using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace LaudoDisco.Core.Idiomas;

/// <summary>
/// Busca de texto do usuario no catalogo do idioma do programa (Textos.resx / Textos.en.resx). A chave se escreve
/// <c>nameof(Chaves.X)</c>, assim chave inexistente nao compila.
/// </summary>
public static partial class Texto
{
    [GeneratedRegex(@"\{@([A-Za-z0-9_]+)\}")]
    private static partial Regex Inclusao();

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Lacuna();

    /// <summary>
    /// Texto da chave no idioma atual, com as lacunas preenchidas na Cultura do programa.
    /// Antes de preencher, troca cada "{@OutraChave}" do valor pelo texto dessa outra chave (um nivel so).
    /// </summary>
    public static string De(string chave, params object?[] lacunas) => DeRecursos(Chaves.ResourceManager, chave, lacunas);

    /// <summary>O mesmo de <see cref="De"/>, para um catalogo de textos de outro projeto (a ferramenta de linha de comando).</summary>
    public static string DeRecursos(ResourceManager recursos, string chave, params object?[] lacunas)
    {
        var valor = recursos.GetString(chave, IdiomaDoPrograma.Cultura)
            ?? throw new InvalidOperationException($"A chave de texto \"{chave}\" nao existe no catalogo.");
        return string.Format(IdiomaDoPrograma.Cultura, Incluir(recursos, valor, chave), lacunas);
    }

    /// <summary>Nulo quando a chave nao existe ou as lacunas nao cabem no valor (nunca lanca).</summary>
    public static string? Tentar(string chave, IReadOnlyList<string> lacunas)
    {
        try
        {
            var valor = Chaves.ResourceManager.GetString(chave, IdiomaDoPrograma.Cultura);
            if (valor is null) return null;
            return string.Format(IdiomaDoPrograma.Cultura, Incluir(Chaves.ResourceManager, valor, chave), lacunas.Cast<object?>().ToArray());
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or MissingManifestResourceException)
        {
            return null;
        }
    }

    /// <summary>
    /// Como <see cref="Tentar"/>, mas tambem nulo quando o numero de lacunas e diferente do que o valor usa (a maior
    /// lacuna {n} + 1, com as inclusoes ja trocadas; {{ e }} nao sao lacunas). Para codigo lido de arquivo: lacuna a mais
    /// ou a menos quer dizer que o codigo nao e o que este programa conhece. Nunca lanca.
    /// </summary>
    public static string? TentarExato(string chave, IReadOnlyList<string> lacunas)
    {
        try
        {
            var valor = Chaves.ResourceManager.GetString(chave, IdiomaDoPrograma.Cultura);
            if (valor is null) return null;
            var completo = Incluir(Chaves.ResourceManager, valor, chave);
            var semEscapes = completo.Replace("{{", "", StringComparison.Ordinal).Replace("}}", "", StringComparison.Ordinal);
            var usadas = Lacuna().Matches(semEscapes).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + 1)
                .DefaultIfEmpty(0).Max();
            if (usadas != lacunas.Count) return null;
            return string.Format(IdiomaDoPrograma.Cultura, completo, lacunas.Cast<object?>().ToArray());
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or MissingManifestResourceException
                                      or OverflowException)
        {
            return null;
        }
    }

    /// <summary>
    /// Verdadeiro quando o catalogo do nucleo e cada um dos <paramref name="outrosCatalogos"/> tem a versao em ingles (o
    /// arquivo en\*.resources.dll ao lado do programa). Nunca lanca: catalogo que nao abre conta como sem ingles.
    /// </summary>
    public static bool TemOsTextosIngleses(params ResourceManager[] outrosCatalogos)
    {
        var ingles = CultureInfo.GetCultureInfo("en");
        foreach (var catalogo in outrosCatalogos.Prepend(Chaves.ResourceManager))
        {
            try
            {
                if (catalogo.GetResourceSet(ingles, createIfNotExists: true, tryParents: false) is null) return false;
            }
            catch (Exception e) when (e is MissingManifestResourceException or MissingSatelliteAssemblyException
                                          or FileLoadException or BadImageFormatException or IOException)
            {
                return false;
            }
        }
        return true;
    }

    static string Incluir(ResourceManager recursos, string valor, string chave) =>
        Inclusao().Replace(valor, m =>
            recursos.GetString(m.Groups[1].Value, IdiomaDoPrograma.Cultura)
            ?? throw new InvalidOperationException($"A chave \"{chave}\" inclui \"{m.Groups[1].Value}\", que nao existe no catalogo."));
}
