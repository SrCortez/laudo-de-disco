namespace LaudoDisco.App.Tests;

/// <summary>Acha a pasta do repositorio subindo da pasta de saida dos testes ate a que tem o LaudoDisco.sln.</summary>
internal static class Repositorio
{
    public static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LaudoDisco.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("LaudoDisco.sln nao encontrado.");
    }

    public static string Aplicativo() => Path.Combine(Raiz(), "src", "LaudoDisco.App");
}
