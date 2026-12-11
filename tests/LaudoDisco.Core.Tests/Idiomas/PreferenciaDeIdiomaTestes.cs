using System.Globalization;
using System.Text;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Tests.Idiomas;

public sealed class PreferenciaDeIdiomaTestes : IDisposable
{
    readonly string raiz = Path.Combine(Path.GetTempPath(), "laudodisco-idioma-" + Guid.NewGuid().ToString("N"));
    string Programa => Path.Combine(raiz, "programa");
    string Reserva => Path.Combine(raiz, "reserva");

    public PreferenciaDeIdiomaTestes()
    {
        Directory.CreateDirectory(Programa);
        Directory.CreateDirectory(Reserva);
    }

    public void Dispose()
    {
        try { Directory.Delete(raiz, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    void Escrever(string pasta, string texto) => File.WriteAllText(Path.Combine(pasta, PreferenciaDeIdioma.NomeDoArquivo), texto);

    [Fact] public void Sem_arquivo_nao_ha_escolha() => Assert.Null(PreferenciaDeIdioma.Ler(Programa, Reserva));

    [Fact]
    public void Arquivo_ao_lado_do_programa_vale()
    {
        Escrever(Programa, "en");
        Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Arquivo_so_na_reserva_vale()
    {
        Escrever(Reserva, "en");
        Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    void Datar(string pasta, DateTime quando) =>
        File.SetLastWriteTimeUtc(Path.Combine(pasta, PreferenciaDeIdioma.NomeDoArquivo), quando);

    [Fact]
    public void Com_os_dois_vale_o_da_pasta_do_programa()
    {
        Escrever(Programa, "pt");
        Escrever(Reserva, "en");
        var agora = DateTime.UtcNow;
        Datar(Programa, agora);
        Datar(Reserva, agora.AddMinutes(-5));
        Assert.Equal(Idioma.Portugues, PreferenciaDeIdioma.Ler(Programa, Reserva));
        Datar(Reserva, agora);   // empate: a pasta do programa
        Assert.Equal(Idioma.Portugues, PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Escolha_mais_nova_na_reserva_vence_o_arquivo_antigo_da_pasta_do_programa()
    {
        // A pasta do programa tinha idioma.txt e deixou de aceitar gravacao: a escolha nova foi para a reserva.
        Escrever(Programa, "pt");
        Escrever(Reserva, "en");
        Datar(Programa, DateTime.UtcNow.AddDays(-1));
        Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Arquivo_com_BOM_vale()
    {
        File.WriteAllText(Path.Combine(Programa, PreferenciaDeIdioma.NomeDoArquivo), "en" + Environment.NewLine, new UTF8Encoding(true));
        Assert.Equal(0xEF, File.ReadAllBytes(Path.Combine(Programa, PreferenciaDeIdioma.NomeDoArquivo))[0]);
        Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Pasta_do_programa_vazia_nao_vira_a_pasta_atual()
    {
        var naPastaAtual = Path.Combine(Environment.CurrentDirectory, PreferenciaDeIdioma.NomeDoArquivo);
        var existia = File.Exists(naPastaAtual);
        try
        {
            Assert.True(PreferenciaDeIdioma.Gravar(Idioma.Ingles, "", Reserva));
            Assert.Equal("en", File.ReadAllText(Path.Combine(Reserva, PreferenciaDeIdioma.NomeDoArquivo)));
            Assert.Equal(existia, File.Exists(naPastaAtual));
        }
        finally
        {
            if (!existia && File.Exists(naPastaAtual)) File.Delete(naPastaAtual);
        }
    }

    [Theory]
    [InlineData("lixo")] [InlineData("")] [InlineData("   ")]
    public void Lixo_ou_vazio_nao_e_escolha(string texto)
    {
        Escrever(Programa, texto);
        Assert.Null(PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Uma_pasta_com_o_nome_do_arquivo_nao_lanca()
    {
        Directory.CreateDirectory(Path.Combine(Programa, PreferenciaDeIdioma.NomeDoArquivo));
        Assert.Null(PreferenciaDeIdioma.Ler(Programa, Reserva));
    }

    [Fact]
    public void Gravar_cria_o_arquivo_na_pasta_do_programa()
    {
        Assert.True(PreferenciaDeIdioma.Gravar(Idioma.Ingles, Programa, Reserva));
        Assert.Equal("en", File.ReadAllText(Path.Combine(Programa, PreferenciaDeIdioma.NomeDoArquivo)));
        Assert.False(File.Exists(Path.Combine(Reserva, PreferenciaDeIdioma.NomeDoArquivo)));
    }

    [Fact]
    public void Pasta_do_programa_impossivel_grava_na_reserva()
    {
        var arquivo = Path.Combine(raiz, "arquivo.bin");
        File.WriteAllText(arquivo, "x");
        var impossivel = Path.Combine(arquivo, "filho");   // o pai e um arquivo
        Assert.True(PreferenciaDeIdioma.Gravar(Idioma.Ingles, impossivel, Reserva));
        Assert.Equal(Idioma.Ingles, PreferenciaDeIdioma.Ler(impossivel, Reserva));
    }

    [Fact]
    public void As_duas_impossiveis_devolvem_falso_sem_lancar()
    {
        var arquivo = Path.Combine(raiz, "arquivo.bin");
        File.WriteAllText(arquivo, "x");
        Assert.False(PreferenciaDeIdioma.Gravar(Idioma.Ingles, Path.Combine(arquivo, "a"), Path.Combine(arquivo, "b")));
    }

    [Fact] public void Reserva_padrao_fica_em_LocalAppData_LaudoDisco() =>
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LaudoDisco"),
            PreferenciaDeIdioma.PastaReservaPadrao);

    [Theory]
    [InlineData("en", Idioma.Portugues, "pt-BR", Idioma.Ingles)]
    [InlineData(null, Idioma.Ingles, "pt-BR", Idioma.Ingles)]
    [InlineData(null, null, "es-ES", Idioma.Ingles)]
    [InlineData(null, null, "pt-PT", Idioma.Portugues)]
    [InlineData("xx", Idioma.Portugues, "en-US", Idioma.Portugues)]
    public void Resolver_na_ordem_do_desenho(string? opcao, Idioma? guardada, string windows, Idioma esperado) =>
        Assert.Equal(esperado, PreferenciaDeIdioma.Resolver(opcao, guardada, CultureInfo.GetCultureInfo(windows)));
}
