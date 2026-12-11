using System.Reflection;
using System.Text.Json.Nodes;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Julgamento;

public class ArquivoDeRegrasTestes
{
    /// <summary>O JSON padrao, lido do recurso embutido, como arvore editavel.</summary>
    static JsonObject JsonPadrao()
    {
        using var fluxo = typeof(ArquivoDeRegras).Assembly.GetManifestResourceStream("LaudoDisco.Core.Julgamento.regras.json")
            ?? throw new InvalidOperationException("Recurso regras.json nao esta embutido.");
        using var leitor = new StreamReader(fluxo);
        return (JsonObject)JsonNode.Parse(leitor.ReadToEnd())!;
    }

    static JsonObject RegraDe(JsonObject json, string id) =>
        json["regras"]!.AsArray().Select(n => (JsonObject)n!).Single(r => (string)r["id"]! == id);

    [Fact]
    public void Regras_padrao_carregam_com_versao_e_37_regras()
    {
        var regras = ArquivoDeRegras.Padrao();
        Assert.Equal("2026.12.5", regras.Versao);
        Assert.Equal(37, JsonPadrao()["regras"]!.AsArray().Count);
        Assert.Equal(10, regras.Regra("realocados").NaoUsar);
        Assert.Equal(1, regras.Regra("realocados").Ressalva);
        Assert.Equal(1_200_001, regras.Regra("estacionamento-2-5").NaoUsar);
        Assert.Null(regras.Regra("erros-incorrigiveis-registrados").Ressalva);
        Assert.Equal(1, regras.Regra("erros-incorrigiveis-registrados").NaoUsar);
        Assert.Null(regras.Regra("pendentes").Ressalva);
        Assert.Equal(new byte[] { 0xBE, 0xC2 }, regras.ItensForaDoLimiteNoPassado.Order().ToArray());
    }

    [Fact]
    public void Regras_padrao_trazem_grupo_titulo_e_marcas_provisorias()
    {
        var regras = ArquivoDeRegras.Padrao();
        var r = regras.Regra("estacionamento-3-5");
        Assert.Equal(Grupo.Uso, r.Grupo);
        Assert.Equal("Ciclos de estacionamento da cabeça (3,5\" ou tamanho não informado)", r.Titulo);
        Assert.Equal(300_001, r.Ressalva);
        Assert.Equal(1_200_001, r.NaoUsar);
        Assert.Equal(Grupo.Leitura, regras.Regra("dados-minimos").Grupo);
        Assert.Equal(Grupo.Trato, regras.Regra("erros-de-cabo").Grupo);
        Assert.Equal(Grupo.Defeito, regras.Regra("nvme-aviso-critico").Grupo);
        Assert.True(regras.Regra("horas-ligadas").EscolhaNossa);
        Assert.False(regras.Regra("pendentes").EscolhaNossa);
    }

    /// <summary>
    /// As regras que o docs/regras/fontes.md marca como "sustentada" sem ressalva (limite todo apoiado em fonte
    /// publica). Ficam de fora as que so tem metade sustentada (realocados e estacionamento-2-5). Desde a decisao de
    /// 08/12/2026 o erros-incorrigiveis-registrados (BB) segue a fonte (nao usar a partir de 1) e entra aqui. Desde as
    /// regras 2026.12.4 o autoteste (que cita o ACS-3) tambem.
    /// </summary>
    static readonly string[] RegrasSustentadas =
    [
        "pendentes", "incorrigiveis", "erros-incorrigiveis-registrados", "tempo-esgotado-de-comando", "limite-do-fabricante-prefalha",
        "autodiagnostico-geral", "nvme-reserva", "nvme-aviso-critico", "nvme-aviso-de-temperatura", "erros-de-cabo", "autoteste",
    ];

    [Fact]
    public void Toda_regra_tem_fonte_e_so_as_sustentadas_nao_sao_escolha_nossa()
    {
        var regras = JsonPadrao()["regras"]!.AsArray().Select(n => (JsonObject)n!).ToList();
        Assert.All(regras, r =>
        {
            var fonte = (string)r["fonte"]!;
            Assert.False(string.IsNullOrWhiteSpace(fonte), (string)r["id"]!);
            Assert.NotEqual("A confirmar (Task 7)", fonte);
        });

        var padrao = ArquivoDeRegras.Padrao();
        Assert.Equal(11, RegrasSustentadas.Length);
        var semEscolha = regras.Where(r => !(bool)r["escolhaNossa"]!).Select(r => (string)r["id"]!).Order().ToList();
        Assert.Equal(RegrasSustentadas.Order().ToList(), semEscolha);
        Assert.Equal(RegrasSustentadas.Length, padrao.Todas.Count(r => !r.EscolhaNossa));

        // sustentada traz o endereco da fonte; escolha nossa diz que e escolha nossa.
        Assert.All(regras.Where(r => !(bool)r["escolhaNossa"]!), r => Assert.Contains("http", (string)r["fonte"]!));
        Assert.DoesNotContain("A fonte discorda", padrao.Regra("erros-incorrigiveis-registrados").Fonte);
        Assert.All(regras.Where(r => (bool)r["escolhaNossa"]!),
            r => Assert.Contains("scolha nossa", (string)r["fonte"]!));
    }

    [Fact]
    public void Regra_desconhecida_e_recusada_com_o_id()
    {
        var json = JsonPadrao();
        json["regras"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "inventada", ["grupo"] = "Defeito", ["titulo"] = "X", ["title"] = "X", ["fonte"] = "F", ["escolhaNossa"] = true,
        });
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("inventada", erro.Message);
    }

    [Fact]
    public void Regra_obrigatoria_faltando_e_recusada_com_o_id()
    {
        var json = JsonPadrao();
        var lista = json["regras"]!.AsArray();
        lista.Remove(RegraDe(json, "pendentes"));
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("pendentes", erro.Message);
    }

    [Fact]
    public void Limite_invertido_e_recusado()
    {
        var json = JsonPadrao();
        var r = RegraDe(json, "realocados");
        r["ressalva"] = 10;
        r["naoUsar"] = 5;
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("realocados", erro.Message);
    }

    [Fact]
    public void Limite_igual_tambem_e_recusado()
    {
        var json = JsonPadrao();
        var r = RegraDe(json, "realocados");
        r["ressalva"] = 5;
        r["naoUsar"] = 5;
        Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
    }

    [Fact]
    public void Valor_negativo_e_recusado()
    {
        var json = JsonPadrao();
        RegraDe(json, "pendentes")["naoUsar"] = -1;
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("pendentes", erro.Message);
    }

    [Theory]
    [InlineData("titulo")]
    [InlineData("title")]
    [InlineData("fonte")]
    public void Titulo_ou_fonte_vazio_e_recusado(string campo)
    {
        var json = JsonPadrao();
        RegraDe(json, "quedas")[campo] = "  ";
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("quedas", erro.Message);
    }

    [Theory]
    [InlineData("titulo")]
    [InlineData("title")]
    public void Titulo_ausente_e_recusado_dizendo_a_regra_e_o_campo(string campo)
    {
        var json = JsonPadrao();
        RegraDe(json, "quedas").Remove(campo);
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("quedas", erro.Message);
        Assert.Contains($"\"{campo}\"", erro.Message);
    }

    [Fact]
    public void Toda_regra_do_arquivo_padrao_tem_titulo_em_ingles()
    {
        var regras = JsonPadrao()["regras"]!.AsArray().Select(n => (JsonObject)n!).ToList();
        Assert.All(regras, r => Assert.False(string.IsNullOrWhiteSpace((string?)r["title"]), (string)r["id"]!));
        var realocados = ArquivoDeRegras.Padrao().Regra("realocados");
        Assert.Equal("Setores realocados", realocados.TituloEmPortugues);
        Assert.Equal("Reallocated sectors", realocados.TituloEmIngles);
    }

    [Fact]
    public void Versao_vazia_e_recusada()
    {
        var json = JsonPadrao();
        json["versao"] = "";
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("versão", erro.Message);
    }

    [Fact]
    public void Id_repetido_e_recusado()
    {
        var json = JsonPadrao();
        json["regras"]!.AsArray().Add(JsonNode.Parse(RegraDe(json, "quedas").ToJsonString()));
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("quedas", erro.Message);
    }

    [Fact]
    public void Grupo_invalido_e_recusado_com_o_id()
    {
        var json = JsonPadrao();
        RegraDe(json, "quedas")["grupo"] = "Outro";
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("quedas", erro.Message);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("defeito")]
    public void Grupo_numerico_ou_com_outra_caixa_e_recusado_com_o_id(string grupo)
    {
        var json = JsonPadrao();
        RegraDe(json, "quedas")["grupo"] = grupo;
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("quedas", erro.Message);
    }

    [Fact]
    public void Lista_de_itens_fora_do_limite_no_passado_e_obrigatoria_e_o_erro_nomeia_a_propriedade()
    {
        var json = JsonPadrao();
        json.Remove("itensForaDoLimiteNoPassado");
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("itensForaDoLimiteNoPassado", erro.Message);
    }

    [Fact]
    public void Lista_vazia_de_itens_fora_do_limite_no_passado_e_aceita()
    {
        var json = JsonPadrao();
        json["itensForaDoLimiteNoPassado"] = new JsonArray();
        Assert.Empty(ArquivoDeRegras.DeJson(json.ToJsonString()).ItensForaDoLimiteNoPassado);
    }

    [Theory]
    [InlineData("B")]
    [InlineData("BEE")]
    [InlineData("")]
    [InlineData("ZZ")]
    [InlineData("0xBE")]
    [InlineData(" BE")]
    public void Item_fora_do_limite_no_passado_que_nao_tem_dois_digitos_hexadecimais_e_recusado(string item)
    {
        var json = JsonPadrao();
        json["itensForaDoLimiteNoPassado"] = new JsonArray("BE", item);
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("itensForaDoLimiteNoPassado", erro.Message);
    }

    [Fact]
    public void Item_fora_do_limite_no_passado_repetido_e_recusado()
    {
        var json = JsonPadrao();
        json["itensForaDoLimiteNoPassado"] = new JsonArray("BE", "C2", "BE");
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("itensForaDoLimiteNoPassado", erro.Message);
    }

    [Theory]
    [InlineData("texto")]
    [InlineData("numero")]
    [InlineData("nulo")]
    public void Itens_fora_do_limite_no_passado_que_nao_e_lista_e_recusado(string tipo)
    {
        var json = JsonPadrao();
        json["itensForaDoLimiteNoPassado"] = tipo switch
        {
            "texto" => JsonValue.Create("BE"),
            "numero" => JsonValue.Create(5),
            _ => null,
        };
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("itensForaDoLimiteNoPassado", erro.Message);
    }

    [Fact]
    public void Item_fora_do_limite_no_passado_que_nao_e_texto_e_recusado()
    {
        var json = JsonPadrao();
        json["itensForaDoLimiteNoPassado"] = new JsonArray("BE", 194);
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(json.ToJsonString()));
        Assert.Contains("itensForaDoLimiteNoPassado", erro.Message);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("{ \"versao\": \"1\" }")]
    [InlineData("[]")]
    public void Arquivo_ilegivel_e_recusado_dizendo_que_esta_ilegivel(string texto)
    {
        var erro = Assert.Throws<FormatException>(() => ArquivoDeRegras.DeJson(texto));
        Assert.Contains("arquivo de regras", erro.Message);
        Assert.Contains("ilegível", erro.Message);
    }

    [Fact]
    public void Regra_pedida_que_nao_existe_lanca() =>
        Assert.Throws<KeyNotFoundException>(() => ArquivoDeRegras.Padrao().Regra("nao-existe"));

    [Fact]
    public void Todas_as_regras_saem_na_ordem_do_arquivo()
    {
        var ids = JsonPadrao()["regras"]!.AsArray().Select(n => (string)n!["id"]!);
        Assert.Equal(ids, ArquivoDeRegras.Padrao().Todas.Select(r => r.Id));
    }
}
