using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Julgamento;

public class ResumoDoDiscoTestes
{
    static LeituraDeDisco Ler(DiscoCapturado d) => LeituraDeDisco.De(d, OrigemDaLeitura.Direta);

    [Fact]
    public void Seagate_500_tem_os_numeros_do_relatorio()
    {
        var r = ResumoDoDisco.De(Ler(DiscoDeTeste.Seagate500()));
        Assert.Equal(8138, r.HorasLigado);
        Assert.Equal(4617, r.VezesLigado);
        Assert.Equal(35, r.TemperaturaAtual);
        Assert.Equal(64, r.TemperaturaMaxima);
        Assert.Null(r.VidaUsadaPercentual);
    }

    [Fact]
    public void Nvme_X15_tem_horas_vida_usada_e_temperatura()
    {
        var r = ResumoDoDisco.De(Ler(DiscoDeTeste.X15()));
        Assert.Equal(1287, r.HorasLigado);
        Assert.Equal(16, r.VidaUsadaPercentual);
        Assert.Equal(43, r.TemperaturaAtual);
        Assert.Null(r.TemperaturaMaxima);
        Assert.Null(r.CiclosDeEstacionamento);
    }

    [Fact]
    public void Nvme_informa_vezes_ligado_pelo_registro_de_saude()
    {
        Assert.Equal(316, ResumoDoDisco.De(Ler(DiscoDeTeste.X15())).VezesLigado);
        Assert.Equal(834, ResumoDoDisco.De(Ler(DiscoDeTeste.Micron256())).VezesLigado);
    }

    [Fact]
    public void Familia_desconhecida_nao_informa_horas_nem_temperatura_mas_informa_vezes_ligado()
    {
        var leitura = Ler(DiscoDeTeste.Hitachi160()) with { Familia = FamiliaDeFabricante.Desconhecida };
        var r = ResumoDoDisco.De(leitura);
        Assert.Null(r.HorasLigado);
        Assert.Null(r.TemperaturaAtual);
        Assert.Equal(11069, r.VezesLigado);
    }

    [Fact]
    public void Hitachi_160_tem_ciclos_de_estacionamento()
    {
        var r = ResumoDoDisco.De(Ler(DiscoDeTeste.Hitachi160()));
        Assert.Equal(2_405_980, r.CiclosDeEstacionamento);
        Assert.Equal(19333, r.HorasLigado);
        Assert.Equal(37, r.TemperaturaAtual);
        Assert.Equal(50, r.TemperaturaMaxima);
    }

    [Fact]
    public void WD_nao_informa_temperatura_maxima()
    {
        var r = ResumoDoDisco.De(Ler(CapturaDeTeste.Disco("rodada-1.json", "WDC WD2500BEVT-75ZCT2")));
        Assert.Null(r.TemperaturaMaxima);
        Assert.Equal(15417, r.HorasLigado);
        Assert.NotNull(r.TemperaturaAtual);
    }

    [Fact]
    public void Ssd_sata_tem_os_mesmos_numeros_de_um_hd_e_sem_C1_nao_informa_ciclos()
    {
        var leitura = Ler(DiscoDeTeste.ComPalavraDaIdentidade(DiscoDeTeste.Hitachi160(), 217, 1));
        Assert.Equal(TipoDeDisco.SsdSata, leitura.Tipo);
        leitura = leitura with { Itens = leitura.Itens.Where(i => i.Codigo != 0xC1).ToList() };
        var r = ResumoDoDisco.De(leitura);
        Assert.Equal(19333, r.HorasLigado);
        Assert.Equal(11069, r.VezesLigado);
        Assert.Equal(37, r.TemperaturaAtual);
        Assert.Null(r.VidaUsadaPercentual);
        Assert.Null(r.CiclosDeEstacionamento);
    }

    static readonly ResumoDoDisco TodoNulo = new(null, null, null, null, null, null);

    [Fact]
    public void Leitura_incoerente_nao_mostra_numero_nenhum()
    {
        var leitura = Ler(DiscoDeTeste.Misturado());
        Assert.False(leitura.Coerente);
        Assert.False(leitura.NaoEhDisco);
        Assert.Equal(TodoNulo, ResumoDoDisco.De(leitura));
    }

    [Fact]
    public void Aparelho_que_nao_e_disco_nao_mostra_numero_nenhum()
    {
        var leitura = Ler(DiscoDeTeste.Hitachi160() with { NaoEhDisco = true });
        Assert.True(leitura.NaoEhDisco);
        Assert.Equal(TodoNulo, ResumoDoDisco.De(leitura));
    }

    [Fact]
    public void Ssd_sata_com_item_C1_nao_informa_ciclos_de_estacionamento()
    {
        var leitura = Ler(DiscoDeTeste.ComPalavraDaIdentidade(DiscoDeTeste.Hitachi160(), 217, 1));
        Assert.Equal(TipoDeDisco.SsdSata, leitura.Tipo);
        Assert.Contains(leitura.Itens, i => i.Codigo == 0xC1);
        var r = ResumoDoDisco.De(leitura);
        Assert.Null(r.CiclosDeEstacionamento);
        Assert.Equal(19333, r.HorasLigado);
    }

    [Fact]
    public void Nvme_sem_registro_de_saude_fica_todo_nulo()
    {
        var leitura = Ler(DiscoDeTeste.X15() with { NvmeSaude = null });
        Assert.Equal(TipoDeDisco.Nvme, leitura.Tipo);
        Assert.Equal(new ResumoDoDisco(null, null, null, null, null, null), ResumoDoDisco.De(leitura));
    }

    [Fact]
    public void Nvme_com_valor_que_nao_cabe_fica_nulo_e_temperatura_impossivel_tambem()
    {
        var leitura = Ler(DiscoDeTeste.X15());
        leitura = leitura with
        {
            Saude = leitura.Saude! with
            {
                HorasLigadas = (UInt128)long.MaxValue + 1, CiclosDeEnergia = UInt128.MaxValue, TemperaturaCelsius = -273,
            },
        };
        var r = ResumoDoDisco.De(leitura);
        Assert.Null(r.HorasLigado);
        Assert.Null(r.VezesLigado);
        Assert.Null(r.TemperaturaAtual);
        Assert.Equal(16, r.VidaUsadaPercentual);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 1)]
    [InlineData(99, 99)]
    [InlineData(100, null)]
    public void Nvme_temperatura_so_vale_de_1_a_99(int graus, int? esperado)
    {
        var leitura = Ler(DiscoDeTeste.X15());
        leitura = leitura with { Saude = leitura.Saude! with { TemperaturaCelsius = graus } };
        Assert.Equal(esperado, ResumoDoDisco.De(leitura).TemperaturaAtual);
    }
}
