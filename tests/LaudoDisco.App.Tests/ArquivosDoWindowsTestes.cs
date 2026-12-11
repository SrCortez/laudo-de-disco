using LaudoDisco.App.Services;

namespace LaudoDisco.App.Tests;

public sealed class ArquivosDoWindowsTestes : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "laudodisco-arquivos-" + Guid.NewGuid().ToString("N"));

    public ArquivosDoWindowsTestes() => Directory.CreateDirectory(_pasta);

    public void Dispose()
    {
        try { Directory.Delete(_pasta, true); } catch (IOException) { }
    }

    [Fact]
    public void Grava_um_arquivo_e_le_de_volta()
    {
        var arquivos = new ArquivosDoWindows();
        var caminho = Path.Combine(_pasta, "a.json");
        arquivos.GravarTexto(caminho, "olá");
        Assert.Equal("olá", arquivos.LerTexto(caminho));
        Assert.Equal(new FileInfo(caminho).Length, arquivos.Tamanho(caminho));
        Assert.Equal([caminho], Directory.GetFiles(_pasta));   // nenhum arquivo temporario sobrou
    }

    [Fact]
    public void Troca_o_arquivo_que_o_usuario_confirmou_no_dialogo_do_Windows()
    {
        var arquivos = new ArquivosDoWindows();
        var caminho = Path.Combine(_pasta, "a.json");
        File.WriteAllText(caminho, "antigo");
        arquivos.GravarTexto(caminho, "novo");
        Assert.Equal("novo", File.ReadAllText(caminho));
        Assert.Equal([caminho], Directory.GetFiles(_pasta));
    }

    [Fact]
    public void Falha_no_meio_da_gravacao_deixa_o_arquivo_antigo_inteiro_e_nao_deixa_sobra()
    {
        var arquivos = new ArquivosDoWindows();
        var caminho = Path.Combine(_pasta, "a.json");
        File.WriteAllText(caminho, "antigo");
        // Um caractere que nao vira UTF-8: a gravacao falha depois de o arquivo temporario existir.
        Assert.ThrowsAny<Exception>(() => arquivos.GravarTexto(caminho, "novo \uD800"));
        Assert.Equal("antigo", File.ReadAllText(caminho));
        Assert.Equal([caminho], Directory.GetFiles(_pasta));
    }
}
