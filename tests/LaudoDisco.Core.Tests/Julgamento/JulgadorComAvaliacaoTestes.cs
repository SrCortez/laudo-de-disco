using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests.Julgamento;

/// <summary>O julgamento com o resultado da avaliacao completa: superficie, autoteste e o antes e depois.</summary>
public class JulgadorComAvaliacaoTestes
{
    static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();
    static readonly Julgador Juiz = new(Regras);

    static readonly string[] RegrasNovas =
        ["superficie-sem-leitura", "superficie-lenta", "parou-de-responder", "piorou-durante-o-teste", "erros-de-cabo-subindo", "autoteste"];

    /// <summary>HD de 2,5" limpo (o mesmo do JulgadorTestes): sem avaliacao, "pode usar" sem achado nenhum.</summary>
    static LeituraDeDisco HdLimpo() =>
        LeituraDeDisco.De(
            DiscoDeTeste.Com(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, 0xC1, bruto: 1_000),
            OrigemDaLeitura.Direta);

    static ResultadoDaSuperficie Superficie(
        FimDaSuperficie fim = FimDaSuperficie.Completa, long lidos = 1_000, long pulados = 0,
        int lentos = 0, int comErro = 0, int semResposta = 0) =>
        new(fim, 1_000, lidos, pulados, lentos, comErro, semResposta,
            Enumerable.Repeat(EstadoDoBloco.Bom, 10).ToList(), 3_600, 0, true, 41);

    static ResultadoDaAvaliacao Avaliacao(
        ResultadoDaSuperficie? superficie = null, ResultadoDoAutoteste autoteste = ResultadoDoAutoteste.Passou,
        IReadOnlyList<Variacao>? variacoes = null, bool trocado = false) =>
        new(DateTimeOffset.UnixEpoch, autoteste, superficie, variacoes ?? [], trocado);

    static Laudo Julgar(ResultadoDaAvaliacao? avaliacao) => Juiz.Julgar(HdLimpo(), avaliacao);

    static IEnumerable<Achado> Da(Laudo laudo, string regraId) => laudo.Achados.Where(a => a.RegraId == regraId);

    [Fact]
    public void Sem_avaliacao_o_laudo_e_identico_ao_de_hoje()
    {
        var discos = new (DiscoCapturado Disco, Veredito Esperado)[]
        {
            (DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom }, Veredito.NaoUsar),
            (DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, Veredito.NaoUsar),
            (DiscoDeTeste.Hitachi500Sintetico(), Veredito.NaoUsar),
            (DiscoDeTeste.Misturado(), Veredito.SemDadosSuficientes),
            (DiscoDeTeste.St2000(), Veredito.PodeUsar),
            (DiscoDeTeste.X15(), Veredito.PodeUsar),
            (DiscoDeTeste.Micron256(), Veredito.PodeUsar),
        };
        foreach (var (disco, esperado) in discos)
        {
            var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
            var hoje = Juiz.Julgar(leitura);
            var semAvaliacao = Juiz.Julgar(leitura, null);
            Assert.Equal(esperado, hoje.Veredito);
            Assert.Equal(hoje.Veredito, semAvaliacao.Veredito);
            Assert.Equal(hoje.Achados, semAvaliacao.Achados);
            Assert.Equal(hoje.NaoAvaliados, semAvaliacao.NaoAvaliados);
            Assert.False(semAvaliacao.SuperficieTestada);
            Assert.Null(semAvaliacao.PercentualDaSuperficie);
            Assert.DoesNotContain(semAvaliacao.Achados, a => RegrasNovas.Contains(a.RegraId));
        }
    }

    [Fact]
    public void Disco_bom_com_superficie_completa_sai_pode_usar_sem_a_ressalva_de_superficie()
    {
        var laudo = Julgar(Avaliacao(Superficie()));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.True(laudo.SuperficieTestada);
        Assert.Equal(100, laudo.PercentualDaSuperficie);
        Assert.Empty(laudo.Achados);
        Assert.Empty(laudo.NaoAvaliados);
        Assert.Equal("PODE USAR", TextoDoLaudo.TextoDoVeredito(laudo));
    }

    [Fact]
    public void Um_trecho_sem_leitura_da_nao_usar()
    {
        var laudo = Julgar(Avaliacao(Superficie(comErro: 1)));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("superficie-sem-leitura", a.RegraId);
        Assert.Equal(Grupo.Defeito, a.Grupo);
        Assert.Equal("Trechos que o disco não conseguiu ler: 1.", a.Motivo);

        // Com erro e sem resposta somam.
        var doze = Assert.Single(Da(Julgar(Avaliacao(Superficie(comErro: 5, semResposta: 7))), "superficie-sem-leitura"));
        Assert.Equal("Trechos que o disco não conseguiu ler: 12.", doze.Motivo);
        Assert.Equal(Nivel.NaoUsar, doze.Nivel);
    }

    [Fact]
    public void Quatro_trechos_lentos_so_informam_e_cinco_dao_ressalva()
    {
        Assert.Empty(Julgar(Avaliacao(Superficie(lentos: 0))).Achados);

        var quatro = Julgar(Avaliacao(Superficie(lentos: 4)));
        Assert.Equal(Veredito.PodeUsar, quatro.Veredito);
        var a = Assert.Single(quatro.Achados);
        Assert.Equal(("superficie-lenta", Nivel.Informativo), (a.RegraId, a.Nivel));
        Assert.Equal("Trechos muito lentos na leitura: 4.", a.Motivo);

        var cinco = Julgar(Avaliacao(Superficie(lentos: 5)));
        Assert.Equal(Veredito.UsarComRessalvas, cinco.Veredito);
        var b = Assert.Single(cinco.Achados);
        Assert.Equal(("superficie-lenta", Nivel.Ressalva), (b.RegraId, b.Nivel));
        Assert.Equal("Trechos muito lentos na leitura: 5.", b.Motivo);
    }

    [Fact]
    public void Superficie_cancelada_nao_rebaixa_e_nao_conta_como_testada()
    {
        var laudo = Julgar(Avaliacao(Superficie(FimDaSuperficie.Cancelada, lidos: 375)));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.False(laudo.SuperficieTestada);
        Assert.Equal(37, laudo.PercentualDaSuperficie);
        Assert.Empty(laudo.Achados);
        Assert.Equal("PODE USAR (só 37% da superfície testada)", TextoDoLaudo.TextoDoVeredito(laudo));

        // Teste que chegou ao fim mas pulou um trecho tambem nao conta como testado.
        var pulado = Julgar(Avaliacao(Superficie(lidos: 990, pulados: 10)));
        Assert.False(pulado.SuperficieTestada);
        Assert.Equal(99, pulado.PercentualDaSuperficie);
    }

    /// <summary>
    /// O que o motor devolve quando o disco para de responder: Fim DiscoParouDeResponder, o bloco abandonado so no mapa
    /// (celula SemResposta) e fora de BlocosSemResposta; <paramref name="semRespostaAntes"/> conta blocos que estouraram
    /// o tempo e voltaram antes de o disco parar.
    /// </summary>
    static ResultadoDaSuperficie ParouDeResponder(long lidos, int semRespostaAntes = 0)
    {
        var mapa = Enumerable.Repeat(EstadoDoBloco.NaoLido, 10).ToArray();
        for (var c = 0; c < 4; c++) mapa[c] = EstadoDoBloco.Bom;
        if (semRespostaAntes > 0) mapa[1] = EstadoDoBloco.SemResposta;
        mapa[4] = EstadoDoBloco.SemResposta;   // onde o disco parou
        return new ResultadoDaSuperficie(
            FimDaSuperficie.DiscoParouDeResponder, 1_000, lidos, 0, 0, 0, semRespostaAntes, mapa, 600, 0, true, 41);
    }

    [Fact]
    public void Disco_que_parou_de_responder_depois_de_um_trecho_sem_leitura_da_nao_usar()
    {
        var laudo = Julgar(Avaliacao(ParouDeResponder(lidos: 420, semRespostaAntes: 1)));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Equal(Nivel.NaoUsar, Assert.Single(Da(laudo, "superficie-sem-leitura")).Nivel);
        Assert.Equal(Nivel.Ressalva, Assert.Single(Da(laudo, "parou-de-responder")).Nivel);
        Assert.False(laudo.SuperficieTestada);
    }

    [Fact]
    public void Disco_que_parou_de_responder_da_ressalva_e_superficie_nao_testada()
    {
        var laudo = Julgar(Avaliacao(ParouDeResponder(lidos: 420)));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        Assert.False(laudo.SuperficieTestada);
        Assert.Equal(42, laudo.PercentualDaSuperficie);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("parou-de-responder", Grupo.Defeito, Nivel.Ressalva), (a.RegraId, a.Grupo, a.Nivel));
        Assert.Contains("42%", a.Motivo);
    }

    [Fact]
    public void Pendentes_que_subiram_dao_nao_usar()
    {
        var laudo = Julgar(Avaliacao(variacoes: [new Variacao("pendentes", 0, 8)]));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("piorou-durante-o-teste", Grupo.Defeito, Nivel.NaoUsar), (a.RegraId, a.Grupo, a.Nivel));
        Assert.Equal("Defeitos que aumentaram durante o teste: setores pendentes, de 0 para 8.", a.Motivo);

        // Varios defeitos num motivo so; o CRC que subiu vai para a regra dele.
        var varios = Julgar(Avaliacao(variacoes:
        [
            new Variacao("realocados", 2, 1_500), new Variacao("pendentes", 0, 8), new Variacao("erros-de-cabo", 1, 2),
        ]));
        var b = Assert.Single(Da(varios, "piorou-durante-o-teste"));
        Assert.Equal(
            "Defeitos que aumentaram durante o teste: setores realocados, de 2 para 1.500; setores pendentes, de 0 para 8.",
            b.Motivo);
        Assert.Single(Da(varios, "erros-de-cabo-subindo"));
    }

    [Fact]
    public void Crc_que_subiu_da_ressalva_no_grupo_trato()
    {
        var laudo = Julgar(Avaliacao(variacoes: [new Variacao("erros-de-cabo", 31, 47)]));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("erros-de-cabo-subindo", Grupo.Trato, Nivel.Ressalva), (a.RegraId, a.Grupo, a.Nivel));
        Assert.StartsWith("Erros de comunicação aumentando agora: de 31 para 47.", a.Motivo);
        Assert.True(RegraDoConselhoSeguro.EhConselho(a.Motivo), "O motivo do CRC subindo deveria trazer o conselho de cabo.");
        Assert.Empty(RegraDoConselhoSeguro.Problemas(a.Motivo));
    }

    [Fact]
    public void Autoteste_que_falhou_da_nao_usar_e_o_que_nao_terminou_fica_como_nao_avaliado()
    {
        var falhou = Julgar(Avaliacao(autoteste: ResultadoDoAutoteste.Falhou));
        Assert.Equal(Veredito.NaoUsar, falhou.Veredito);
        var a = Assert.Single(falhou.Achados);
        Assert.Equal(("autoteste", Grupo.Defeito, Nivel.NaoUsar), (a.RegraId, a.Grupo, a.Nivel));

        var passou = Julgar(Avaliacao(autoteste: ResultadoDoAutoteste.Passou));
        Assert.Empty(passou.Achados);
        Assert.Empty(passou.NaoAvaliados);

        foreach (var resultado in new[]
                 {
                     ResultadoDoAutoteste.NaoTerminou, ResultadoDoAutoteste.Interrompido,
                     ResultadoDoAutoteste.NaoSuportado, ResultadoDoAutoteste.NaoRodou,
                 })
        {
            var laudo = Julgar(Avaliacao(autoteste: resultado));
            Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
            Assert.Empty(laudo.Achados);
            Assert.Equal(new[] { "Autoteste do disco" }, laudo.NaoAvaliados);
        }
    }

    [Fact]
    public void Disco_trocado_fica_sem_veredito_e_sem_achado_da_avaliacao()
    {
        var avaliacao = Avaliacao(
            Superficie(comErro: 3, lentos: 9), ResultadoDoAutoteste.Falhou,
            [new Variacao("pendentes", 0, 8), new Variacao("erros-de-cabo", 1, 9)], trocado: true);
        var laudo = Julgar(avaliacao);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("leitura-incoerente", Nivel.SemDados), (a.RegraId, a.Nivel));
        Assert.Contains("conecte de novo", a.Motivo);
        Assert.Empty(RegraDoConselhoSeguro.Problemas(a.Motivo));
        Assert.Empty(laudo.NaoAvaliados);
        Assert.False(laudo.SuperficieTestada);
        Assert.Null(laudo.PercentualDaSuperficie);
    }

    static ResultadoDaAvaliacao SemDepois(ResultadoDaSuperficie? superficie,
        ResultadoDoAutoteste autoteste = ResultadoDoAutoteste.Passou) =>
        new(DateTimeOffset.UnixEpoch, autoteste, superficie, [], false, SemLeituraDeDepois: true);

    [Fact]
    public void Sem_leitura_de_depois_a_superficie_completa_nao_conta_como_testada_e_da_ressalva()
    {
        var laudo = Julgar(SemDepois(Superficie()));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        Assert.False(laudo.SuperficieTestada);
        Assert.Equal(100, laudo.PercentualDaSuperficie);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("parou-de-responder", Nivel.Ressalva), (a.RegraId, a.Nivel));
        Assert.DoesNotContain("não é o mesmo", a.Motivo);
        Assert.Contains("Comparação antes e depois", laudo.NaoAvaliados);
    }

    [Fact]
    public void Sem_leitura_de_depois_os_trechos_ilegiveis_de_antes_ainda_dao_nao_usar()
    {
        var laudo = Julgar(SemDepois(ParouDeResponder(lidos: 420, semRespostaAntes: 1) with { BlocosComErro = 2 }));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Equal(Nivel.NaoUsar, Assert.Single(Da(laudo, "superficie-sem-leitura")).Nivel);
        Assert.Contains("Trechos que o disco não conseguiu ler: 3", Assert.Single(Da(laudo, "superficie-sem-leitura")).Motivo);
        Assert.Single(Da(laudo, "parou-de-responder"));   // um achado so, mesmo com o Fim e a falta da leitura de depois
        Assert.False(laudo.SuperficieTestada);
    }

    [Fact]
    public void Sem_leitura_de_depois_o_autoteste_que_falhou_ainda_da_nao_usar()
    {
        var laudo = Julgar(SemDepois(null, ResultadoDoAutoteste.Falhou));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Single(Da(laudo, "autoteste"));
        Assert.Equal(Nivel.Ressalva, Assert.Single(Da(laudo, "parou-de-responder")).Nivel);
        Assert.Null(laudo.PercentualDaSuperficie);
        Assert.Contains("Comparação antes e depois", laudo.NaoAvaliados);
    }

    [Fact]
    public void O_motivo_de_parou_de_responder_diz_o_que_fazer_e_segue_o_conselho_seguro()
    {
        foreach (var avaliacao in new[] { Avaliacao(ParouDeResponder(lidos: 420)), SemDepois(Superficie()), SemDepois(null) })
        {
            var motivo = Assert.Single(Da(Julgar(avaliacao), "parou-de-responder")).Motivo;
            Assert.Contains("adaptador", motivo);
            Assert.Contains("avaliação de novo", motivo);
            Assert.True(RegraDoConselhoSeguro.EhConselho(motivo));
            Assert.Empty(RegraDoConselhoSeguro.Problemas(motivo));
            Assert.Contains("Isso não prova defeito do disco: a causa pode ser o adaptador ou o cabo.", motivo);
        }
        var naSuperficie = Assert.Single(Da(Julgar(Avaliacao(ParouDeResponder(lidos: 420))), "parou-de-responder")).Motivo;
        Assert.StartsWith("Não deu para testar a superfície: o disco parou de responder com ", naSuperficie);
        Assert.Contains("% lido, e o resto ficou sem teste. Isso não prova defeito do disco", naSuperficie);
    }

    [Fact]
    public void Toda_regra_nova_tem_fonte_ou_marca_de_escolha_nossa_e_texto_de_ajuda()
    {
        Assert.Equal("2026.12.5", Regras.Versao);
        var textos = TextosDeAjuda.Padrao();
        var fontes = File.ReadAllText(Path.Combine(RaizDoRepositorio(), "docs", "regras", "fontes.md"));
        foreach (var id in RegrasNovas)
        {
            var regra = Regras.Regra(id);
            Assert.False(string.IsNullOrWhiteSpace(regra.Fonte), id);
            if (regra.EscolhaNossa) Assert.Contains("scolha nossa", regra.Fonte);
            else Assert.Contains("http", regra.Fonte);
            Assert.False(string.IsNullOrWhiteSpace(textos.DaRegra(id).OQueE), id);
            Assert.False(string.IsNullOrWhiteSpace(textos.DaRegra(id).PorQueImporta), id);
            Assert.Contains($"### `{id}`", fontes);
        }

        Assert.False(Regras.Regra("autoteste").EscolhaNossa);
        Assert.Contains("ACS-3", Regras.Regra("autoteste").Fonte);
        Assert.All(RegrasNovas.Where(id => id != "autoteste"), id => Assert.True(Regras.Regra(id).EscolhaNossa, id));
        Assert.Equal(Grupo.Trato, Regras.Regra("erros-de-cabo-subindo").Grupo);
        Assert.Equal(5, Regras.Regra("superficie-lenta").Ressalva);
        Assert.Null(Regras.Regra("superficie-lenta").NaoUsar);
    }

    static string RaizDoRepositorio()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "LaudoDisco.sln"))) return d.FullName;
        throw new InvalidOperationException("Não achei a pasta do repositório (LaudoDisco.sln) acima da pasta dos testes.");
    }
}
