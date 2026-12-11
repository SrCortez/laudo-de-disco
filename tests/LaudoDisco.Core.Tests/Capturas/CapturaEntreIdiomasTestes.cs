using System.Text.Json.Nodes;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Leitura;

namespace LaudoDisco.Core.Tests.Capturas;

/// <summary>
/// O arquivo de leitura nao tem idioma (desenho 6.4): grava codigo e lacunas ao lado da frase, e quem abre ve a frase no
/// proprio idioma. Arquivo antigo (so a frase) e codigo desconhecido caem na frase gravada.
/// </summary>
public class CapturaEntreIdiomasTestes
{
    const string Acento = "[À-ÿ]";

    /// <summary>Um disco com um erro de leitura (codigo 121 do Windows) e dois motivos de incoerencia, no idioma atual.</summary>
    static Captura CapturaComErroEIncoerencia()
    {
        var erro = Avisos.ExplicarCodigo(121);
        var windows = new DescritorWindows(1, Barramento.Usb, "WDC", "WD2500BEVT-75ZCT", "SERIE-TROCADA-0001", 250_059_350_016UL, false);
        var coerencia = Coerencia.De(false,
        [
            TextoCodificado.De(nameof(Chaves.Coerencia_ValoresNaoLidos)),
            TextoCodificado.De(nameof(Chaves.Coerencia_ItensSemLimite), "05, C4"),
        ]);
        var disco = new DiscoCapturado(windows, "sat12", null, null, null, EstadoGeralSmart.Desconhecido, null, null,
            coerencia, [new ErroRegistrado("SmartLerValores", 121, erro.Montar(), "sat12", null, erro)]);
        return new Captura(Captura.FormatoAtual, "teste", "1.0", "Windows", DateTimeOffset.UnixEpoch, [disco]);
    }

    static string Relatorio(string nome) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", nome));

    [Fact]
    public void Gravada_em_portugues_abre_em_ingles_sem_portugues()
    {
        var json = CapturaComErroEIncoerencia().ParaJson();
        using var _ = IdiomaDeTeste.Ingles();
        var disco = Captura.DeJson(json).Discos[0];
        Assert.All(disco.Coerencia.MotivosNoIdioma(), m => Assert.DoesNotMatch(Acento, m));
        Assert.DoesNotMatch(Acento, disco.Erros[0].MensagemNoIdioma());
        Assert.Contains("05, C4", string.Join(" ", disco.Coerencia.MotivosNoIdioma()));
        Assert.Contains("121", disco.Erros[0].MensagemNoIdioma());
        Assert.NotEqual(disco.Erros[0].Mensagem, disco.Erros[0].MensagemNoIdioma());
    }

    [Fact]
    public void Gravada_em_ingles_abre_em_portugues_igual_a_gravada_em_portugues()
    {
        var emPortugues = Captura.DeJson(CapturaComErroEIncoerencia().ParaJson()).Discos[0];
        string jsonEmIngles;
        using (IdiomaDeTeste.Ingles()) jsonEmIngles = CapturaComErroEIncoerencia().ParaJson();
        var emIngles = Captura.DeJson(jsonEmIngles).Discos[0];

        Assert.DoesNotMatch(Acento, emIngles.Erros[0].Mensagem);   // gravada mesmo em ingles
        Assert.Equal(emPortugues.Coerencia.MotivosNoIdioma(), emIngles.Coerencia.MotivosNoIdioma());
        Assert.Equal(emPortugues.Erros[0].MensagemNoIdioma(), emIngles.Erros[0].MensagemNoIdioma());
        Assert.Equal(emPortugues.Coerencia.Motivos, emIngles.Coerencia.MotivosNoIdioma());
        Assert.Equal(emPortugues.Erros[0].Mensagem, emIngles.Erros[0].MensagemNoIdioma());
    }

    [Fact]
    public void O_arquivo_continua_trazendo_a_frase_no_idioma_de_quem_gravou()
    {
        var disco = JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!["discos"]![0]!;
        var erro = disco["erros"]![0]!;
        Assert.False(string.IsNullOrWhiteSpace(erro["mensagem"]!.GetValue<string>()));
        Assert.Matches(Acento, erro["mensagem"]!.GetValue<string>());
        Assert.Equal("Avisos_Codigo_SemRespostaATempo", erro["codigo"]!["chave"]!.GetValue<string>());
        Assert.Equal("121", erro["codigo"]!["lacunas"]![0]!.GetValue<string>());

        var motivos = disco["coerencia"]!["motivos"]!.AsArray();
        Assert.Equal(2, motivos.Count);
        Assert.All(motivos, m => Assert.False(string.IsNullOrWhiteSpace(m!.GetValue<string>())));
        var codigos = disco["coerencia"]!["codigos"]!.AsArray();
        Assert.Equal("Coerencia_ItensSemLimite", codigos[1]!["chave"]!.GetValue<string>());
        Assert.Equal("05, C4", codigos[1]!["lacunas"]![0]!.GetValue<string>());
        Assert.Equal(1, JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!["formato"]!.GetValue<int>());
    }

    static IEnumerable<(string RegraId, Nivel Nivel)> Achados(Laudo laudo) => laudo.Achados.Select(a => (a.RegraId, a.Nivel));

    [Theory]
    [InlineData("rodada-1.json")]
    [InlineData("rodada-2.json")]
    [InlineData("rodada-3.json")]
    public void Arquivo_antigo_abre_e_e_julgado_igual_nos_dois_idiomas(string arquivo)
    {
        var julgador = new Julgador(ArquivoDeRegras.Padrao());
        var captura = CapturaDeTeste.Carregar(arquivo);
        foreach (var disco in captura.Discos)
        {
            Assert.Null(disco.Coerencia.Codigos);
            Assert.All(disco.Erros, e => Assert.Null(e.Codigo));
            Assert.Equal(disco.Coerencia.Motivos, disco.Coerencia.MotivosNoIdioma());
            Assert.All(disco.Erros, e => Assert.Equal(e.Mensagem, e.MensagemNoIdioma()));

            var leituraPt = LeituraDeDisco.De(disco, captura.Origem);
            if (leituraPt.NaoEhDisco) continue;
            var laudoPt = julgador.Julgar(leituraPt);
            Laudo laudoEn;
            using (IdiomaDeTeste.Ingles()) laudoEn = julgador.Julgar(LeituraDeDisco.De(disco, captura.Origem));
            Assert.Equal(laudoPt.Veredito, laudoEn.Veredito);
            Assert.Equal(Achados(laudoPt), Achados(laudoEn));
        }
    }

    [Fact]
    public void Arquivo_antigo_com_o_motivo_generico_ainda_ganha_o_motivo_melhor()
    {
        var pendrive = CapturaDeTeste.Carregar("rodada-2.json").Discos.Single(d => d.Windows.Produto == "Cruzer Blade");
        Assert.Contains(ClassificadorDeAparelho.MotivoSemIdentidadeEmArquivoAntigo, pendrive.Coerencia.Motivos);
        using var _ = IdiomaDeTeste.Ingles();
        var leitura = LeituraDeDisco.De(pendrive, OrigemDaLeitura.Direta);
        Assert.Equal([ClassificadorDeAparelho.MotivoNaoEhDisco], leitura.MotivosDeIncoerencia);
        Assert.DoesNotMatch(Acento, leitura.MotivosDeIncoerencia[0]);
    }

    [Fact]
    public void Arquivo_novo_com_o_codigo_generico_tambem_ganha_o_motivo_melhor_em_qualquer_idioma()
    {
        var pendrive = CapturaDeTeste.Carregar("rodada-2.json").Discos.Single(d => d.Windows.Produto == "Cruzer Blade");
        string json;
        using (IdiomaDeTeste.Ingles())
        {
            var generico = Coerencia.De(false, [TextoCodificado.De(nameof(Chaves.Aparelho_SemIdentidade))]);
            json = new Captura(1, "teste", "1.0", "Windows", DateTimeOffset.UnixEpoch, [pendrive with { Coerencia = generico }]).ParaJson();
        }
        var leitura = LeituraDeDisco.De(Captura.DeJson(json).Discos[0], OrigemDaLeitura.Direta);
        Assert.Equal([ClassificadorDeAparelho.MotivoNaoEhDisco], leitura.MotivosDeIncoerencia);
    }

    /// <summary>JSON da captura de teste com o codigo dado no primeiro erro e no primeiro motivo, e frases "gravadas".</summary>
    static string ComCodigo(string codigo)
    {
        var raiz = JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!;
        var disco = raiz["discos"]![0]!;
        disco["erros"]![0]!["mensagem"] = "frase gravada";
        disco["erros"]![0]!["codigo"] = JsonNode.Parse(codigo);
        disco["coerencia"]!["motivos"]![0] = "motivo gravado";
        disco["coerencia"]!["codigos"]![0] = JsonNode.Parse(codigo);
        return raiz.ToJsonString();
    }

    [Theory]
    [InlineData("{\"chave\":\"Chave_Que_Nao_Existe\",\"lacunas\":[]}")]
    [InlineData("{\"chave\":\"Coerencia_ItensSemLimite\",\"lacunas\":[]}")]
    [InlineData("{\"chave\":null,\"lacunas\":null}")]
    [InlineData("null")]
    [InlineData("\"texto\"")]
    [InlineData("5")]
    [InlineData("[\"Avisos_Codigo_Outro\", \"121\"]")]
    [InlineData("{\"chave\":5,\"lacunas\":[]}")]
    [InlineData("{\"chave\":\"X\",\"lacunas\":[]}")]
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\"}")]                       // sem lacunas
    [InlineData("{\"lacunas\":[\"121\"]}")]                                     // sem chave
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":[121]}")]     // lacuna que nao e texto
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":[null]}")]
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":\"121\"}")] // lacunas que nao e lista
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":{\"a\":1}}")]
    [InlineData("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":[\"1\",\"2\"]}")] // lacuna a mais
    [InlineData("{\"chave\":\"Avisos_NaoAbriu_Outro\",\"lacunas\":[\"1\"]}")]       // lacuna a menos (a do disco)
    public void Codigo_desconhecido_ou_torto_cai_na_frase_gravada(string codigo)
    {
        var json = ComCodigo(codigo);
        foreach (var idioma in new[] { Idioma.Portugues, Idioma.Ingles })
        {
            using var _ = IdiomaDoPrograma.Escopo(idioma);
            var disco = Captura.DeJson(json).Discos[0];
            Assert.Equal("frase gravada", disco.Erros[0].MensagemNoIdioma());
            Assert.Equal("motivo gravado", disco.Coerencia.MotivosNoIdioma()[0]);
            Assert.DoesNotContain("{0}", disco.Coerencia.MotivosNoIdioma()[1]);
            var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
            Assert.Contains("motivo gravado", leitura.MotivosDeIncoerencia);
        }
    }

    [Fact]
    public void Codigo_com_campo_a_mais_ainda_e_montado()
    {
        var json = ComCodigo("{\"chave\":\"Avisos_Codigo_Outro\",\"lacunas\":[\"4242\"],\"novo\":{\"x\":[1]}}");
        using var _ = IdiomaDeTeste.Ingles();
        var disco = Captura.DeJson(json).Discos[0];
        Assert.Equal("Windows returned code 4242. Read again; if it happens again, write down this code.", disco.Erros[0].MensagemNoIdioma());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("\"codigos\"")]
    [InlineData("5")]
    [InlineData("true")]
    public void Lista_de_codigos_que_nao_e_lista_fica_nula_e_os_motivos_gravados_valem(string codigos)
    {
        var raiz = JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!;
        raiz["discos"]![0]!["coerencia"]!["codigos"] = JsonNode.Parse(codigos);
        using var _ = IdiomaDeTeste.Ingles();
        var disco = Captura.DeJson(raiz.ToJsonString()).Discos[0];
        Assert.Null(disco.Coerencia.Codigos);
        Assert.Equal(disco.Coerencia.Motivos, disco.Coerencia.MotivosNoIdioma());
        Assert.Contains("121", disco.Erros[0].MensagemNoIdioma());   // o resto do arquivo carregou
    }

    [Fact]
    public void Item_torto_na_lista_de_codigos_vira_nulo_e_os_outros_valem()
    {
        var raiz = JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!;
        raiz["discos"]![0]!["coerencia"]!["codigos"]![0] = JsonNode.Parse("[1, {\"chave\": 2}]");
        using var _ = IdiomaDeTeste.Ingles();
        var coerencia = Captura.DeJson(raiz.ToJsonString()).Discos[0].Coerencia;
        Assert.Null(coerencia.Codigos![0]);
        Assert.Equal(coerencia.Motivos[0], coerencia.MotivosNoIdioma()[0]);
        Assert.Equal("Items without a limit: 05, C4.", coerencia.MotivosNoIdioma()[1]);
    }

    [Fact]
    public void Lacuna_a_mais_no_codigo_nao_monta_mas_o_Tentar_continua_aceitando()
    {
        Assert.Null(new TextoCodificado(nameof(Chaves.Avisos_Codigo_Outro), ["1", "2"]).TentarMontar());
        Assert.Null(new TextoCodificado(nameof(Chaves.Avisos_Codigo_Outro), []).TentarMontar());
        Assert.NotNull(new TextoCodificado(nameof(Chaves.Avisos_Codigo_Outro), ["1"]).TentarMontar());
        Assert.NotNull(Texto.Tentar(nameof(Chaves.Avisos_Codigo_Outro), ["1", "2"]));
        // As inclusoes contam: NaoAbriu usa {0} e {1}; ConfiraOCabo (incluido) nao tem lacuna.
        Assert.NotNull(new TextoCodificado(nameof(Chaves.Avisos_NaoAbriu_SemRespostaATempo), ["121", "3"]).TentarMontar());
    }

    [Fact]
    public void Gravar_um_codigo_e_ler_de_volta_da_o_mesmo_codigo()
    {
        var disco = Captura.DeJson(CapturaComErroEIncoerencia().ParaJson()).Discos[0];
        Assert.Equal("Avisos_Codigo_SemRespostaATempo", disco.Erros[0].Codigo!.Chave);
        Assert.Equal(["121"], disco.Erros[0].Codigo!.Lacunas);
        Assert.Equal(["Coerencia_ValoresNaoLidos", "Coerencia_ItensSemLimite"], disco.Coerencia.Codigos!.Select(c => c!.Chave));
        Assert.Equal(["05, C4"], disco.Coerencia.Codigos![1]!.Lacunas);
    }

    [Fact]
    public void Lista_de_codigos_de_tamanho_diferente_da_de_motivos_e_ignorada()
    {
        var coerencia = new Coerencia(false, ["um", "dois"], [TextoCodificado.De(nameof(Chaves.Coerencia_ItensSemLimite), "05")]);
        Assert.Equal(["um", "dois"], coerencia.MotivosNoIdioma());

        var raiz = JsonNode.Parse(CapturaComErroEIncoerencia().ParaJson())!;
        raiz["discos"]![0]!["coerencia"]!["codigos"]!.AsArray().RemoveAt(1);
        using var _ = IdiomaDeTeste.Ingles();
        var disco = Captura.DeJson(raiz.ToJsonString()).Discos[0];
        Assert.Equal(disco.Coerencia.Motivos, disco.Coerencia.MotivosNoIdioma());
    }

    [Fact]
    public void Tem_procura_o_codigo_pela_chave()
    {
        var coerencia = CapturaComErroEIncoerencia().Discos[0].Coerencia;
        Assert.True(coerencia.Tem(nameof(Chaves.Coerencia_ItensSemLimite)));
        Assert.False(coerencia.Tem(nameof(Chaves.Coerencia_LimitesNaoLidos)));
        Assert.False(new Coerencia(false, ["Itens sem limite: 05."]).Tem(nameof(Chaves.Coerencia_ItensSemLimite)));
    }

    [Theory]
    [InlineData(Idioma.Portugues, "Peça o relatório de novo")]
    [InlineData(Idioma.Ingles, "Ask for the report again")]
    public void Relatorio_do_CrystalDiskInfo_sem_valores_e_reconhecido_nos_dois_idiomas(Idioma idioma, string pedido)
    {
        using var _ = IdiomaDoPrograma.Escopo(idioma);
        var captura = RelatorioCrystalDiskInfo.Ler(Relatorio("cortado.txt"));
        var ultimo = captura.Discos[3];
        Assert.True(ultimo.Coerencia.Coerente, string.Join(" ", ultimo.Coerencia.MotivosNoIdioma()));
        var laudo = new Julgador(ArquivoDeRegras.Padrao()).Julgar(LeituraDeDisco.De(ultimo, OrigemDaLeitura.RelatorioImportado));
        Assert.Contains(laudo.Achados.Select(a => a.Motivo).Concat(laudo.NaoAvaliados), m => m.Contains(pedido, StringComparison.Ordinal));
    }
}
