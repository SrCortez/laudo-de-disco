using LaudoDisco.Core.Nvme;

namespace LaudoDisco.Core.Tests;

public class SaudeNvmeTestes
{
    [Fact]
    public void X15_tem_16_por_cento_de_vida_usada_e_1287_horas()
    {
        var s = SaudeNvme.Ler(LeitorHex.Ler("x15-saude.hex"));
        Assert.Equal(0, s.AvisoCritico);
        Assert.Equal(43, s.TemperaturaCelsius);
        Assert.Equal(100, s.ReservaPercentual);
        Assert.Equal(1, s.LimiteDaReserva);
        Assert.Equal(16, s.VidaUsadaPercentual);
        Assert.Equal((UInt128)1287, s.HorasLigadas);
        Assert.Equal((UInt128)56, s.DesligamentosInseguros);
        Assert.Equal((UInt128)0, s.ErrosDeMidia);
        Assert.Equal((UInt128)316, s.CiclosDeEnergia);
    }

    [Fact]
    public void Micron256_tem_3_por_cento_de_vida_usada_e_limite_de_reserva_10()
    {
        var s = SaudeNvme.Ler(LeitorHex.Ler("micron256-saude.hex"));
        Assert.Equal(3, s.VidaUsadaPercentual);
        Assert.Equal(10, s.LimiteDaReserva);
        Assert.Equal((UInt128)3383, s.HorasLigadas);
        Assert.Equal((UInt128)834, s.CiclosDeEnergia);
    }
}
