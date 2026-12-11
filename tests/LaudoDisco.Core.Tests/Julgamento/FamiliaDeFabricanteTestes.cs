using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Tests.Julgamento;

public class FamiliaDeFabricanteTestes
{
    [Theory]
    [InlineData("ST500VT000-1DK142", FamiliaDeFabricante.Seagate)]
    [InlineData("ST2000DM008-2UB102", FamiliaDeFabricante.Seagate)]
    [InlineData("WDC WD2500BEVT-75ZCT2", FamiliaDeFabricante.WesternDigital)]
    [InlineData("Hitachi HTS543216A7A384", FamiliaDeFabricante.Hitachi)]
    [InlineData("Hitachi HDS721050DLE630", FamiliaDeFabricante.Hitachi)]
    [InlineData("HGST HTS545050A7E680", FamiliaDeFabricante.Hitachi)]
    [InlineData("TOSHIBA MQ01ABD100", FamiliaDeFabricante.Toshiba)]
    [InlineData("X15 Lite SSD 512GB", FamiliaDeFabricante.Desconhecida)]
    [InlineData("STANDARD SSD", FamiliaDeFabricante.Desconhecida)]   // "ST" sem digito depois
    [InlineData("", FamiliaDeFabricante.Desconhecida)]
    public void Familia_pelo_modelo(string modelo, FamiliaDeFabricante esperada) =>
        Assert.Equal(esperada, FamiliaDeFabricanteExt.Detectar(modelo));

    [Theory]
    [InlineData("  st500vt000", FamiliaDeFabricante.Seagate)]          // aparar e ignorar maiusculas
    [InlineData("wd5000aakx", FamiliaDeFabricante.WesternDigital)]     // "WD" e digito
    [InlineData("WDS240G2G0A", FamiliaDeFabricante.Desconhecida)]      // "WD" sem digito depois (SSD WD Green)
    [InlineData("HUA721010KLA330", FamiliaDeFabricante.Hitachi)]
    [InlineData("HDT722525DLA380", FamiliaDeFabricante.Hitachi)]
    [InlineData("HTE541010G9AT00", FamiliaDeFabricante.Hitachi)]
    [InlineData("MK5059GSXP", FamiliaDeFabricante.Toshiba)]
    [InlineData("MQ01ABF050", FamiliaDeFabricante.Toshiba)]
    [InlineData("DT01ACA100", FamiliaDeFabricante.Toshiba)]
    [InlineData("MKX", FamiliaDeFabricante.Desconhecida)]
    [InlineData("S", FamiliaDeFabricante.Desconhecida)]
    [InlineData("ST", FamiliaDeFabricante.Desconhecida)]
    public void Familia_casos_de_borda(string modelo, FamiliaDeFabricante esperada) =>
        Assert.Equal(esperada, FamiliaDeFabricanteExt.Detectar(modelo));
}
