using System.Buffers.Binary;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Leitura;

/// <summary>
/// Em que discos fisicos fica a pasta de um caminho (uma pasta do disco C: fica no disco 0, por exemplo). Serve para o programa
/// recusar gravar um arquivo no proprio disco analisado. So pergunta ao Windows: o volume e aberto sem acesso nenhum.
/// </summary>
public static class DiscosDoCaminho
{
    /// <summary>Cabecalho de VOLUME_DISK_EXTENTS: a quantidade (4 bytes) e o alinhamento ate 8.</summary>
    const int Cabecalho = 8;

    /// <summary>Tamanho de cada DISK_EXTENT: numero do disco (4), alinhamento (4), inicio (8) e tamanho (8).</summary>
    const int TamanhoDoTrecho = 24;

    /// <summary>Volumes comuns ficam em um disco so; 32 cobre os volumes espalhados por varios discos.</summary>
    const int MaximoDeTrechos = 32;

    /// <summary>
    /// Os indices dos discos fisicos (os N de \\.\PhysicalDriveN) onde fica o caminho. Lista vazia quando nao da para
    /// saber: pasta de rede, caminho sem letra de unidade ou volume que o Windows nao deixou consultar.
    /// </summary>
    public static IReadOnlyList<int> De(string caminho)
    {
        if (LetraDe(caminho) is not { } letra) return [];
        using var volume = Nativo.TentarAbrirVolume(letra);
        if (volume is null) return [];
        var resposta = new byte[Cabecalho + TamanhoDoTrecho * MaximoDeTrechos];
        try
        {
            var devolvidos = Nativo.Enviar(volume, Nativo.IoctlVolumeGetVolumeDiskExtents, resposta, 0, "DiscosDoVolume");
            return Ler(resposta.AsSpan(0, devolvidos));
        }
        catch (ErroDeLeitura)
        {
            return [];
        }
    }

    /// <summary>A letra da unidade de um caminho completo ("C" em "C:\pasta\arquivo.json"); nulo se nao tiver.</summary>
    internal static char? LetraDe(string caminho)
    {
        string raiz;
        try
        {
            raiz = Path.GetPathRoot(Path.GetFullPath(caminho)) ?? "";
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException or IOException
                                      or System.Security.SecurityException)
        {
            return null;
        }
        return raiz.Length >= 2 && raiz[1] == ':' && char.IsAsciiLetter(raiz[0]) ? char.ToUpperInvariant(raiz[0]) : null;
    }

    /// <summary>Os numeros de disco de uma resposta VOLUME_DISK_EXTENTS, sem repetir e em ordem.</summary>
    internal static IReadOnlyList<int> Ler(ReadOnlySpan<byte> resposta)
    {
        if (resposta.Length < Cabecalho) return [];
        var quantidade = BinaryPrimitives.ReadUInt32LittleEndian(resposta);
        var discos = new SortedSet<int>();
        for (var i = 0; i < quantidade && Cabecalho + (i + 1) * TamanhoDoTrecho <= resposta.Length; i++)
            discos.Add((int)BinaryPrimitives.ReadUInt32LittleEndian(resposta[(Cabecalho + i * TamanhoDoTrecho)..]));
        return [.. discos];
    }
}
