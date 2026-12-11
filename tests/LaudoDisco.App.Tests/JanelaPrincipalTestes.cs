using System.Windows;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.Views;

namespace LaudoDisco.App.Tests;

public sealed class JanelaPrincipalTestes
{
    [Fact]
    public void A_janela_vazia_tem_titulo_tamanho_e_fundo_do_tema() => Ui.Run(() =>
    {
        var janela = new JanelaPrincipal();   // nunca mostrada
        Assert.Equal("Laudo de Disco", janela.Title);
        Assert.Equal(Strings.App_Title, janela.Title);
        Assert.Equal(WorkAreaMode.Center, WorkAreaFit.GetMode(janela));
        Assert.Equal(900, janela.MinWidth);
        Assert.Equal(600, janela.MinHeight);
        Assert.Same(Application.Current.FindResource("BrushBackground"), janela.Background);
        Assert.Same(Application.Current.FindResource("BrushText"), janela.Foreground);
        return Task.CompletedTask;
    });
}
