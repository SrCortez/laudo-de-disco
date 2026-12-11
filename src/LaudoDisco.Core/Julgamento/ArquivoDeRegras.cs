using System.Text.Json;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Julgamento;

/// <param name="TituloEmPortugues">Campo "titulo" do arquivo.</param>
/// <param name="TituloEmIngles">Campo "title" do arquivo.</param>
/// <param name="Ressalva">Menor valor que dispara a ressalva; nulo quando a regra nao tem esse nivel.</param>
/// <param name="NaoUsar">Menor valor que dispara "nao usar"; nulo quando a regra nao tem esse nivel.</param>
/// <param name="Fonte">De onde vem o limite (documento publico ou "escolha nossa").</param>
/// <param name="EscolhaNossa">Verdadeiro quando o limite e uma decisao do projeto, sem norma publica por tras.</param>
public sealed record Regra(
    string Id, Grupo Grupo, string TituloEmPortugues, string TituloEmIngles, long? Ressalva, long? NaoUsar, string Fonte,
    bool EscolhaNossa)
{
    /// <summary>O titulo no idioma do programa.</summary>
    public string Titulo => IdiomaDoPrograma.Atual == Idioma.Ingles ? TituloEmIngles : TituloEmPortugues;
}

/// <summary>
/// Limites, titulos e fontes do julgamento, lidos de um arquivo versionado (<c>regras.json</c>, embutido no programa).
/// O arquivo e conferido por inteiro ao carregar: um arquivo errado nunca vira julgamento errado.
/// </summary>
public sealed class ArquivoDeRegras
{
    /// <summary>Todos os ids que o programa conhece; o arquivo precisa trazer exatamente estes.</summary>
    static readonly string[] IdsConhecidos =
    [
        "realocados", "pendentes", "incorrigiveis", "erros-incorrigiveis-registrados", "tempo-esgotado-de-comando",
        "erro-ponta-a-ponta", "tentativas-de-partida", "limite-do-fabricante-prefalha",
        "limite-do-fabricante-desgaste", "limite-no-passado", "autodiagnostico-geral", "nvme-erros-de-midia",
        "nvme-reserva", "nvme-aviso-critico", "autoteste", "superficie-sem-leitura", "superficie-lenta",
        "parou-de-responder", "piorou-durante-o-teste", "estacionamento-2-5", "estacionamento-3-5", "horas-ligadas",
        "vida-usada", "desgaste-nao-avaliado", "temperatura-maxima", "temperatura-atual",
        "limite-do-fabricante-temperatura", "nvme-aviso-de-temperatura", "erros-de-cabo", "erros-de-cabo-subindo",
        "pancadas", "quedas", "voos-altos", "nvme-desligamentos-sem-aviso", "nvme-reducao-por-temperatura",
        "leitura-incoerente", "dados-minimos",
    ];

    const string RecursoPadrao = "LaudoDisco.Core.Julgamento.regras.json";

    readonly Dictionary<string, Regra> _regras;

    ArquivoDeRegras(
        string versao, Dictionary<string, Regra> regras, IReadOnlyList<Regra> naOrdem, IReadOnlySet<byte> foraDoPassado)
    {
        Versao = versao;
        _regras = regras;
        Todas = naOrdem;
        ItensForaDoLimiteNoPassado = foraDoPassado;
    }

    public string Versao { get; }

    /// <summary>
    /// Codigos de item que a regra "limite-no-passado" nao olha: os de temperatura, cujo episodio de calor e assunto da
    /// regra "temperatura-maxima" (um evento, um motivo). As regras de "atual no limite" continuam valendo para eles.
    /// </summary>
    public IReadOnlySet<byte> ItensForaDoLimiteNoPassado { get; }

    /// <summary>Todas as regras, na ordem em que aparecem no arquivo (a ordem da tabela de regras).</summary>
    public IReadOnlyList<Regra> Todas { get; }

    /// <summary>A regra pelo id; lanca <see cref="KeyNotFoundException"/> quando o id nao existe.</summary>
    public Regra Regra(string id) =>
        _regras.TryGetValue(id, out var regra)
            ? regra
            : throw new KeyNotFoundException($"A regra \"{id}\" não existe no arquivo de regras.");

    /// <summary>As regras que vem dentro do programa.</summary>
    public static ArquivoDeRegras Padrao()
    {
        using var fluxo = typeof(ArquivoDeRegras).Assembly.GetManifestResourceStream(RecursoPadrao)
            ?? throw new FormatException(
                "O arquivo de regras que vem com o programa não foi encontrado. Reinstale o programa.");
        using var leitor = new StreamReader(fluxo);
        return DeJson(leitor.ReadToEnd());
    }

    /// <summary>Le e confere um arquivo de regras; lanca <see cref="FormatException"/> dizendo o que esta errado.</summary>
    public static ArquivoDeRegras DeJson(string json)
    {
        try
        {
            using var documento = JsonDocument.Parse(json);
            return Ler(documento.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new FormatException(
                "O arquivo de regras está ilegível (não é um JSON no formato esperado). "
                + "Use o arquivo de regras que vem com o programa.", ex);
        }
    }

    static ArquivoDeRegras Ler(JsonElement raiz)
    {
        var versao = raiz.GetProperty("versao").GetString();
        if (string.IsNullOrWhiteSpace(versao))
            throw new FormatException("O arquivo de regras está sem versão. Preencha o campo \"versao\".");

        var regras = new Dictionary<string, Regra>(StringComparer.Ordinal);
        var naOrdem = new List<Regra>();
        foreach (var elemento in raiz.GetProperty("regras").EnumerateArray())
        {
            var regra = LerRegra(elemento);
            if (!IdsConhecidos.Contains(regra.Id))
                throw new FormatException(
                    $"O arquivo de regras tem a regra \"{regra.Id}\", que este programa não conhece. Remova-a ou atualize o programa.");
            if (!regras.TryAdd(regra.Id, regra))
                throw new FormatException($"A regra \"{regra.Id}\" aparece mais de uma vez no arquivo de regras.");
            naOrdem.Add(regra);
        }

        var faltando = IdsConhecidos.Where(id => !regras.ContainsKey(id)).ToList();
        if (faltando.Count > 0)
            throw new FormatException(
                "O arquivo de regras não traz: " + string.Join(", ", faltando.Select(id => $"\"{id}\"")) + ". Inclua essas regras.");

        return new ArquivoDeRegras(versao, regras, naOrdem, LerItensForaDoPassado(raiz));
    }

    const string PropriedadeForaDoPassado = "itensForaDoLimiteNoPassado";

    static HashSet<byte> LerItensForaDoPassado(JsonElement raiz)
    {
        if (!raiz.TryGetProperty(PropriedadeForaDoPassado, out var lista) || lista.ValueKind != JsonValueKind.Array)
            throw new FormatException(
                $"O arquivo de regras está sem a lista \"{PropriedadeForaDoPassado}\" (ou ela não é uma lista). "
                + "Inclua a lista de códigos de item, por exemplo [\"BE\", \"C2\"].");

        var itens = new HashSet<byte>();
        foreach (var entrada in lista.EnumerateArray())
        {
            var texto = entrada.ValueKind == JsonValueKind.String ? entrada.GetString() : null;
            if (texto is not { Length: 2 } || !texto.All(Uri.IsHexDigit))
            {
                var mostrada = texto is null ? entrada.GetRawText() : "\"" + texto + "\"";
                throw new FormatException(
                    $"A lista \"{PropriedadeForaDoPassado}\" tem uma entrada que não é um código de item com dois dígitos "
                    + $"hexadecimais (como \"BE\"): {mostrada}. Corrija a entrada.");
            }
            if (!itens.Add(Convert.ToByte(texto, 16)))
                throw new FormatException(
                    $"A lista \"{PropriedadeForaDoPassado}\" repete o item \"{texto.ToUpperInvariant()}\". Deixe cada item uma vez só.");
        }

        return itens;
    }

    static Regra LerRegra(JsonElement e)
    {
        var id = e.GetProperty("id").GetString();
        if (string.IsNullOrWhiteSpace(id))
            throw new FormatException("Há uma regra sem \"id\" no arquivo de regras. Preencha o id.");

        var texto = e.GetProperty("grupo").GetString();
        // So os quatro nomes: Enum.TryParse tambem aceitaria "1" (numero escrito como texto).
        if (texto is null || !Enum.GetNames<Grupo>().Contains(texto, StringComparer.Ordinal)
            || !Enum.TryParse(texto, ignoreCase: false, out Grupo grupo))
            throw new FormatException(
                $"A regra \"{id}\" tem o grupo \"{texto}\", que não existe. Use Defeito, Uso, Trato ou Leitura.");

        var titulo = Titulo(e, "titulo", id);
        var title = Titulo(e, "title", id);
        var fonte = e.GetProperty("fonte").GetString();
        if (string.IsNullOrWhiteSpace(fonte))
            throw new FormatException($"A regra \"{id}\" está sem fonte. Preencha o campo \"fonte\".");

        var ressalva = Limite(e, "ressalva", id);
        var naoUsar = Limite(e, "naoUsar", id);
        if (ressalva is not null && naoUsar is not null && ressalva >= naoUsar)
            throw new FormatException(
                $"A regra \"{id}\" tem o limite de ressalva ({ressalva}) igual ou maior que o de não usar ({naoUsar}). "
                + "A ressalva precisa ser menor.");

        return new Regra(id, grupo, titulo, title, ressalva, naoUsar, fonte, e.GetProperty("escolhaNossa").GetBoolean());
    }

    /// <summary>O titulo de um idioma ("titulo" em portugues, "title" em ingles): obrigatorio e nao vazio.</summary>
    static string Titulo(JsonElement e, string campo, string id)
    {
        var titulo = e.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
        if (string.IsNullOrWhiteSpace(titulo))
            throw new FormatException($"A regra \"{id}\" está sem título. Preencha o campo \"{campo}\".");
        return titulo;
    }

    static long? Limite(JsonElement e, string campo, string id)
    {
        if (!e.TryGetProperty(campo, out var valor) || valor.ValueKind == JsonValueKind.Null) return null;
        if (!valor.TryGetInt64(out var numero))
            throw new FormatException($"A regra \"{id}\" tem o campo \"{campo}\" que não é um número inteiro.");
        if (numero < 0)
            throw new FormatException($"A regra \"{id}\" tem o campo \"{campo}\" negativo ({numero}). Use zero ou mais.");
        return numero;
    }
}
