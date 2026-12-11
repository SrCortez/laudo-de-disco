using System.Windows.Controls;
using System.Windows.Data;

namespace LaudoDisco.App.Views;

/// <summary>
/// O disco escolhido: cabecalho, faixa do veredito, os quatro numeros, as tres perguntas e o rodape. O contexto e a janela
/// (<see cref="ViewModels.JanelaPrincipalViewModel"/>); nada aqui decide sobre a saude do disco.
/// </summary>
public partial class PainelDoDisco : UserControl
{
    public PainelDoDisco()
    {
        InitializeComponent();
    }

    private void OnSpoken(object? sender, DataTransferEventArgs e)
    {
        if (e.TargetObject is TextBlock text) LiveRegion.Announce(text);
    }
}
