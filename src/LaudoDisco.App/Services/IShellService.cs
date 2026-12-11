using System.Diagnostics;

namespace LaudoDisco.App.Services;

/// <summary>What the program asks of Windows outside its own windows; kept apart so it can be faked. (Copied from PS2 Kit, without OpenPage: this program opens no page.)</summary>
public interface IShellService
{
    /// <summary>Shows the folder in the Windows Explorer (created first when missing, so the button always works).</summary>
    void OpenFolder(string path);
}

public sealed class ShellService : IShellService
{
    public void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            // The path is one argument of its own: never parsed as options of the Explorer.
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false })?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
    }
}
