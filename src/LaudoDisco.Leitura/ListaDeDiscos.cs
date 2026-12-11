using System.Buffers.Binary;
using System.Text;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Leitura;

/// <summary>Lista os discos fisicos e o que o Windows sabe deles, sem enviar comando nenhum ao disco.</summary>
internal static class ListaDeDiscos
{
    const int MaiorIndice = 31;
    const int TamanhoDaResposta = 1024;
    const int CodigoNaoExiste = 2;   // ERROR_FILE_NOT_FOUND: nao ha disco com esse numero

    // STORAGE_PROPERTY_QUERY (winioctl.h): PropertyId (4) @0, QueryType (4) @4, AdditionalParameters[1] @8;
    // sizeof = 12 com o alinhamento de 4.
    const int TamanhoDaConsulta = 12;
    const uint StorageDeviceProperty = 0;
    const uint PropertyStandardQuery = 0;

    // STORAGE_DEVICE_DESCRIPTOR (winioctl.h), deslocamentos:
    // Version @0, Size @4, DeviceType @8, DeviceTypeModifier @9, RemovableMedia @10, CommandQueueing @11,
    // VendorIdOffset @12, ProductIdOffset @16, ProductRevisionOffset @20, SerialNumberOffset @24, BusType @28,
    // RawPropertiesLength @32, RawDeviceProperties @36.
    const int PosTamanho = 4;
    const int PosRemovivel = 10;
    const int PosFabricante = 12;
    const int PosProduto = 16;
    const int PosSerie = 24;
    const int PosBarramento = 28;
    const int MinimoDoDescritor = 32;   // ate o fim de BusType

    /// <param name="codigosDeErro">Recebe os codigos do Windows de cada disco que nao abriu, menos o 2 (nao existe).</param>
    public static IReadOnlyList<DescritorWindows> Listar(List<int> codigosDeErro)
    {
        var discos = new List<DescritorWindows>();
        for (var indice = 0; indice <= MaiorIndice; indice++)
        {
            using var disco = Nativo.TentarAbrir(indice, Nativo.SemAcesso, out var codigo);
            if (disco is null)
            {
                if (codigo != CodigoNaoExiste) codigosDeErro.Add(codigo);
                continue;
            }

            byte[] resposta;
            try
            {
                var buffer = new byte[TamanhoDaResposta];
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(0), StorageDeviceProperty);
                BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4), PropertyStandardQuery);
                var devolvidos = Nativo.Enviar(disco, Nativo.IoctlStorageQueryProperty, buffer, TamanhoDaConsulta,
                    "Listar");
                resposta = buffer[..devolvidos];
            }
            catch (ErroDeLeitura)
            {
                resposta = [];   // o disco existe, mas o Windows nao o descreveu
            }

            discos.Add(LerDescritor(resposta, indice, LerTamanho(indice)));
        }
        return discos;
    }

    /// <summary>O tamanho exige GENERIC_READ; se o Windows negar, fica 0.</summary>
    static ulong LerTamanho(int indice)
    {
        using var disco = Nativo.TentarAbrir(indice, Nativo.GenericRead, out _);
        return disco is null ? 0 : Nativo.LerTamanho(disco) ?? 0;
    }

    /// <summary>Le um STORAGE_DEVICE_DESCRIPTOR devolvido pelo Windows, conferindo cada deslocamento.</summary>
    internal static DescritorWindows LerDescritor(ReadOnlySpan<byte> resposta, int indice, ulong bytes)
    {
        if (resposta.Length < MinimoDoDescritor)
            return new DescritorWindows(indice, Barramento.Desconhecido, "", "", "", bytes, false);

        var tamanhoDeclarado = BinaryPrimitives.ReadUInt32LittleEndian(resposta[PosTamanho..]);
        var limite = (int)Math.Min((uint)resposta.Length, tamanhoDeclarado);
        var dados = resposta[..Math.Max(limite, MinimoDoDescritor)];

        return new DescritorWindows(
            indice,
            BarramentoDe(BinaryPrimitives.ReadUInt32LittleEndian(dados[PosBarramento..])),
            Texto(dados, BinaryPrimitives.ReadUInt32LittleEndian(dados[PosFabricante..])),
            Texto(dados, BinaryPrimitives.ReadUInt32LittleEndian(dados[PosProduto..])),
            Texto(dados, BinaryPrimitives.ReadUInt32LittleEndian(dados[PosSerie..])),
            bytes,
            dados[PosRemovivel] != 0);
    }

    /// <summary>STORAGE_BUS_TYPE: 3 BusTypeAta e 11 BusTypeSata, 7 BusTypeUsb, 17 BusTypeNvme.</summary>
    internal static Barramento BarramentoDe(uint tipo) => tipo switch
    {
        3 or 11 => Barramento.Sata,
        7 => Barramento.Usb,
        17 => Barramento.Nvme,
        _ => Barramento.Outro,
    };

    /// <summary>Texto terminado em zero no deslocamento dado; 0 ou fora da resposta = ausente.</summary>
    static string Texto(ReadOnlySpan<byte> dados, uint deslocamento)
    {
        if (deslocamento == 0 || deslocamento < MinimoDoDescritor || deslocamento >= (uint)dados.Length) return "";
        var resto = dados[(int)deslocamento..];
        var fim = resto.IndexOf((byte)0);
        if (fim >= 0) resto = resto[..fim];
        return Encoding.Latin1.GetString(resto).Trim();
    }
}
