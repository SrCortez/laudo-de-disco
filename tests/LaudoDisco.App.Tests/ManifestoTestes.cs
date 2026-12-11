namespace LaudoDisco.App.Tests;

public sealed class ManifestoTestes
{
    private static string Ler(string relativo) => File.ReadAllText(Path.Combine(Repositorio.Raiz(), relativo));

    [Fact]
    public void A_janela_pede_administrador_e_a_sonda_nao()
    {
        Assert.Contains("requireAdministrator", Ler("src/LaudoDisco.App/app.manifest"));
        Assert.Contains("asInvoker", Ler("src/LaudoDisco.Sonda/app.manifest"));
    }
}
