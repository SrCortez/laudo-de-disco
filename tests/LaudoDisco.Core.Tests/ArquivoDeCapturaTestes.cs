using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// O arquivo da leitura automatica, o mesmo para a janela e para a sonda: o nome e reservado (nunca sobrescreve outra
/// leitura, nem a de outro programa no mesmo segundo) e cada gravacao passa por um temporario de nome unico.
/// </summary>
public sealed class ArquivoDeCapturaTestes : IDisposable
{
    readonly string _pasta = Path.Combine(Path.GetTempPath(), "laudodisco-arquivo-" + Guid.NewGuid().ToString("N"));

    static readonly DateTimeOffset Agora = new(2026, 12, 9, 10, 30, 5, TimeSpan.Zero);

    public void Dispose()
    {
        try { Directory.Delete(_pasta, true); } catch (IOException) { }
    }

    static Captura Leitura(string programa = "teste") =>
        new LeitorDeDiscos(new FabricaFalsa().ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata")), TimeProvider.System)
            .LerTudo(programa);

    [Fact]
    public void Reservar_cria_a_pasta_e_o_arquivo_com_o_nome_da_hora()
    {
        var arquivo = ArquivoDeCaptura.Reservar(_pasta, Agora);
        Assert.Equal(Path.Combine(_pasta, "captura-20261209-103005.json"), arquivo.Caminho);
        Assert.True(File.Exists(arquivo.Caminho));
    }

    [Fact]
    public void Duas_reservas_no_mesmo_segundo_nunca_tem_o_mesmo_nome()
    {
        var a = ArquivoDeCaptura.Reservar(_pasta, Agora);
        var b = ArquivoDeCaptura.Reservar(_pasta, Agora);
        var c = ArquivoDeCaptura.Reservar(_pasta, Agora);
        Assert.Equal(Path.Combine(_pasta, "captura-20261209-103005-2.json"), b.Caminho);
        Assert.Equal(Path.Combine(_pasta, "captura-20261209-103005-3.json"), c.Caminho);
        Assert.Equal(3, new[] { a.Caminho, b.Caminho, c.Caminho }.Distinct().Count());
    }

    [Fact]
    public void Reservas_ao_mesmo_tempo_em_varias_linhas_de_execucao_tem_nomes_diferentes()
    {
        var caminhos = new string[16];
        Parallel.For(0, caminhos.Length, i => caminhos[i] = ArquivoDeCaptura.Reservar(_pasta, Agora).Caminho);
        Assert.Equal(caminhos.Length, caminhos.Distinct().Count());
        Assert.Equal(caminhos.Length, Directory.GetFiles(_pasta).Length);
    }

    [Fact]
    public void Nunca_sobrescreve_uma_leitura_que_ja_existe()
    {
        Directory.CreateDirectory(_pasta);
        var anterior = Path.Combine(_pasta, "captura-20261209-103005.json");
        File.WriteAllText(anterior, "leitura de outro programa");

        var arquivo = ArquivoDeCaptura.Reservar(_pasta, Agora);
        Assert.Null(arquivo.Gravar(Leitura()));

        Assert.Equal("leitura de outro programa", File.ReadAllText(anterior));
        Assert.NotEqual(anterior, arquivo.Caminho);
    }

    [Fact]
    public void Gravar_poe_a_leitura_no_arquivo_reservado_e_nao_deixa_temporario()
    {
        var arquivo = ArquivoDeCaptura.Reservar(_pasta, Agora);
        var captura = Leitura();

        Assert.Null(arquivo.Gravar(captura));
        Assert.Null(arquivo.Gravar(captura with { Programa = "de novo" }));

        Assert.Equal("de novo", Captura.DeJson(File.ReadAllText(arquivo.Caminho)).Programa);
        Assert.Single(Directory.GetFiles(_pasta));
    }

    [Fact]
    public void Gravar_sem_serie_troca_as_series()
    {
        var arquivo = ArquivoDeCaptura.Reservar(_pasta, Agora);
        var captura = Leitura();
        var comSerie = captura with
        {
            Discos = [captura.Discos[0] with { Windows = captura.Discos[0].Windows with { Serie = "SERIE-FALSA-0001" } }],
        };

        Assert.Null(arquivo.Gravar(comSerie, semSerie: true));

        var texto = File.ReadAllText(arquivo.Caminho);
        Assert.DoesNotContain("SERIE-FALSA-0001", texto);
        Assert.Contains("SERIE-TROCADA-0001", texto);
    }

    [Fact]
    public void Falha_ao_gravar_volta_como_erro_sem_lancar_e_sem_deixar_temporario()
    {
        var arquivo = ArquivoDeCaptura.Reservar(_pasta, Agora);
        File.SetAttributes(arquivo.Caminho, FileAttributes.ReadOnly);
        try
        {
            var erro = arquivo.Gravar(Leitura());
            Assert.NotNull(erro);
            Assert.Single(Directory.GetFiles(_pasta));
        }
        finally
        {
            File.SetAttributes(arquivo.Caminho, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Descartar_apaga_so_a_reserva_vazia()
    {
        var vazia = ArquivoDeCaptura.Reservar(_pasta, Agora);
        var gravada = ArquivoDeCaptura.Reservar(_pasta, Agora);
        Assert.Null(gravada.Gravar(Leitura()));

        vazia.DescartarSeVazio();
        gravada.DescartarSeVazio();

        Assert.False(File.Exists(vazia.Caminho));
        Assert.True(File.Exists(gravada.Caminho));
    }

    [Fact]
    public void Pasta_que_nao_pode_ser_criada_lanca_ao_reservar()
    {
        Directory.CreateDirectory(_pasta);
        var bloqueio = Path.Combine(_pasta, "arquivo");
        File.WriteAllText(bloqueio, "nao e pasta");
        Assert.ThrowsAny<IOException>(() => ArquivoDeCaptura.Reservar(Path.Combine(bloqueio, "capturas"), Agora));
    }
}
