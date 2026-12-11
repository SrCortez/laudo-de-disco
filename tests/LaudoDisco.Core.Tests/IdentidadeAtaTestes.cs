using LaudoDisco.Core.Ata;

namespace LaudoDisco.Core.Tests;

public class IdentidadeAtaTestes
{
    [Fact]
    public void Hitachi160_e_um_HD_de_2_5_polegadas_a_5400_rpm()
    {
        var id = IdentidadeAta.Ler(LeitorHex.Ler("hitachi160-identify.hex"));
        Assert.Equal("Hitachi HTS543216A7A384", id.Modelo);
        Assert.Equal("ES1OA70F", id.Firmware);
        Assert.Equal(312_581_808UL, id.Setores);
        Assert.Equal(5400, id.RotacaoRpm);
        Assert.False(id.EhSsd);
        Assert.Equal(FormatoFisico.Polegadas25, id.Formato);
        Assert.True(id.SmartSuportado);
        Assert.True(id.SmartLigado);
    }

    [Fact]
    public void ST2000_e_um_HD_de_3_5_polegadas_a_5900_rpm()
    {
        var id = IdentidadeAta.Ler(LeitorHex.Ler("st2000-identify.hex"));
        Assert.Equal("ST2000DM008-2UB102", id.Modelo);
        Assert.Equal(3_907_029_168UL, id.Setores);
        Assert.Equal(5900, id.RotacaoRpm);
        Assert.Equal(FormatoFisico.Polegadas35, id.Formato);
    }
}
