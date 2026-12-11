using System.Windows;

namespace LaudoDisco.App.Views;

/// <summary>"Esconder os numeros de serie?" antes de salvar. So responde; quem grava e o ViewModel.</summary>
public partial class DialogoDeSalvar : Window
{
    public DialogoDeSalvar()
    {
        InitializeComponent();
    }

    /// <summary>A escolha: verdadeiro (o que vem marcado) esconde os numeros de serie no arquivo.</summary>
    public bool EsconderSeries => OpcaoEsconder.IsChecked == true;

    private void AoContinuar(object sender, RoutedEventArgs e) => DialogResult = true;
}
