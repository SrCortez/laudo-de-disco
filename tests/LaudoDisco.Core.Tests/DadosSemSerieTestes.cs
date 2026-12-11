using LaudoDisco.Core.Ata;

namespace LaudoDisco.Core.Tests;

public class DadosSemSerieTestes
{
    [Theory]
    [InlineData("hitachi160-identify.hex")]
    [InlineData("st2000-identify.hex")]
    [InlineData("seagate500-identify.hex")]
    public void Nenhum_identify_do_repositorio_tem_serie_real(string arquivo)
    {
        var id = IdentidadeAta.Ler(LeitorHex.Ler(arquivo));
        Assert.StartsWith("SERIE-TROCADA-", id.Serie);
    }
}
