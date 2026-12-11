using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.App.Views;

/// <summary>
/// O mapa do teste de superficie: uma celula por regiao do disco, em grade de <see cref="Colunas"/> colunas, cada uma na
/// cor do seu estado. Desenhado num so <see cref="OnRender"/> (mil celulas nao viram mil elementos). As cores vem do
/// tema (tokens BrushMapa*, que tambem trocam no Alto Contraste); o estado nunca depende so da cor: a tela poe a legenda
/// com os numeros ao lado, e o leitor de tela le a legenda como o nome do mapa (AutomationProperties.Name).
/// </summary>
public sealed class MapaDoDisco : FrameworkElement
{
    public const int Colunas = 50;

    /// <summary>Altura de cada celula; a largura vem da largura disponivel.</summary>
    public const double AlturaDaCelula = 6;

    private const double Vao = 1;

    public static readonly DependencyProperty EstadosProperty = DependencyProperty.Register(
        nameof(Estados), typeof(IReadOnlyList<EstadoDoBloco>), typeof(MapaDoDisco),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty[] Pinceis =
    [
        Pincel("PincelNaoLido"), Pincel("PincelBom"), Pincel("PincelLento"), Pincel("PincelComErro"), Pincel("PincelSemResposta"),
    ];

    private static readonly DependencyProperty PincelDaBorda = Pincel("PincelDaBorda");

    private static DependencyProperty Pincel(string nome) => DependencyProperty.Register(
        nome, typeof(Brush), typeof(MapaDoDisco), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public MapaDoDisco()
    {
        // Na ordem de EstadoDoBloco: NaoLido, Bom, Lento, ComErro, SemResposta. Referencia dinamica: segue a troca de tema.
        string[] chaves = ["BrushMapaNaoLido", "BrushMapaBom", "BrushMapaLento", "BrushMapaComErro", "BrushMapaSemResposta"];
        for (var i = 0; i < Pinceis.Length; i++) SetResourceReference(Pinceis[i], chaves[i]);
        SetResourceReference(PincelDaBorda, "BrushBorder");
        SnapsToDevicePixels = true;
    }

    public IReadOnlyList<EstadoDoBloco>? Estados
    {
        get => (IReadOnlyList<EstadoDoBloco>?)GetValue(EstadosProperty);
        set => SetValue(EstadosProperty, value);
    }

    private int Linhas => Estados is { Count: > 0 } e ? (e.Count + Colunas - 1) / Colunas : 0;

    protected override Size MeasureOverride(Size availableSize) => new(0, Linhas * AlturaDaCelula);

    protected override void OnRender(DrawingContext dc)
    {
        if (Estados is not { Count: > 0 } estados || ActualWidth <= 0) return;
        var largura = ActualWidth / Colunas;
        var vao = largura > 3 ? Vao : 0;
        var pinceis = Pinceis.Select(p => (Brush?)GetValue(p)).ToArray();
        for (var i = 0; i < estados.Count; i++)
        {
            var indice = (int)estados[i];
            var pincel = indice >= 0 && indice < pinceis.Length ? pinceis[indice] : pinceis[0];
            if (pincel is null) continue;
            var x = i % Colunas * largura;
            var y = i / Colunas * AlturaDaCelula;
            dc.DrawRectangle(pincel, null, new Rect(x, y, Math.Max(1, largura - vao), Math.Max(1, AlturaDaCelula - vao)));
        }
        // A borda mostra o tamanho do disco inteiro mesmo quando o que falta ler tem a cor do fundo (Alto Contraste).
        if (GetValue(PincelDaBorda) is Brush borda)
            dc.DrawRectangle(null, new Pen(borda, 1), new Rect(0.5, 0.5, Math.Max(0, ActualWidth - 1), Math.Max(0, Linhas * AlturaDaCelula - 1)));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Par(this);

    /// <summary>Para o leitor de tela o mapa e uma imagem cujo nome e a legenda (os cinco numeros).</summary>
    public sealed class Par(MapaDoDisco mapa) : FrameworkElementAutomationPeer(mapa)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override string GetClassNameCore() => nameof(MapaDoDisco);
        protected override bool IsContentElementCore() => true;
        protected override string GetNameCore() => AutomationProperties.GetName(Owner);
    }
}
