using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;

namespace LaudoDisco.App.Tests.Fakes;

/// <summary>
/// Uma thread STA com dispatcher e os estilos do programa, compartilhada pelos testes que precisam de controles de verdade
/// (o WPF permite uma Application por processo). Nada aparece na area de trabalho.
/// </summary>
internal static class Ui
{
    /// <summary>
    /// Os recursos do App.xaml numa Application comum. A classe App do programa nunca pode ser criada aqui: o WPF chama o
    /// OnStartup dela assim que o dispatcher roda, e isso abriria a janela.
    /// </summary>
    private static ResourceDictionary ReadStyles()
    {
        using var stream = typeof(Ui).Assembly.GetManifestResourceStream("App.xaml")!;
        var app = XDocument.Load(stream).Root!;
        var resources = app.Element(app.Name.Namespace + "Application.Resources")!;
        // O App.xaml embrulha o conteudo num ResourceDictionary explicito (que junta os arquivos de Themes): desembrulhar.
        var content = resources.Elements().SingleOrDefault(e => e.Name.LocalName == "ResourceDictionary") ?? resources;
        var dictionary = new XElement(app.Name.Namespace + "ResourceDictionary",
            app.Attributes().Where(a => a.IsNamespaceDeclaration), content.Nodes());
        // Sem o contexto do assembly do programa, os conversores do App.xaml precisam do nome do assembly.
        return (ResourceDictionary)XamlReader.Parse(dictionary.ToString()
            .Replace("\"clr-namespace:LaudoDisco.App.Converters\"", "\"clr-namespace:LaudoDisco.App.Converters;assembly=LaudoDisco\""));
    }

    private static readonly Lazy<Dispatcher> Thread = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            try
            {
                // Desligamento explicito: fechar uma janela feita por um teste nao pode encerrar a Application.
                _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = ReadStyles() };
            }
            catch (Exception e)
            {
                ready.SetException(e);
                return;
            }
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    });

    private static readonly object UmDeCadaVez = new();

    /// <summary>Um corpo de teste por vez: eles dividem o dispatcher e alguns ganchos estaticos dele.</summary>
    public static void Run(Func<Task> body)
    {
        lock (UmDeCadaVez)
            Thread.Value.InvokeAsync(body).Task.Unwrap().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
    }

    /// <summary>Deixa passar bindings, layout e tudo o que ja estava na fila.</summary>
    public static Task Settle() => Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;

    /// <summary>
    /// Da ao elemento uma fonte de entrada de verdade: uma janela so de mensagens, que nunca aparece nem pega o foco.
    /// <paramref name="width"/> e <paramref name="height"/> em pixels; o tamanho do elemento se fixa nele mesmo.
    /// </summary>
    public static HwndSource Host(FrameworkElement element, int width, int height) =>
        new(new HwndSourceParameters("LaudoDisco.Teste", width, height) { ParentWindow = new IntPtr(-3), WindowStyle = 0 })
        {
            SizeToContent = SizeToContent.Manual,
            RootVisual = element,
        };

    /// <summary>
    /// O conteudo de uma janela que nunca e mostrada, tirado dela e posto numa fonte de teste com o tamanho da area interna
    /// (em unidades independentes de DPI). Leva junto o que a janela passava por heranca: contexto, letra e cores.
    /// </summary>
    public static (FrameworkElement Content, HwndSource Source) HostContent(Window window, double width, double height)
    {
        var content = (FrameworkElement)window.Content;
        var context = window.DataContext;
        window.Content = null;
        content.DataContext = context;
        content.SetValue(TextElement.FontFamilyProperty, window.FontFamily);
        content.SetValue(TextElement.FontSizeProperty, window.FontSize);
        content.SetValue(TextElement.ForegroundProperty, window.Foreground);
        var surface = new System.Windows.Controls.Border
        {
            Background = window.Background, Child = content, Width = width, Height = height,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        return (content, Host(surface, (int)(width * 2), (int)(height * 2)));
    }

    /// <summary>Varias passadas: bindings, layout, e o que o layout pos de novo na fila.</summary>
    public static async Task SettleAll()
    {
        for (var i = 0; i < 4; i++) await Settle();
    }

    /// <summary>A tecla como o WPF a entrega ao elemento: primeiro a previa, depois a propria tecla.</summary>
    public static void PressKey(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("O elemento não está numa janela.");
        KeyEventArgs Args(RoutedEvent routed) => new(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = routed };
        var preview = Args(Keyboard.PreviewKeyDownEvent);
        target.RaiseEvent(preview);
        if (!preview.Handled) target.RaiseEvent(Args(Keyboard.KeyDownEvent));
    }

    public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit) yield return hit;
            foreach (var deep in All<T>(child)) yield return deep;
        }
    }
}
