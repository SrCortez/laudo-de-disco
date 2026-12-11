using System.Globalization;
using System.Text;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Capturas;

/// <summary>
/// O arquivo da leitura automatica (captura-AAAAMMDD-HHMMSS.json), o mesmo para a janela e para a sonda. O nome e
/// reservado criando o arquivo (nunca sobrescreve uma leitura anterior, nem a que outro programa reservou no mesmo
/// segundo), e cada gravacao passa por um temporario de nome unico antes de ir para o lugar. Nunca toca o disco analisado:
/// so grava na pasta escolhida.
/// </summary>
public sealed class ArquivoDeCaptura
{
    /// <summary>Nomes tentados no mesmo segundo antes de desistir (-2, -3...).</summary>
    const int Tentativas = 10_000;

    ArquivoDeCaptura(string caminho) => Caminho = caminho;

    public string Caminho { get; }

    /// <summary>
    /// Cria a pasta e reserva o primeiro nome livre para a hora dada. Lanca a excecao do Windows quando a pasta nao pode
    /// ser criada ou o arquivo nao pode ser reservado (quem chama avisa e segue sem arquivo).
    /// </summary>
    public static ArquivoDeCaptura Reservar(string pasta, DateTimeOffset horaLocal)
    {
        Directory.CreateDirectory(pasta);
        var nome = "captura-" + horaLocal.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        for (var n = 1; n <= Tentativas; n++)
        {
            var caminho = Path.Combine(pasta, n == 1 ? nome + ".json" : $"{nome}-{n}.json");
            try
            {
                using (new FileStream(caminho, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                return new ArquivoDeCaptura(caminho);
            }
            catch (IOException) when (File.Exists(caminho) || Directory.Exists(caminho))
            {
                // Nome ja usado (por outra leitura, ou por outro programa agora mesmo): o proximo.
            }
        }
        throw new IOException(Texto.De(nameof(Chaves.Captura_SemNomeLivre), pasta));
    }

    /// <summary>
    /// Grava a captura (sem series, se pedido) por um temporario novo e o poe no lugar do arquivo reservado. Devolve o erro
    /// em vez de lancar: a leitura nao pode parar porque o arquivo dela nao foi gravado.
    /// </summary>
    public Exception? Gravar(Captura captura, bool semSerie = false)
    {
        var temporario = $"{Caminho}.{Guid.NewGuid():N}.gravando";
        try
        {
            var texto = (semSerie ? captura.SemSeries() : captura).ParaJson();
            using (var fluxo = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var escritor = new StreamWriter(fluxo, new UTF8Encoding(false)))
                escritor.Write(texto);
            File.Move(temporario, Caminho, overwrite: true);
            return null;
        }
        catch (Exception ex)
        {
            try { File.Delete(temporario); } catch (Exception) { /* quem chamou avisa o erro original */ }
            return ex;
        }
    }

    /// <summary>Apaga a reserva quando nada foi gravado nela (nenhum disco lido); nunca lanca.</summary>
    public void DescartarSeVazio()
    {
        try
        {
            var info = new FileInfo(Caminho);
            if (info.Exists && info.Length == 0) info.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sobra um arquivo vazio: nao atrapalha nada.
        }
    }
}
