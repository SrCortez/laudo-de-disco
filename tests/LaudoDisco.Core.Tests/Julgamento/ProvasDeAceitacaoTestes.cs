using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests.Julgamento;

/// <summary>Secao 8 do desenho: o que o julgador tem de dizer sobre os discos conhecidos.</summary>
public class ProvasDeAceitacaoTestes
{
    static Laudo Julgar(DiscoCapturado d, OrigemDaLeitura o = OrigemDaLeitura.Direta) =>
        new Julgador(ArquivoDeRegras.Padrao()).Julgar(LeituraDeDisco.De(d, o));

    [Fact]
    public void Seagate_500_nao_usar_por_erros_incorrigiveis()
    {
        var laudo = Julgar(DiscoDeTeste.Seagate500() with { EstadoGeral = EstadoGeralSmart.Bom });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        var a = laudo.Achados[0];
        Assert.Equal("erros-incorrigiveis-registrados", a.RegraId);
        Assert.Contains("4.149", a.Motivo);
        Assert.Contains(laudo.Achados, x => x.RegraId == "temperatura-maxima" && x.Nivel == Nivel.Ressalva && x.Motivo.Contains("64"));
        // Um evento, um motivo: o episodio de 64 graus aparece uma vez so, e nao tambem como "item que ja esteve abaixo do limite".
        Assert.Single(laudo.Achados, x => x.Nivel == Nivel.Ressalva && x.Motivo.Contains("64"));
        Assert.DoesNotContain(laudo.Achados, x => x.RegraId == "limite-no-passado" && x.Motivo.Contains("BE"));
        Assert.Contains(laudo.Achados, x => x.RegraId == "tempo-esgotado-de-comando" && x.Motivo.Contains("50"));
    }

    [Fact]
    public void Hitachi_160_nao_usar_por_ciclos_de_estacionamento()
    {
        var laudo = Julgar(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom });
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Contains(laudo.Achados, x => x.RegraId == "estacionamento-2-5" && x.Nivel == Nivel.NaoUsar && x.Motivo.Contains("2.405.980"));
    }

    [Fact]
    public void Hitachi_500_de_3_5_nao_usar_por_616_realocados()
    {
        // disco sintetico com os numeros da ficha do PC 01: 05=616, C5=0, C6=0, C7=208.062, 09=23.255
        var laudo = Julgar(DiscoDeTeste.Hitachi500Sintetico());
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
        Assert.Contains(laudo.Achados, x => x.RegraId == "realocados" && x.Motivo.Contains("616"));
        Assert.Contains(laudo.Achados, x => x.RegraId == "erros-de-cabo" && x.Nivel == Nivel.Informativo && x.Motivo.Contains("208.062"));
    }

    [Fact]
    public void Leitura_misturada_fica_sem_veredito_e_manda_reconectar()
    {
        var laudo = Julgar(DiscoDeTeste.Misturado());
        Assert.Equal(Veredito.SemDadosSuficientes, laudo.Veredito);
        var a = Assert.Single(laudo.Achados);
        Assert.Equal("leitura-incoerente", a.RegraId);
        Assert.Contains("conecte de novo", a.Motivo);
    }

    [Theory]
    [InlineData("rodada-1.json", "ST2000DM008-2UB102")]
    [InlineData("rodada-1.json", "MTFDHBL256TDQ")]
    [InlineData("rodada-1.json", "X15 Lite SSD 512GB")]
    [InlineData("rodada-1.json", "WDC WD2500BEVT-75ZCT2")]
    public void Discos_bons_das_capturas_reais_nao_sao_reprovados(string arquivo, string modelo)
    {
        var laudo = Julgar(CapturaDeTeste.Disco(arquivo, modelo));
        Assert.Equal(Veredito.PodeUsar, laudo.Veredito);
        Assert.False(laudo.SuperficieTestada);
        Assert.DoesNotContain(laudo.Achados, x => x.Nivel is Nivel.Ressalva or Nivel.SemDados or Nivel.NaoUsar);
    }

    [Fact]
    public void Seagate_500_da_captura_real_nao_usar()
    {
        var laudo = Julgar(CapturaDeTeste.Disco("rodada-3.json", "ST500VT000-1DK142"));
        Assert.Equal(Veredito.NaoUsar, laudo.Veredito);
    }
}
