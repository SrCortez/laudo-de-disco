using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.App.Tests;

public sealed class NomeCurtoDoDiscoTestes
{
    private static string Nome(string modelo, ulong bytes) =>
        NomeCurtoDoDisco.Para(modelo, FamiliaDeFabricanteExt.Detectar(modelo), bytes);

    [Theory]
    [InlineData("ST2000DM008-2UB102", 2_000_398_934_016UL, "Seagate 2 TB")]
    [InlineData("ST500VT000-1DK142", 500_107_862_016UL, "Seagate 500 GB")]
    [InlineData("WD2500BEVT-75ZCT", 250_059_350_016UL, "WD 250 GB")]
    [InlineData("WDC WD10EZEX-00BN5A0", 1_000_204_886_016UL, "WD 1 TB")]
    [InlineData("HITACHI HTS543216A7A384", 160_041_885_696UL, "Hitachi 160 GB")]
    [InlineData("TOSHIBA MQ01ABD100", 1_000_204_886_016UL, "Toshiba 1 TB")]
    [InlineData("ST1500DM003-9YN16G", 1_500_301_910_016UL, "Seagate 1,5 TB")]
    [InlineData("ST4000DM004-2CV104", 4_000_787_030_016UL, "Seagate 4 TB")]
    [InlineData("ST320LT007-9ZV142", 320_072_933_376UL, "Seagate 320 GB")]
    [InlineData("ST9120817AS", 120_034_123_776UL, "Seagate 120 GB")]
    [InlineData("ST9120817AS", 120_000_000_000UL, "Seagate 120 GB")]
    public void Marca_conhecida_e_capacidade_comercial(string modelo, ulong bytes, string esperado) =>
        Assert.Equal(esperado, Nome(modelo, bytes));

    [Theory]
    [InlineData("MTFDHBL256TDQ", 256_060_514_304UL)]
    [InlineData("X15 Lite SSD 512GB", 512_110_190_592UL)]
    [InlineData("BR25 UDISK", 0UL)]
    public void Marca_desconhecida_fica_com_o_modelo_como_esta(string modelo, ulong bytes) =>
        Assert.Equal(modelo, Nome(modelo, bytes));

    [Fact]
    public void Tamanho_fora_dos_comerciais_vira_o_inteiro_mais_proximo() =>
        Assert.Equal("Seagate 400 GB", Nome("ST400LM000", 400_088_457_216UL));

    [Fact]
    public void Tamanho_desconhecido_deixa_so_a_marca() => Assert.Equal("Seagate", Nome("ST500VT000", 0));

    [Theory]
    [InlineData(999_000_000_000UL, "1 TB")]
    [InlineData(960_197_124_096UL, "960 GB")]
    [InlineData(512_110_190_592UL, "512 GB")]
    public void Capacidade_perto_de_mil_gigas(ulong bytes, string esperado) => Assert.Equal(esperado, NomeCurtoDoDisco.Capacidade(bytes));
}
