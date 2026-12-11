using System.Text;

namespace LaudoDisco.App.Services;

/// <summary>Os arquivos de verdade.</summary>
public sealed class ArquivosDoWindows : IArquivos
{
    public string LerTexto(string caminho) => File.ReadAllText(caminho);

    public long Tamanho(string caminho) => new FileInfo(caminho).Length;

    public IReadOnlyList<int> DiscosDoCaminho(string caminho) => LaudoDisco.Leitura.DiscosDoCaminho.De(caminho);

    /// <summary>
    /// Grava o texto inteiro num arquivo temporario novo na mesma pasta e so entao o poe no lugar do escolhido. Se a
    /// gravacao falhar, o temporario e apagado e o arquivo que ja existia fica como estava.
    /// </summary>
    public void GravarTexto(string caminho, string texto)
    {
        var pasta = Path.GetDirectoryName(Path.GetFullPath(caminho)) ?? throw new ArgumentException(null, nameof(caminho));
        var temporario = Path.Combine(pasta, $".{Path.GetFileName(caminho)}.{Guid.NewGuid():N}.tmp");
        var fluxo = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write);   // se falhar aqui, nada foi criado
        try
        {
            using (fluxo)
            using (var escritor = new StreamWriter(fluxo, new UTF8Encoding(false, throwOnInvalidBytes: true)))
                escritor.Write(texto);
            File.Move(temporario, caminho, overwrite: true);
        }
        catch
        {
            try { File.Delete(temporario); } catch (Exception) { /* o erro original e o que importa */ }
            throw;
        }
    }
}
