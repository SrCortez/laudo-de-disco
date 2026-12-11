using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

public sealed class ServicoDeLeituraTestes : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "laudodisco-servico-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_pasta, true); } catch (IOException) { }
    }

    private sealed class Mensagens : IProgress<string>
    {
        public List<string> Lista { get; } = [];
        public void Report(string value) => Lista.Add(value);
    }

    private sealed class Progresso(Action<string> aoRelatar) : IProgress<string>
    {
        public void Report(string value) => aoRelatar(value);
    }

    private static FabricaFalsa Fabrica() =>
        new FabricaFalsa().ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"));

    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Le_os_discos_em_segundo_plano_relata_o_andamento_e_grava_o_arquivo()
    {
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta);
        var mensagens = new Mensagens();

        var leitura = await servico.LerAsync(mensagens, CancellationToken.None);

        Assert.Single(leitura.Captura.Discos);
        Assert.True(leitura.ArquivoGuardado);
        Assert.Equal(["Lendo Hitachi HTS543216A7A384…"], mensagens.Lista);
        var arquivo = Assert.Single(Directory.GetFiles(_pasta));
        Assert.EndsWith(".json", arquivo);
        Assert.StartsWith("captura-", Path.GetFileName(arquivo));
        Assert.Single(Captura.DeJson(File.ReadAllText(arquivo)).Discos);
        Assert.Empty(Directory.GetFiles(_pasta, "*.gravando"));
    }

    [Fact]
    public void Dentro_da_janela_o_andamento_volta_para_a_thread_da_tela() => Ui.Run(async () =>
    {
        var thread = Environment.CurrentManagedThreadId;
        var threads = new List<int>();
        var andamento = new Progresso(_ => threads.Add(Environment.CurrentManagedThreadId));
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta);

        await servico.LerAsync(andamento, CancellationToken.None);
        await Ui.Settle();

        Assert.Equal([thread], threads);   // um disco, um aviso, na thread da tela e nao na da leitura
    });

    [Fact]
    public async Task Nunca_sobrescreve_uma_leitura_anterior()
    {
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta);
        await servico.LerAsync(new Mensagens(), CancellationToken.None);
        var primeiro = Directory.GetFiles(_pasta).Single();
        var texto = File.ReadAllText(primeiro);

        await servico.LerAsync(new Mensagens(), CancellationToken.None);

        Assert.Equal(2, Directory.GetFiles(_pasta).Length);
        Assert.Equal(texto, File.ReadAllText(primeiro));
        Assert.Contains(Directory.GetFiles(_pasta), f => f.EndsWith("-2.json", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cancelado_antes_de_comecar_um_disco_nao_le_o_disco_e_deixa_o_que_ja_foi_lido()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"))
            .ComDisco(1, Barramento.Sata, CanalFalso.Hitachi160("ata"));
        using var cancelamento = new CancellationTokenSource();
        var abertos = new List<int>();
        fabrica.AoAbrir = d =>
        {
            abertos.Add(d.Indice);
            cancelamento.Cancel();   // o usuario fecha a janela com o primeiro disco em leitura
        };
        var servico = new ServicoDeLeitura(fabrica, new RelogioFalso(Agora), _pasta);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servico.LerAsync(new Mensagens(), cancelamento.Token));

        Assert.Equal([0], abertos);   // o disco em andamento terminou; o seguinte nem comecou
        var arquivo = Assert.Single(Directory.GetFiles(_pasta));
        Assert.Single(Captura.DeJson(File.ReadAllText(arquivo)).Discos);
    }

    [Fact]
    public async Task Cancelado_antes_do_primeiro_disco_nao_deixa_arquivo_vazio()
    {
        using var cancelamento = new CancellationTokenSource();
        await cancelamento.CancelAsync();   // o usuario fecha a janela antes de o primeiro disco comecar
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servico.LerAsync(new Mensagens(), cancelamento.Token));

        Assert.Empty(Directory.GetFiles(_pasta));
    }

    [Fact]
    public async Task Sem_permissao_de_administrador_nao_grava_leitura_em_Documentos_e_nao_avisa_de_arquivo_nao_guardado()
    {
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta, comPermissao: () => false);

        var leitura = await servico.LerAsync(new Mensagens(), CancellationToken.None);

        Assert.Single(leitura.Captura.Discos);   // a janela ainda mostra o resultado (disco nao lido, com o motivo)
        Assert.False(Directory.Exists(_pasta));   // nem a pasta, nem arquivo vazio, nem arquivo inutil
        Assert.True(leitura.ArquivoGuardado);     // nao havia o que guardar: o aviso de "nao guardou" seria falso
    }

    [Fact]
    public async Task Pasta_que_nao_pode_ser_criada_nao_derruba_a_leitura()
    {
        Directory.CreateDirectory(_pasta);
        var bloqueio = Path.Combine(_pasta, "arquivo");
        File.WriteAllText(bloqueio, "nao e pasta");
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), Path.Combine(bloqueio, "capturas"));

        var leitura = await servico.LerAsync(new Mensagens(), CancellationToken.None);

        Assert.Single(leitura.Captura.Discos);
        Assert.False(leitura.ArquivoGuardado);   // a janela avisa numa faixa
    }

    [Fact]
    public async Task Arquivo_que_nao_pode_ser_gravado_e_avisado_no_resultado()
    {
        var fabrica = Fabrica();
        fabrica.AoAbrir = _ =>
        {
            foreach (var reservado in Directory.GetFiles(_pasta, "*.json")) File.SetAttributes(reservado, FileAttributes.ReadOnly);
        };
        var servico = new ServicoDeLeitura(fabrica, new RelogioFalso(Agora), _pasta);
        try
        {
            var leitura = await servico.LerAsync(new Mensagens(), CancellationToken.None);
            Assert.Single(leitura.Captura.Discos);
            Assert.False(leitura.ArquivoGuardado);
            Assert.Empty(Directory.GetFiles(_pasta, "*.gravando"));
        }
        finally
        {
            foreach (var reservado in Directory.GetFiles(_pasta)) File.SetAttributes(reservado, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task Se_so_a_ultima_regravacao_falha_o_arquivo_com_o_primeiro_disco_conta_como_guardado()
    {
        var fabrica = new FabricaFalsa()
            .ComDisco(0, Barramento.Sata, CanalFalso.Hitachi160("ata"))
            .ComDisco(1, Barramento.Sata, CanalFalso.Hitachi160("ata"));
        fabrica.AoAbrir = d =>
        {
            // O arquivo ja guarda o disco 0; do disco 1 em diante nenhuma regravacao consegue trocar o arquivo.
            if (d.Indice != 1) return;
            foreach (var reservado in Directory.GetFiles(_pasta, "*.json")) File.SetAttributes(reservado, FileAttributes.ReadOnly);
        };
        var servico = new ServicoDeLeitura(fabrica, new RelogioFalso(Agora), _pasta);
        try
        {
            var leitura = await servico.LerAsync(new Mensagens(), CancellationToken.None);

            Assert.Equal(2, leitura.Captura.Discos.Count);
            Assert.True(leitura.ArquivoGuardado);   // a janela so avisa quando nenhuma gravacao deu certo
        }
        finally
        {
            foreach (var reservado in Directory.GetFiles(_pasta)) File.SetAttributes(reservado, FileAttributes.Normal);
        }
    }

    [Fact]
    public async Task A_janela_e_a_sonda_no_mesmo_segundo_nao_gravam_no_mesmo_arquivo()
    {
        // A sonda reservou o nome deste segundo um instante antes (o arquivo dela ainda esta vazio).
        var daSonda = ArquivoDeCaptura.Reservar(_pasta, new RelogioFalso(Agora).GetLocalNow());
        var servico = new ServicoDeLeitura(Fabrica(), new RelogioFalso(Agora), _pasta);

        await servico.LerAsync(new Mensagens(), CancellationToken.None);

        Assert.Equal(0, new FileInfo(daSonda.Caminho).Length);
        Assert.Equal(2, Directory.GetFiles(_pasta).Length);
    }

    [Fact]
    public async Task O_andamento_nunca_mostra_a_serie_que_o_Windows_pos_no_nome()
    {
        var fabrica = new FabricaFalsa().ComDescritor(
            new DescritorWindows(0, Barramento.Usb, "Generic", "USB Disk SERIE-FALSA-99", "SERIE-FALSA-99", 0, false),
            CanalFalso.Hitachi160("sat12"));
        var mensagens = new Mensagens();

        await new ServicoDeLeitura(fabrica, new RelogioFalso(Agora), _pasta).LerAsync(mensagens, CancellationToken.None);

        Assert.Equal(["Lendo Generic USB Disk…"], mensagens.Lista);
    }

    [Fact]
    public void A_pasta_padrao_e_a_da_sonda_em_Documentos()
    {
        var esperado = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LaudoDisco", "capturas");
        Assert.Equal(esperado, ServicoDeLeitura.PastaPadrao());
    }
}
