using System.Windows.Controls;
using System.Windows.Data;

namespace LaudoDisco.App.Views;

/// <summary>
/// O andamento da avaliacao completa, logo abaixo da faixa do veredito do disco em avaliacao: os quatro passos, a barra,
/// a velocidade, a temperatura, o mapa com a legenda, Pausar e Cancelar. So apresenta.
/// </summary>
public partial class PainelDaAvaliacao : UserControl
{
    public PainelDaAvaliacao()
    {
        InitializeComponent();
    }

    private void OnSpoken(object? sender, DataTransferEventArgs e)
    {
        if (e.TargetObject is TextBlock text) LiveRegion.Announce(text);
    }
}
