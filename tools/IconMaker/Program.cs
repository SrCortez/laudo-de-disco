using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Gera o .ico do programa (uma imagem PNG por tamanho, dentro do ICO) a partir do IconDrawing.xaml que fica na
// mesma pasta do .ico. Se pedido, grava tambem cada tamanho como PNG solto numa pasta, para conferir a olho.
// Uso: IconMaker <caminho do .ico> [--previa <pasta>]
// Trazido do ps2-kit (tools/IconMaker) e ajustado: aqui o desenho pequeno e um desenho proprio no XAML.

internal static class Program
{
    private static readonly int[] Tamanhos = [16, 20, 24, 32, 40, 48, 64, 256];

    // Ate este tamanho vale o desenho simplificado (AppIconDrawingSmall).
    private const int MaiorTamanhoSimplificado = 24;

    // O desenho ocupa uma area de 160x160.
    private const double LadoDoDesenho = 160.0;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 1 || args[0].StartsWith("--", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Uso: IconMaker <caminho do .ico> [--previa <pasta>]");
            return 1;
        }

        string caminhoDoIco = Path.GetFullPath(args[0]);
        string? pastaDaPrevia = null;
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--previa" && i + 1 < args.Length)
            {
                pastaDaPrevia = Path.GetFullPath(args[++i]);
            }
            else
            {
                Console.Error.WriteLine("Argumento desconhecido: " + args[i]);
                return 1;
            }
        }

        string pasta = Path.GetDirectoryName(caminhoDoIco)!;
        string caminhoDoDesenho = Path.Combine(pasta, "IconDrawing.xaml");
        if (!File.Exists(caminhoDoDesenho))
        {
            Console.Error.WriteLine("Não achei o desenho em " + caminhoDoDesenho + ". Ponha o .ico na mesma pasta do IconDrawing.xaml.");
            return 1;
        }

        ResourceDictionary desenhos;
        using (var arquivo = File.OpenRead(caminhoDoDesenho))
        {
            desenhos = (ResourceDictionary)XamlReader.Load(arquivo);
        }
        var grande = (DrawingImage)desenhos["AppIconDrawing"];
        var pequeno = (DrawingImage)desenhos["AppIconDrawingSmall"];

        var imagens = new List<(int Tamanho, byte[] Png)>();
        foreach (int tamanho in Tamanhos)
        {
            imagens.Add((tamanho, Desenhar(tamanho <= MaiorTamanhoSimplificado ? pequeno : grande, tamanho)));
        }

        File.WriteAllBytes(caminhoDoIco, MontarIco(imagens));
        Console.WriteLine("Ícone gravado em " + caminhoDoIco);

        if (pastaDaPrevia is not null)
        {
            Directory.CreateDirectory(pastaDaPrevia);
            foreach (var (tamanho, png) in imagens)
            {
                File.WriteAllBytes(Path.Combine(pastaDaPrevia, $"icone-{tamanho}.png"), png);
            }
            Console.WriteLine("Prévia gravada em " + pastaDaPrevia);
        }
        return 0;
    }

    private static byte[] Desenhar(DrawingImage imagem, int tamanho)
    {
        var visual = new DrawingVisual();
        using (var contexto = visual.RenderOpen())
        {
            contexto.PushTransform(new ScaleTransform(tamanho / LadoDoDesenho, tamanho / LadoDoDesenho));
            contexto.DrawDrawing(imagem.Drawing);
            contexto.Pop();
        }
        var bitmap = new RenderTargetBitmap(tamanho, tamanho, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(BitmapFrame.Create(bitmap));
        using var memoria = new MemoryStream();
        codificador.Save(memoria);
        return memoria.ToArray();
    }

    // ICONDIR (6 bytes) + uma ICONDIRENTRY (16 bytes) por imagem + os dados PNG.
    private static byte[] MontarIco(List<(int Tamanho, byte[] Png)> imagens)
    {
        using var memoria = new MemoryStream();
        using var escritor = new BinaryWriter(memoria);
        escritor.Write((ushort)0);
        escritor.Write((ushort)1);
        escritor.Write((ushort)imagens.Count);
        int posicao = 6 + 16 * imagens.Count;
        foreach (var (tamanho, png) in imagens)
        {
            // 256 se escreve como 0: o campo tem um byte so.
            escritor.Write((byte)(tamanho >= 256 ? 0 : tamanho));
            escritor.Write((byte)(tamanho >= 256 ? 0 : tamanho));
            escritor.Write((byte)0);
            escritor.Write((byte)0);
            escritor.Write((ushort)1);
            escritor.Write((ushort)32);
            escritor.Write((uint)png.Length);
            escritor.Write((uint)posicao);
            posicao += png.Length;
        }
        foreach (var (_, png) in imagens)
        {
            escritor.Write(png);
        }
        escritor.Flush();
        return memoria.ToArray();
    }
}
