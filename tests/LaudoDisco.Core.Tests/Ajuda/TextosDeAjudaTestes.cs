using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Ajuda;

public class TextosDeAjudaTestes
{
    static readonly string[] Numeros = ["horas-ligado", "vezes-ligado", "temperatura-atual", "temperatura-maxima", "vida-usada"];

    static string JsonPadrao()
    {
        using var fluxo = typeof(TextosDeAjuda).Assembly.GetManifestResourceStream("LaudoDisco.Core.Ajuda.ajuda.json")!;
        using var leitor = new StreamReader(fluxo);
        return leitor.ReadToEnd();
    }

    /// <summary>Todos os textos do ajuda.json, cada um com a chave de onde veio.</summary>
    static IEnumerable<(string Chave, string Texto)> TodosOsTextos()
    {
        var raiz = JsonNode.Parse(JsonPadrao())!.AsObject();
        foreach (var (secao, entradas) in raiz)
        foreach (var (chave, partes) in entradas!.AsObject())
        foreach (var (parte, texto) in partes!.AsObject())
            yield return ($"{secao}.{chave}.{parte}", texto!.GetValue<string>());
    }

    static FormatException Recusar(Action<JsonObject> mudar)
    {
        var raiz = JsonNode.Parse(JsonPadrao())!.AsObject();
        mudar(raiz);
        return Assert.Throws<FormatException>(() => TextosDeAjuda.DeJson(raiz.ToJsonString(), ArquivoDeRegras.Padrao()));
    }

    [Fact]
    public void Toda_regra_todo_numero_e_todo_veredito_tem_texto()
    {
        var regras = ArquivoDeRegras.Padrao();
        var textos = TextosDeAjuda.Padrao();
        foreach (var r in regras.Todas)
        {
            var t = textos.DaRegra(r.Id);
            Assert.False(string.IsNullOrWhiteSpace(t.OQueE));
            Assert.False(string.IsNullOrWhiteSpace(t.PorQueImporta));
        }
        foreach (var c in Numeros) Assert.NotNull(textos.DoNumero(c));
        foreach (var v in Enum.GetValues<Veredito>()) Assert.NotNull(textos.DoVeredito(v));
    }

    [Theory]
    [InlineData("S.M.A.R.T")] [InlineData("SMART")] [InlineData("0x")] [InlineData("threshold")] [InlineData("raw")]
    public void Nenhum_texto_usa_jargao(string proibido)
    {
        foreach (var (chave, texto) in TodosOsTextos())
            Assert.False(texto.Contains(proibido, StringComparison.OrdinalIgnoreCase), $"{chave} usa \"{proibido}\".");
    }

    /// <summary>Palavras que o guia de escrita proibe, conferidas como palavra inteira ("basta" nao pega "bastante").</summary>
    [Theory]
    [InlineData("drive")] [InlineData("unidade")] [InlineData("dispositivo")] [InlineData("atributo")]
    [InlineData("simplesmente")] [InlineData("basta")] [InlineData("apenas")] [InlineData("bruto")]
    public void Nenhum_texto_usa_palavra_proibida(string proibida)
    {
        var padrao = new Regex($@"\b{proibida}s?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        foreach (var (chave, texto) in TodosOsTextos())
            Assert.False(padrao.IsMatch(texto), $"{chave} usa \"{proibida}\".");
    }

    [Fact]
    public void Cada_parte_tem_de_duas_a_quatro_frases_e_nenhuma_exclamacao()
    {
        foreach (var (chave, texto) in TodosOsTextos())
        {
            Assert.DoesNotContain("!", texto);
            var frases = Regex.Split(texto.Trim(), @"(?<=[.?])\s+").Count(f => f.Length > 0);
            Assert.True(frases is >= 2 and <= 4, $"{chave} tem {frases} frases.");
        }
    }

    /// <summary>
    /// A mesma regra do conselho seguro dos textos de src/ (<see cref="RegraDoConselhoSeguro"/>), conferida em cada
    /// texto inteiro (o que e e por que importa juntos). Os textos do NVMe citam a placa-mae so para dizer onde ele costuma
    /// ficar: essa frase descritiva sai antes de conferir.
    /// </summary>
    [Fact]
    public void Texto_que_manda_mexer_no_disco_diz_como_fazer_com_seguranca()
    {
        const string Descritivo = "encaixado direto na placa-mãe";
        var raiz = JsonNode.Parse(JsonPadrao())!.AsObject();
        var conferidos = 0;
        var falhas = new List<string>();
        foreach (var (secao, entradas) in raiz)
        foreach (var (chave, partes) in entradas!.AsObject())
        {
            var inteiro = partes!["oQueE"]!.GetValue<string>() + " " + partes["porQueImporta"]!.GetValue<string>();
            var conferir = inteiro.Replace(Descritivo, "", StringComparison.Ordinal);
            if (!RegraDoConselhoSeguro.EhConselho(conferir)) continue;
            conferidos++;
            falhas.AddRange(RegraDoConselhoSeguro.Problemas(conferir).Select(p => $"{secao}.{chave} {p}."));
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
        Assert.True(conferidos >= 5, $"Só {conferidos} conselhos conferidos; o teste deixou de achar os textos.");
    }

    /// <summary>O pedido de dados completos nao manda todo mundo para a placa-mae: o disco ja de dentro so le de novo.</summary>
    [Theory]
    [InlineData("regras", "dados-minimos")]
    [InlineData("vereditos", "SemDadosSuficientes")]
    public void Falta_de_dados_separa_o_adaptador_USB_do_disco_que_ja_esta_dentro(string secao, string chave)
    {
        var partes = JsonNode.Parse(JsonPadrao())![secao]![chave]!;
        var porQue = partes["porQueImporta"]!.GetValue<string>();
        Assert.Contains("adaptador USB", porQue);
        Assert.Contains("outro adaptador", porQue);
        Assert.Contains("dentro do computador, leia de novo", porQue);
    }

    [Fact]
    public void Dados_minimos_nao_diz_que_o_autodiagnostico_e_sempre_exigido()
    {
        var oQueE = JsonNode.Parse(JsonPadrao())!["regras"]!["dados-minimos"]!["oQueE"]!.GetValue<string>();
        Assert.DoesNotContain("e a avaliação que o disco faz de si mesmo", oQueE);
        // Na leitura direta, sem o autodiagnostico o resultado e "sem dados suficientes" (o Julgador), nao "mais cauteloso".
        Assert.Contains("na leitura direta, sem ela o resultado é \"sem dados suficientes\"", oQueE);
        Assert.DoesNotContain("mais cauteloso", oQueE);
    }

    [Fact]
    public void Texto_faltando_e_recusado_com_a_chave()
    {
        var ex = Recusar(r => r["regras"]!.AsObject().Remove("pendentes"));
        Assert.Contains("pendentes", ex.Message);
        ex = Recusar(r => r["numeros"]!.AsObject().Remove("vida-usada"));
        Assert.Contains("vida-usada", ex.Message);
        ex = Recusar(r => r["vereditos"]!.AsObject().Remove("NaoUsar"));
        Assert.Contains("NaoUsar", ex.Message);
        ex = Recusar(r => r["regras"]!["quedas"]!.AsObject().Remove("porQueImporta"));
        Assert.Contains("quedas", ex.Message);
    }

    [Fact]
    public void Chave_desconhecida_e_recusada()
    {
        var ex = Recusar(r => r["regras"]!.AsObject().Add("regra-inventada", new JsonObject { ["oQueE"] = "a.", ["porQueImporta"] = "b." }));
        Assert.Contains("regra-inventada", ex.Message);
        ex = Recusar(r => r["numeros"]!.AsObject().Add("peso", new JsonObject { ["oQueE"] = "a.", ["porQueImporta"] = "b." }));
        Assert.Contains("peso", ex.Message);
        ex = Recusar(r => r["regras"]!["quedas"]!.AsObject().Add("exemplo", "c."));
        Assert.Contains("exemplo", ex.Message);
        ex = Recusar(r => r.Add("rodape", new JsonObject()));
        Assert.Contains("rodape", ex.Message);
    }

    [Fact]
    public void Texto_longo_demais_e_recusado()
    {
        var ex = Recusar(r => r["regras"]!["realocados"]!["oQueE"] = new string('a', 401));
        Assert.Contains("realocados", ex.Message);
        Recusar(r => r["vereditos"]!["PodeUsar"]!["porQueImporta"] = "   ");
        TextosDeAjuda.DeJson(
            ComTexto(r => r["regras"]!["realocados"]!["oQueE"] = new string('a', 400)), ArquivoDeRegras.Padrao());
    }

    static string ComTexto(Action<JsonObject> mudar)
    {
        var raiz = JsonNode.Parse(JsonPadrao())!.AsObject();
        mudar(raiz);
        return raiz.ToJsonString();
    }

    [Fact]
    public void Json_ilegivel_e_recusado()
    {
        Assert.Throws<FormatException>(() => TextosDeAjuda.DeJson("{ isto nao e json", ArquivoDeRegras.Padrao()));
        Assert.Throws<FormatException>(() => TextosDeAjuda.DeJson("[]", ArquivoDeRegras.Padrao()));
    }

    [Fact]
    public void Padrao_le_o_arquivo_uma_vez_so_mesmo_em_varias_linhas_de_execucao()
    {
        var instancias = new TextosDeAjuda[16];
        Parallel.For(0, instancias.Length, i => instancias[i] = TextosDeAjuda.Padrao());
        Assert.All(instancias, t => Assert.Same(TextosDeAjuda.Padrao(), t));
    }

    [Fact]
    public void Regra_que_nao_existe_e_avisada()
    {
        Assert.Throws<KeyNotFoundException>(() => TextosDeAjuda.Padrao().DaRegra("nao-existe"));
        Assert.Throws<KeyNotFoundException>(() => TextosDeAjuda.Padrao().DoNumero("nao-existe"));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // O documento docs/ajuda/textos-do-ponto-de-interrogacao.md e gerado a partir do ajuda.json, para o autor ler os
    // textos em sequencia. Este teste falha quando o arquivo nao bate com o JSON. Para gerar de novo, rode os testes
    // com a variavel de ambiente LAUDO_GERAR_AJUDA=1 (em PowerShell: $env:LAUDO_GERAR_AJUDA = "1"; dotnet test) e
    // confira o arquivo no git.
    // ---------------------------------------------------------------------------------------------------------------

    const string CaminhoDoDocumento = "docs/ajuda/textos-do-ponto-de-interrogacao.md";

    static readonly (Veredito Veredito, string Nome)[] NomesDosVereditos =
    [
        (Veredito.PodeUsar, "Pode usar"), (Veredito.UsarComRessalvas, "Usar com ressalvas"),
        (Veredito.NaoUsar, "Não usar para guardar dados nem vender"), (Veredito.SemDadosSuficientes, "Sem dados suficientes"),
    ];

    [Fact]
    public void Documento_de_revisao_esta_em_dia_com_o_json()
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
        var regras = ArquivoDeRegras.Padrao();
        var textos = TextosDeAjuda.Padrao();
        var s = new StringBuilder();
        s.Append("# Textos do ponto de interrogação\n\n");
        s.Append("Gerado a partir de `src/LaudoDisco.Core/Ajuda/ajuda.json`; para mudar um texto, mude o JSON e gere de novo.\n");

        void Parte(string titulo, TextoDeAjuda t) =>
            s.Append($"\n## {titulo}\n\n**O que é:** {t.OQueE}\n\n**Por que importa:** {t.PorQueImporta}\n");

        s.Append("\n# Regras\n");
        foreach (var r in regras.Todas) Parte(r.Titulo, textos.DaRegra(r.Id));
        s.Append("\n# Números do disco\n");
        foreach (var c in Numeros) Parte(ExplicacaoDoAchado.NomeDoNumero(c), textos.DoNumero(c));
        s.Append("\n# Vereditos\n");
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
