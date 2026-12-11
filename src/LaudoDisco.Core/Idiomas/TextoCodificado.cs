using System.Globalization;

namespace LaudoDisco.Core.Idiomas;

/// <summary>
/// O que vai para o arquivo de leitura no lugar da frase: a chave e as lacunas como texto neutro (numeros sem separador,
/// codigos). A frase so se monta na hora de mostrar, no idioma de quem le.
/// </summary>
public sealed record TextoCodificado(string Chave, IReadOnlyList<string> Lacunas)
{
    /// <summary>As lacunas viram texto com a cultura invariante (4149, 0.5).</summary>
    public static TextoCodificado De(string chave, params object?[] lacunas) =>
        new(chave, lacunas.Select(l => l is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : l?.ToString() ?? "").ToList());

    /// <summary>Monta a frase no idioma atual (<see cref="Texto.De"/>).</summary>
    public string Montar() => Texto.De(Chave, Lacunas.Cast<object?>().ToArray());

    /// <summary>
    /// Monta a frase, ou devolve nulo se a chave nao existe ou o numero de lacunas e diferente do que o valor usa
    /// (<see cref="Texto.TentarExato"/>): o codigo veio de outra versao do programa. Codigo lido de arquivo pode vir sem
    /// chave ou sem lacunas: tambem devolve nulo, nunca lanca.
    /// </summary>
    public string? TentarMontar() =>
        Chave is null || Lacunas is null || Lacunas.Any(l => l is null) ? null : Texto.TentarExato(Chave, Lacunas);
}
