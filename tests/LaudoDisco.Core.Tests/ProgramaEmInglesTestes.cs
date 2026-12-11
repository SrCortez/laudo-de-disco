using System.Text.RegularExpressions;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests.Superficie;
using LaudoDisco.Sonda;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// A sonda em ingles: a opcao --idioma/--lang, os nomes de comando e de opcao em ingles e a saida sem portugues.
/// As capturas vao para pastas temporarias (--saida), nunca para Documentos.
/// </summary>
public sealed partial class ProgramaEmInglesTestes : IDisposable
{
    readonly List<string> _pastas = [];
    readonly FabricaFalsa _fabrica = new();
    readonly TimeProvider _relogio = TimeProvider.System;

    public void Dispose()
    {
        foreach (var pasta in _pastas)
        {
            try { Directory.Delete(pasta, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    [GeneratedRegex("[À-ÿ]")]
    private static partial Regex Acentuada();

    string PastaTemporaria()
    {
        var pasta = Directory.CreateTempSubdirectory().FullName;
        _pastas.Add(pasta);
        return pasta;
    }

    static string Dado(string pasta, string nome) => Path.Combine(AppContext.BaseDirectory, "Dados", pasta, nome);

    static FabricaFalsa DiscoHitachi() =>
        new FabricaFalsa().ComDisco(0, Barramento.Usb,
            CanalFalso.Hitachi160("sat12").FalhandoEm(nameof(ComandoAta.SmartAutotesteCurto), 0),
            serieWindows: "SERIE-TROCADA-0008");

    sealed class FabricaDeFontesFalsa(Func<DescritorWindows, IFonteDeBlocos> abrir) : IFabricaDeFontes
    {
        public IFonteDeBlocos Abrir(DescritorWindows disco) => abrir(disco);
    }

    /// <summary>Relogio parado num instante fixo, em UTC, para o nome do arquivo ser previsivel.</summary>
    sealed class RelogioParado(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    static (int Codigo, string Texto) Rodar(IFabricaDeCanais fabrica, bool admin, TimeProvider relogio, params string[] args)
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar(args, fabrica, () => admin, saida, relogio);
        return (codigo, saida.ToString());
    }

    [Fact]
    public void Uso_em_ingles_com_a_opcao()
    {
        var saida = new StringWriter();
        Assert.Equal(2, Programa.Executar(["--lang", "en", "comando-que-nao-existe"], _fabrica, () => true, saida, _relogio));
        Assert.Contains("sonda read", saida.ToString());
        Assert.DoesNotMatch("[À-ÿ]", saida.ToString());
    }

    [Fact]
    public void Uso_em_ingles_mostra_os_nomes_em_ingles()
    {
        var (codigo, texto) = Rodar(_fabrica, true, _relogio, "--idioma", "en", "--apagar");
        Assert.Equal(2, codigo);
        Assert.Contains("sonda judge", texto);
        Assert.Contains("sonda strip-serial", texto);
        Assert.Contains("sonda check", texto);
        Assert.Contains("--output", texto);
        Assert.Contains("--no-serial", texto);
        Assert.Contains("--surface-only", texto);
        Assert.Contains("--until", texto);
        Assert.DoesNotContain("--saida", texto);
        Assert.DoesNotContain("sonda ler", texto);
    }

    [Fact]
    public void A_opcao_nao_vaza_para_depois_da_chamada()
    {
        Rodar(_fabrica, true, _relogio, "--lang", "en", "comando-que-nao-existe");
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);
        // e sem a opcao a sonda fala o idioma atual
        var (_, texto) = Rodar(_fabrica, true, _relogio, "comando-que-nao-existe");
        Assert.Contains("sonda ler", texto);
        using (IdiomaDeTeste.Ingles())
            Assert.Contains("sonda read", Rodar(_fabrica, true, _relogio, "comando-que-nao-existe").Texto);
    }

    [Fact]
    public void A_opcao_em_portugues_vale_dentro_do_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var (codigo, texto) = Rodar(_fabrica, true, _relogio, "--idioma", "pt", "comando-que-nao-existe");
        Assert.Equal(2, codigo);
        Assert.Contains("sonda ler", texto);
        Assert.Equal(Idioma.Ingles, IdiomaDoPrograma.Atual);
    }

    [Theory]
    [InlineData("--idioma", "xx", "ler")]
    [InlineData("ler", "--idioma")]
    [InlineData("--lang")]
    [InlineData("julgar", "arquivo.json", "--lang", "fr")]
    public void Opcao_de_idioma_ilegivel_da_codigo_2(params string[] args)
    {
        var (codigo, texto) = Rodar(_fabrica, true, _relogio, args);
        Assert.Equal(2, codigo);
        Assert.Contains("sonda ler", texto);   // o uso, no idioma que ja valia
    }

    (int Codigo, string Texto) RodarComando(string comando, string portugues)
    {
        var pasta = PastaTemporaria();
        var relogio = new RelogioParado(new DateTimeOffset(2026, 12, 8, 14, 30, 0, TimeSpan.Zero));
        string[] args = portugues switch
        {
            "ler" => [comando, "--saida", pasta],
            "julgar" => [comando, Dado("capturas", "rodada-3.json")],
            _ => [comando, Dado("capturas", "rodada-1.json"), Path.Combine(pasta, "saida.json")],
        };
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"));
        var (codigo, texto) = Rodar(fabrica, true, relogio, args);
        return (codigo, texto.Replace(pasta, "<pasta>", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("read", "ler")]
    [InlineData("judge", "julgar")]
    [InlineData("strip-serial", "sem-serie")]
    public void Nome_em_ingles_faz_o_mesmo_que_o_nome_em_portugues(string ingles, string portugues)
    {
        var emPortugues = RodarComando(portugues, portugues);
        var emIngles = RodarComando(ingles, portugues);
        Assert.Equal(emPortugues, emIngles);
        Assert.Matches(Acentuada(), emIngles.Texto);   // a saida continua em portugues
    }

    [Fact]
    public void Opcoes_em_ingles_fazem_o_mesmo_que_as_opcoes_em_portugues()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa().ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"), serieWindows: "SERIE-TROCADA-0009");
        var (codigo, texto) = Rodar(fabrica, true, _relogio, "read", "--output", pasta, "--no-serial", "--judge");
        Assert.Equal(0, codigo);
        Assert.Contains("NÃO USAR para guardar dados nem vender", texto);
        var arquivo = Assert.Single(Directory.GetFiles(pasta, "captura-*.json"));
        Assert.DoesNotContain("SERIE-TROCADA-0009", File.ReadAllText(arquivo));
    }

    [Fact]
    public void Julgar_em_ingles_o_disco_reprovado()
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar(["julgar", Dado("capturas", "rodada-3.json"), "--lang", "en"], _fabrica, () => false,
            saida, _relogio);
        Assert.Equal(1, codigo);
        Assert.Contains("DO NOT USE: not for storing data or for resale", saida.ToString());
        Assert.Contains("Is it faulty?", saida.ToString());
        Assert.Contains("No program can guarantee that a drive will not fail.", saida.ToString());
        Assert.StartsWith("Reading taken on ", saida.ToString());
        Assert.DoesNotMatch(Acentuada(), saida.ToString());
    }

    [Fact]
    public void Os_ramos_de_um_so_dizem_item_e_code_no_singular()
    {
        var canal = CanalFalso.Hitachi160("sat12").ComBloco(nameof(ComandoAta.SmartLerValores), ProgramaTestes.ValoresComUmItem());
        var (_, texto) = Rodar(new FabricaFalsa().ComDisco(1, Barramento.Usb, canal), true, _relogio,
            "--lang", "en", "read", "--output", PastaTemporaria());
        Assert.Contains("  1 item  ", texto);

        var umCodigo = new LaudoDisco.Leitura.FabricaDeCanais(codigos =>
        {
            codigos.Add(5);
            return [];
        });
        var (codigo, nenhum) = Rodar(umCodigo, true, _relogio, "--lang", "en", "read", "--output", PastaTemporaria());
        Assert.Equal(1, codigo);
        Assert.Contains("No drives found (Windows code: 5). Check that the drive is connected and try again.", nenhum);
    }

    [Fact]
    public void Ler_e_avaliar_em_ingles_nao_trazem_portugues()
    {
        var pasta = PastaTemporaria();
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Usb, CanalFalso.Hitachi160("sat12"))
            .ComDisco(1, Barramento.Usb, CanalFalso.QueFalhaEmTudo("sat12"));
        var ler = Rodar(fabrica, true, _relogio, "--lang", "en", "read", "--judge", "--output", pasta);
        var lerPt = Rodar(fabrica, true, _relogio, "ler", "--julgar", "--saida", PastaTemporaria());
        Assert.Equal(lerPt.Codigo, ler.Codigo);
        Assert.DoesNotMatch(Acentuada(), ler.Texto);
        Assert.Contains("Reading drive [0] Hitachi HTS543216A7A384...", ler.Texto);
        Assert.Contains("160.0 GB", ler.Texto);
        Assert.Contains("Reading saved to ", ler.Texto);

        var relogio = new Superficie.RelogioFalso();
        IFabricaDeFontes Fontes() => new FabricaDeFontesFalsa(_ => new FonteFalsa(relogio, 10 * 1024 * 1024));
        var avaliar = new StringWriter();
        var codigo = Programa.Executar(["check", "0", "--output", PastaTemporaria(), "--lang", "en"], DiscoHitachi(), () => true,
            avaliar, relogio, fontes: Fontes());
        var avaliarPt = new StringWriter();
        var codigoPt = Programa.Executar(["avaliar", "0", "--saida", PastaTemporaria()], DiscoHitachi(), () => true, avaliarPt,
            relogio, fontes: Fontes());
        Assert.Equal(codigoPt, codigo);
        Assert.Equal(0, codigo);
        Assert.DoesNotMatch(Acentuada(), avaliar.ToString());
        Assert.Contains("Checking drive [0] Hitachi HTS543216A7A384", avaliar.ToString());
        Assert.Contains("Surface scan: the whole drive was read.", avaliar.ToString());
        Assert.Contains("Rules version", avaliar.ToString());
    }

    [Fact]
    public void Tempo_por_bloco_com_um_bloco_so_fica_no_singular()
    {
        var relogio = new Superficie.RelogioFalso();
        // Disco de 1 MiB: a primeira leitura (partida do disco) fica de fora do mediano e sobra 1 bloco.
        IFabricaDeFontes Fontes() => new FabricaDeFontesFalsa(_ => new FonteFalsa(relogio, 1024 * 1024));
        var pt = new StringWriter();
        Programa.Executar(["avaliar", "0", "--saida", PastaTemporaria()], DiscoHitachi(), () => true, pt, relogio, fontes: Fontes());
        Assert.Contains("(1 bloco);", pt.ToString());
        var en = new StringWriter();
        Programa.Executar(["check", "0", "--output", PastaTemporaria(), "--lang", "en"], DiscoHitachi(), () => true, en, relogio,
            fontes: Fontes());
        Assert.Contains("(1 block);", en.ToString());
    }

    [Fact]
    public void Sem_administrador_em_ingles()
    {
        var (codigo, texto) = Rodar(_fabrica, false, _relogio, "--lang", "en", "read");
        Assert.Equal(2, codigo);
        Assert.Contains("as administrator", texto);
        Assert.DoesNotMatch(Acentuada(), texto);
        var avaliar = Rodar(_fabrica, false, _relogio, "check", "0", "--lang", "en");
        Assert.Equal(2, avaliar.Codigo);
        Assert.Contains("as administrator", avaliar.Texto);
    }

    [Fact]
    public void Erro_inesperado_com_a_opcao_sai_no_idioma_da_opcao_uma_vez_so()
    {
        var saida = new StringWriter();
        // O Proteger de fora faz o papel do Main: o erro ja foi tratado dentro do escopo e nao sai de novo.
        var codigo = Programa.Proteger(() => Programa.Executar(["--lang", "en", "read"], _fabrica,
            () => throw new InvalidOperationException("x"), saida, _relogio), saida);
        Assert.Equal(3, codigo);
        Assert.Single(Regex.Matches(saida.ToString(), "unexpected error"));
        Assert.Contains("InvalidOperationException", saida.ToString());
        Assert.DoesNotMatch(Acentuada(), saida.ToString());
        Assert.Equal(Idioma.Portugues, IdiomaDoPrograma.Atual);
    }

    [Fact]
    public void Erro_inesperado_com_idioma_pt_dentro_do_ingles_sai_em_portugues()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var saida = new StringWriter();
        var codigo = Programa.Executar(["--idioma", "pt", "read"], _fabrica, () => throw new InvalidOperationException("x"),
            saida, _relogio);
        Assert.Equal(3, codigo);
        Assert.Contains("A sonda parou por um erro inesperado.", saida.ToString());
        Assert.DoesNotContain("unexpected error", saida.ToString());
    }

    [Fact]
    public void Uso_mostra_a_opcao_de_idioma_nos_dois_idiomas()
    {
        var pt = Rodar(_fabrica, true, _relogio, "comando-que-nao-existe").Texto;
        Assert.Contains("--idioma pt|en", pt);
        Assert.Contains("escolhe o idioma desta execução", pt);
        var en = Rodar(_fabrica, true, _relogio, "--lang", "en", "comando-que-nao-existe").Texto;
        Assert.Contains("--lang pt|en", en);
        Assert.Contains("sets the language for this run", en);
    }

    [Fact]
    public void Erro_inesperado_em_ingles()
    {
        using var _ = IdiomaDeTeste.Ingles();
        var saida = new StringWriter();
        Assert.Equal(3, Programa.Proteger(() => throw new InvalidOperationException("x"), saida));
        Assert.Contains("InvalidOperationException", saida.ToString());
        Assert.DoesNotMatch(Acentuada(), saida.ToString());
    }
}
