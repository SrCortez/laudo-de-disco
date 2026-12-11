using System.Buffers.Binary;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Leitura;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>
/// Fala ATA embrulhado em SCSI (SAT, comando ATA PASS-THROUGH de 12 ou 16 bytes) pelo IOCTL_SCSI_PASS_THROUGH.
/// E o caminho dos adaptadores USB e de controladoras que nao aceitam o IOCTL_ATA_PASS_THROUGH.
/// </summary>
internal sealed class CanalSat : ICanalDeDisco
{
    // SCSI_PASS_THROUGH (ntddscsi.h), x64, sizeof = 56:
    // Length (USHORT) @0, ScsiStatus @2, PathId @3, TargetId @4, Lun @5, CdbLength @6, SenseInfoLength @7,
    // DataIn @8, [3 de alinhamento] @9, DataTransferLength (ULONG) @12, TimeOutValue (ULONG) @16,
    // [4 de alinhamento] @20, DataBufferOffset (ULONG_PTR) @24, SenseInfoOffset (ULONG) @32, Cdb[16] @36,
    // [4 de alinhamento] @52.
    // Depois do cabecalho: 32 bytes de sense @56 e o bloco de 512 bytes @88.
    internal const int TamanhoDoCabecalho = 56;
    internal const int TamanhoDoSense = 32;
    internal const int PosSense = TamanhoDoCabecalho;
    internal const int PosDados = PosSense + TamanhoDoSense;   // 88, alinhado em 8
    internal const int TamanhoDoBloco = 512;
    const int PosScsiStatus = 2;
    const int PosTamanhoDoCdb = 6;
    const int PosTamanhoDoSense = 7;
    const int PosDirecao = 8;
    const int PosTamanhoDosDados = 12;
    const int PosTempoLimite = 16;
    const int PosDeslocamentoDosDados = 24;
    const int PosDeslocamentoDoSense = 32;
    internal const int PosCdb = 36;

    const byte ScsiIoctlDataIn = 1;
    const byte ScsiIoctlDataUnspecified = 2;

    readonly SafeFileHandle disco;
    readonly int tamanhoDoCdb;

    public CanalSat(SafeFileHandle disco, int tamanhoDoCdb)
    {
        if (tamanhoDoCdb is not (12 or 16))
            throw new ArgumentOutOfRangeException(nameof(tamanhoDoCdb), "O CDB do SAT tem 12 ou 16 bytes.");
        this.disco = disco;
        this.tamanhoDoCdb = tamanhoDoCdb;
    }

    public string Nome => tamanhoDoCdb == 12 ? "sat12" : "sat16";
    public bool EhNvme => false;

    public byte[] LerBlocoAta(ComandoAta comando)
    {
        comando.Validar();
        var etapa = CanalAta.EtapaDe(comando);
        if (!comando.DevolveDados)
            throw new InvalidOperationException("Este comando não devolve bloco de dados.");

        var buffer = MontarPedido(comando, tamanhoDoCdb);
        var devolvidos = Nativo.Enviar(disco, Nativo.IoctlScsiPassThrough, buffer, buffer.Length, etapa);
        return ExtrairBloco(buffer, devolvidos, etapa);
    }

    public LeituraDeEstado LerEstadoGeral()
    {
        var comando = ComandoAta.SmartEstadoGeral;
        comando.Validar();
        var etapa = CanalAta.EtapaDe(comando);

        var buffer = MontarPedido(comando, tamanhoDoCdb);
        var devolvidos = Nativo.Enviar(disco, Nativo.IoctlScsiPassThrough, buffer, buffer.Length, etapa);
        return LerEstadoDaResposta(buffer, devolvidos, etapa);
    }

    public void DispararAutotesteCurto()
    {
        var comando = ComandoAta.SmartAutotesteCurto;
        comando.Validar();
        var etapa = CanalAta.EtapaDe(comando);

        var buffer = MontarPedido(comando, tamanhoDoCdb);
        var devolvidos = Nativo.Enviar(disco, Nativo.IoctlScsiPassThrough, buffer, buffer.Length, etapa);
        ConferirComandoSemDados(buffer, devolvidos, etapa);
    }

    /// <summary>
    /// Julga a resposta de um comando sem dados enviado com CK_COND. Um adaptador que entende o SAT responde CHECK
    /// CONDITION com os registradores ATA no sense; so isso prova que o comando chegou ao disco. Aceita apenas o
    /// estado SCSI 02h com status ATA presente (formato fixo: chave 01h RECOVERED ERROR, ASC/ASCQ 00h/1Dh "ATA
    /// PASS-THROUGH INFORMATION AVAILABLE"; ou descritor 09h) e bit ERR desligado. GOOD sem sense, outra chave
    /// (por exemplo ILLEGAL REQUEST) ou sense sem o status ATA e recusa.
    /// </summary>
    internal static void ConferirComandoSemDados(ReadOnlySpan<byte> buffer, int devolvidos, string etapa)
    {
        if (devolvidos < TamanhoDoCabecalho)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaIncompleta, Detalhe(buffer, devolvidos));
        var estadoScsi = buffer[PosScsiStatus];
        if (estadoScsi != 0x02)
            throw new ErroDeLeitura(etapa, 0, Avisos.AdaptadorRecusou(estadoScsi), Detalhe(buffer, devolvidos));
        var statusAta = LerStatusAtaDoSense(SenseDevolvido(buffer, devolvidos));
        if (statusAta is not { } s)
            throw new ErroDeLeitura(etapa, 0, Avisos.AdaptadorRecusou(estadoScsi), Detalhe(buffer, devolvidos));
        if ((s & 0x01) != 0)
            throw new ErroDeLeitura(etapa, 0, Avisos.AtaRecusou(s, 0), Detalhe(buffer, devolvidos));
    }

    /// <summary>
    /// Registrador de estado ATA no sense, ou nulo se o sense nao e do tipo "informacao ATA disponivel". Formato fixo:
    /// chave 01h e ASC/ASCQ 00h/1Dh (exige 14 bytes), estado no byte 4. Descritor: o descritor 09h, estado no byte 13.
    /// </summary>
    internal static byte? LerStatusAtaDoSense(ReadOnlySpan<byte> sense)
    {
        if (sense.Length < 1) return null;
        switch (sense[0] & 0x7F)
        {
            case 0x70 or 0x71:
                if (sense.Length < 14) return null;
                return (sense[2] & 0x0F) == 0x01 && sense[12] == 0x00 && sense[13] == 0x1D ? sense[4] : null;
            case 0x72 or 0x73:
                if (sense.Length < 8) return null;
                var fim = Math.Min(sense.Length, 8 + sense[7]);
                var i = 8;
                while (i + 2 <= fim)
                {
                    var tamanho = sense[i + 1] + 2;
                    if (i + tamanho > fim) break;
                    if (sense[i] == 0x09 && tamanho >= 14) return sense[i + 13];
                    i += tamanho;
                }
                return null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Julga a resposta de um comando com dados: o buffer inteiro do pedido, com <paramref name="devolvidos"/>
    /// bytes preenchidos pelo Windows. Exige cabecalho inteiro, estado SCSI GOOD, DataTransferLength devolvido e
    /// bytes devolvidos que cobrem o bloco de 512.
    /// </summary>
    internal static byte[] ExtrairBloco(ReadOnlySpan<byte> buffer, int devolvidos, string etapa)
    {
        if (devolvidos < TamanhoDoCabecalho)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaIncompleta, Detalhe(buffer, devolvidos));

        var estadoScsi = buffer[PosScsiStatus];
        if (estadoScsi != 0)
            throw new ErroDeLeitura(etapa, 0, Avisos.AdaptadorRecusou(estadoScsi), Detalhe(buffer, devolvidos));

        var transferidos = BinaryPrimitives.ReadUInt32LittleEndian(buffer[PosTamanhoDosDados..]);
        var noBuffer = Math.Max(0, devolvidos - PosDados);
        if (transferidos < TamanhoDoBloco || noBuffer < TamanhoDoBloco)
            throw new ErroDeLeitura(etapa, 0, Avisos.DadosAMenos(Math.Min(transferidos, noBuffer), TamanhoDoBloco),
                Detalhe(buffer, devolvidos));
        return buffer.Slice(PosDados, TamanhoDoBloco).ToArray();
    }

    /// <summary>
    /// Julga a resposta do SMART RETURN STATUS. Com CK_COND ligado o disco responde CHECK CONDITION de proposito:
    /// o resultado vem no sense. Sem assinatura conhecida, o estado fica Desconhecido e o detalhe diz o que voltou.
    /// </summary>
    internal static LeituraDeEstado LerEstadoDaResposta(ReadOnlySpan<byte> buffer, int devolvidos, string etapa)
    {
        if (devolvidos < TamanhoDoCabecalho)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaIncompleta, Detalhe(buffer, devolvidos));
        var estado = LerEstadoDoSense(SenseDevolvido(buffer, devolvidos));
        return new LeituraDeEstado(estado, estado == EstadoGeralSmart.Desconhecido ? Detalhe(buffer, devolvidos) : null);
    }

    /// <summary>O sense que o Windows de fato devolveu: SenseInfoLength de saida, limitado ao espaco e aos bytes devolvidos.</summary>
    static ReadOnlySpan<byte> SenseDevolvido(ReadOnlySpan<byte> buffer, int devolvidos)
    {
        var tamanho = Math.Min((int)buffer[PosTamanhoDoSense], TamanhoDoSense);
        tamanho = Math.Min(tamanho, Math.Max(0, devolvidos - PosSense));
        return buffer.Slice(PosSense, tamanho);
    }

    /// <summary>
    /// Diagnostico da resposta: bytes devolvidos e, com o cabecalho inteiro, ScsiStatus (hexadecimal),
    /// DataTransferLength e SenseInfoLength de saida e o sense devolvido.
    /// </summary>
    internal static string Detalhe(ReadOnlySpan<byte> buffer, int devolvidos)
    {
        if (devolvidos < TamanhoDoCabecalho) return $"devolvidos={devolvidos}";
        return $"devolvidos={devolvidos}; estadoScsi={buffer[PosScsiStatus]:X2}; " +
               $"transferidos={BinaryPrimitives.ReadUInt32LittleEndian(buffer[PosTamanhoDosDados..])}; " +
               $"tamanhoDoSense={buffer[PosTamanhoDoSense]}; " +
               $"sense={Convert.ToHexString(SenseDevolvido(buffer, devolvidos))}";
    }

    public byte[] LerIdentidadeNvme() => throw new NotSupportedException("O canal SAT não lê NVMe.");
    public byte[] LerSaudeNvme() => throw new NotSupportedException("O canal SAT não lê NVMe.");

    public void Dispose() => disco.Dispose();

    /// <summary>Monta SCSI_PASS_THROUGH, o espaco do sense e (com dados) o bloco de 512 bytes.</summary>
    internal static byte[] MontarPedido(ComandoAta comando, int tamanhoDoCdb)
    {
        var cdb = MontarCdb(comando, tamanhoDoCdb);
        var buffer = new byte[comando.DevolveDados ? PosDados + TamanhoDoBloco : PosDados];
        var s = buffer.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(s, TamanhoDoCabecalho);
        s[PosTamanhoDoCdb] = (byte)cdb.Length;
        s[PosTamanhoDoSense] = TamanhoDoSense;
        s[PosDirecao] = comando.DevolveDados ? ScsiIoctlDataIn : ScsiIoctlDataUnspecified;
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTamanhoDosDados..], comando.DevolveDados ? TamanhoDoBloco : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTempoLimite..], Nativo.TempoLimiteSegundos);
        BinaryPrimitives.WriteUInt64LittleEndian(s[PosDeslocamentoDosDados..], comando.DevolveDados ? PosDados : 0ul);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosDeslocamentoDoSense..], PosSense);
        cdb.CopyTo(s[PosCdb..]);
        return buffer;
    }

    /// <summary>
    /// CDB do ATA PASS-THROUGH (SAT). Byte 1: protocolo PIO de entrada (4 &lt;&lt; 1 = 08h) ou sem dados (3 &lt;&lt; 1 = 06h).
    /// Byte 2: 0Eh = T_DIR do disco, BYTE_BLOCK, T_LENGTH no campo contagem; 20h = CK_COND (pede os registradores).
    /// </summary>
    internal static byte[] MontarCdb(ComandoAta comando, int tamanhoDoCdb)
    {
        comando.Validar();
        var protocolo = comando.DevolveDados ? (byte)0x08 : (byte)0x06;
        var transferencia = comando.DevolveDados ? (byte)0x0E : (byte)0x20;
        var cdb = new byte[tamanhoDoCdb];
        switch (tamanhoDoCdb)
        {
            case 12:
                cdb[0] = 0xA1;
                cdb[1] = protocolo;
                cdb[2] = transferencia;
                cdb[3] = comando.Recurso;
                cdb[4] = comando.Contagem;
                cdb[5] = comando.LbaBaixo;
                cdb[6] = comando.LbaMedio;
                cdb[7] = comando.LbaAlto;
                cdb[8] = CanalAta.Dispositivo;
                cdb[9] = comando.Comando;
                break;
            case 16:
                cdb[0] = 0x85;
                cdb[1] = protocolo;
                cdb[2] = transferencia;
                cdb[4] = comando.Recurso;
                cdb[6] = comando.Contagem;
                cdb[8] = comando.LbaBaixo;
                cdb[10] = comando.LbaMedio;
                cdb[12] = comando.LbaAlto;
                cdb[13] = CanalAta.Dispositivo;
                cdb[14] = comando.Comando;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(tamanhoDoCdb), "O CDB do SAT tem 12 ou 16 bytes.");
        }
        return cdb;
    }

    /// <summary>
    /// Le a assinatura do SMART RETURN STATUS no sense devolvido com CK_COND ligado. O codigo de resposta (byte 0,
    /// 7 bits de baixo) diz o formato:
    /// <list type="bullet">
    /// <item>72h/73h (descritor): procura o descritor ATA Status Return (09h); LBA medio no byte 9 e alto no byte 11
    /// do descritor.</item>
    /// <item>70h/71h (fixo, SAT "ATA PASS-THROUGH ... fixed format sense data"): INFORMATION, bytes 3 a 6 = ERROR,
    /// STATUS, DEVICE, COUNT(7:0); COMMAND-SPECIFIC INFORMATION, bytes 8 a 11 = flags, LBA(7:0), LBA(15:8),
    /// LBA(23:16). Logo LBA medio no byte 10 e alto no byte 11; exige pelo menos 12 bytes.</item>
    /// </list>
    /// Qualquer outra forma, ou sense curto demais = Desconhecido.
    /// </summary>
    internal static EstadoGeralSmart LerEstadoDoSense(ReadOnlySpan<byte> sense)
    {
        if (sense.Length < 1) return EstadoGeralSmart.Desconhecido;
        return (sense[0] & 0x7F) switch
        {
            0x70 or 0x71 => sense.Length < 12
                ? EstadoGeralSmart.Desconhecido
                : CanalAta.EstadoPorAssinatura(sense[10], sense[11]),
            0x72 or 0x73 => LerEstadoDoSenseDescritor(sense),
            _ => EstadoGeralSmart.Desconhecido,
        };
    }

    static EstadoGeralSmart LerEstadoDoSenseDescritor(ReadOnlySpan<byte> sense)
    {
        if (sense.Length < 8) return EstadoGeralSmart.Desconhecido;

        var fim = Math.Min(sense.Length, 8 + sense[7]);
        var i = 8;
        while (i + 2 <= fim)
        {
            var codigo = sense[i];
            var tamanho = sense[i + 1] + 2;
            if (i + tamanho > fim) break;
            if (codigo == 0x09 && tamanho >= 14)
                return CanalAta.EstadoPorAssinatura(sense[i + 9], sense[i + 11]);
            i += tamanho;
        }
        return EstadoGeralSmart.Desconhecido;
    }
}
