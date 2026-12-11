using System.Windows;
using LaudoDisco.App.ViewModels;

namespace LaudoDisco.App.Views;

/// <summary>
/// "Ver todos os itens" (contexto: <see cref="DiscoViewModel"/>): a identificacao completa e a tabela tecnica. No NVMe a
/// tabela tem so o nome do campo e o valor, e as outras colunas somem. "Copiar tudo" copia sem a serie.
/// </summary>
public partial class DialogoDeItens : Window
{
    public DialogoDeItens()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AjustarColunas();
    }

    /// <summary>Quem poe o texto na area de transferencia; os testes trocam.</summary>
    internal Action<string> Copiar { get; set; } = Clipboard.SetText;

    /// <summary>NVMe: so nome e valor (a coluna "Atual" vira "Valor").</summary>
    private void AjustarColunas()
    {
        var nvme = DataContext is DiscoViewModel { EhNvme: true };
        var outras = nvme ? Visibility.Collapsed : Visibility.Visible;
        ColunaCodigo.Visibility = ColunaPior.Visibility = ColunaLimite.Visibility = ColunaBruto.Visibility = outras;
        ColunaAtual.Header = nvme ? Strings.Itens_ColValor : Strings.Itens_ColAtual;
    }

    private void AoCopiar(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DiscoViewModel disco) return;
        try
        {
            Copiar(disco.TextoParaCopiar);
            SituacaoDaCopia.Text = Strings.Itens_Copiado;
        }
        catch (Exception)
        {
            // Outro programa pode estar segurando a area de transferencia: isso nao e erro do programa.
            SituacaoDaCopia.Text = Strings.Itens_NaoCopiou;
        }
        LiveRegion.Announce(SituacaoDaCopia);
    }

    private void AoFechar(object sender, RoutedEventArgs e) => Close();
}
