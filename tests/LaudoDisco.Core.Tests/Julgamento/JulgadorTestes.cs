using System.Globalization;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests.Julgamento;

public class JulgadorTestes
{
    static readonly Julgador Juiz = new(ArquivoDeRegras.Padrao());

    static Laudo Julgar(DiscoCapturado d, OrigemDaLeitura o = OrigemDaLeitura.Direta) =>
        Juiz.Julgar(LeituraDeDisco.De(d, o));

    /// <summary>HD de 2,5" limpo: o Hitachi 160 com estado geral Bom e C1 baixado para 1.000.</summary>
    static DiscoCapturado HdLimpo25() =>
        DiscoDeTeste.Com(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, 0xC1, bruto: 1_000);

    /// <summary>HD de 3,5" limpo: o Hitachi 500 sintetico com 05 = 0 e C7 = 0.</summary>
    static DiscoCapturado HdLimpo35() =>
        DiscoDeTeste.Com(DiscoDeTeste.Com(DiscoDeTeste.Hitachi500Sintetico(), 0x05, bruto: 0), 0xC7, bruto: 0);

    static IEnumerable<Achado> Da(Laudo laudo, string regraId) => laudo.Achados.Where(a => a.RegraId == regraId);

    [Fact]
    public void Bases_limpas_podem_ser_usadas_sem_achado()
    {
        foreach (var disco in new[] { HdLimpo25(), HdLimpo35() })
        {
            var laudo = Julgar(disco);
            Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
            Assert.Empty(laudo.Achados);
            Assert.Empty(laudo.NaoAvaliados);
            Assert.False(laudo.SuperficieTestada);
            Assert.Equal("2026.12.5", laudo.VersaoDasRegras);
        }
    }

    [Fact]
    public void Realocados_zero_nao_gera_achado()
    {
        Assert.Empty(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 0)), "realocados"));
    }

    [Fact]
    public void Um_realocado_e_ressalva_com_o_aviso_de_quando_passa_a_nao_usar()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 1));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("realocados", a.RegraId);
        Assert.Equal(Grupo.Defeito, a.Grupo);
        Assert.Equal(Nivel.Ressalva, a.Nivel);
        Assert.Equal("Setores realocados: 1. Passa a 'não usar' a partir de 10.", a.Motivo);
    }

    [Theory]
    [InlineData(9UL, Nivel.Ressalva)]
    [InlineData(10UL, Nivel.NaoUsar)]
    public void Realocados_nove_e_ressalva_e_dez_e_nao_usar(ulong bruto, Nivel esperado)
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: bruto)), "realocados"));
        Assert.Equal(esperado, a.Nivel);
    }

    [Fact]
    public void Realocados_em_nao_usar_diz_a_partir_de_quanto_vale_o_nao_usar()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 4_149)), "realocados"));
        Assert.Equal("Setores realocados: 4.149. 'Não usar' vale a partir de 10.", a.Motivo);
    }

    [Fact]
    public void Realocados_exatamente_no_limite_nao_repete_o_numero()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 10)), "realocados"));
        Assert.Equal("Setores realocados: 10.", a.Motivo);
    }

    [Fact]
    public void Erros_incorrigiveis_registrados_em_nao_usar_nao_ganham_regua()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBB, bruto: 4_149)), "erros-incorrigiveis-registrados"));
        Assert.Equal("Erros incorrigíveis registrados: 4.149.", a.Motivo);
    }

    [Fact]
    public void Estacionamento_em_nao_usar_no_2_5_diz_a_partir_de_quanto()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 2_405_980)), "estacionamento-2-5"));
        Assert.Equal(
            "Ciclos de estacionamento da cabeça (2,5\"): 2.405.980. 'Não usar' vale acima de 1.200.000.", a.Motivo);
    }

    [Fact]
    public void Estacionamento_em_ressalva_com_700_mil_ciclos_diz_acima_de_1_200_000()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 700_000)), "estacionamento-2-5"));
        Assert.Equal("Ciclos de estacionamento da cabeça (2,5\"): 700.000. Passa a 'não usar' acima de 1.200.000.", a.Motivo);
    }

    [Fact]
    public void Limite_que_nao_e_redondo_continua_com_a_partir_de_na_ressalva()
    {
        // 10 e 100% nao sao "N+1 de milhar": o texto antigo fica.
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 3)), "realocados"));
        Assert.Equal("Setores realocados: 3. Passa a 'não usar' a partir de 10.", a.Motivo);
    }

    [Fact]
    public void Setores_pendentes_acima_de_um_nao_ganham_o_limite_no_motivo()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC5, bruto: 3)), "pendentes"));
        Assert.Equal("Setores pendentes: 3.", a.Motivo);
    }

    [Theory]
    [InlineData((byte)0xC5, "pendentes", "Setores pendentes: 1.")]
    [InlineData((byte)0xC6, "incorrigiveis", "Setores incorrigíveis: 1.")]
    public void Um_setor_pendente_ou_incorrigivel_e_nao_usar(byte codigo, string regraId, string motivo)
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), codigo, bruto: 1));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(regraId, a.RegraId);
        Assert.Equal(Nivel.NaoUsar, a.Nivel);
        Assert.Equal(motivo, a.Motivo);
    }

    [Theory]
    [InlineData(600_000UL, null)]
    [InlineData(600_001UL, Nivel.Ressalva)]
    [InlineData(1_200_000UL, Nivel.Ressalva)]
    [InlineData(1_200_001UL, Nivel.NaoUsar)]
    public void Estacionamento_em_disco_de_2_5(ulong ciclos, Nivel? esperado)
    {
        var achados = Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: ciclos)), "estacionamento-2-5").ToList();
        Assert.Empty(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: ciclos)), "estacionamento-3-5"));
        if (esperado is null) Assert.Empty(achados);
        else Assert.Equal(esperado, Assert.Single(achados).Nivel);
    }

    [Fact]
    public void Estacionamento_em_ressalva_no_2_5_diz_quando_passa_a_nao_usar()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 600_001)), "estacionamento-2-5"));
        Assert.Equal("Ciclos de estacionamento da cabeça (2,5\"): 600.001. Passa a 'não usar' acima de 1.200.000.", a.Motivo);
    }

    [Theory]
    [InlineData(300_000UL, null)]
    [InlineData(300_001UL, Nivel.Ressalva)]
    [InlineData(1_200_000UL, Nivel.Ressalva)]
    [InlineData(1_200_001UL, Nivel.NaoUsar)]
    [InlineData(5_000_000UL, Nivel.NaoUsar)]
    public void Estacionamento_em_disco_de_3_5(ulong ciclos, Nivel? esperado)
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo35(), 0xC1, bruto: ciclos));
        var achados = Da(laudo, "estacionamento-3-5").ToList();
        Assert.Empty(Da(laudo, "estacionamento-2-5"));
        if (esperado is null) Assert.Empty(achados);
        else
        {
            var a = Assert.Single(achados);
            Assert.Equal(esperado, a.Nivel);
            Assert.Equal(Grupo.Uso, a.Grupo);
            if (esperado == Nivel.Ressalva) Assert.EndsWith(" Passa a 'não usar' acima de 1.200.000.", a.Motivo);
            else Assert.DoesNotContain("Passa a", a.Motivo);
        }
    }

    [Fact]
    public void Estacionamento_em_ressalva_no_3_5_diz_quando_passa_a_nao_usar()
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo35(), 0xC1, bruto: 300_001)), "estacionamento-3-5"));
        Assert.Equal(
            "Ciclos de estacionamento da cabeça (3,5\" ou tamanho não informado): 300.001. Passa a 'não usar' acima de 1.200.000.",
            a.Motivo);
    }

    [Fact]
    public void Estacionamento_sem_tamanho_informado_com_2_4_milhoes_de_ciclos_e_nao_usar()
    {
        // Hitachi 160 com o tamanho apagado (palavra 168 da identidade em zero).
        var disco = DiscoDeTeste.ComPalavraDaIdentidade(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 2_405_980), 168, 0);
        var laudo = Julgar(disco);
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(Da(laudo, "estacionamento-3-5"));
        Assert.Equal(Nivel.NaoUsar, a.Nivel);
        Assert.Contains("2.405.980", a.Motivo);
        Assert.Empty(Da(laudo, "estacionamento-2-5"));
    }

    [Fact]
    public void Estacionamento_sem_tamanho_informado_usa_a_regra_de_3_5()
    {
        var disco = DiscoDeTeste.ComPalavraDaIdentidade(DiscoDeTeste.Com(HdLimpo25(), 0xC1, bruto: 300_001), 168, 0);
        Assert.Single(Da(Julgar(disco), "estacionamento-3-5"));
    }

    [Theory]
    [InlineData(30_000UL, null)]
    [InlineData(30_001UL, Nivel.Ressalva)]
    public void Horas_ligadas(ulong horas, Nivel? esperado)
    {
        var achados = Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x09, bruto: horas)), "horas-ligadas").ToList();
        if (esperado is null) Assert.Empty(achados);
        else
        {
            var a = Assert.Single(achados);
            Assert.Equal(esperado, a.Nivel);
            Assert.Equal("Horas ligadas (HD): 30.001.", a.Motivo);
        }
    }

    [Fact]
    public void Item_pre_falha_no_limite_do_fabricante_e_nao_usar()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 5, pior: 5, limite: 5, preFalha: true));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("limite-do-fabricante-prefalha", a.RegraId);
        Assert.Equal(Nivel.NaoUsar, a.Nivel);
        Assert.Equal("O item 05 está em 5, e o limite do fabricante é 5.", a.Motivo);
    }

    [Fact]
    public void Item_de_desgaste_no_limite_do_fabricante_e_ressalva()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 5, pior: 5, limite: 5, preFalha: false));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("limite-do-fabricante-desgaste", a.RegraId);
        Assert.Equal(Nivel.Ressalva, a.Nivel);
    }

    [Fact]
    public void Item_que_ja_esteve_no_limite_e_voltou_e_ressalva()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 100, pior: 5, limite: 5, preFalha: true));
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("limite-no-passado", a.RegraId);
        Assert.Equal(Nivel.Ressalva, a.Nivel);
        Assert.Equal("O item 05 já esteve em 5, abaixo do limite 5 do fabricante, e voltou.", a.Motivo);
    }

    [Theory]
    [InlineData((byte)253, (byte)40, (byte)51)]    // atual 253 ("ainda nao medido"): o item inteiro fica de fora
    [InlineData((byte)255, (byte)253, (byte)253)]  // pior 253: a regra do passado nao olha
    [InlineData((byte)0, (byte)0, (byte)0)]        // limite 0: o fabricante nao da limite
    public void Valores_especiais_e_limite_zero_nao_geram_achado_de_limite(byte atual, byte pior, byte limite)
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: atual, pior: pior, limite: limite, preFalha: true));
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId.StartsWith("limite-", StringComparison.Ordinal));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
    }

    [Fact]
    public void Item_pode_dar_achado_de_contador_e_de_limite_ao_mesmo_tempo()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 20, atual: 5, pior: 5, limite: 5, preFalha: true));
        Assert.Equal(["realocados", "limite-do-fabricante-prefalha"], laudo.Achados.Select(a => a.RegraId));
    }

    [Fact]
    public void Disco_que_avisa_que_vai_falhar_e_nao_usar()
    {
        var laudo = Julgar(HdLimpo25() with { EstadoGeral = EstadoGeralSmart.VaiFalhar });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("autodiagnostico-geral", a.RegraId);
        Assert.Equal("O próprio disco avisa que vai falhar.", a.Motivo);
    }

    [Fact]
    public void Autodiagnostico_desconhecido_em_leitura_direta_fica_sem_dados_e_manda_ligar_na_placa_mae()
    {
        var laudo = Julgar(HdLimpo25() with { EstadoGeral = EstadoGeralSmart.Desconhecido });
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("dados-minimos", a.RegraId);
        Assert.Equal(Grupo.Leitura, a.Grupo);
        Assert.Equal(Nivel.SemDados, a.Nivel);
        Assert.Equal(
            "O disco não informou o autodiagnóstico geral por este caminho (comum em adaptador USB). "
            + "Para uma avaliação completa, o disco precisa ser ligado direto na placa-mãe, com o computador desligado "
            + "e fora da tomada. Se nunca fez isso, peça ajuda a quem entende.", a.Motivo);
    }

    [Fact]
    public void Autodiagnostico_desconhecido_em_relatorio_importado_e_ressalva()
    {
        var laudo = Julgar(HdLimpo25() with { EstadoGeral = EstadoGeralSmart.Desconhecido }, OrigemDaLeitura.RelatorioImportado);
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("dados-minimos", a.RegraId);
        Assert.Equal(Nivel.Ressalva, a.Nivel);
        Assert.Equal("O relatório não traz o autodiagnóstico geral do disco.", a.Motivo);
    }

    [Theory]
    [InlineData(OrigemDaLeitura.Direta)]
    [InlineData(OrigemDaLeitura.RelatorioImportado)]
    public void Falta_de_05_e_C5_fica_sem_dados_em_qualquer_origem(OrigemDaLeitura origem)
    {
        var leitura = LeituraDeDisco.De(HdLimpo25(), origem);
        leitura = leitura with { Itens = leitura.Itens.Where(i => i.Codigo is not (0x05 or 0xC5)).ToList() };
        var laudo = Juiz.Julgar(leitura);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        Assert.Equal(
            ["O disco não informou os setores realocados.", "O disco não informou os setores pendentes."],
            laudo.Achados.Select(a => a.Motivo));
        Assert.All(laudo.Achados, a => Assert.Equal(Nivel.SemDados, a.Nivel));
    }

    const string RelatorioSemValores =
        "O relatório não traz os valores SMART deste disco, ou veio cortado. Peça o relatório de novo: no " +
        "CrystalDiskInfo, Editar > Copiar, e cole tudo num arquivo de texto.";

    const string RelatorioSemLimites =
        "O relatório não traz os limites do fabricante deste disco, ou veio cortado. Peça o relatório de novo: no " +
        "CrystalDiskInfo, Editar > Copiar, e cole tudo num arquivo de texto.";

    [Fact]
    public void Relatorio_sem_valores_nem_limites_diz_que_o_relatorio_nao_traz_e_manda_pedir_de_novo()
    {
        var laudo = Julgar(HdLimpo25() with { SmartValores = null, SmartLimites = null }, OrigemDaLeitura.RelatorioImportado);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        Assert.Equal([RelatorioSemValores, RelatorioSemLimites], Da(laudo, "dados-minimos").Where(a => a.Nivel == Nivel.SemDados).Select(a => a.Motivo));
    }

    [Fact]
    public void Leitura_direta_sem_valores_nem_limites_mantem_os_textos_do_disco()
    {
        var laudo = Julgar(HdLimpo25() with { SmartValores = null, SmartLimites = null });
        Assert.Equal(
            ["O disco não informou os setores realocados.", "O disco não informou os setores pendentes.",
             "Não foi possível ler os limites do fabricante."],
            Da(laudo, "dados-minimos").Select(a => a.Motivo));
    }

    [Fact]
    public void Relatorio_com_valores_e_sem_limites_diz_que_o_relatorio_nao_traz_os_limites()
    {
        var laudo = Julgar(HdLimpo25() with { SmartLimites = null }, OrigemDaLeitura.RelatorioImportado);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("dados-minimos", Nivel.SemDados, RelatorioSemLimites), (a.RegraId, a.Nivel, a.Motivo));
    }

    [Fact]
    public void Relatorio_cortado_julga_o_disco_cortado_como_falta_de_dado_do_relatorio()
    {
        var texto = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", "cortado.txt"));
        var ultimo = Core.Importacao.RelatorioCrystalDiskInfo.Ler(texto).Discos[3];
        var laudo = Julgar(ultimo, OrigemDaLeitura.RelatorioImportado);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        Assert.Equal(
            [
                ("dados-minimos", Nivel.SemDados, RelatorioSemValores),
                ("dados-minimos", Nivel.SemDados, RelatorioSemLimites),
                ("dados-minimos", Nivel.Ressalva, "O relatório não traz o autodiagnóstico geral do disco."),
            ],
            laudo.Achados.Select(a => (a.RegraId, a.Nivel, a.Motivo)));
    }

    [Fact]
    public void Sem_bloco_de_limites_fica_sem_dados()
    {
        var laudo = Julgar(HdLimpo25() with { SmartLimites = null });
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("dados-minimos", a.RegraId);
        Assert.Equal("Não foi possível ler os limites do fabricante.", a.Motivo);
    }

    [Fact]
    public void Nao_usar_vence_sem_dados()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC5, bruto: 3) with { SmartLimites = null });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Contains(laudo.Achados, a => a.Nivel == Nivel.SemDados);
        Assert.Equal("pendentes", laudo.Achados[0].RegraId);
    }

    [Fact]
    public void Familia_desconhecida_nao_julga_horas_nem_temperatura_e_diz_o_que_ficou_de_fora()
    {
        var leitura = LeituraDeDisco.De(HdLimpo25(), OrigemDaLeitura.Direta) with { Familia = FamiliaDeFabricante.Desconhecida };
        Assert.NotNull(leitura.Item(0x09));
        Assert.NotNull(leitura.Item(0xC2));
        Assert.Equal(0UL, leitura.Item(0x05)!.Bruto);
        Assert.Equal(0UL, leitura.Item(0xC5)!.Bruto);
        var laudo = Juiz.Julgar(leitura);
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.Equal(
            ["Horas ligadas (HD)", "Maior temperatura já registrada", "Temperatura agora (HD)"],
            laudo.NaoAvaliados);
        Assert.DoesNotContain(laudo.Achados, a => a.Motivo.Contains("oras", StringComparison.Ordinal)
                                                  || a.Motivo.Contains("emperatura", StringComparison.Ordinal));
    }

    [Fact]
    public void Tempo_esgotado_de_familia_desconhecida_entra_em_nao_avaliados()
    {
        var disco = DiscoDeTeste.Com(HdLimpo25(), 0xBC, bruto: 7);
        var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta) with { Familia = FamiliaDeFabricante.Desconhecida };
        var laudo = Juiz.Julgar(leitura);
        Assert.Contains("Tempos esgotados de comando", laudo.NaoAvaliados);
        Assert.Empty(Da(laudo, "tempo-esgotado-de-comando"));
    }

    [Fact]
    public void Ssd_sata_limpo_tem_ressalva_de_desgaste_nao_avaliado()
    {
        var laudo = Julgar(DiscoDeTeste.ComPalavraDaIdentidade(HdLimpo25(), 217, 1));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("desgaste-nao-avaliado", a.RegraId);
        Assert.Equal(Grupo.Uso, a.Grupo);
        Assert.Equal("Este programa ainda não mede o desgaste deste SSD.", a.Motivo);
    }

    static Laudo JulgarNvme(Func<SaudeNvme, SaudeNvme> trocar)
    {
        // Os dois contadores "para saber" saem zerados: cada teste daqui olha uma regra so.
        var leitura = LeituraDeDisco.De(DiscoDeTeste.X15(), OrigemDaLeitura.Direta);
        var limpa = leitura.Saude! with { DesligamentosInseguros = 0, ReducoesPorTemperatura = 0 };
        return Juiz.Julgar(leitura with { Saude = trocar(limpa) });
    }

    [Fact]
    public void Nvme_mostra_desligamentos_sem_aviso_e_reducoes_por_temperatura_sem_julgar()
    {
        var laudo = JulgarNvme(s => s with { DesligamentosInseguros = 56, ReducoesPorTemperatura = 3 });
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.Equal(
            [("nvme-desligamentos-sem-aviso", Nivel.Informativo, "Desligamentos sem aviso (NVMe): 56."),
             ("nvme-reducao-por-temperatura", Nivel.Informativo, "Reduções de velocidade por temperatura (NVMe): 3.")],
            laudo.Achados.Select(a => (a.RegraId, a.Nivel, a.Motivo)));
        Assert.All(laudo.Achados, a => Assert.Equal(Grupo.Trato, a.Grupo));
        Assert.Empty(JulgarNvme(s => s).Achados);
    }

    [Fact]
    public void Nvme_le_as_reducoes_por_temperatura_do_registro_de_saude()
    {
        var bloco = new byte[SaudeNvme.Tamanho];
        bloco[216] = 2; bloco[217] = 1;   // 258 vezes no primeiro nivel
        bloco[220] = 5;                   // 5 no segundo
        Assert.Equal(263, SaudeNvme.Ler(bloco).ReducoesPorTemperatura);
        Assert.Equal(0, SaudeNvme.Ler(new byte[SaudeNvme.Tamanho]).ReducoesPorTemperatura);
    }

    [Theory]
    [InlineData(79, Veredito.PodeUsar)]
    [InlineData(80, Veredito.UsarComRessalvas)]
    [InlineData(99, Veredito.UsarComRessalvas)]
    [InlineData(100, Veredito.NaoUsar)]
    public void Nvme_vida_usada(byte vida, Veredito esperado)
    {
        Assert.Equal(esperado, JulgarNvme(s => s with { VidaUsadaPercentual = vida }).Veredito);
    }

    [Fact]
    public void Nvme_vida_usada_em_ressalva_diz_quando_passa_a_nao_usar()
    {
        var a = Assert.Single(JulgarNvme(s => s with { VidaUsadaPercentual = 80 }).Achados);
        Assert.Equal("vida-usada", a.RegraId);
        Assert.Equal("Vida usada (SSD e NVMe): 80%. Passa a 'não usar' a partir de 100%.", a.Motivo);
    }

    [Fact]
    public void Nvme_vida_usada_em_100_nao_repete_o_limite()
    {
        var a = Assert.Single(JulgarNvme(s => s with { VidaUsadaPercentual = 100 }).Achados);
        Assert.Equal(("vida-usada", Nivel.NaoUsar), (a.RegraId, a.Nivel));
        Assert.Equal(
            "Vida usada (SSD e NVMe): 100%. A vida útil prevista pelo fabricante acabou. Isso não quer dizer que o disco "
            + "parou, mas ele passou do que era esperado.", a.Motivo);
    }

    [Fact]
    public void Nvme_com_erro_de_midia_e_nao_usar()
    {
        var a = Assert.Single(JulgarNvme(s => s with { ErrosDeMidia = (UInt128)1 }).Achados);
        Assert.Equal(("nvme-erros-de-midia", Nivel.NaoUsar, "Erros de mídia (NVMe): 1."), (a.RegraId, a.Nivel, a.Motivo));
    }

    [Fact]
    public void Nvme_com_reserva_abaixo_do_limite_e_nao_usar()
    {
        var a = Assert.Single(JulgarNvme(s => s with { ReservaPercentual = 5, LimiteDaReserva = 10 }).Achados);
        Assert.Equal(("nvme-reserva", Nivel.NaoUsar), (a.RegraId, a.Nivel));
        Assert.Equal("Reserva de blocos em 5%, abaixo do limite de 10% do fabricante.", a.Motivo);
    }

    [Fact]
    public void Nvme_aviso_de_temperatura_e_ressalva()
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = 0x02 });
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("nvme-aviso-de-temperatura", Grupo.Trato), (a.RegraId, a.Grupo));
        Assert.Equal("O disco avisa que está fora da faixa de temperatura.", a.Motivo);
    }

    [Theory]
    [InlineData((byte)0x01, "O disco avisa que a reserva de blocos está abaixo do limite.")]
    [InlineData((byte)0x04, "O disco avisa que a confiabilidade está comprometida.")]
    [InlineData((byte)0x08, "O disco entrou em modo somente leitura.")]
    [InlineData((byte)0x10, "O disco avisa que a proteção de dados na queda de energia falhou.")]
    public void Nvme_aviso_critico_e_nao_usar(byte aviso, string motivo)
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = aviso });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("nvme-aviso-critico", Nivel.NaoUsar, motivo), (a.RegraId, a.Nivel, a.Motivo));
    }

    [Fact]
    public void Nvme_com_varios_avisos_da_um_achado_por_bit()
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = 0x0A });
        Assert.Equal(["nvme-aviso-critico", "nvme-aviso-de-temperatura"], laudo.Achados.Select(a => a.RegraId));
    }

    const string AvisoDesconhecido =
        "O disco sinaliza um aviso crítico que este programa não conhece (código {0}). Trate com cautela.";

    [Theory]
    [InlineData((byte)0x20, "20")]
    [InlineData((byte)0x40, "40")]
    [InlineData((byte)0x80, "80")]
    [InlineData((byte)0xE0, "E0")]
    public void Nvme_aviso_critico_de_bit_desconhecido_e_uma_ressalva(byte aviso, string codigo)
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = aviso });
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("nvme-aviso-critico", Nivel.Ressalva), (a.RegraId, a.Nivel));
        Assert.Equal(string.Format(CultureInfo.InvariantCulture, AvisoDesconhecido, codigo), a.Motivo);
    }

    [Fact]
    public void Nvme_aviso_critico_conhecido_e_desconhecido_juntos()
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = 0x24 });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Equal(
            [
                ("nvme-aviso-critico", Nivel.NaoUsar, "O disco avisa que a confiabilidade está comprometida."),
                ("nvme-aviso-critico", Nivel.Ressalva, string.Format(CultureInfo.InvariantCulture, AvisoDesconhecido, "20")),
            ],
            laudo.Achados.Select(a => (a.RegraId, a.Nivel, a.Motivo)));
    }

    [Fact]
    public void Nvme_sem_aviso_critico_nao_gera_achado_de_aviso()
    {
        var laudo = JulgarNvme(s => s with { AvisoCritico = 0x00 });
        Assert.Empty(Da(laudo, "nvme-aviso-critico"));
        Assert.Empty(Da(laudo, "nvme-aviso-de-temperatura"));
    }

    [Fact]
    public void Nvme_sem_registro_de_saude_fica_sem_dados()
    {
        var laudo = Julgar(DiscoDeTeste.X15() with { NvmeSaude = null });
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("dados-minimos", "Não foi possível ler o registro de saúde do disco."), (a.RegraId, a.Motivo));
    }

    [Fact]
    public void Erros_de_cabo_sozinhos_so_informam()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC7, bruto: 500));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("erros-de-cabo", Grupo.Trato, Nivel.Informativo), (a.RegraId, a.Grupo, a.Nivel));
        Assert.Equal("Erros de comunicação registrados: 500. Costuma ser cabo ou adaptador, e o contador nunca zera.", a.Motivo);
    }

    [Fact]
    public void Pancadas_e_quedas_so_informam()
    {
        var disco = DiscoDeTeste.Com(DiscoDeTeste.Com(HdLimpo25(), 0xBF, bruto: 3), 0xFE, bruto: 2);
        var laudo = Julgar(disco);
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.Equal(["Pancadas registradas: 3.", "Quedas detectadas: 2."], laudo.Achados.Select(a => a.Motivo));
        Assert.All(laudo.Achados, a => Assert.Equal(Nivel.Informativo, a.Nivel));
    }

    // ---- Guardas da regra 6: disco saudavel nao e condenado por valor que nao e medida ----
    //
    // Leitura da regra 6 (decisao de 08/12/2026): quando o valor ATUAL e 0, 253, 254 ou 255 o disco esta dizendo que o
    // campo nao e uma medida, e o item fica de fora das DUAS regras de limite. Quando so o PIOR e um desses valores,
    // so a conferencia "ja esteve abaixo do limite" (limite-no-passado) e pulada; "atual no limite" continua valendo.

    [Fact]
    public void Pior_zero_com_atual_normal_nao_gera_limite_no_passado()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 100, pior: 0, limite: 5, preFalha: true));
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId.StartsWith("limite-", StringComparison.Ordinal));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
    }

    [Fact]
    public void Atual_zero_em_item_de_pre_falha_nao_condena_o_disco()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 0, pior: 100, limite: 5, preFalha: true));
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId.StartsWith("limite-", StringComparison.Ordinal));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
    }

    [Theory]
    [InlineData((byte)254)]
    [InlineData((byte)255)]
    public void Atual_254_ou_255_deixa_o_item_fora_das_duas_regras_de_limite(byte atual)
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: atual, pior: 40, limite: 51, preFalha: true));
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId.StartsWith("limite-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData((byte)254)]
    [InlineData((byte)255)]
    public void Limite_254_ou_255_nao_e_piso_de_verdade_e_o_item_fica_de_fora(byte limite)
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 100, pior: 100, limite: limite, preFalha: true));
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId.StartsWith("limite-", StringComparison.Ordinal));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
    }

    [Fact]
    public void Limite_253_e_piso_legitimo_e_condena_item_de_pre_falha()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x05, atual: 100, pior: 100, limite: 253, preFalha: true));
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("limite-do-fabricante-prefalha", Nivel.NaoUsar), (a.RegraId, a.Nivel));
        Assert.Equal("O item 05 está em 100, e o limite do fabricante é 253.", a.Motivo);
    }

    // ---- Um evento, um motivo: temperatura fica de fora de limite-no-passado ----

    [Fact]
    public void Item_de_temperatura_que_ja_esteve_abaixo_do_limite_nao_gera_limite_no_passado()
    {
        // BE: atual 60, pior 40, limite 45; o episodio de calor e assunto da regra temperatura-maxima.
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBE, atual: 60, pior: 40, limite: 45, preFalha: false));
        Assert.Empty(Da(laudo, "limite-no-passado"));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
    }

    [Fact]
    public void Item_de_temperatura_com_atual_no_limite_e_ressalva_de_disco_quente_na_leitura()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBE, atual: 40, pior: 40, limite: 45, preFalha: false));
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("limite-do-fabricante-temperatura", Nivel.Ressalva, Grupo.Trato), (a.RegraId, a.Nivel, a.Grupo));
        Assert.Equal(
            "O disco estava quente demais na hora da leitura: o item BE está em 40, e o limite do fabricante é 45. "
            + "Espere o disco esfriar e leia de novo.", a.Motivo);
    }

    /// <summary>
    /// Decisao de 10/12/2026: calor na hora da leitura passa quando o disco esfria, entao nem o item de temperatura
    /// marcado como essencial condena o disco. Antes dava "nao usar" pela regra limite-do-fabricante-prefalha.
    /// </summary>
    [Fact]
    public void Item_de_temperatura_de_pre_falha_com_atual_no_limite_e_ressalva_e_nao_nao_usar()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC2, atual: 40, pior: 40, limite: 45, preFalha: true));
        Assert.Equal(Veredito.UsarComRessalvas, laudo.Veredito);
        Assert.Contains(laudo.Achados, a => a.RegraId == "limite-do-fabricante-temperatura" && a.Nivel == Nivel.Ressalva);
        Assert.Empty(Da(laudo, "limite-do-fabricante-prefalha"));
    }

    [Fact]
    public void Item_que_nao_e_de_temperatura_de_pre_falha_no_limite_continua_nao_usar()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x03, atual: 40, pior: 40, limite: 45, preFalha: true));
        Assert.Contains(laudo.Achados, a => a.RegraId == "limite-do-fabricante-prefalha" && a.Nivel == Nivel.NaoUsar);
        Assert.Empty(Da(laudo, "limite-do-fabricante-temperatura"));
    }

    [Fact]
    public void Item_que_nao_e_de_temperatura_continua_gerando_limite_no_passado()
    {
        var laudo = Julgar(DiscoDeTeste.Com(HdLimpo25(), 0x03, atual: 60, pior: 40, limite: 45, preFalha: false));
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("limite-no-passado", Nivel.Ressalva), (a.RegraId, a.Nivel));
        Assert.Equal("O item 03 já esteve em 40, abaixo do limite 45 do fabricante, e voltou.", a.Motivo);
    }

    [Fact]
    public void Lista_de_itens_fora_do_limite_no_passado_vem_do_arquivo_de_regras()
    {
        // Um arquivo cuja lista tem so o item 03: agora e o 03 que fica de fora, e o BE volta a gerar o achado.
        var json = System.Text.Json.Nodes.JsonNode.Parse(RegrasComoTexto())!.AsObject();
        json["itensForaDoLimiteNoPassado"] = new System.Text.Json.Nodes.JsonArray("03");
        var juiz = new Julgador(ArquivoDeRegras.DeJson(json.ToJsonString()));

        var com03 = juiz.Julgar(LeituraDeDisco.De(
            DiscoDeTeste.Com(HdLimpo25(), 0x03, atual: 60, pior: 40, limite: 45, preFalha: false), OrigemDaLeitura.Direta));
        Assert.Empty(Da(com03, "limite-no-passado"));

        var comBe = juiz.Julgar(LeituraDeDisco.De(
            DiscoDeTeste.Com(HdLimpo25(), 0xBE, atual: 60, pior: 40, limite: 45, preFalha: false), OrigemDaLeitura.Direta));
        Assert.Single(Da(comBe, "limite-no-passado"));
    }

    static string RegrasComoTexto()
    {
        using var fluxo = typeof(ArquivoDeRegras).Assembly.GetManifestResourceStream("LaudoDisco.Core.Julgamento.regras.json")!;
        using var leitor = new StreamReader(fluxo);
        return leitor.ReadToEnd();
    }

    // ---- Precedencia: sem dados vence ressalva ----

    [Fact]
    public void Ssd_sata_limpo_sem_bloco_de_limites_fica_sem_dados_e_nao_com_ressalva()
    {
        var disco = DiscoDeTeste.ComPalavraDaIdentidade(HdLimpo25() with { SmartLimites = null }, 217, 1);
        var laudo = Julgar(disco);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        Assert.Contains(laudo.Achados, a => a.RegraId == "desgaste-nao-avaliado" && a.Nivel == Nivel.Ressalva);
        Assert.Contains(laudo.Achados, a => a.RegraId == "dados-minimos" && a.Nivel == Nivel.SemDados);
    }

    // ---- Fronteiras de cada lado ----

    [Theory]
    [InlineData(1UL, "Erros incorrigíveis registrados: 1.")]
    [InlineData(99UL, "Erros incorrigíveis registrados: 99.")]
    public void Erros_incorrigiveis_registrados_a_partir_de_1_e_nao_usar(ulong bruto, string motivo)
    {
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBB, bruto: bruto)), "erros-incorrigiveis-registrados"));
        Assert.Equal(Nivel.NaoUsar, a.Nivel);
        Assert.Equal(motivo, a.Motivo);
    }

    [Fact]
    public void Erros_incorrigiveis_registrados_zero_nao_gera_achado()
    {
        Assert.Empty(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBB, bruto: 0)), "erros-incorrigiveis-registrados"));
    }

    [Theory]
    [InlineData(0UL, null)]
    [InlineData(1UL, Nivel.Ressalva)]
    public void Tempo_esgotado_de_comando_zero_nao_gera_e_um_e_ressalva(ulong bruto, Nivel? esperado)
    {
        var achados = Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xBC, bruto: bruto)), "tempo-esgotado-de-comando").ToList();
        if (esperado is null) Assert.Empty(achados);
        else Assert.Equal(esperado, Assert.Single(achados).Nivel);
    }

    [Theory]
    [InlineData((byte)0xB8, "erro-ponta-a-ponta")]
    [InlineData((byte)0x0A, "tentativas-de-partida")]
    public void Erro_ponta_a_ponta_e_tentativas_de_partida_zero_nao_geram_e_um_e_nao_usar(byte codigo, string regraId)
    {
        Assert.Empty(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), codigo, bruto: 0)), regraId));
        var a = Assert.Single(Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), codigo, bruto: 1)), regraId));
        Assert.Equal(Nivel.NaoUsar, a.Nivel);
    }

    /// <summary>Formato Hitachi do C2: byte 0 = agora, bytes 2-3 = minima, bytes 4-5 = maxima.</summary>
    static ulong C2(ulong agora, ulong maxima) => agora | 20UL << 16 | maxima << 32;

    [Theory]
    [InlineData(55UL, null)]
    [InlineData(56UL, Nivel.Ressalva)]
    public void Temperatura_maxima_55_nao_gera_e_56_e_ressalva(ulong maxima, Nivel? esperado)
    {
        var achados = Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC2, bruto: C2(40, maxima))), "temperatura-maxima").ToList();
        if (esperado is null) Assert.Empty(achados);
        else Assert.Equal(esperado, Assert.Single(achados).Nivel);
    }

    [Theory]
    [InlineData(50UL, null)]
    [InlineData(51UL, Nivel.Ressalva)]
    public void Temperatura_atual_50_nao_gera_e_51_e_ressalva(ulong agora, Nivel? esperado)
    {
        var achados = Da(Julgar(DiscoDeTeste.Com(HdLimpo25(), 0xC2, bruto: C2(agora, 52))), "temperatura-atual").ToList();
        if (esperado is null) Assert.Empty(achados);
        else Assert.Equal(esperado, Assert.Single(achados).Nivel);
    }

    [Theory]
    [InlineData(10, 10, false)]
    [InlineData(9, 10, true)]
    public void Nvme_reserva_igual_ao_limite_nao_gera_e_um_abaixo_e_nao_usar(byte reserva, byte limite, bool gera)
    {
        var laudo = JulgarNvme(s => s with { ReservaPercentual = reserva, LimiteDaReserva = limite });
        var achados = Da(laudo, "nvme-reserva").ToList();
        if (!gera) Assert.Empty(achados);
        else Assert.Equal(Nivel.NaoUsar, Assert.Single(achados).Nivel);
    }

    // ---- Formato pelo idioma do programa, nao pela regiao do Windows ----

    [Fact]
    public void Numeros_do_motivo_usam_ponto_de_milhar_mesmo_com_a_cultura_da_maquina_em_ingles()
    {
        // So a regiao (CurrentCulture) muda: o formato segue o idioma do programa, que nos testes e o portugues.
        var cultura = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var laudo = Julgar(DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom });
            var a = Assert.Single(Da(laudo, "erros-incorrigiveis-registrados"));
            Assert.Contains("4.149", a.Motivo);
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
        }
    }

    [Fact]
    public void Leitura_incoerente_junta_os_motivos_e_nao_aplica_outra_regra()
    {
        var leitura = LeituraDeDisco.De(DiscoDeTeste.Com(HdLimpo25(), 0xC5, bruto: 9), OrigemDaLeitura.Direta)
            with { Coerente = false, MotivosDeIncoerencia = ["Primeiro motivo.", "Segundo motivo."] };
        var laudo = Juiz.Julgar(leitura);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal(("leitura-incoerente", Grupo.Leitura, Nivel.SemDados), (a.RegraId, a.Grupo, a.Nivel));
        Assert.Equal(
            "A leitura veio incoerente: Primeiro motivo. Segundo motivo. "
            + "Feche o que estiver usando o disco, use a opção \"Remover com segurança\" do Windows, desconecte o cabo USB "
            + "do adaptador, conecte de novo e leia outra vez.", a.Motivo);
    }

    [Fact]
    public void Item_05_repetido_na_leitura_fica_sem_dados_so_com_a_incoerencia()
    {
        var limpo = HdLimpo25();
        var valores = Convert.FromHexString(limpo.SmartValores!);
        Assert.Equal(0UL, LeituraDeDisco.De(limpo, OrigemDaLeitura.Direta).Item(0x05)!.Bruto);
        var repetido = VerificadorDeCoerenciaTestes.ComRepetido(valores, 500, 0x05);   // 05 = 0 e depois 05 = 500
        var disco = limpo with
        {
            SmartValores = Convert.ToHexString(repetido),
            Coerencia = VerificadorDeCoerencia.Conferir(limpo.Windows, Convert.FromHexString(limpo.Identify!),
                repetido, Convert.FromHexString(limpo.SmartLimites!)),
        };
        var laudo = Julgar(disco);
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("leitura-incoerente", a.RegraId);
        Assert.Contains("Item repetido na leitura: 05.", a.Motivo);
    }

    [Fact]
    public void Aparelho_que_nao_e_disco_nao_e_julgado()
    {
        var leitura = LeituraDeDisco.De(HdLimpo25() with { NaoEhDisco = true }, OrigemDaLeitura.Direta);
        var erro = Assert.Throws<ArgumentException>(() => Juiz.Julgar(leitura));
        Assert.Equal("Este aparelho não é um disco.", erro.Message);
    }

    [Fact]
    public void Achados_saem_por_nivel_e_depois_na_ordem_da_tabela()
    {
        // 05 = 1 (ressalva), C5 = 1 (nao usar), C7 = 5 (informativo), estado desconhecido (sem dados)
        var disco = DiscoDeTeste.Com(DiscoDeTeste.Com(DiscoDeTeste.Com(HdLimpo25(), 0x05, bruto: 1), 0xC5, bruto: 1), 0xC7, bruto: 5)
            with { EstadoGeral = EstadoGeralSmart.Desconhecido };
        var laudo = Julgar(disco);
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Equal(
            [("pendentes", Nivel.NaoUsar), ("dados-minimos", Nivel.SemDados), ("realocados", Nivel.Ressalva), ("erros-de-cabo", Nivel.Informativo)],
            laudo.Achados.Select(a => (a.RegraId, a.Nivel)));
    }
}
