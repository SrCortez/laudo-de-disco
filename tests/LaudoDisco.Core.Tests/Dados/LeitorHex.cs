namespace LaudoDisco.Core.Tests;

/// <summary>Le arquivos .hex de teste (bytes em hexadecimal separados por espaco).</summary>
public static class LeitorHex
{
    public static byte[] Ler(string nomeDoArquivoEmDados)
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, "Dados", nomeDoArquivoEmDados);
        var partes = File.ReadAllText(caminho)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return partes.Select(p => Convert.ToByte(p, 16)).ToArray();
    }
}
