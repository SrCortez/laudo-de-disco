namespace LaudoDisco.App;

/// <summary>
/// Tira o numero de serie do Windows de um texto montado com o fabricante e o produto que o Windows informa: alguns
/// adaptadores USB poem a serie no nome do produto, e esse nome aparece na lista, no titulo e no andamento da leitura.
/// </summary>
public static class SerieEscondida
{
    /// <summary>Serie mais curta que isto nao e trocada: apagaria pedacos comuns do nome (o mesmo minimo da Captura).</summary>
    public const int Minimo = 4;

    /// <summary>O texto com cada ocorrencia da serie (sem espacos nem zeros nas pontas, sem diferenca de maiusculas) trocada por "…".</summary>
    public static string Em(string texto, string? serie)
    {
        var limpa = serie?.Trim(' ', '\0') ?? "";
        return limpa.Length < Minimo ? texto : texto.Replace(limpa, "…", StringComparison.OrdinalIgnoreCase);
    }
}
