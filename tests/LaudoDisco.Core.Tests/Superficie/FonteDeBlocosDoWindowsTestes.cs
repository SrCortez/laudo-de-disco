using LaudoDisco.Core.Leitura;
using LaudoDisco.Leitura;

namespace LaudoDisco.Core.Tests.Superficie;

/// <summary>
/// A fonte de blocos real sobre um arquivo comum aberto como o disco seria (sem cache do Windows e com E/S
/// sobreposta): confere leitura alinhada, erro, cancelamento e fonte fechada sem precisar de administrador.
/// </summary>
public sealed class FonteDeBlocosDoWindowsTestes : IDisposable
{
    const FileOptions SemCache = (FileOptions)0x20000000;   // FILE_FLAG_NO_BUFFERING
    const int Tamanho = 4 * 1024 * 1024;

    readonly string _arquivo = Path.Combine(Path.GetTempPath(), $"fonte-{Guid.NewGuid():N}.bin");

    public FonteDeBlocosDoWindowsTestes()
    {
        var dados = new byte[Tamanho];
        new Random(7).NextBytes(dados);
        File.WriteAllBytes(_arquivo, dados);
    }

    public void Dispose()
    {
        try { File.Delete(_arquivo); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    FonteDeBlocosDoWindows Abrir(long bytes = Tamanho) =>
        new(File.OpenHandle(_arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite,
            FileOptions.Asynchronous | SemCache), bytes);

    [Fact]
    public async Task Le_blocos_alinhados_ao_setor_de_4096()
    {
        await using var fonte = Abrir();
        Assert.Equal(Tamanho, fonte.Bytes);
        Assert.Equal(4096, fonte.BytesPorSetor);
        await fonte.LerAsync(0, 1024 * 1024, CancellationToken.None);
        await fonte.LerAsync(Tamanho - 4096, 4096, CancellationToken.None);
        await fonte.LerAsync(4096, 2 * 1024 * 1024, CancellationToken.None);   // maior que o anterior: buffer cresce
    }

    [Fact]
    public async Task Leitura_alem_do_fim_vira_ErroDeLeitura()
    {
        await using var fonte = Abrir(bytes: Tamanho * 2L);
        var erro = await Assert.ThrowsAsync<ErroDeLeitura>(async () => await fonte.LerAsync(Tamanho, 4096, CancellationToken.None));
        Assert.Equal("Superficie", erro.Etapa);
        Assert.DoesNotContain("Exception", erro.Message);
    }

    [Fact]
    public async Task Leitura_desalinhada_vira_ErroDeLeitura()
    {
        await using var fonte = Abrir();
        await Assert.ThrowsAsync<ErroDeLeitura>(async () => await fonte.LerAsync(512, 4096, CancellationToken.None));
    }

    [Fact]
    public async Task Cancelada_lanca_OperationCanceledException_e_nunca_ErroDeLeitura()
    {
        await using var fonte = Abrir();
        using var cancelar = new CancellationTokenSource();
        cancelar.Cancel();
        var excecao = await Assert.ThrowsAnyAsync<Exception>(async () => await fonte.LerAsync(0, 4096, cancelar.Token));
        Assert.IsAssignableFrom<OperationCanceledException>(excecao);
    }

    [Fact]
    public async Task Fonte_fechada_vira_DiscoSumiu()
    {
        var fonte = Abrir();
        await fonte.DisposeAsync();
        var erro = await Assert.ThrowsAsync<DiscoSumiu>(async () => await fonte.LerAsync(0, 4096, CancellationToken.None));
        Assert.DoesNotContain("Exception", erro.Message);
        await fonte.DisposeAsync();   // fechar de novo nao lanca
    }

    /// <summary>Codigos do Windows de "o aparelho nao esta mais la": disco desconectado, desligado ou removido.</summary>
    [Theory]
    [InlineData(1167)]   // ERROR_DEVICE_NOT_CONNECTED
    [InlineData(433)]    // ERROR_NO_SUCH_DEVICE
    [InlineData(55)]     // ERROR_DEV_NOT_EXIST
    [InlineData(21)]     // ERROR_NOT_READY
    [InlineData(2)]      // ERROR_FILE_NOT_FOUND
    [InlineData(6)]      // ERROR_INVALID_HANDLE
    public void Codigo_de_disco_que_sumiu_vira_DiscoSumiu(int codigo)
    {
        foreach (var falha in new Exception[]
                 {
                     new IOException("falhou", unchecked((int)0x80070000) | codigo), new System.ComponentModel.Win32Exception(codigo),
                 })
        {
            var erro = FonteDeBlocosDoWindows.Traduzir(falha, 3 * 1024 * 1024, CancellationToken.None);
            var sumiu = Assert.IsType<DiscoSumiu>(erro);
            Assert.Equal(codigo, sumiu.CodigoWindows);
            Assert.Equal("Superficie", sumiu.Etapa);
            Assert.DoesNotContain("Exception", sumiu.Message);
        }
    }

    [Theory]
    [InlineData(23)]     // ERROR_CRC: trecho que o disco nao conseguiu ler
    [InlineData(1117)]   // ERROR_IO_DEVICE
    [InlineData(5)]      // ERROR_ACCESS_DENIED
    public void Outro_codigo_continua_sendo_trecho_que_nao_leu(int codigo)
    {
        var erro = FonteDeBlocosDoWindows.Traduzir(
            new IOException("falhou", unchecked((int)0x80070000) | codigo), 0, CancellationToken.None);
        Assert.IsType<ErroDeLeitura>(erro);
    }

    [Fact]
    public void Objeto_fechado_vira_DiscoSumiu()
    {
        Assert.IsType<DiscoSumiu>(
            FonteDeBlocosDoWindows.Traduzir(new ObjectDisposedException("disco"), 0, CancellationToken.None));
    }
}
