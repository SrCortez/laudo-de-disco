using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Capturas;

/// <param name="Canal">Canal que falhou ("ata", "sat12", "sat16", "nvme"); null antes de abrir um canal.</param>
/// <param name="Detalhe">Diagnostico do canal: pares "chave=valor" separados por "; ", hexadecimal maiusculo.</param>
/// <param name="Mensagem">A frase no idioma de quem gravou (arquivo antigo: sempre em portugues).</param>
/// <param name="Codigo">A mesma frase como codigo e lacunas, para montar no idioma de quem le; nulo em arquivo antigo.</param>
public sealed record ErroRegistrado(
    string Etapa, int CodigoWindows, string Mensagem, string? Canal = null, string? Detalhe = null,
    TextoCodificado? Codigo = null)
{
    /// <summary>A frase no idioma atual; sem codigo, ou com codigo que este programa nao sabe montar, a frase gravada.</summary>
    public string MensagemNoIdioma() => Codigo?.TentarMontar() ?? Mensagem;

    /// <summary>Erro com a frase montada agora (no idioma atual) e o codigo junto.</summary>
    public static ErroRegistrado De(string etapa, int codigoWindows, TextoCodificado texto, string? canal = null,
        string? detalhe = null) => new(etapa, codigoWindows, texto.Montar(), canal, detalhe, texto);
}

/// <param name="Motivos">As frases no idioma de quem gravou (arquivo antigo: sempre em portugues).</param>
/// <param name="Codigos">
/// Os mesmos motivos como codigo e lacunas, na mesma ordem; nulo em arquivo antigo. Lista de outro tamanho e ignorada.
/// </param>
public sealed record Coerencia(bool Coerente, IReadOnlyList<string> Motivos, IReadOnlyList<TextoCodificado?>? Codigos = null)
{
    /// <summary>Os motivos no idioma atual; cada um sem codigo (ou com codigo que nao se monta) fica com a frase gravada.</summary>
    public IReadOnlyList<string> MotivosNoIdioma()
    {
        if (Codigos is not { } codigos || codigos.Count != Motivos.Count) return Motivos;
        return Motivos.Select((motivo, i) => codigos[i]?.TentarMontar() ?? motivo).ToList();
    }

    /// <summary>Verdadeiro quando algum motivo tem o codigo desta chave.</summary>
    public bool Tem(string chave) => Codigos?.Any(c => c?.Chave == chave) == true;

    /// <summary>Coerencia com os motivos montados agora (no idioma atual) e os codigos juntos.</summary>
    public static Coerencia De(bool coerente, IEnumerable<TextoCodificado> motivos)
    {
        var codigos = motivos.ToList();
        return new Coerencia(coerente, codigos.Select(c => c.Montar()).ToList(), codigos);
    }
}

/// <summary>
/// Tudo o que foi lido de um disco. Blocos em hexadecimal maiusculo sem separador; null quando nao lido.
/// <paramref name="DuracaoMs"/> e o tempo gasto com este disco, em milissegundos.
/// <paramref name="NaoEhDisco"/> e verdadeiro para pendrive, cartao de memoria e leitor ou adaptador sem disco
/// reconhecido; capturas antigas sem o campo carregam como falso.
/// <paramref name="Avaliacao"/> e o resultado da avaliacao completa, quando este disco passou por ela (os blocos sao
/// entao os da leitura de depois); capturas antigas sem o campo carregam como nulo.
/// </summary>
public sealed record DiscoCapturado(
    DescritorWindows Windows, string? Canal, string? Identify, string? SmartValores, string? SmartLimites,
    EstadoGeralSmart EstadoGeral, string? NvmeIdentify, string? NvmeSaude,
    Coerencia Coerencia, IReadOnlyList<ErroRegistrado> Erros, long DuracaoMs = 0, bool NaoEhDisco = false,
    ResultadoDaAvaliacao? Avaliacao = null);

/// <summary>
/// Resultado de uma leitura de todos os discos, gravavel em JSON para teste e para conferencia posterior.
/// <paramref name="Versao"/> e a versao do programa (LaudoDisco.Core) e <paramref name="Sistema"/> a do Windows.
/// </summary>
public sealed record Captura(
    int Formato, string Programa, string Versao, string Sistema, DateTimeOffset LidoEm,
    IReadOnlyList<DiscoCapturado> Discos)
{
    public const int FormatoAtual = 1;

    /// <summary>
    /// De onde veio a leitura, para o julgamento: a captura feita ao importar um relatorio do CrystalDiskInfo (e a mesma
    /// captura gravada em arquivo e aberta de novo) guarda o nome dele em <see cref="Programa"/> e e julgada como
    /// relatorio; qualquer outra e leitura direta. A regra e uma so, para a janela e para a sonda; nao vai para o JSON.
    /// </summary>
    [JsonIgnore]
    public Julgamento.OrigemDaLeitura Origem =>
        Programa?.StartsWith("CrystalDiskInfo", StringComparison.OrdinalIgnoreCase) == true
            ? Julgamento.OrigemDaLeitura.RelatorioImportado
            : Julgamento.OrigemDaLeitura.Direta;

    /// <summary>Captura no formato atual, com a versao do programa e a do sistema desta maquina.</summary>
    public static Captura Nova(string programa, DateTimeOffset lidoEm, IReadOnlyList<DiscoCapturado> discos) =>
        new(FormatoAtual, programa, VersaoDoPrograma(), Environment.OSVersion.VersionString, lidoEm, discos);

    /// <summary>A versao do programa (LaudoDisco.Core), a mesma em tudo o que ele grava.</summary>
    internal static string VersaoDoPrograma() =>
        typeof(Captura).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(Captura).Assembly.GetName().Version?.ToString()
        ?? "desconhecida";

    static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(), new ConversorDoMapa(), new ConversorDoCodigo(), new ConversorDosCodigos() },
    };

    public string ParaJson() => JsonSerializer.Serialize(this, Opcoes);

    /// <summary>
    /// Le a captura e confere o que nao pode faltar: a lista de discos (pode ser vazia) e, em cada disco,
    /// <c>windows</c>, <c>coerencia</c> com <c>motivos</c> e <c>erros</c>. Falta lanca <see cref="FormatException"/>
    /// dizendo o que falta. Campos que capturas antigas nao tem (<c>versao</c>, <c>sistema</c>, <c>naoEhDisco</c>,
    /// <c>duracaoMs</c>, <c>canal</c> e <c>detalhe</c> dos erros) continuam opcionais; texto ausente do Windows ou de
    /// um erro vira texto vazio.
    /// </summary>
    public static Captura DeJson(string json)
    {
        var captura = JsonSerializer.Deserialize<Captura>(json, Opcoes)
            ?? throw Incompleto(nameof(Chaves.Captura_ArquivoVazio));
        if (captura.Discos is null) throw Incompleto(nameof(Chaves.Captura_SemListaDeDiscos));
        var discos = new List<DiscoCapturado>(captura.Discos.Count);
        for (var i = 0; i < captura.Discos.Count; i++)
        {
            var d = captura.Discos[i];
            var numero = i + 1;
            if (d is null) throw Incompleto(nameof(Chaves.Captura_DiscoVazio), numero);
            if (d.Windows is null) throw Incompleto(nameof(Chaves.Captura_DiscoSemCampo), numero, "windows");
            if (d.Coerencia is null) throw Incompleto(nameof(Chaves.Captura_DiscoSemCampo), numero, "coerencia");
            if (d.Coerencia.Motivos is null) throw Incompleto(nameof(Chaves.Captura_DiscoSemCampo), numero, "coerencia.motivos");
            if (d.Coerencia.Motivos.Any(m => m is null)) throw Incompleto(nameof(Chaves.Captura_MotivoVazio), numero);
            if (d.Erros is null) throw Incompleto(nameof(Chaves.Captura_DiscoSemCampo), numero, "erros");
            if (d.Erros.Any(e => e is null)) throw Incompleto(nameof(Chaves.Captura_ErroVazio), numero);
            ConferirHex(d.Identify, "identify", i + 1);
            ConferirHex(d.SmartValores, "smartValores", i + 1);
            ConferirHex(d.SmartLimites, "smartLimites", i + 1);
            ConferirHex(d.NvmeIdentify, "nvmeIdentify", i + 1);
            ConferirHex(d.NvmeSaude, "nvmeSaude", i + 1);
            ConferirAvaliacao(d.Avaliacao, i + 1);
            discos.Add(d with
            {
                Windows = d.Windows with
                {
                    Fabricante = d.Windows.Fabricante ?? "", Produto = d.Windows.Produto ?? "", Serie = d.Windows.Serie ?? "",
                },
                Erros = d.Erros.Select(e => e with { Etapa = e.Etapa ?? "", Mensagem = e.Mensagem ?? "" }).ToList(),
            });
        }
        return captura with { Discos = discos };
    }

    /// <summary>Bloco presente tem de ser hexadecimal de tamanho par; o tamanho do bloco em si e conferido adiante.</summary>
    static void ConferirHex(string? bloco, string nome, int numeroDoDisco)
    {
        if (bloco is null) return;
        if (bloco.Length % 2 != 0 || !bloco.All(char.IsAsciiHexDigit))
            throw Incompleto(nameof(Chaves.Captura_BlocoNaoHex), nome, numeroDoDisco);
    }

    /// <summary>
    /// Avaliacao presente tem de trazer as variacoes (lista vazia quando nada aumentou) e, havendo superficie, o mapa:
    /// faltar uma delas poderia esconder um defeito, entao o arquivo e recusado em vez de lido pela metade.
    /// </summary>
    static void ConferirAvaliacao(ResultadoDaAvaliacao? avaliacao, int numeroDoDisco)
    {
        if (avaliacao is null) return;
        if (avaliacao.Variacoes is null) throw Incompleto(nameof(Chaves.Captura_AvaliacaoSemCampo), numeroDoDisco, "variacoes");
        if (avaliacao.Variacoes.Any(v => v?.Chave is null))
            throw Incompleto(nameof(Chaves.Captura_VariacaoSemChave), numeroDoDisco);
        if (avaliacao.Superficie is { Mapa: null })
            throw Incompleto(nameof(Chaves.Captura_SemMapa), numeroDoDisco);
    }

    /// <summary>"O arquivo de leitura esta incompleto: ...", uma frase inteira por caso, no idioma atual.</summary>
    static FormatException Incompleto(string chave, params object?[] lacunas) => new(Texto.De(chave, lacunas));

    /// <summary>
    /// Copia sem numeros de serie, WWN nem identificadores; a numeracao segue a posicao do disco, de 1 em diante.
    /// Alem dos campos de identidade, apaga a serie do Windows e a da identidade do disco onde mais aparecerem: nos
    /// outros blocos (com 'X') e nos textos (com a serie trocada). Pontes USB as vezes informam a serie com outra
    /// forma; por isso as duas fontes sao varridas.
    /// </summary>
    public Captura SemSeries()
    {
        var discos = new List<DiscoCapturado>(Discos.Count);
        for (var i = 0; i < Discos.Count; i++)
        {
            var numero = i + 1;
            var d = Discos[i];
            var series = SeriesDoDisco(d, apenasDosBlocos: false);
            var seriesDosBlocos = SeriesDoDisco(d, apenasDosBlocos: true);
            var trocada = Anonimizador.SerieTrocada(numero);
            string SemSerie(string t) => TrocarNoTexto(t, series, trocada);

            discos.Add(d with
            {
                Windows = d.Windows with
                {
                    Serie = trocada, Fabricante = SemSerie(d.Windows.Fabricante), Produto = SemSerie(d.Windows.Produto),
                },
                Identify = d.Identify is null ? null
                    : Convert.ToHexString(Anonimizador.IdentifyAta(Convert.FromHexString(d.Identify), numero, seriesDosBlocos)),
                SmartValores = Varrer(d.SmartValores, seriesDosBlocos, tambemTrocada: true, refazerSoma: true),
                SmartLimites = Varrer(d.SmartLimites, seriesDosBlocos, tambemTrocada: true, refazerSoma: true),
                NvmeIdentify = d.NvmeIdentify is null ? null
                    : Convert.ToHexString(Anonimizador.IdentifyNvme(Convert.FromHexString(d.NvmeIdentify), numero, seriesDosBlocos)),
                NvmeSaude = Varrer(d.NvmeSaude, seriesDosBlocos, tambemTrocada: false, refazerSoma: false),
                Coerencia = d.Coerencia with
                {
                    Motivos = d.Coerencia.Motivos.Select(SemSerie).ToList(),
                    Codigos = d.Coerencia.Codigos?.Select(c => Codigo(c, SemSerie)).ToList(),
                },
                Erros = d.Erros
                    .Select(e => e with
                    {
                        Mensagem = SemSerie(e.Mensagem), Detalhe = e.Detalhe is null ? null : SemSerie(e.Detalhe),
                        Codigo = Codigo(e.Codigo, SemSerie),
                    })
                    .ToList(),
            });
        }
        return this with { Discos = discos };
    }

    /// <summary>As lacunas do codigo tambem passam pela troca da serie (codigo lido de arquivo pode vir sem lacunas).</summary>
    static TextoCodificado? Codigo(TextoCodificado? codigo, Func<string, string> semSerie) =>
        codigo?.Lacunas is null ? codigo : codigo with { Lacunas = codigo.Lacunas.Select(l => semSerie(l ?? "")).ToList() };

    /// <summary>
    /// Serie do Windows e serie lida da identidade do disco, sem espacos, so as que serao varridas. Nos blocos, a
    /// serie do Windows so entra com <see cref="MinimoDaSerieDoWindowsNosBlocos"/> caracteres ou mais: series curtas
    /// (por exemplo "0000") apagariam pedacos comuns de dados.
    /// </summary>
    static IReadOnlyList<string> SeriesDoDisco(DiscoCapturado d, bool apenasDosBlocos)
    {
        var series = new List<string>();
        var doWindows = d.Windows.Serie.Trim(' ', '\0');
        if (!apenasDosBlocos || doWindows.Length >= MinimoDaSerieDoWindowsNosBlocos) series.Add(d.Windows.Serie);
        try
        {
            if (d.Identify is not null) series.Add(Ata.IdentidadeAta.Ler(Convert.FromHexString(d.Identify)).Serie);
            if (d.NvmeIdentify is not null) series.Add(Nvme.IdentidadeNvme.Ler(Convert.FromHexString(d.NvmeIdentify)).Serie);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            // bloco ilegivel: a anonimizacao do bloco abaixo falha do mesmo jeito e avisa
        }
        return series.Select(s => s.Trim(' ', '\0'))
            .Where(s => s.Length >= Anonimizador.MinimoDaSerieVarrida)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Menor serie do Windows varrida dentro dos blocos (a da identidade do disco continua com o minimo de 4).</summary>
    public const int MinimoDaSerieDoWindowsNosBlocos = 8;

    /// <summary>
    /// Varre as copias da serie no bloco. Em bloco SMART cuja soma de verificacao conferia antes, refaz o byte 511
    /// para continuar conferindo.
    /// </summary>
    static string? Varrer(string? hex, IReadOnlyList<string> series, bool tambemTrocada, bool refazerSoma)
    {
        if (hex is null) return null;
        var bloco = Convert.FromHexString(hex);
        var conferia = refazerSoma && Ata.BlocoSmart.SomaConfere(bloco);
        foreach (var serie in series) Anonimizador.ApagarCopias(bloco, serie, tambemTrocada);
        if (conferia)
        {
            byte soma = 0;
            for (var i = 0; i < Ata.BlocoSmart.Tamanho - 1; i++) soma += bloco[i];
            bloco[Ata.BlocoSmart.Tamanho - 1] = (byte)(0x100 - soma);
        }
        return Convert.ToHexString(bloco);
    }

    /// <summary>Troca a serie no texto pela serie trocada, e a serie em hexadecimal pelo hexadecimal de 'X'.</summary>
    static string TrocarNoTexto(string texto, IReadOnlyList<string> series, string trocada)
    {
        foreach (var serie in series)
        {
            texto = texto.Replace(serie, trocada, StringComparison.Ordinal);
            var hex = Convert.ToHexString(System.Text.Encoding.Latin1.GetBytes(serie));
            texto = texto.Replace(hex, string.Concat(Enumerable.Repeat("58", serie.Length)), StringComparison.OrdinalIgnoreCase);
        }
        return texto;
    }
}

/// <summary>
/// O mapa da superficie no JSON: um texto com um digito por celula, o valor numerico de <see cref="EstadoDoBloco"/>
/// (0 nao lido, 1 bom, 2 lento, 3 com erro, 4 sem resposta). Mil celulas ocupam uma linha so, e nao mil.
/// Qualquer outro caractere e recusado.
/// </summary>
internal sealed class ConversorDoMapa : JsonConverter<IReadOnlyList<EstadoDoBloco>>
{
    static readonly int MaiorEstado = Enum.GetValues<EstadoDoBloco>().Max(e => (int)e);

    public override IReadOnlyList<EstadoDoBloco> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException(Texto.De(nameof(Chaves.Captura_MapaNaoEhTexto)));
        var texto = reader.GetString()!;
        var mapa = new EstadoDoBloco[texto.Length];
        for (var i = 0; i < texto.Length; i++)
        {
            var valor = texto[i] - '0';
            if (valor < 0 || valor > MaiorEstado)
                throw new JsonException(Texto.De(nameof(Chaves.Captura_MapaComCaractere), texto[i]));
            mapa[i] = (EstadoDoBloco)valor;
        }
        return mapa;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<EstadoDoBloco> value, JsonSerializerOptions options) =>
        writer.WriteStringValue(string.Concat(value.Select(e => (char)('0' + (int)e))));
}

/// <summary>
/// O codigo de uma frase no JSON (<c>{ "chave": "...", "lacunas": ["..."] }</c>), lido com tolerancia: qualquer outra forma
/// (texto, numero, lista, chave que nao e texto, lacuna que nao e texto, falta de chave ou de lacunas) vira codigo nulo, e
/// quem mostra cai na frase gravada. Um codigo torto nunca torna o arquivo de leitura ilegivel (desenho 6.4). Campos a mais
/// sao ignorados. A gravacao e a de sempre.
/// </summary>
internal sealed class ConversorDoCodigo : JsonConverter<TextoCodificado>
{
    public override TextoCodificado? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        DoElemento(JsonElement.ParseValue(ref reader));

    /// <summary>O codigo do elemento, ou nulo quando ele nao tem a forma de um codigo.</summary>
    internal static TextoCodificado? DoElemento(JsonElement elemento)
    {
        if (elemento.ValueKind != JsonValueKind.Object) return null;
        if (!elemento.TryGetProperty("chave", out var chave) || chave.ValueKind != JsonValueKind.String) return null;
        if (!elemento.TryGetProperty("lacunas", out var lacunas) || lacunas.ValueKind != JsonValueKind.Array) return null;
        var textos = new List<string>(lacunas.GetArrayLength());
        foreach (var lacuna in lacunas.EnumerateArray())
        {
            if (lacuna.ValueKind != JsonValueKind.String) return null;
            textos.Add(lacuna.GetString()!);
        }
        return new TextoCodificado(chave.GetString()!, textos);
    }

    public override void Write(Utf8JsonWriter writer, TextoCodificado value, JsonSerializerOptions options) => Escrever(writer, value);

    internal static void Escrever(Utf8JsonWriter writer, TextoCodificado value)
    {
        writer.WriteStartObject();
        writer.WriteString("chave", value.Chave);
        writer.WriteStartArray("lacunas");
        foreach (var lacuna in value.Lacunas) writer.WriteStringValue(lacuna);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

/// <summary>
/// A lista de codigos dos motivos de coerencia, lida com tolerancia: se nao for lista, fica nula (os motivos gravados
/// valem); cada item torto vira nulo e os outros continuam valendo.
/// </summary>
internal sealed class ConversorDosCodigos : JsonConverter<IReadOnlyList<TextoCodificado?>>
{
    public override IReadOnlyList<TextoCodificado?>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var elemento = JsonElement.ParseValue(ref reader);
        if (elemento.ValueKind != JsonValueKind.Array) return null;
        return elemento.EnumerateArray().Select(ConversorDoCodigo.DoElemento).ToList();
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<TextoCodificado?> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var codigo in value)
        {
            if (codigo is null) writer.WriteNullValue();
            else ConversorDoCodigo.Escrever(writer, codigo);
        }
        writer.WriteEndArray();
    }
}
