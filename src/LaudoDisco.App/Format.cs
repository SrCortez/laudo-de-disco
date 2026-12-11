using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App;

/// <summary>
/// Tamanhos no formato do idioma do programa ("2,5 GB" em portugues, "2.5 GB" em ingles), nunca o da regiao do Windows.
/// GB e MB sao de 1024, como no Explorador do Windows.
/// </summary>
public static class Format
{
    private const double Mib = 1024.0 * 1024;
    private const double Gib = Mib * 1024;

    public static string Size(long bytes) => bytes >= Gib
        ? (bytes / Gib).ToString("0.0", IdiomaDoPrograma.Cultura) + " GB"
        : (bytes / Mib).ToString("0", IdiomaDoPrograma.Cultura) + " MB";
}
