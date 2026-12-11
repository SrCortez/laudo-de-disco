using System.Text.RegularExpressions;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests.Julgamento;

/// <summary>O julgamento, o laudo em texto e os nomes dos itens com o programa em ingles; o veredito e o mesmo do portugues.</summary>
public partial class JulgamentoEmInglesTestes
{
    static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();
    static readonly Julgador Juiz = new(Regras);

    static Laudo Julgar(DiscoCapturado d, OrigemDaLeitura o = OrigemDaLeitura.Direta) => Juiz.Julgar(LeituraDeDisco.De(d, o));

    /// <summary>HD de 2,5" limpo (o mesmo do JulgadorTestes).</summary>
    static DiscoCapturado HdLimpo25() =>
        DiscoDeTeste.Com(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, 0xC1, bruto: 1_000);

    static Laudo LaudoCom(Veredito veredito, bool superficieTestada = false, int? percentual = null) =>
        new(veredito, superficieTestada, [], [], Regras.Versao, percentual);

    static string[] Linhas(string texto) => texto.Split('\n');

    [GeneratedRegex("[À-ÿ]")]
    private static partial Regex Acentuada();

    [Fact]
    public void Titulos_das_regras_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var regras = ArquivoDeRegras.Padrao();
        Assert.Equal("Reallocated sectors", regras.Regra("realocados").Titulo);
        Assert.All(regras.Todas, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.TituloEmIngles));
            Assert.DoesNotMatch("[À-ÿ]", r.TituloEmIngles);
        });
        Assert.Equal(regras.Todas.Count, regras.Todas.Select(r => r.TituloEmIngles).Distinct().Count());
    }

    [Fact]
    public void Titulo_segue_o_idioma_do_programa()
    {
        var regra = Regras.Regra("realocados");
        Assert.Equal("Setores realocados", regra.Titulo);
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Reallocated sectors", regra.Titulo);
    }

    [Fact]
    public void Motivo_de_contador_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 4149));
        var achado = Assert.Single(laudo.Achados, a => a.RegraId == "realocados");
        Assert.Equal("Reallocated sectors: 4,149. \"Do not use\" applies from 10 up.", achado.Motivo);
    }

    [Fact]
    public void Reguas_do_contador_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        // Ressalva com "nao usar" acima de 1.200.000 (limite 1.200.001): "From ... up" nao, "Above ...".
        var ressalva = Assert.Single(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 700_000)).Achados, a => a.RegraId == "estacionamento-2-5");
        Assert.Equal("Head parking cycles (2.5\"): 700,000. Above 1,200,000, this becomes \"Do not use\".", ressalva.Motivo);
        var naoUsar = Assert.Single(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 2_000_000)).Achados, a => a.RegraId == "estacionamento-2-5");
        Assert.Equal("Head parking cycles (2.5\"): 2,000,000. \"Do not use\" applies above 1,200,000.", naoUsar.Motivo);
        var realocados = Assert.Single(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 3)).Achados, a => a.RegraId == "realocados");
        Assert.Equal("Reallocated sectors: 3. From 10 up, this becomes \"Do not use\".", realocados.Motivo);
    }

    [Fact]
    public void Linha_do_veredito_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("DO NOT USE: not for storing data or for resale", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.NaoUsar)));
        Assert.Equal("OK TO USE (surface not tested)", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.PodeUsar)));
        Assert.Equal("OK TO USE", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.PodeUsar, superficieTestada: true)));
        Assert.Equal("OK TO USE (only 37% of the surface tested)", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.PodeUsar, percentual: 37)));
        Assert.Equal("USE WITH CAUTION", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.UsarComRessalvas)));
        Assert.Equal("NOT ENOUGH DATA to assess this drive", TextoDoLaudo.TextoDoVeredito(LaudoCom(Veredito.SemDadosSuficientes)));
    }

    [Fact]
    public void Rodape_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Rules version 2026.12.5. No program can guarantee that a drive will not fail.", TextoDoLaudo.Rodape(ArquivoDeRegras.Padrao()));
    }

    [Fact]
    public void Tamanho_e_tipo_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var seagate = LeituraDeDisco.De(DiscoDeTeste.Seagate500(), OrigemDaLeitura.Direta);
        Assert.Equal(500107862016UL, seagate.Bytes);
        Assert.Equal("500.1 GB", TextoDoLaudo.Tamanho(seagate));
        Assert.Equal("2.5\" hard drive", TextoDoLaudo.Tipo(seagate));
        Assert.Equal("3.5\" hard drive", TextoDoLaudo.Tipo(LeituraDeDisco.De(DiscoDeTeste.Hitachi500Sintetico(), OrigemDaLeitura.Direta)));
        Assert.Equal("Hard drive", TextoDoLaudo.Tipo(seagate with { Formato = Core.Ata.FormatoFisico.Outro }));
        Assert.Equal("SATA SSD", TextoDoLaudo.Tipo(LeituraDeDisco.De(DiscoDeTeste.Micron256(), OrigemDaLeitura.Direta) with { Tipo = TipoDeDisco.SsdSata }));
        Assert.Equal("NVMe SSD", TextoDoLaudo.Tipo(LeituraDeDisco.De(DiscoDeTeste.X15(), OrigemDaLeitura.Direta)));
    }

    [Fact]
    public void Laudo_em_texto_do_Seagate_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom }, OrigemDaLeitura.Direta);
        var linhas = Linhas(TextoDoLaudo.Escrever(leitura, Juiz.Julgar(leitura), Regras));
        Assert.Equal(
            new[]
            {
                "ST500VT000-1DK142 · 2.5\" hard drive · 500.1 GB",
                "DO NOT USE: not for storing data or for resale",
                "",
                "  Is it faulty?",
                "    DO NOT USE: Reported uncorrectable errors: 4,149.",
                "    Caution: Command timeouts: 50.",
                "  Has it been mishandled?",
                "    Caution: Highest temperature ever recorded: 64 °C.",
                "    Good to know: Shocks recorded: 1.",
            },
            linhas);
    }

    [Fact]
    public void Faltou_e_nao_avaliado_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var misturado = Linhas(TextoDoLaudo.Escrever(LeituraDeDisco.De(DiscoDeTeste.Misturado(), OrigemDaLeitura.Direta),
            Julgar(DiscoDeTeste.Misturado()), Regras));
        Assert.Contains("  The reading", misturado);
        Assert.Contains(misturado, l => l.StartsWith("    Missing: The reading was inconsistent: ", StringComparison.Ordinal));

        var leitura = LeituraDeDisco.De(DiscoDeTeste.Hitachi500Sintetico(), OrigemDaLeitura.Direta) with { Familia = FamiliaDeFabricante.Desconhecida };
        var linha = Assert.Single(Linhas(TextoDoLaudo.Escrever(leitura, Juiz.Julgar(leitura), Regras)), l => l.StartsWith("  Not assessed: ", StringComparison.Ordinal));
        Assert.Contains("Power-on hours (hard drive)", linha);
    }

    [Fact]
    public void Defeitos_que_aumentaram_e_comparacao_sem_leitura_de_depois_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var hd = LeituraDeDisco.De(HdLimpo25(), OrigemDaLeitura.Direta);
        var avaliacao = new ResultadoDaAvaliacao(DateTimeOffset.UnixEpoch, ResultadoDoAutoteste.Passou, null,
            [new Variacao("realocados", 2, 1_500), new Variacao("pendentes", 0, 3)], false);
        var achado = Assert.Single(Juiz.Julgar(hd, avaliacao).Achados, a => a.RegraId == "piorou-durante-o-teste");
        Assert.Equal("Defects that went up during the test: Reallocated sectors, from 2 to 1,500; Pending sectors, from 0 to 3.", achado.Motivo);

        var semDepois = new ResultadoDaAvaliacao(DateTimeOffset.UnixEpoch, ResultadoDoAutoteste.Passou, null, [], false, SemLeituraDeDepois: true);
        var laudo = Juiz.Julgar(hd, semDepois);
        Assert.Contains("Before-and-after comparison", laudo.NaoAvaliados);
        Assert.Equal("Before-and-after comparison", Julgador.ComparacaoAntesEDepois);
        var parou = Assert.Single(laudo.Achados, a => a.RegraId == "parou-de-responder");
        Assert.StartsWith("The drive stopped responding before the final reading of the check, so the before-and-after comparison could not be made. ", parou.Motivo);
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas(parou.Motivo));
    }

    [Fact]
    public void Conselho_de_cabo_e_pedido_do_relatorio_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        Assert.StartsWith("If the drive is in a USB adapter, use \"Safely Remove Hardware\"", ConselhoDeCabo.ConfiraOCabo);
        Assert.True(RegraDoConselhoSeguroEmIngles.EhConselho(ConselhoDeCabo.ConfiraOCabo));
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas(ConselhoDeCabo.ConfiraOCabo));
        Assert.StartsWith("Ask for the report again: in CrystalDiskInfo, Edit > Copy", Julgador.PecaDeNovo);
    }

    [Fact]
    public void Nomes_dos_itens_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        Assert.Equal("Reallocated sectors", NomesDosItens.Nome(0x05));
        Assert.Equal("Spin-up time", NomesDosItens.Nome(0x03));
        Assert.Equal("Power-on hours", NomesDosItens.Nome(0x09));
        Assert.Equal("Vendor-specific item", NomesDosItens.Nome(0xE7));
        var conhecidos = Enumerable.Range(0, 256).Select(c => (byte)c).Where(NomesDosItens.Conhecido).ToList();
        Assert.Equal(30, conhecidos.Count);
        Assert.Equal(30, conhecidos.Select(NomesDosItens.Nome).Distinct().Count());
        Assert.All(conhecidos, c => Assert.DoesNotMatch("[À-ÿ]", NomesDosItens.Nome(c)));
        foreach (var (codigo, regra) in new (byte, string)[]
                 {
                     (0x05, "realocados"), (0xC5, "pendentes"), (0xC6, "incorrigiveis"),
                     (0xBB, "erros-incorrigiveis-registrados"), (0xBC, "tempo-esgotado-de-comando"),
                     (0xB8, "erro-ponta-a-ponta"), (0x0A, "tentativas-de-partida"), (0xC7, "erros-de-cabo"),
                     (0xBF, "pancadas"), (0xFE, "quedas"),
                 })
            Assert.Equal(Regras.Regra(regra).Titulo, NomesDosItens.Nome(codigo));
    }

    public static TheoryData<string> Provas() =>
        new("Seagate500", "Hitachi160", "Hitachi500Sintetico", "Misturado", "St2000", "X15", "Micron256",
            "rodada-1/ST2000DM008-2UB102", "rodada-1/MTFDHBL256TDQ", "rodada-1/X15 Lite SSD 512GB",
            "rodada-1/WDC WD2500BEVT-75ZCT2", "rodada-3/ST500VT000-1DK142");

    static DiscoCapturado Prova(string nome) => nome switch
    {
        "Seagate500" => DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom },
        "Hitachi160" => DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom },
        "Hitachi500Sintetico" => DiscoDeTeste.Hitachi500Sintetico(),
        "Misturado" => DiscoDeTeste.Misturado(),
        "St2000" => DiscoDeTeste.St2000(),
        "X15" => DiscoDeTeste.X15(),
        "Micron256" => DiscoDeTeste.Micron256(),
        _ => CapturaDeTeste.Disco(nome.Split('/')[0] + ".json", nome.Split('/')[1]),
    };

    [Theory]
    [MemberData(nameof(Provas))]
    public void Provas_de_aceitacao_dao_o_mesmo_laudo_nos_dois_idiomas(string arquivo)
    {
        var disco = Prova(arquivo);
        var emPortugues = Julgar(disco);
        Laudo emIngles;
        using (IdiomaDeTeste.Ingles()) emIngles = Julgar(disco);

        Assert.Equal(emPortugues.Veredito, emIngles.Veredito);
        Assert.Equal(emPortugues.Achados.Select(a => (a.RegraId, a.Nivel, a.Grupo)), emIngles.Achados.Select(a => (a.RegraId, a.Nivel, a.Grupo)));
        Assert.Equal(emPortugues.NaoAvaliados.Count, emIngles.NaoAvaliados.Count);
        Assert.All(emIngles.Achados.Where(a => a.RegraId != "leitura-incoerente"),
            a => Assert.False(Acentuada().IsMatch(a.Motivo), a.Motivo));
        Assert.All(emIngles.NaoAvaliados, n => Assert.False(Acentuada().IsMatch(n), n));
    }

    [Fact]
    public void Explicacao_do_ponto_de_interrogacao_monta_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var textos = TextosDeAjuda.Padrao();
        Assert.Equal("On this drive: 33 °C.", ExplicacaoDoAchado.ParaNumero("temperatura-atual", 33, textos).NesteDisco);
        Assert.Equal("On this drive: 26,406.", ExplicacaoDoAchado.ParaNumero("horas-ligado", 26406, textos).NesteDisco);
        Assert.Equal("Power-on hours", ExplicacaoDoAchado.NomeDoNumero("horas-ligado"));
        Assert.StartsWith("This drive does not report", ExplicacaoDoAchado.ParaNumero("vida-usada", null, textos).NesteDisco);

        var achado = new Achado("pancadas", Grupo.Trato, Nivel.Informativo, "Shocks recorded: 3.");
        var e = ExplicacaoDoAchado.Para(achado, Regras, textos);
        Assert.Equal("Shocks recorded", e.Titulo);
        Assert.StartsWith("Shocks recorded: 3. ", e.NesteDisco);
        Assert.DoesNotMatch("[À-ÿ]", e.NesteDisco);
        Assert.Same(TextosDeAjuda.Padrao(Idioma.Ingles), textos);
        Assert.StartsWith("Some drives have a sensor", e.OQueE);
        Assert.DoesNotMatch("[À-ÿ]", e.OQueE + e.PorQueImporta);
        var numero = ExplicacaoDoAchado.ParaNumero("horas-ligado", 26406, textos);
        Assert.Contains("8,760 hours", numero.OQueE);
    }

    [Fact]
    public void Superficie_que_parou_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var superficie = new ResultadoDaSuperficie(FimDaSuperficie.DiscoParouDeResponder, 1_000, 370, 0, 0, 0, 0,
            Enumerable.Repeat(EstadoDoBloco.Bom, 10).ToList(), 3_600, 0, true, 41);
        var avaliacao = new ResultadoDaAvaliacao(DateTimeOffset.UnixEpoch, ResultadoDoAutoteste.Passou, superficie, [], false);
        var parou = Assert.Single(Juiz.Julgar(LeituraDeDisco.De(HdLimpo25(), OrigemDaLeitura.Direta), avaliacao).Achados,
            a => a.RegraId == "parou-de-responder");
        Assert.StartsWith($"The read-only surface scan could not be done: the drive stopped responding with {superficie.PercentualLido}% read", parou.Motivo);
        Assert.Contains("This does not prove the drive is faulty", parou.Motivo);
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas(parou.Motivo));
    }
}
