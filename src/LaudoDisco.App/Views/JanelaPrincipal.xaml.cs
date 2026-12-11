using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using LaudoDisco.App.Services;
using LaudoDisco.App.ViewModels;

namespace LaudoDisco.App.Views;

/// <summary>A janela: a lista de aparelhos a esquerda, as faixas e o painel do escolhido a direita. So apresenta.</summary>
public partial class JanelaPrincipal : Window
{
    public JanelaPrincipal()
    {
        InitializeComponent();
    }

    /// <summary>A janela ja tem identificador no Windows: pede o aviso de disco conectado ou removido.</summary>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        AvisoDeDiscos.Ligar(this, () =>
        {
            if (DataContext is JanelaPrincipalViewModel vm) _ = App.RunStartupAsync(vm.DiscosMudaramAsync, App.ShowUnexpected);
        });
    }

    /// <summary>A pergunta de fechar ja foi respondida com "sim" e o motor ja devolveu (ou o tempo acabou).</summary>
    private bool _podeFechar;

    /// <summary>A pergunta (ou a espera do motor) esta em curso: outro pedido de fechar so e segurado.</summary>
    private bool _decidindo;

    /// <summary>
    /// Fechando: o disco que ja esta sendo lido termina sozinho, mas nenhum outro comeca. Com uma avaliacao em andamento a
    /// janela fica aberta e pergunta; com "sim", cancela, espera o motor devolver (por tempo limitado) e entao fecha.
    /// </summary>
    internal async void AoFechar(object? sender, CancelEventArgs e)
    {
        if (DataContext is not JanelaPrincipalViewModel vm) return;
        vm.CancelarLeitura();
        if (_podeFechar || vm.Avaliacao is null) return;
        e.Cancel = true;
        if (_decidindo) return;
        _decidindo = true;
        try
        {
            if (!await vm.PodeFecharAsync()) return;
            _podeFechar = true;
            Close();
        }
        finally
        {
            _decidindo = false;
        }
    }

    /// <summary>
    /// A janela fechou de vez: o view model nao comeca mais nada (o programa pode seguir aberto com a janela nova, depois
    /// da troca de idioma, e um aviso de disco que ja estava esperando nao pode ler os discos por uma janela fechada).
    /// </summary>
    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is JanelaPrincipalViewModel vm) vm.JanelaFechou();
        base.OnClosed(e);
    }

    private void OnSpoken(object? sender, DataTransferEventArgs e)
    {
        if (e.TargetObject is TextBlock text) LiveRegion.Announce(text);
    }
}
