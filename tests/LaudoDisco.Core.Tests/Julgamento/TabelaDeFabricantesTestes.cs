using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Julgamento;

public class TabelaDeFabricantesTestes
{
    static LeituraDeDisco Seagate500() => LeituraDeDisco.De(DiscoDeTeste.Seagate500(), OrigemDaLeitura.Direta);
    static LeituraDeDisco Hitachi160() => LeituraDeDisco.De(DiscoDeTeste.Hitachi160(), OrigemDaLeitura.Direta);
    static LeituraDeDisco St2000() => LeituraDeDisco.De(DiscoDeTeste.St2000(), OrigemDaLeitura.Direta);

    // O terceiro disco (WD) da rodada-1, lido um dia depois do relatorio: horas 0x3C39, temperatura perto de 34.
    static LeituraDeDisco TerceiroWd() => LeituraDeDisco.De(
        CapturaDeTeste.Disco("rodada-1.json", "WDC WD2500BEVT-75ZCT2"), OrigemDaLeitura.Direta);

    static LeituraDeDisco Desconhecida() =>
        Hitachi160() with { Familia = FamiliaDeFabricante.Desconhecida };

    [Fact]
    public void Seagate500_horas_ligadas_usam_os_32_bits_baixos()
    {
        Assert.Equal(0xCD5500001FCAUL, Seagate500().Item(0x09)!.Bruto);
        Assert.Equal(8138L, TabelaDeFabricantes.HorasLigadas(Seagate500()));
    }

    [Fact]
    public void Seagate500_tempo_esgotado_usa_os_16_bits_baixos()
    {
        Assert.Equal(0x003200320032UL, Seagate500().Item(0xBC)!.Bruto);
        Assert.Equal(50L, TabelaDeFabricantes.Contagem(Seagate500(), 0xBC));
    }

    [Fact]
    public void Seagate500_contador_simples_usa_o_bruto_inteiro()
        => Assert.Equal(4149L, TabelaDeFabricantes.Contagem(Seagate500(), 0xBB));

    [Fact]
    public void Seagate500_temperatura_atual_e_maxima()
    {
        Assert.Equal(35, TabelaDeFabricantes.TemperaturaAtual(Seagate500()));
        Assert.Equal(64, TabelaDeFabricantes.TemperaturaMaxima(Seagate500()));
    }

    [Fact]
    public void Seagate_sem_C2_a_maxima_sai_de_100_menos_o_pior_do_BE()
    {
        var sem = Seagate500();
        sem = sem with { Itens = sem.Itens.Where(i => i.Codigo != 0xC2).ToList() };
        Assert.Equal(36, sem.Item(0xBE)!.Pior);
        Assert.Equal(64, TabelaDeFabricantes.TemperaturaMaxima(sem));
        Assert.Null(TabelaDeFabricantes.TemperaturaAtual(sem));
    }

    [Fact]
    public void Seagate_sem_C2_e_sem_BE_a_maxima_e_nula()
    {
        var sem = Seagate500();
        sem = sem with { Itens = sem.Itens.Where(i => i.Codigo is not (0xC2 or 0xBE)).ToList() };
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(sem));
    }

    [Fact]
    public void Hitachi160_horas_ligadas_usam_o_bruto_inteiro()
        => Assert.Equal(19333L, TabelaDeFabricantes.HorasLigadas(Hitachi160()));

    [Fact]
    public void Hitachi160_temperatura_atual_e_maxima_dos_bytes_certos()
    {
        Assert.Equal(0x003200120025UL, Hitachi160().Item(0xC2)!.Bruto);
        Assert.Equal(37, TabelaDeFabricantes.TemperaturaAtual(Hitachi160()));
        Assert.Equal(50, TabelaDeFabricantes.TemperaturaMaxima(Hitachi160()));
    }

    [Fact]
    public void Hitachi160_contador_C1_usa_o_bruto_inteiro()
        => Assert.Equal(2_405_980L, TabelaDeFabricantes.Contagem(Hitachi160(), 0xC1));

    [Fact]
    public void St2000_horas_e_temperatura_maxima()
    {
        var l = St2000();
        Assert.Equal(0x6726UL, l.Item(0x09)!.Bruto);
        Assert.Equal(26406L, TabelaDeFabricantes.HorasLigadas(l));
        Assert.Equal(l.Item(0xC2)!.Pior, TabelaDeFabricantes.TemperaturaMaxima(l));
        Assert.Equal(48, TabelaDeFabricantes.TemperaturaMaxima(l));
    }

    [Fact]
    public void TerceiroWd_horas_e_temperatura()
    {
        var l = TerceiroWd();
        Assert.Equal(FamiliaDeFabricante.WesternDigital, l.Familia);
        Assert.Equal(15417L, TabelaDeFabricantes.HorasLigadas(l));
        var atual = TabelaDeFabricantes.TemperaturaAtual(l);
        Assert.NotNull(atual);
        Assert.InRange(atual.Value, 20, 60);
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(l));
    }

    /// <summary>
    /// Decisao de 10/12/2026: sem fonte nem disco Toshiba de teste, horas e temperatura ficam sem leitura (a regra sai
    /// como "nao avaliado") em vez de serem lidas como no WD e no Hitachi. As contagens simples continuam valendo.
    /// </summary>
    [Fact]
    public void Toshiba_nao_le_horas_nem_temperatura_ate_ter_disco_medido()
    {
        var l = Hitachi160() with { Familia = FamiliaDeFabricante.Toshiba };
        Assert.Null(TabelaDeFabricantes.HorasLigadas(l));
        Assert.Null(TabelaDeFabricantes.TemperaturaAtual(l));
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(l));
        Assert.Equal(TabelaDeFabricantes.Contagem(Hitachi160(), 0x05), TabelaDeFabricantes.Contagem(l, 0x05));

        var laudo = new Julgador(ArquivoDeRegras.Padrao()).Julgar(l);
        Assert.Equal(["Horas ligadas (HD)", "Maior temperatura já registrada", "Temperatura agora (HD)"], laudo.NaoAvaliados);
        Assert.DoesNotContain(laudo.Achados, a => a.RegraId is "horas-ligadas" or "temperatura-atual" or "temperatura-maxima");
    }

    [Fact]
    public void Voos_altos_so_aparecem_no_Seagate()
    {
        var seagate = LeituraDeDisco.De(DiscoDeTeste.St2000(), OrigemDaLeitura.Direta);
        var juiz = new Julgador(ArquivoDeRegras.Padrao());
        var a = Assert.Single(juiz.Julgar(seagate).Achados);
        Assert.Equal(("voos-altos", Nivel.Informativo, Grupo.Trato), (a.RegraId, a.Nivel, a.Grupo));
        Assert.DoesNotContain(
            juiz.Julgar(seagate with { Familia = FamiliaDeFabricante.WesternDigital }).Achados, x => x.RegraId == "voos-altos");
    }

    [Fact]
    public void Familia_desconhecida_nao_le_horas_temperatura_nem_tempo_esgotado()
    {
        var l = Desconhecida();
        Assert.Null(TabelaDeFabricantes.HorasLigadas(l));
        Assert.Null(TabelaDeFabricantes.TemperaturaAtual(l));
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(l));
        Assert.Null(TabelaDeFabricantes.Contagem(l, 0xBC));
    }

    [Fact]
    public void Familia_desconhecida_le_contador_simples_pelo_bruto()
        => Assert.Equal((long)Hitachi160().Item(0x05)!.Bruto, TabelaDeFabricantes.Contagem(Desconhecida(), 0x05));

    [Fact]
    public void Contagem_de_item_que_nao_existe_e_nula()
    {
        var sem = Hitachi160();
        sem = sem with { Itens = sem.Itens.Where(i => i.Codigo != 0x05).ToList() };
        Assert.Null(TabelaDeFabricantes.Contagem(sem, 0x05));
    }

    [Fact]
    public void Contagem_de_codigo_fora_da_lista_lanca()
        => Assert.Throws<ArgumentException>(() => TabelaDeFabricantes.Contagem(Hitachi160(), 0x09));

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Temperatura_fora_de_1_a_99_e_nula(byte bruto)
    {
        var l = Hitachi160();
        var c2 = l.Item(0xC2)! with { Bruto = bruto };
        l = l with { Itens = l.Itens.Select(i => i.Codigo == 0xC2 ? c2 : i).ToList() };
        Assert.Null(TabelaDeFabricantes.TemperaturaAtual(l));
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(l));
    }

    [Fact]
    public void Hitachi_com_maxima_100_nos_bytes_4_e_5_tem_maxima_nula_e_atual_valida()
    {
        // 0x006400120025: agora 0x25 = 37, minima 0x12 = 18, maxima 0x0064 = 100 (fora de 1..99).
        var l = Hitachi160();
        var c2 = l.Item(0xC2)! with { Bruto = 0x006400120025UL };
        l = l with { Itens = l.Itens.Select(i => i.Codigo == 0xC2 ? c2 : i).ToList() };
        Assert.Null(TabelaDeFabricantes.TemperaturaMaxima(l));
        Assert.Equal(37, TabelaDeFabricantes.TemperaturaAtual(l));
    }
}
