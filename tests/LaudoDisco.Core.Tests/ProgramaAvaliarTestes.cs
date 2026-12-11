using System.Text;
using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests.Superficie;
using LaudoDisco.Sonda;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// O comando "sonda avaliar": a avaliacao completa com fonte de blocos falsa. A captura vai para uma pasta temporaria
/// (--saida), nunca para a pasta Documentos de verdade. O disco de teste recusa o autoteste, para a avaliacao nao
/// esperar o relogio falso; o autoteste que anda e testado em AvaliacaoCompletaTestes.
/// </summary>
public sealed class ProgramaAvaliarTestes : IDisposable
{
    const string Serie = "SERIE-TROCADA-0007";
    const long MiB = 1024 * 1024;

    readonly Superficie.RelogioFalso _relogio = new();
    readonly string _pasta = Directory.CreateTempSubdirectory().FullName;

    public void Dispose()
    {
        try { Directory.Delete(_pasta, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    sealed class FabricaDeFontesFalsa(Func<DescritorWindows, IFonteDeBlocos> abrir) : IFabricaDeFontes
    {
        public List<DescritorWindows> Abertos { get; } = [];

        public IFonteDeBlocos Abrir(DescritorWindows disco)
        {
            Abertos.Add(disco);
            return abrir(disco);
        }
    }

    static FabricaFalsa DiscoHitachi() =>
        new FabricaFalsa().ComDisco(0, Barramento.Usb,
            CanalFalso.Hitachi160("sat12").FalhandoEm(nameof(ComandoAta.SmartAutotesteCurto), 0), serieWindows: Serie);

    /// <summary>Roda a sonda com a pasta temporaria em --saida (depois dos argumentos dados).</summary>
    (int Codigo, string Texto) Rodar(IFabricaDeCanais canais, IFabricaDeFontes fontes, bool admin, params string[] args)
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar([.. args, "--saida", _pasta], canais, () => admin, saida, _relogio, fontes: fontes);
        return (codigo, saida.ToString());
    }

    string[] Arquivos() => Directory.GetFiles(_pasta);

    Captura CapturaGravada() =>
        Captura.DeJson(File.ReadAllText(Assert.Single(Arquivos()), Encoding.UTF8));

    FabricaDeFontesFalsa Fontes(FonteFalsa fonte) => new(_ => fonte);

    FonteFalsa Fonte(long bytes = 10 * MiB) => new(_relogio, bytes);

    [Fact]
    public void Sonda_avaliar_sem_indice_explica_o_uso()
    {
        var fontes = Fontes(Fonte());
        var (codigo, texto) = Rodar(DiscoHitachi(), fontes, admin: true, "avaliar");
        Assert.Equal(2, codigo);
        Assert.Contains("Use: sonda avaliar <número do disco> [--so-superficie] [--ate <percentual>]", texto);
        Assert.Empty(fontes.Abertos);
    }

    [Theory]
    [InlineData("avaliar", "x")]
    [InlineData("avaliar", "-1")]
    [InlineData("avaliar", "0", "--ate")]
    [InlineData("avaliar", "0", "--ate", "0")]
    [InlineData("avaliar", "0", "--ate", "100")]
    [InlineData("avaliar", "0", "--ate", "dois")]
    [InlineData("avaliar", "0", "--apagar")]
    [InlineData("avaliar", "0", "1")]
    public void Sonda_avaliar_com_argumento_errado_explica_o_uso(params string[] args)
    {
        var fontes = Fontes(Fonte());
        var (codigo, texto) = Rodar(DiscoHitachi(), fontes, admin: true, args);
        Assert.Equal(2, codigo);
        Assert.Contains("Use: sonda avaliar", texto);
        Assert.Empty(fontes.Abertos);
    }

    [Fact]
    public void Sonda_avaliar_sem_administrador_explica_o_que_fazer()
    {
        var fontes = Fontes(Fonte());
        var (codigo, texto) = Rodar(DiscoHitachi(), fontes, admin: false, "avaliar", "0");
        Assert.Equal(2, codigo);
        Assert.Contains("Executar como administrador", texto);
        Assert.Empty(fontes.Abertos);
    }

    [Fact]
    public void Sonda_avaliar_disco_que_nao_existe_diz_como_achar_o_numero()
    {
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(Fonte()), admin: true, "avaliar", "7");
        Assert.Equal(2, codigo);
        Assert.Contains("Não encontrei o disco 7", texto);
        Assert.Contains("sonda ler", texto);
    }

    [Fact]
    public void Sonda_avaliar_le_a_superficie_inteira_e_sai_com_0()
    {
        var fonte = Fonte();
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(fonte), admin: true, "avaliar", "0");
        Assert.Equal(0, codigo);
        Assert.Contains("Hitachi HTS543216A7A384", texto);
        Assert.Contains("Autoteste do disco: não terminou", texto);   // o disco de teste recusa o autoteste
        Assert.Contains("Superfície lida por inteiro", texto);
        Assert.Contains("37 °C", texto);   // temperatura do Hitachi 160 de teste, lida durante o teste
        Assert.Contains("Tempo por bloco", texto);
        Assert.Contains("Regras versão", texto);   // o laudo, com o rodape das regras
        Assert.Contains("Avaliação gravada em", texto);
        Assert.DoesNotContain(Serie, texto);
        Assert.DoesNotContain("Exception", texto);
        Assert.Equal(10 * MiB - MiB, fonte.Leituras.Max(l => l.Posicao));

        // A captura leva a leitura de depois com a avaliacao; a serie fica no arquivo, como no "ler".
        var disco = Assert.Single(CapturaGravada().Discos);
        var avaliacao = Assert.IsType<ResultadoDaAvaliacao>(disco.Avaliacao);
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, avaliacao.Autoteste);
        Assert.True(avaliacao.Superficie!.Completa);
        Assert.False(avaliacao.DiscoTrocado);
        Assert.Equal(Serie, disco.Windows.Serie);
    }

    [Fact]
    public void Sonda_avaliar_sem_serie_grava_a_captura_sem_a_serie()
    {
        var (codigo, _) = Rodar(DiscoHitachi(), Fontes(Fonte()), admin: true, "avaliar", "0", "--sem-serie");
        Assert.Equal(0, codigo);
        Assert.DoesNotContain(Serie, File.ReadAllText(Assert.Single(Arquivos())));
    }

    [Fact]
    public void Sonda_avaliar_so_superficie_tambem_le_a_superficie()
    {
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(Fonte()), admin: true, "avaliar", "0", "--so-superficie");
        Assert.Equal(0, codigo);
        Assert.Contains("Superfície lida por inteiro", texto);
        Assert.Contains("Autoteste do disco: pulado", texto);
        Assert.Equal(ResultadoDoAutoteste.NaoRodou, Assert.Single(CapturaGravada().Discos).Avaliacao!.Autoteste);
    }

    [Fact]
    public void Sonda_avaliar_ate_para_no_percentual_e_nao_conta_como_completa()
    {
        var fonte = Fonte();
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(fonte), admin: true, "avaliar", "0", "--ate", "50");
        Assert.Equal(1, codigo);
        Assert.All(fonte.Leituras, l => Assert.True(l.Posicao < 5 * MiB, $"leu em {l.Posicao}"));
        Assert.Contains(fonte.Leituras, l => l.Posicao == 4 * MiB);
        Assert.Contains("--ate", texto);
        Assert.DoesNotContain("Superfície lida por inteiro", texto);
        var superficie = Assert.Single(CapturaGravada().Discos).Avaliacao!.Superficie!;
        Assert.Equal(FimDaSuperficie.Cancelada, superficie.Fim);
    }

    [Fact]
    public void Sonda_avaliar_com_bloco_com_erro_sai_com_1()
    {
        var fonte = Fonte().Com(3 * MiB, new Comportamento.Erro());
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(fonte), admin: true, "avaliar", "0");
        Assert.Equal(1, codigo);
        Assert.Contains("com erro: 1", texto);
    }

    [Fact]
    public void Sonda_avaliar_quando_o_disco_nao_abre_explica_guarda_o_resto_e_sai_com_1()
    {
        var fontes = new FabricaDeFontesFalsa(_ => throw new ErroDeLeitura("Superficie", 5,
            "Não foi possível abrir o disco 0. Feche o programa e abra de novo como administrador."));
        var (codigo, texto) = Rodar(DiscoHitachi(), fontes, admin: true, "avaliar", "0");
        Assert.Equal(1, codigo);
        Assert.Contains("Teste de superfície: não foi feito. Não foi possível abrir o disco 0", texto);
        Assert.DoesNotContain("interrompida", texto);
        Assert.DoesNotContain("Exception", texto);
        Assert.Contains("Regras versão", texto);   // o laudo sai com o que foi feito
        // A avaliacao nao e jogada fora: o autoteste e a comparacao ficam no arquivo, sem superficie.
        var avaliacao = Assert.Single(CapturaGravada().Discos).Avaliacao!;
        Assert.Null(avaliacao.Superficie);
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, avaliacao.Autoteste);
    }

    [Fact]
    public void Sonda_avaliar_com_erro_interno_na_superficie_avisa_guarda_e_sai_com_1()
    {
        var fonte = Fonte();
        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) throw new InvalidOperationException("falha simulada fora do contrato");
        };
        var (codigo, texto) = Rodar(DiscoHitachi(), Fontes(fonte), admin: true, "avaliar", "0");
        Assert.Equal(1, codigo);
        Assert.Contains("A avaliação terminou sem o teste de superfície por causa de um erro do próprio programa " +
            "(InvalidOperationException).", texto);
        Assert.DoesNotContain("interrompida", texto);
        Assert.Contains("Regras versão", texto);
        Assert.Null(Assert.Single(CapturaGravada().Discos).Avaliacao!.Superficie);
    }

    [Fact]
    public void Sonda_avaliar_disco_que_nao_responde_a_leitura_final_nao_diz_que_foi_trocado()
    {
        var sumiu = false;
        var fabrica = DiscoHitachi();
        fabrica.AoAbrir = _ =>
        {
            if (sumiu) throw new ErroDeLeitura("Abrir", 1167, "Falha simulada: o disco foi desconectado.");
        };
        var fonte = Fonte();
        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) sumiu = true;
        };

        var (codigo, texto) = Rodar(fabrica, Fontes(fonte), admin: true, "avaliar", "0");

        Assert.Equal(1, codigo);
        Assert.Contains("O disco parou de responder antes da leitura final, então não deu para comparar com a leitura " +
            "de antes.", texto);
        Assert.DoesNotContain("não é o mesmo", texto);
        Assert.Contains("Regras versão", texto);
        var disco = Assert.Single(CapturaGravada().Discos);
        Assert.True(disco.Avaliacao!.SemLeituraDeDepois);
        Assert.False(disco.Avaliacao.DiscoTrocado);
        Assert.NotNull(disco.Identify);   // a leitura de antes, que o disco respondeu
    }

    [Fact]
    public void Sonda_avaliar_aparelho_que_nao_e_disco_explica_e_sai_com_2()
    {
        var pendrive = new DescritorWindows(3, Barramento.Usb, "SanDisk", "Cruzer Blade", "", 8_002_732_032UL, true);
        var fontes = Fontes(Fonte());
        var (codigo, texto) = Rodar(new FabricaFalsa().ComDescritor(pendrive, CanalFalso.QueRecusa("sat12")), fontes,
            admin: true, "avaliar", "3");
        Assert.Equal(2, codigo);
        Assert.Contains("não é um disco", texto);
        Assert.Contains("sonda ler", texto);
        Assert.Empty(fontes.Abertos);
        Assert.Empty(Arquivos());
    }

    [Fact]
    public void Sonda_avaliar_com_saida_que_e_dispositivo_explica_o_uso()
    {
        var saida = new StringWriter();
        var codigo = Programa.Executar(["avaliar", "0", "--saida", @"\\.\PhysicalDrive0"], DiscoHitachi(), () => true, saida,
            _relogio, fontes: Fontes(Fonte()));
        Assert.Equal(2, codigo);
        Assert.Contains("não pode ser um dispositivo", saida.ToString());
    }

    [Fact]
    public void Sonda_avaliar_sem_temperatura_avisa_e_continua()
    {
        // NVMe cujo registro de saude traz temperatura 0 kelvin: o termometro a descarta e o teste roda sem vigia.
        var x15 = DiscoDeTeste.X15();
        var saude = Convert.FromHexString(x15.NvmeSaude!);
        saude[1] = saude[2] = 0;
        var canal = CanalFalso.Nvme("nvme", Convert.FromHexString(x15.NvmeIdentify!), saude);
        var fabrica = new FabricaFalsa().ComDescritor(x15.Windows with { Indice = 0 }, canal);
        var (codigo, texto) = Rodar(fabrica, Fontes(Fonte()), admin: true, "avaliar", "0");
        Assert.Equal(0, codigo);
        Assert.Contains("Superfície lida por inteiro", texto);
        Assert.Contains("não foi possível ler a temperatura", texto);
    }
}
