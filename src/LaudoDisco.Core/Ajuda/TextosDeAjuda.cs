using System.Text.Json;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Ajuda;

/// <summary>As duas partes da explicacao do "?": o que o disco esta contando e por que isso importa.</summary>
public sealed record TextoDeAjuda(string OQueE, string PorQueImporta);

/// <summary>
/// Os textos do botao "?" para cada regra, cada numero do disco e cada veredito, lidos de <c>ajuda.json</c> (portugues)
/// ou <c>ajuda.en.json</c> (ingles), embutidos no programa. Cada arquivo e conferido por inteiro ao carregar, com a mesma
/// validacao: falta, sobra, texto vazio ou longo demais e recusado.
/// </summary>
public sealed class TextosDeAjuda
{
    /// <summary>Chaves dos numeros do disco, na ordem em que aparecem na tela.</summary>
    public static readonly IReadOnlyList<string> ChavesDosNumeros =
        ["horas-ligado", "vezes-ligado", "temperatura-atual", "temperatura-maxima", "vida-usada"];

    public const int TamanhoMaximo = 400;

    const string RecursoEmPortugues = "LaudoDisco.Core.Ajuda.ajuda.json";
    const string RecursoEmIngles = "LaudoDisco.Core.Ajuda.ajuda.en.json";
    const string OQueE = "oQueE";
    const string PorQueImporta = "porQueImporta";

    readonly Dictionary<string, TextoDeAjuda> _regras;
    readonly Dictionary<string, TextoDeAjuda> _numeros;
    readonly Dictionary<string, TextoDeAjuda> _vereditos;

    TextosDeAjuda(
        Dictionary<string, TextoDeAjuda> regras, Dictionary<string, TextoDeAjuda> numeros,
        Dictionary<string, TextoDeAjuda> vereditos)
    {
        _regras = regras;
        _numeros = numeros;
        _vereditos = vereditos;
    }

    public TextoDeAjuda DaRegra(string regraId) => Buscar(_regras, regraId, "a regra");

    public TextoDeAjuda DoNumero(string chave) => Buscar(_numeros, chave, "o número");

    public TextoDeAjuda DoVeredito(Veredito v) => Buscar(_vereditos, v.ToString(), "o veredito");

    static TextoDeAjuda Buscar(Dictionary<string, TextoDeAjuda> textos, string chave, string oque) =>
        textos.TryGetValue(chave, out var texto)
            ? texto
            : throw new KeyNotFoundException($"Não há texto de ajuda para {oque} \"{chave}\".");

    // Lazy<T> padrao e seguro entre linhas de execucao: cada arquivo e lido e conferido uma vez so. Se a leitura falhar,
    // a mesma excecao volta em toda chamada.
    static readonly Lazy<TextosDeAjuda> PadraoEmPortugues = new(() => LerPadrao(RecursoEmPortugues));
    static readonly Lazy<TextosDeAjuda> PadraoEmIngles = new(() => LerPadrao(RecursoEmIngles));

    /// <summary>Os textos do idioma do programa que vem dentro dele, conferidos com as regras que vem dentro dele.</summary>
    public static TextosDeAjuda Padrao() => Padrao(IdiomaDoPrograma.Atual);

    /// <summary>Os textos de um idioma especifico que vem dentro do programa.</summary>
    public static TextosDeAjuda Padrao(Idioma idioma) =>
        (idioma == Idioma.Ingles ? PadraoEmIngles : PadraoEmPortugues).Value;

    static TextosDeAjuda LerPadrao(string recurso)
    {
        using var fluxo = typeof(TextosDeAjuda).Assembly.GetManifestResourceStream(recurso)
            ?? throw new FormatException(
                "O arquivo de textos de ajuda que vem com o programa não foi encontrado. Reinstale o programa.");
        using var leitor = new StreamReader(fluxo);
        return DeJson(leitor.ReadToEnd(), ArquivoDeRegras.Padrao());
    }

    /// <summary>
    /// Le e confere os textos: um para cada regra de <paramref name="regras"/>, cada numero e cada veredito, nem mais
    /// nem menos. Lanca <see cref="FormatException"/> dizendo a chave com problema.
    /// </summary>
    public static TextosDeAjuda DeJson(string json, ArquivoDeRegras regras)
    {
        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException(
                "O arquivo de textos de ajuda está ilegível (não é um JSON válido). "
                + "Use o arquivo que vem com o programa.", ex);
        }

        using (documento)
        {
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
                throw new FormatException("O arquivo de textos de ajuda não está no formato esperado. Use o arquivo que vem com o programa.");
            Exatamente(raiz, ["regras", "numeros", "vereditos"], "o arquivo de textos de ajuda");
            return new TextosDeAjuda(
                Secao(raiz, "regras", regras.Todas.Select(r => r.Id)),
                Secao(raiz, "numeros", ChavesDosNumeros),
                Secao(raiz, "vereditos", Enum.GetNames<Veredito>()));
        }
    }

    static Dictionary<string, TextoDeAjuda> Secao(JsonElement raiz, string nome, IEnumerable<string> chaves)
    {
        var secao = raiz.GetProperty(nome);
        var lista = chaves.ToList();
        Exatamente(secao, lista, $"a seção \"{nome}\"");
        var textos = new Dictionary<string, TextoDeAjuda>(StringComparer.Ordinal);
        foreach (var chave in lista)
        {
            var entrada = secao.GetProperty(chave);
            Exatamente(entrada, [OQueE, PorQueImporta], $"o texto \"{nome}.{chave}\"");
            textos[chave] = new TextoDeAjuda(
                Texto(entrada, OQueE, $"{nome}.{chave}"), Texto(entrada, PorQueImporta, $"{nome}.{chave}"));
        }

        return textos;
    }

    /// <summary>Confere que o objeto tem exatamente as chaves pedidas, sem repetir nenhuma.</summary>
    static void Exatamente(JsonElement objeto, IReadOnlyList<string> chaves, string onde)
    {
        if (objeto.ValueKind != JsonValueKind.Object)
            throw new FormatException($"No arquivo de textos de ajuda, {onde} não é um objeto. Use o arquivo que vem com o programa.");

        var vistas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var propriedade in objeto.EnumerateObject())
        {
            if (!chaves.Contains(propriedade.Name))
                throw new FormatException(
                    $"No arquivo de textos de ajuda, {onde} tem a chave \"{propriedade.Name}\", que este programa não conhece. Remova-a.");
            if (!vistas.Add(propriedade.Name))
                throw new FormatException(
                    $"No arquivo de textos de ajuda, {onde} repete a chave \"{propriedade.Name}\". Deixe uma só.");
        }

        var faltando = chaves.Where(c => !vistas.Contains(c)).ToList();
        if (faltando.Count > 0)
            throw new FormatException(
                $"No arquivo de textos de ajuda, {onde} não traz: "
                + string.Join(", ", faltando.Select(c => $"\"{c}\"")) + ". Inclua esses textos.");
    }

    static string Texto(JsonElement entrada, string parte, string chave)
    {
        var valor = entrada.GetProperty(parte);
        var texto = valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
        if (string.IsNullOrWhiteSpace(texto))
            throw new FormatException($"O texto de ajuda \"{chave}.{parte}\" está vazio. Escreva o texto.");
        if (texto.Length > TamanhoMaximo)
            throw new FormatException(
                $"O texto de ajuda \"{chave}.{parte}\" tem {texto.Length} caracteres; o máximo é {TamanhoMaximo}. Encurte o texto.");
        return texto;
    }
}
