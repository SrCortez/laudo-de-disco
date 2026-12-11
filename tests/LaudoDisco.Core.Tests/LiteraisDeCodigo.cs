using System.Text.RegularExpressions;

namespace LaudoDisco.Core.Tests;

/// <summary>Extracao dos literais de texto de um arquivo .cs, usada pelas varreduras (ConselhoSeguroTestes, SemTextoSoltoTestes).</summary>
internal static partial class LiteraisDeCodigo
{
    [GeneratedRegex(@"\$?""(?:[^""\\]|\\.)*""(?:\s*\+\s*\$?""(?:[^""\\]|\\.)*"")*")]
    private static partial Regex LiteraisJuntos();

    [GeneratedRegex(@"\$?""((?:[^""\\]|\\.)*)""")]
    private static partial Regex UmLiteral();

    /// <summary>Os literais do arquivo (sem as linhas de comentario); literais vizinhos ligados por "+" viram um so.</summary>
    public static IEnumerable<string> Do(string arquivo)
    {
        var codigo = string.Join('\n', File.ReadAllLines(arquivo).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        foreach (Match junto in LiteraisJuntos().Matches(codigo))
            yield return string.Concat(UmLiteral().Matches(junto.Value).Select(m => Desfazer(m.Groups[1].Value)));
    }

    static string Desfazer(string literal) => literal.Replace("\\\"", "\"").Replace("\\\\", "\\");
}
