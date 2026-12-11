using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LaudoDisco.App.Services;

/// <summary>
/// Quando o programa e aberto pela segunda vez: acha a janela da copia que ja esta aberta e a traz para a frente
/// (tirando-a da barra de tarefas se estiver minimizada). So fala com a janela; nao toca em disco nenhum.
/// </summary>
public static class JanelaJaAberta
{
    private const int Restaurar = 9;   // SW_RESTORE

    /// <summary>
    /// Verdadeiro quando achou a janela da outra copia e pediu ao Windows para mostra-la. Falso quando nao achou (a
    /// outra copia ainda esta abrindo, ou e de outro usuario): quem chamou mostra o aviso de sempre.
    /// </summary>
    public static bool TrazerParaFrente()
    {
        try
        {
            using var este = Process.GetCurrentProcess();
            foreach (var outro in Process.GetProcessesByName(este.ProcessName))
            {
                using (outro)
                {
                    if (outro.Id == este.Id || outro.SessionId != este.SessionId) continue;
                    var janela = outro.MainWindowHandle;
                    if (janela == 0) continue;
                    if (IsIconic(janela)) ShowWindowAsync(janela, Restaurar);
                    return SetForegroundWindow(janela);
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception
                                      or NotSupportedException or UnauthorizedAccessException)
        {
            // Sem conseguir olhar os outros processos, fica o aviso de sempre.
        }
        return false;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint janela);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindowAsync(nint janela, int comando);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint janela);
}
