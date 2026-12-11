using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LaudoDisco.App.Services;

/// <summary>
/// O aviso do Windows de que um disco foi conectado ou removido (<c>WM_DEVICECHANGE</c>, pedido com
/// <c>RegisterDeviceNotification</c> para a classe de discos). So escuta: nao fala com disco nenhum. Se o Windows
/// recusar o pedido, a lista continua sendo atualizada pelo botao. O pedido acaba sozinho quando a janela fecha.
/// <para>Limite conhecido: trocar o disco dentro do adaptador USB sem tirar o cabo nao gera aviso (o Windows nao
/// percebe a troca).</para>
/// </summary>
internal static class AvisoDeDiscos
{
    private const int MudancaDeAparelho = 0x0219;   // WM_DEVICECHANGE
    private const int AparelhoChegou = 0x8000;      // DBT_DEVICEARRIVAL
    private const int AparelhoSaiu = 0x8004;        // DBT_DEVICEREMOVECOMPLETE
    private const int TipoInterface = 5;            // DBT_DEVTYP_DEVICEINTERFACE

    /// <summary>GUID_DEVINTERFACE_DISK: a classe dos discos (HD, SSD, NVMe e os ligados por USB).</summary>
    private static readonly Guid ClasseDeDiscos = new("53F56307-B6BF-11D0-94F2-00A0C91EFB8B");

    /// <summary>DEV_BROADCAST_DEVICEINTERFACE, so com o que o pedido usa.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Filtro
    {
        public int Tamanho;
        public int Tipo;
        public int Reservado;
        public Guid Classe;
        public char Nome;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr RegisterDeviceNotificationW(IntPtr janela, ref Filtro filtro, uint opcoes);

    /// <summary>Passa a chamar <paramref name="aoMudar"/> (na thread da tela) quando um disco entra ou sai.</summary>
    public static void Ligar(Window janela, Action aoMudar)
    {
        var identificador = new WindowInteropHelper(janela).Handle;
        if (identificador == IntPtr.Zero || HwndSource.FromHwnd(identificador) is not { } fonte) return;
        var filtro = new Filtro { Tamanho = Marshal.SizeOf<Filtro>(), Tipo = TipoInterface, Classe = ClasseDeDiscos };
        if (RegisterDeviceNotificationW(identificador, ref filtro, 0) == IntPtr.Zero) return;
        fonte.AddHook((IntPtr _, int mensagem, IntPtr w, IntPtr l, ref bool _) =>
        {
            if (TrazAparelho(mensagem, w, l) && EhMudancaDeDisco(mensagem, w, Marshal.ReadInt32(l, 4))) aoMudar();
            return IntPtr.Zero;
        });
    }

    /// <summary>
    /// So nos avisos de aparelho que chegou ou saiu o ultimo parametro e um endereco que pode ser lido. Em qualquer
    /// outra mensagem da janela (mouse, teclado, tamanho) ele e um numero comum: ler como endereco derruba o programa.
    /// </summary>
    internal static bool TrazAparelho(int mensagem, IntPtr evento, IntPtr dados) =>
        mensagem == MudancaDeAparelho && (evento == AparelhoChegou || evento == AparelhoSaiu) && dados != IntPtr.Zero;

    /// <summary>
    /// A mensagem e o aviso de que um aparelho da classe pedida (disco) chegou ou saiu. Os outros avisos de aparelho
    /// (volume montado, porta, mudanca generica) nao contam.
    /// </summary>
    /// <param name="tipo">O tipo do aparelho que a mensagem traz; nulo quando ela nao traz nenhum.</param>
    internal static bool EhMudancaDeDisco(int mensagem, IntPtr evento, int? tipo) =>
        mensagem == MudancaDeAparelho && (evento == AparelhoChegou || evento == AparelhoSaiu) && tipo == TipoInterface;
}
