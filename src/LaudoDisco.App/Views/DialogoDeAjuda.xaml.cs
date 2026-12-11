using System.Windows;

namespace LaudoDisco.App.Views;

/// <summary>A ajuda do "?" (contexto: <see cref="Core.Ajuda.Explicacao"/>). So mostra; Enter e Esc fecham.</summary>
public partial class DialogoDeAjuda : Window
{
    public DialogoDeAjuda()
    {
        InitializeComponent();
    }

    private void AoFechar(object sender, RoutedEventArgs e) => Close();
}
