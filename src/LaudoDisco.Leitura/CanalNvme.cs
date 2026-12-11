// Excecao registrada a regra dos 30 segundos de tempo limite por comando: IOCTL_STORAGE_QUERY_PROPERTY nao tem campo
// de tempo limite, entao a regra nao se aplica a este canal (quem limita o tempo e o driver do Windows). Limitar o
// tempo aqui exigiria E/S sobreposta (overlapped), com mais funcoes nativas, e este projeto escolheu nao declarar
// nenhuma alem de CreateFileW e DeviceIoControl.

using System.Buffers.Binary;
using LaudoDisco.Core.Leitura;
using Microsoft.Win32.SafeHandles;

namespace LaudoDisco.Leitura;

/// <summary>
/// Le um NVMe pelas consultas de propriedade do Windows (IOCTL_STORAGE_QUERY_PROPERTY com
/// STORAGE_PROTOCOL_SPECIFIC_DATA), como descrito em "Working with NVMe drives". Nao usa passagem de comando.
/// </summary>
/// <remarks>Sem tempo limite proprio: ver o comentario no topo deste arquivo.</remarks>
internal sealed class CanalNvme(SafeFileHandle disco) : ICanalDeDisco
{
    // Entrada: STORAGE_PROPERTY_QUERY ate AdditionalParameters (PropertyId @0, QueryType @4), seguida de
    // STORAGE_PROTOCOL_SPECIFIC_DATA @8 e do espaco para os dados.
    // Saida: STORAGE_PROTOCOL_DATA_DESCRIPTOR (Version @0, Size @4, ProtocolSpecificData @8; sizeof = 48),
    // com os dados em 8 + ProtocolDataOffset.
    // STORAGE_PROTOCOL_SPECIFIC_DATA (winioctl.h), sizeof = 40: ProtocolType @0, DataType @4,
    // ProtocolDataRequestValue @8, ProtocolDataRequestSubValue @12, ProtocolDataOffset @16, ProtocolDataLength @20,
    // FixedProtocolReturnData @24, ProtocolDataRequestSubValue2..4 (ou Reserved[3]) @28..39.
    internal const int PosDadosDoProtocolo = 8;
    internal const int TamanhoDosDadosDoProtocolo = 40;
    internal const int TamanhoDoDescritor = PosDadosDoProtocolo + TamanhoDosDadosDoProtocolo;   // 48
    const int PosTipoDeProtocolo = PosDadosDoProtocolo + 0;
    const int PosTipoDeDado = PosDadosDoProtocolo + 4;
    const int PosValor = PosDadosDoProtocolo + 8;
    const int PosSubvalor = PosDadosDoProtocolo + 12;
    const int PosDeslocamento = PosDadosDoProtocolo + 16;
    const int PosTamanho = PosDadosDoProtocolo + 20;

    internal const uint StorageAdapterProtocolSpecificProperty = 49;
    internal const uint StorageDeviceProtocolSpecificProperty = 50;
    const uint PropertyStandardQuery = 0;
    const uint ProtocolTypeNvme = 3;
    internal const uint NvmeDataTypeIdentify = 1;
    internal const uint NvmeDataTypeLogPage = 2;
    const uint IdentifyCnsController = 1;
    const uint LogPageSaude = 2;

    internal const int TamanhoDaIdentidade = 4096;
    internal const int TamanhoDaSaude = 512;

    public string Nome => "nvme";
    public bool EhNvme => true;

    public byte[] LerBlocoAta(Core.Ata.ComandoAta comando) => throw new NotSupportedException("O canal NVMe não envia comandos ATA.");
    public void DispararAutotesteCurto() => throw new NotSupportedException("O canal NVMe não envia comandos ATA.");
    public LeituraDeEstado LerEstadoGeral() => throw new NotSupportedException("O canal NVMe não envia comandos ATA.");

    /// <summary>Identify Controller (CNS 1), pedido ao adaptador.</summary>
    public byte[] LerIdentidadeNvme() =>
        Consultar("NvmeIdentidade", StorageAdapterProtocolSpecificProperty, NvmeDataTypeIdentify,
            IdentifyCnsController, 0, TamanhoDaIdentidade);

    /// <summary>
    /// SMART / Health Information (log 02h), pedido ao dispositivo. O subvalor e a parte baixa do deslocamento
    /// dentro do log ("Working with NVMe drives", exemplo Get Log Pages): 0 = desde o inicio.
    /// </summary>
    public byte[] LerSaudeNvme() =>
        Consultar("NvmeSaude", StorageDeviceProtocolSpecificProperty, NvmeDataTypeLogPage,
            LogPageSaude, 0, TamanhoDaSaude);

    public void Dispose() => disco.Dispose();

    byte[] Consultar(string etapa, uint propriedade, uint tipoDeDado, uint valor, uint subvalor, int tamanho)
    {
        var buffer = MontarConsulta(propriedade, tipoDeDado, valor, subvalor, tamanho);
        var devolvidos = Nativo.Enviar(disco, Nativo.IoctlStorageQueryProperty, buffer, buffer.Length, etapa);
        return ExtrairDados(buffer.AsSpan(0, devolvidos), tamanho, etapa);
    }

    internal static byte[] MontarConsulta(uint propriedade, uint tipoDeDado, uint valor, uint subvalor, int tamanho)
    {
        var buffer = new byte[TamanhoDoDescritor + tamanho];
        var s = buffer.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s, propriedade);
        BinaryPrimitives.WriteUInt32LittleEndian(s[4..], PropertyStandardQuery);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTipoDeProtocolo..], ProtocolTypeNvme);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTipoDeDado..], tipoDeDado);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosValor..], valor);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosSubvalor..], subvalor);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosDeslocamento..], TamanhoDosDadosDoProtocolo);
        BinaryPrimitives.WriteUInt32LittleEndian(s[PosTamanho..], (uint)tamanho);
        return buffer;
    }

    /// <summary>Confere o STORAGE_PROTOCOL_DATA_DESCRIPTOR devolvido e copia os dados pedidos.</summary>
    internal static byte[] ExtrairDados(ReadOnlySpan<byte> resposta, int tamanho, string etapa)
    {
        if (resposta.Length < TamanhoDoDescritor)
            throw new ErroDeLeitura(etapa, 0, Avisos.RespostaIncompleta, Detalhe(resposta));

        var versao = BinaryPrimitives.ReadUInt32LittleEndian(resposta);
        var tamanhoDoDescritor = BinaryPrimitives.ReadUInt32LittleEndian(resposta[4..]);
        if (versao != TamanhoDoDescritor || tamanhoDoDescritor != TamanhoDoDescritor)
            throw new ErroDeLeitura(etapa, 0, Avisos.FormatoDesconhecido, Detalhe(resposta));

        var deslocamento = BinaryPrimitives.ReadUInt32LittleEndian(resposta[PosDeslocamento..]);
        var devolvido = BinaryPrimitives.ReadUInt32LittleEndian(resposta[PosTamanho..]);
        if (deslocamento < TamanhoDosDadosDoProtocolo || devolvido < tamanho)
            throw new ErroDeLeitura(etapa, 0, Avisos.DadosAMenos(devolvido, tamanho), Detalhe(resposta));

        var inicio = (long)PosDadosDoProtocolo + deslocamento;
        if (inicio + tamanho > resposta.Length)
            throw new ErroDeLeitura(etapa, 0, Avisos.DadosAMenos(Math.Max(0, resposta.Length - inicio), tamanho),
                Detalhe(resposta));
        return resposta.Slice((int)inicio, tamanho).ToArray();
    }

    /// <summary>Diagnostico: bytes devolvidos e os primeiros 48 (o STORAGE_PROTOCOL_DATA_DESCRIPTOR) em hexadecimal.</summary>
    internal static string Detalhe(ReadOnlySpan<byte> resposta) =>
        $"devolvidos={resposta.Length}; inicio={Convert.ToHexString(resposta[..Math.Min(resposta.Length, TamanhoDoDescritor)])}";
}
