using System.Globalization;

namespace LaudoDisco.Core.Idiomas;

/// <summary>Os idiomas que o programa fala.</summary>
public enum Idioma { Portugues, Ingles }

/// <summary>
/// O unico lugar que decide o idioma do programa. Vale o escopo do fluxo atual (usado pelos testes), senao o idioma global.
/// Formatos de data e numero seguem o idioma do programa, nunca a regiao do Windows.
/// </summary>
public static class IdiomaDoPrograma
{
    static readonly CultureInfo CulturaPt = CultureInfo.GetCultureInfo("pt-BR");
    static readonly CultureInfo CulturaEn = CultureInfo.GetCultureInfo("en-US");

    static readonly AsyncLocal<Idioma?> DoEscopo = new();
    static volatile int idiomaGlobal = (int)Idioma.Portugues;

    /// <summary>O idioma em uso: o do escopo atual, se houver; senao o global (inicial: portugues).</summary>
    public static Idioma Atual => DoEscopo.Value ?? (Idioma)idiomaGlobal;

    /// <summary>A cultura (pt-BR ou en-US) do idioma em uso.</summary>
    public static CultureInfo Cultura => Para(Atual);

    /// <summary>A cultura de um idioma qualquer, sem troca-lo (para ler um texto no idioma novo antes da troca).</summary>
    public static CultureInfo CulturaDe(Idioma idioma) => Para(idioma);

    /// <summary>Define o idioma global e a cultura de interface das threads (a atual e as que nascerem depois).</summary>
    public static void Definir(Idioma idioma)
    {
        idiomaGlobal = (int)idioma;
        var cultura = Para(idioma);
        CultureInfo.DefaultThreadCurrentUICulture = cultura;
        CultureInfo.CurrentUICulture = cultura;
    }

    /// <summary>Troca o idioma so para o fluxo atual (e o trabalho que nascer dentro dele). Dispose devolve o anterior.</summary>
    public static IDisposable Escopo(Idioma idioma) => new EscopoDeIdioma(idioma);

    /// <summary>
    /// O idioma que o programa consegue falar inteiro: o ingles so quando os textos em ingles do programa estao presentes
    /// (a pasta en do pacote). Sem eles, portugues, nos textos e nos formatos de numero e data: nunca texto em portugues
    /// com numero no formato ingles. O portugues nao depende de nada e nao pergunta.
    /// </summary>
    public static Idioma Possivel(Idioma pedido, Func<bool> temOsTextosIngleses) =>
        pedido == Idioma.Ingles && !temOsTextosIngleses() ? Idioma.Portugues : pedido;

    /// <summary>Portugues se a interface do Windows esta em qualquer variante de portugues; qualquer outra, ingles.</summary>
    public static Idioma DoWindows(CultureInfo interfaceDoWindows) =>
        interfaceDoWindows.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase) ? Idioma.Portugues : Idioma.Ingles;

    /// <summary>O codigo guardado em arquivo: "pt" ou "en".</summary>
    public static string Codigo(Idioma idioma) => idioma == Idioma.Ingles ? "en" : "pt";

    /// <summary>Le "pt", "pt-br", "en" ou "en-us" (sem diferenciar maiusculas, com espacos e BOM em volta).</summary>
    public static bool TentarLer(string? texto, out Idioma idioma)
    {
        idioma = default;
        if (texto is null) return false;
        var limpo = texto.Trim().Trim('\uFEFF').Trim().ToLowerInvariant();
        switch (limpo)
        {
            case "pt":
            case "pt-br":
                idioma = Idioma.Portugues;
                return true;
            case "en":
            case "en-us":
                idioma = Idioma.Ingles;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Data sem hora: pt "08/12/2026", en "8 Dec 2026".</summary>
    public static string Data(DateTimeOffset quando) => Atual == Idioma.Ingles
        ? quando.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
        : quando.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>Data e hora: pt "08/12/2026 14:30", en "8 Dec 2026 14:30".</summary>
    public static string DataEHora(DateTimeOffset quando) => Data(quando) + " " + quando.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Numero inteiro com separador de milhar do idioma em uso (pt "4.149", en "4,149").</summary>
    public static string Numero(long valor) => valor.ToString("N0", Cultura);

    static CultureInfo Para(Idioma idioma) => idioma == Idioma.Ingles ? CulturaEn : CulturaPt;

    sealed class EscopoDeIdioma : IDisposable
    {
        readonly Idioma? anterior;
        readonly CultureInfo culturaAnterior;
        bool devolvido;

        public EscopoDeIdioma(Idioma idioma)
        {
            anterior = DoEscopo.Value;
            culturaAnterior = CultureInfo.CurrentUICulture;
            DoEscopo.Value = idioma;
            CultureInfo.CurrentUICulture = Para(idioma);
        }

        public void Dispose()
        {
            if (devolvido) return;
            devolvido = true;
            DoEscopo.Value = anterior;
            CultureInfo.CurrentUICulture = culturaAnterior;
        }
    }
}
