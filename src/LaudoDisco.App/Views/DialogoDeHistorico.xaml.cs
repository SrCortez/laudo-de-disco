using System.Windows;
using LaudoDisco.App.ViewModels;

namespace LaudoDisco.App.Views;

/// <summary>
/// O historico das avaliacoes completas (contexto: <see cref="HistoricoViewModel"/>): a lista, da mais recente para a
/// mais antiga, ou o texto de que nenhuma foi feita ainda. So mostra; Enter e Esc fecham.
/// </summary>
public partial class DialogoDeHistorico : Window
{
    public DialogoDeHistorico()
    {
        InitializeComponent();
    }

    private void AoFechar(object sender, RoutedEventArgs e) => Close();
}
