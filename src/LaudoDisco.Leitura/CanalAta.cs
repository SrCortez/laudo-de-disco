using System.Buffers.Binary;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Leitura;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>Fala ATA direto com o disco pelo IOCTL_ATA_PASS_THROUGH (discos SATA ligados na placa-mae).</summary>
internal sealed class CanalAta(SafeFileHandle disco) : ICanalDeDisco
{
    // ATA_PASS_THROUGH_EX (ntddscsi.h), x64, sizeof = 48:
    // Length (USHORT) @0, AtaFlags (USHORT) @2, PathId @4, TargetId @5, Lun @6, ReservedAsUchar @7,
    // DataTransferLength (ULONG) @8, TimeOutValue (ULONG) @12, ReservedAsUlong (ULONG) @16, [4 de alinhamento] @20,
    // DataBufferOffset (ULONG_PTR) @24, PreviousTaskFile[8] @32, CurrentTaskFile[8] @40.
    internal const int TamanhoDoCabecalho = 48;
    internal const int TamanhoDoBloco = 512;
    const int PosAtaFlags = 2;
    const int PosTamanhoDosDados = 8;
    const int PosTempoLimite = 12;
    const int PosDeslocamentoDosDados = 24;
    internal const int PosTaskFile = 40;

    const ushort AtaFlagsDrdyRequired = 0x01;
    const ushort AtaFlagsDataIn = 0x02;

    /// <summary>Byte de dispositivo do task file (bit 5 e 7 ligados, dispositivo 0).</summary>
    internal const byte Dispositivo = 0xA0;

    public string Nome => "ata";
    public bool EhNvme => false;

    public byte[] LerBlocoAta(ComandoAta comando)
    {
        comando.Validar();
        var etapa = EtapaDe(comando);
        if (!comando.DevolveDados)
            throw new InvalidOperationException("Este comando não devolve bloco de dados.");

        return ExtrairBloco(Executar(comando, etapa), etapa);
    }

    public LeituraDeEstado LerEstadoGeral()
    {
        var comando = ComandoAta.SmartEstadoGeral;
        comando.Validar();
        var etapa = EtapaDe(comando);
        return LerEstadoDaResposta(Executar(comando, etapa), etapa);
    }

    public void DispararAutotesteCurto()
    {
        var comando = ComandoAta.SmartAutotesteCurto;
        comando.Validar();
        var etapa = EtapaDe(comando);
        ConferirTaskFile(Executar(comando, etapa), etapa);
    }

    public byte[] LerIdentidadeNvme() => throw new NotSupportedException("O canal ATA não lê NVMe.");
    public byte[] LerSaudeNvme() => throw new NotSupportedException("O canal ATA não lê NVMe.");

    public void Dispose() => disco.Dispose();

    /// <summary>Envia o pedido e devolve so a parte da resposta que o Windows diz ter preenchido.</summary>
    byte[] Executar(ComandoAta comando, string etapa)
    {
        var buffer = MontarPedido(comando);
        var devolvidos = Nativo.Enviar(disco, Nativo.IoctlAtaPassThrough, buffer, buffer.Length, etapa);
        return buffer[..devolvidos];
    }

    /// <summary>
    /// Julga a resposta de um comando com dados (ja cortada nos bytes devolvidos): cabecalho inteiro, bit ERR
    /// desligado, DataTransferLength de saida e bytes devolvidos que cobrem o bloco de 512.
    /// </summary>
    internal static byte[] ExtrairBloco(ReadOnlySpan<byte> resposta, string etapa)
    {
        ConferirTaskFile(resposta, etapa);
        var transferidos = BinaryPrimitives.ReadUInt32LittleEndian(resposta[PosTamanhoDosDados..]);
        var noBuffer = resposta.Length - TamanhoDoCabecalho;
        if (transferidos < TamanhoDoBloco || noBuffer < TamanhoDoBloco)
            throw new ErroDeLeitura(etapa, 0, Avisos.DadosAMenos(Math.Min(transferidos, noBuffer), TamanhoDoBloco),
                Detalhe(resposta));
        return resposta.Slice(TamanhoDoCabecalho, TamanhoDoBloco).ToArray();
    }

    /// <summary>
    /// Julga a resposta do SMART RETURN STATUS (ja cortada nos bytes devolvidos): cabecalho inteiro, bit ERR
    /// desligado e a assinatura em CurrentTaskFile [3] LBA medio e [4] LBA alto. Sem assinatura conhecida, o
    /// estado fica Desconhecido e o detalhe diz o que voltou.
    /// </summary>
    internal static LeituraDeEstado LerEstadoDaResposta(ReadOnlySpan<byte> resposta, string etapa)
    {
        ConferirTaskFile(resposta, etapa);
        var estado = EstadoPorAssinatura(resposta[PosTaskFile + 3], resposta[PosTaskFile + 4]);
        return new LeituraDeEstado(estado, estado == EstadoGeralSmart.Desconhecido ? Detalhe(resposta) : null);
    }

    /// <summary>
    /// Diagnostico da resposta: bytes devolvidos pelo Windows e, com o cabecalho inteiro, o DataTransferLength
    /// devolvido e os 8 bytes do CurrentTaskFile.
    /// </summary>
    internal static string Detalhe(ReadOnlySpan<byte> resposta)
    {
        if (resposta.Length < TamanhoDoCabecalho) return $"devolvidos={resposta.Length}";
        return $"devolvidos={resposta.Length}; " +
               $"transferidos={BinaryPrimitives.ReadUInt32LittleEndian(resposta[PosTamanhoDosDados..])}; " +
               $"arquivoDeTarefa={Convert.ToHexString(resposta.Slice(PosTaskFile, 8))}";
    }

    /// <summary>Exige o cabecalho inteiro e o bit 0 (ERR) do registrador de estado, CurrentTaskFile[6], desligado.</summary>
    static void ConferirTaskFile(ReadOnlySpan<byte> resposta, string etapa)
    {
        if (resposta.Length < TamanhoDoCabecalho)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaIncompleta, Detalhe(resposta));
        var estado = resposta[PosTaskFile + 6];
        if ((estado & 0x01) != 0)
            throw new ErroDeLeitura(etapa, 0, Avisos.AtaRecusou(estado, resposta[PosTaskFile]), Detalhe(resposta));
    }

    /// <summary>Monta ATA_PASS_THROUGH_EX seguido do espaco de 512 bytes (so quando o comando devolve dados).</summary>
    internal static byte[] MontarPedido(ComandoAta comando)
    {
        comando.Validar();
        var buffer = new byte[comando.DevolveDados ? TamanhoDoCabecalho + TamanhoDoBloco : TamanhoDoCabecalho];
        var s = buffer.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(s, TamanhoDoCabecalho);
        BinaryPrimitives.WriteUInt16LittleEndian(s[PosAtaFlags..],
            comando.DevolveDados ? (ushort)(AtaFlagsDrdyRequired | AtaFlagsDataIn) : AtaFlagsDrdyRequired);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTamanhoDosDados..], comando.DevolveDados ? TamanhoDoBloco : 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTempoLimite..], Nativo.TempoLimiteSegundos);
        BinaryPrimitives.WriteUInt64LittleEndian(s[PosDeslocamentoDosDados..],
            comando.DevolveDados ? TamanhoDoCabecalho : 0ul);
        s[PosTaskFile + 0] = comando.Recurso;
        s[PosTaskFile + 1] = comando.Contagem;
        s[PosTaskFile + 2] = comando.LbaBaixo;
        s[PosTaskFile + 3] = comando.LbaMedio;
        s[PosTaskFile + 4] = comando.LbaAlto;
        s[PosTaskFile + 5] = Dispositivo;
        s[PosTaskFile + 6] = comando.Comando;
        return buffer;
    }

    /// <summary>SMART RETURN STATUS: LBA medio/alto 4Fh/C2h = sem limite ultrapassado; F4h/2Ch = limite ultrapassado.</summary>
    internal static EstadoGeralSmart EstadoPorAssinatura(byte lbaMedio, byte lbaAlto) => (lbaMedio, lbaAlto) switch
    {
        (0x4F, 0xC2) => EstadoGeralSmart.Bom,
        (0xF4, 0x2C) => EstadoGeralSmart.VaiFalhar,
        _ => EstadoGeralSmart.Desconhecido,
    };

    /// <summary>Nome da etapa usado em <see cref="ErroDeLeitura.Etapa"/>, o mesmo do LeitorDeDiscos.</summary>
    internal static string EtapaDe(ComandoAta comando) =>
        comando == ComandoAta.Identificar ? nameof(ComandoAta.Identificar)
        : comando == ComandoAta.SmartLerValores ? nameof(ComandoAta.SmartLerValores)
        : comando == ComandoAta.SmartLerLimites ? nameof(ComandoAta.SmartLerLimites)
        : comando == ComandoAta.SmartAutotesteCurto ? nameof(ComandoAta.SmartAutotesteCurto)
        : nameof(ComandoAta.SmartEstadoGeral);
}
