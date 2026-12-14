using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Sonda;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// "sonda julgar" num arquivo de leitura que guarda uma avaliacao completa: o laudo leva em conta o autoteste e a
/// superficie gravados, como a janela e o "sonda avaliar" fazem.
/// </summary>
public sealed class ProgramaJulgarComAvaliacaoTestes : IDisposable
{
    readonly string _pasta = Directory.CreateTempSubdirectory().FullName;

    public void Dispose()
    {
        try { Directory.Delete(_pasta, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static ResultadoDaAvaliacao AvaliacaoComDefeito() =>
        new(new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero), ResultadoDoAutoteste.Falhou,
            new ResultadoDaSuperficie(FimDaSuperficie.Completa, 1_000, 1_000, 0, 0, BlocosComErro: 1, 0,
                Enumerable.Repeat(EstadoDoBloco.Bom, 9).Append(EstadoDoBloco.ComErro).ToList(), 3_600, 0, true, 41),
            [], false);

    (int Codigo, string Texto) Julgar(DiscoCapturado disco)
    {
        var caminho = Path.Combine(_pasta, "captura.json");
        File.WriteAllText(caminho, Captura.Nova("laudo-de-disco", DateTimeOffset.UnixEpoch, [disco]).ParaJson());
        var saida = new StringWriter();
        var codigo = Programa.Executar(["julgar", caminho], new FabricaFalsa(), () => false, saida, TimeProvider.System);
        return (codigo, saida.ToString());
    }

    [Fact]
    public void Julgar_mostra_a_falha_do_autoteste_e_o_trecho_ilegivel_da_avaliacao_gravada()
    {
        var disco = DiscoDeTeste.St2000() with { Avaliacao = AvaliacaoComDefeito() };
        var regras = ArquivoDeRegras.Padrao();
        var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
        var comAvaliacao = new Julgador(regras).Julgar(leitura, disco.Avaliacao);
        var semAvaliacao = new Julgador(regras).Julgar(leitura);
        var soDaAvaliacao = comAvaliacao.Achados.Where(a => semAvaliacao.Achados.All(s => s.Motivo != a.Motivo)).ToList();
        Assert.Contains(soDaAvaliacao, a => a.RegraId == "autoteste");
        Assert.Contains(soDaAvaliacao, a => a.RegraId == "superficie-sem-leitura");

        var (codigo, texto) = Julgar(disco);

        Assert.Contains("O autoteste do próprio disco terminou com falha.", texto);
        foreach (var achado in soDaAvaliacao) Assert.Contains(achado.Motivo, texto);
        // O mesmo laudo que a janela e o "avaliar" mostram, linha por linha.
        foreach (var linha in TextoDoLaudo.Escrever(leitura, comAvaliacao, regras).Split('\n'))
            Assert.Contains(linha, texto);
        Assert.Equal(Veredito.NaoUsar, comAvaliacao.Veredito);
        Assert.Equal(1, codigo);
    }

    [Fact]
    public void Julgar_sem_avaliacao_gravada_continua_como_antes()
    {
        var disco = DiscoDeTeste.St2000();
        var regras = ArquivoDeRegras.Padrao();
        var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);

        var (codigo, texto) = Julgar(disco);

        foreach (var linha in TextoDoLaudo.Escrever(leitura, new Julgador(regras).Julgar(leitura), regras).Split('\n'))
            Assert.Contains(linha, texto);
        Assert.Equal(0, codigo);
    }
}
