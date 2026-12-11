using LaudoDisco.Core.Ata;

namespace LaudoDisco.Core.Tests;

public class BlocoSmartTestes
{
    [Fact]
    public void Hitachi160_tem_19_atributos_e_ciclos_de_estacionamento_em_2_4_milhoes()
    {
        var valores = BlocoSmart.LerValores(LeitorHex.Ler("hitachi160-valores.hex"));
        Assert.Equal(19, valores.Count);
        var c1 = valores.Single(a => a.Codigo == 0xC1);
        Assert.Equal(1, c1.Atual);
        Assert.Equal(1, c1.Pior);
        Assert.Equal(2_405_980UL, c1.Bruto);
        Assert.Equal(19_333UL, valores.Single(a => a.Codigo == 0x09).Bruto);
        Assert.True(valores.Single(a => a.Codigo == 0x05).PreFalha);
    }

    [Fact]
    public void Hitachi160_limite_dos_realocados_e_5()
    {
        var limites = BlocoSmart.LerLimites(LeitorHex.Ler("hitachi160-limites.hex"));
        Assert.Equal(19, limites.Count);
        Assert.Equal(5, limites[0x05]);
        Assert.Equal(62, limites[0x01]);
    }

    [Fact]
    public void Seagate500_tem_4149_erros_incorrigiveis_e_horas_em_contador_composto()
    {
        var valores = BlocoSmart.LerValores(LeitorHex.Ler("seagate500-valores.hex"));
        Assert.Equal(4_149UL, valores.Single(a => a.Codigo == 0xBB).Bruto);
        Assert.Equal(0xCD5500001FCAUL, valores.Single(a => a.Codigo == 0x09).Bruto);
    }

    [Theory]
    [InlineData("hitachi160-valores.hex")]
    [InlineData("hitachi160-limites.hex")]
    [InlineData("seagate500-valores.hex")]
    [InlineData("terceiro-valores.hex")]
    public void Soma_de_verificacao_confere_nos_blocos_reais(string arquivo) =>
        Assert.True(BlocoSmart.SomaConfere(LeitorHex.Ler(arquivo)));

    [Fact]
    public void Um_byte_alterado_quebra_a_soma()
    {
        var bloco = LeitorHex.Ler("hitachi160-valores.hex");
        bloco[40] ^= 0xFF;
        Assert.False(BlocoSmart.SomaConfere(bloco));
    }

    [Fact]
    public void Bloco_zerado_e_reconhecido_e_nao_tem_atributos()
    {
        var zerado = new byte[512];
        Assert.True(BlocoSmart.TodoZerado(zerado));
        Assert.Empty(BlocoSmart.LerValores(zerado));
    }

    [Fact]
    public void Bloco_de_tamanho_errado_e_recusado() =>
        Assert.Throws<ArgumentException>(() => BlocoSmart.LerValores(new byte[100]));
}
