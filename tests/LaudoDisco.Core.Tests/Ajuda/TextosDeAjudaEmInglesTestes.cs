using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Ajuda;

/// <summary>
/// Os textos do "?" em ingles (ajuda.en.json): as mesmas chaves do portugues, as mesmas travas de forma e a regra do
/// conselho seguro em ingles. O documento docs/ajuda/help-texts-en.md e gerado como o de portugues.
/// </summary>
public class TextosDeAjudaEmInglesTestes
{
    static readonly string[] Numeros = ["horas-ligado", "vezes-ligado", "temperatura-atual", "temperatura-maxima", "vida-usada"];

    static string Json(string recurso)
    {
        using var fluxo = typeof(TextosDeAjuda).Assembly.GetManifestResourceStream(recurso)
            ?? throw new InvalidOperationException($"O recurso {recurso} não está embutido.");
        using var leitor = new StreamReader(fluxo);
        return leitor.ReadToEnd();
    }

    static string JsonEmIngles() => Json("LaudoDisco.Core.Ajuda.ajuda.en.json");

    static string JsonEmPortugues() => Json("LaudoDisco.Core.Ajuda.ajuda.json");

    /// <summary>Todos os textos do ajuda.en.json, cada um com a chave de onde veio.</summary>
    static IEnumerable<(string Chave, string Texto)> TodosOsTextos()
    {
        var raiz = JsonNode.Parse(JsonEmIngles())!.AsObject();
        foreach (var (secao, entradas) in raiz)
        foreach (var (chave, partes) in entradas!.AsObject())
        foreach (var (parte, texto) in partes!.AsObject())
            yield return ($"{secao}.{chave}.{parte}", texto!.GetValue<string>());
    }

    /// <summary>Cada parte de cada entrada (secao.chave.parte): as duas partes de toda entrada contam.</summary>
    static IEnumerable<string> Chaves(string json) =>
        JsonNode.Parse(json)!.AsObject().SelectMany(s => s.Value!.AsObject()
            .SelectMany(e => e.Value!.AsObject().Select(p => $"{s.Key}.{e.Key}.{p.Key}")));

    [Fact]
    public void Mesmas_chaves_do_portugues()
    {
        Assert.Equal(Chaves(JsonEmPortugues()).Order(), Chaves(JsonEmIngles()).Order());
        Assert.Equal(92, TodosOsTextos().Count());

        var pt = TextosDeAjuda.Padrao(Idioma.Portugues);
        var en = TextosDeAjuda.Padrao(Idioma.Ingles);
        // As duas partes de cada texto estao traduzidas (nenhuma ficou igual ao portugues).
        static void Diferentes(TextoDeAjuda pt, TextoDeAjuda en)
        {
            Assert.NotEqual(pt.OQueE, en.OQueE);
            Assert.NotEqual(pt.PorQueImporta, en.PorQueImporta);
        }
        foreach (var r in ArquivoDeRegras.Padrao().Todas) Diferentes(pt.DaRegra(r.Id), en.DaRegra(r.Id));
        foreach (var c in Numeros) Diferentes(pt.DoNumero(c), en.DoNumero(c));
        foreach (var v in Enum.GetValues<Veredito>()) Diferentes(pt.DoVeredito(v), en.DoVeredito(v));
    }

    [Fact]
    public void Padrao_segue_o_idioma_do_programa()
    {
        Assert.Same(TextosDeAjuda.Padrao(Idioma.Portugues), TextosDeAjuda.Padrao());
        using (IdiomaDeTeste.Ingles())
        {
            Assert.Same(TextosDeAjuda.Padrao(Idioma.Ingles), TextosDeAjuda.Padrao());
            Assert.StartsWith("A sector is", TextosDeAjuda.Padrao().DaRegra("realocados").OQueE);
        }

        Assert.StartsWith("Setor é", TextosDeAjuda.Padrao().DaRegra("realocados").OQueE);
    }

    [Fact]
    public void Cada_parte_tem_de_2_a_4_frases_sem_exclamacao_e_ate_400_caracteres()
    {
        foreach (var (chave, texto) in TodosOsTextos())
        {
            Assert.DoesNotContain("!", texto);
            Assert.True(texto.Length <= TextosDeAjuda.TamanhoMaximo, $"{chave} tem {texto.Length} caracteres.");
            var frases = Regex.Split(texto.Trim(), @"(?<=[.?])\s+").Count(f => f.Length > 0);
            Assert.True(frases is >= 2 and <= 4, $"{chave} tem {frases} frases.");
        }
    }

    /// <summary>
    /// Palavra inteira (com o plural), sem diferenciar maiusculas: "just" nao pega "adjust", "raw" nao pega "drawn". O "0x"
    /// conta no comeco de palavra, seguido ou nao de algarismos ("0x1F").
    /// </summary>
    [Theory]
    [InlineData("SMART")] [InlineData("S.M.A.R.T")] [InlineData("0x")] [InlineData("threshold")] [InlineData("raw")]
    [InlineData("attribute")] [InlineData("device")] [InlineData("simply")] [InlineData("just")]
    public void Sem_jargao(string proibido)
    {
        var fim = proibido == "0x" ? "" : @"s?(?![A-Za-z0-9])";
        var padrao = new Regex($@"(?<![A-Za-z0-9]){Regex.Escape(proibido)}{fim}",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        foreach (var (chave, texto) in TodosOsTextos())
            Assert.False(padrao.IsMatch(texto), $"{chave} usa \"{proibido}\".");
    }

    [Fact]
    public void Nenhuma_letra_acentuada()
    {
        foreach (var (chave, texto) in TodosOsTextos())
            Assert.DoesNotMatch("[À-ÿ]", texto);
    }

    /// <summary>
    /// A regra do conselho seguro em ingles em cada entrada inteira (o que e e por que importa juntos), sem as frases
    /// descritivas da regra (onde o NVMe costuma ficar), como no portugues.
    /// </summary>
    [Fact]
    public void Conselhos_seguem_a_regra_em_ingles()
    {
        var raiz = JsonNode.Parse(JsonEmIngles())!.AsObject();
        var conferidos = 0;
        var falhas = new List<string>();
        foreach (var (secao, entradas) in raiz)
        foreach (var (chave, partes) in entradas!.AsObject())
        {
            var inteiro = partes!["oQueE"]!.GetValue<string>() + " " + partes["porQueImporta"]!.GetValue<string>();
            var conferir = RegraDoConselhoSeguroEmIngles.SemDescricoes(inteiro);
            if (!RegraDoConselhoSeguroEmIngles.EhConselho(conferir)) continue;
            conferidos++;
            falhas.AddRange(RegraDoConselhoSeguroEmIngles.Problemas(conferir).Select(p => $"{secao}.{chave} {p}."));
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
        Assert.True(conferidos >= 5, $"Só {conferidos} conselhos conferidos; o teste deixou de achar os textos.");
    }

    [Fact]
    public void Sem_dados_nao_e_aprovacao()
    {
        var t = TextosDeAjuda.Padrao(Idioma.Ingles).DoVeredito(Veredito.SemDadosSuficientes);
        var inteiro = t.OQueE + " " + t.PorQueImporta;
        Assert.True(inteiro.Contains("not a pass", StringComparison.Ordinal) || inteiro.Contains("not an approval", StringComparison.Ordinal),
            inteiro);
    }

    [Fact]
    public void Pode_usar_nao_e_garantia()
    {
        var t = TextosDeAjuda.Padrao(Idioma.Ingles).DoVeredito(Veredito.PodeUsar);
        Assert.Contains("not a guarantee", t.OQueE + " " + t.PorQueImporta);
    }

    /// <summary>Como no portugues: o pedido de dados completos separa o adaptador USB do disco que ja esta dentro.</summary>
    [Theory]
    [InlineData("regras", "dados-minimos")]
    [InlineData("vereditos", "SemDadosSuficientes")]
    public void Falta_de_dados_separa_o_adaptador_USB_do_disco_que_ja_esta_dentro(string secao, string chave)
    {
        var porQue = JsonNode.Parse(JsonEmIngles())![secao]![chave]!["porQueImporta"]!.GetValue<string>();
        Assert.Contains("USB adapter", porQue);
        Assert.Contains("another adapter", porQue);
        Assert.Contains("already inside the computer, read it again", porQue);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // O documento docs/ajuda/help-texts-en.md e gerado a partir do ajuda.en.json, para ler os textos em sequencia. Para
    // gerar de novo, rode os testes com LAUDO_GERAR_AJUDA=1 (em PowerShell: $env:LAUDO_GERAR_AJUDA = "1"; dotnet test).
    // ---------------------------------------------------------------------------------------------------------------

    const string CaminhoDoDocumento = "docs/ajuda/help-texts-en.md";

    static readonly (Veredito Veredito, string Nome)[] NomesDosVereditos =
    [
        (Veredito.PodeUsar, "OK to use"), (Veredito.UsarComRessalvas, "Use with caution"),
        (Veredito.NaoUsar, "Do not use: not for storing data or for resale"), (Veredito.SemDadosSuficientes, "Not enough data"),
    ];

    [Fact]
    public void Documento_de_revisao_em_ingles_esta_em_dia()
    {
        var caminho = Path.Combine(RaizDoRepositorio(), CaminhoDoDocumento);
        var esperado = Documento();
        if (Environment.GetEnvironmentVariable("LAUDO_GERAR_AJUDA") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
            File.WriteAllText(caminho, esperado, new UTF8Encoding(false));
        }

        Assert.True(File.Exists(caminho), $"{CaminhoDoDocumento} não existe. Gere com LAUDO_GERAR_AJUDA=1.");
        var atual = File.ReadAllText(caminho).Replace("\r\n", "\n");
        Assert.True(atual == esperado, $"{CaminhoDoDocumento} está desatualizado. Gere de novo com LAUDO_GERAR_AJUDA=1.");
    }

    static string Documento()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var regras = ArquivoDeRegras.Padrao();
        var textos = TextosDeAjuda.Padrao();
        var s = new StringBuilder();
        s.Append("# Help texts (the \"?\" button)\n\n");
        s.Append("Generated from `src/LaudoDisco.Core/Ajuda/ajuda.en.json`; to change a text, change the JSON and generate again.\n");

        void Parte(string titulo, TextoDeAjuda t) =>
            s.Append($"\n## {titulo}\n\n**What it is:** {t.OQueE}\n\n**Why it matters:** {t.PorQueImporta}\n");

        s.Append("\n# Rules\n");
        foreach (var r in regras.Todas) Parte(r.Titulo, textos.DaRegra(r.Id));
        s.Append("\n# Drive numbers\n");
        foreach (var c in Numeros) Parte(ExplicacaoDoAchado.NomeDoNumero(c), textos.DoNumero(c));
        s.Append("\n# Verdicts\n");
        foreach (var (v, nome) in NomesDosVereditos) Parte(nome, textos.DoVeredito(v));
        return s.ToString();
    }

    static string RaizDoRepositorio()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "LaudoDisco.sln"))) return d.FullName;
        throw new InvalidOperationException("Não achei a pasta do repositório (LaudoDisco.sln) acima da pasta dos testes.");
    }
}
