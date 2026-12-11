using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// A marca de avaliacao no cartao do disco, o aviso de nao desconectar e a lista que se atualiza sozinha quando um disco
/// entra ou sai (sem reler no meio de uma avaliacao e sem apagar o resultado de uma avaliacao feita).
/// </summary>
public sealed partial class AvaliacaoViewModelTestes
{
    /// <summary>Como <see cref="ProntaAsync"/>, sem a espera depois do aviso do Windows.</summary>
    private static async Task<Cenas.Cena> ProntaSemEsperaAsync()
    {
        var c = await ProntaAsync();
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        return c;
    }

    [Fact]
    public async Task O_cartao_do_disco_mostra_a_avaliacao_em_andamento_com_o_percentual()
    {
        var c = await ProntaAsync();
        var disco = c.Vm.DiscoEscolhido!;
        var outro = c.Vm.Discos.First(d => !ReferenceEquals(d, disco));
        Assert.Equal("", disco.MarcaDaAvaliacao);
        Assert.False(disco.EmAvaliacao);
        Assert.True(disco.MostrarSelo);
        var mudou = new List<string?>();
        disco.PropertyChanged += (_, e) => mudou.Add(e.PropertyName);

        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);

        Assert.Equal("Avaliação completa em andamento", disco.MarcaDaAvaliacao);
        Assert.True(disco.EmAvaliacao);
        Assert.False(disco.MostrarSelo);
        Assert.EndsWith(", Avaliação completa em andamento", disco.TextoParaLeitorDeTela);
        Assert.Contains(nameof(DiscoViewModel.MarcaDaAvaliacao), mudou);
        Assert.Contains(nameof(DiscoViewModel.MostrarSelo), mudou);
        Assert.Contains(nameof(DiscoViewModel.TextoParaLeitorDeTela), mudou);
        Assert.Equal("", outro.MarcaDaAvaliacao);   // so o disco em avaliacao leva a marca

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37)));
        Assert.Equal("Avaliação completa em andamento · 37%", disco.MarcaDaAvaliacao);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
        Assert.Equal("", disco.MarcaDaAvaliacao);
        Assert.All(c.Vm.Discos, d => Assert.False(d.EmAvaliacao));
        Assert.True(c.Vm.DiscoEscolhido!.MostrarSelo);
    }

    [Fact]
    public async Task A_marca_sai_do_cartao_quando_a_avaliacao_falha()
    {
        var c = await ProntaAsync();
        var disco = c.Vm.DiscoEscolhido!;
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        Assert.True(disco.EmAvaliacao);

        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null));
        await clique;

        Assert.False(disco.EmAvaliacao);
        Assert.True(disco.MostrarSelo);
    }

    [Fact]
    public void A_pergunta_e_o_painel_avisam_para_nao_retirar_o_disco_nem_fechar_o_programa()
    {
        Assert.Contains("Enquanto a avaliação roda, não retire o disco e não feche o programa. Se o disco for retirado, "
            + "a avaliação para e precisa ser feita de novo.", Strings.Avaliacao_Confirmar);
        Assert.Equal("Não retire o disco nem feche o programa enquanto a avaliação roda. Para parar, clique em Cancelar.",
            Strings.Avaliacao_DeixeRodar);
    }

    [Fact]
    public async Task Quando_um_disco_entra_ou_sai_a_lista_e_lida_de_novo_sozinha()
    {
        var c = await ProntaSemEsperaAsync();
        var lista = c.Vm.Discos;
        Assert.Equal(1, c.Servico.Chamadas);

        await c.Vm.DiscosMudaramAsync();

        Assert.Equal(2, c.Servico.Chamadas);
        Assert.NotSame(lista, c.Vm.Discos);
        Assert.Equal(Seagate2Tb, c.Vm.DiscoEscolhido!.Modelo);   // a escolha continua
        Assert.False(c.Vm.Ocupado);
        Assert.Empty(c.Dialogos.Erros);
    }

    [Fact]
    public async Task Uma_rajada_de_avisos_le_a_lista_uma_vez_so()
    {
        var c = await ProntaAsync();
        c.Vm.EsperaDaMudanca = TimeSpan.FromMilliseconds(50);

        await Task.WhenAll(c.Vm.DiscosMudaramAsync(), c.Vm.DiscosMudaramAsync(), c.Vm.DiscosMudaramAsync());

        Assert.Equal(2, c.Servico.Chamadas);
    }

    [Fact]
    public async Task Durante_a_avaliacao_a_lista_espera_e_se_atualiza_no_fim_sem_apagar_o_resultado()
    {
        var c = await ProntaSemEsperaAsync();
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        var lista = c.Vm.Discos;

        await c.Vm.DiscosMudaramAsync();
        Assert.Equal(1, c.Servico.Chamadas);   // nada e relido no meio da avaliacao
        Assert.Same(lista, c.Vm.Discos);
        Assert.NotNull(c.Vm.Avaliacao);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;

        Assert.Equal(2, c.Servico.Chamadas);   // terminou: agora sim
        Assert.Equal("Avaliação concluída.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Sucesso, c.Vm.TipoDaFaixa);
        var avaliado = c.Vm.DiscoEscolhido!;
        Assert.Equal(Seagate2Tb, avaliado.Modelo);
        Assert.NotNull(avaliado.Capturado!.Avaliacao);
        Assert.True(avaliado.TemSuperficie);
        Assert.All(c.Vm.Discos.Where(d => !ReferenceEquals(d, avaliado)), d => Assert.Null(d.Capturado?.Avaliacao));
    }

    [Fact]
    public async Task Atualizar_a_lista_pelo_botao_mantem_a_avaliacao_feita_do_disco_que_continua_conectado()
    {
        var c = await ProntaAsync();
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
        var rodape = c.Vm.DiscoEscolhido!.Rodape;

        await c.Vm.LerDeNovoCommand.ExecuteAsync(null);

        var avaliado = c.Vm.DiscoEscolhido!;
        Assert.NotNull(avaliado.Capturado!.Avaliacao);
        Assert.True(avaliado.TemSuperficie);
        Assert.Equal(rodape, avaliado.Rodape);
        // E o "Salvar leitura" grava a avaliacao junto.
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\saida.json";
        c.Vm.SalvarCommand.Execute(null);
        Assert.Contains("\"avaliacao\"", c.Arquivos.Gravados[@"C:\teste\saida.json"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_avaliacao_feita_nao_passa_para_outro_disco()
    {
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var semOAvaliado = captura with { Discos = captura.Discos.Where(d => d.Windows.Produto != Seagate2Tb).ToList() };
        var respostas = new Queue<LaudoDisco.Core.Capturas.Captura>([captura, semOAvaliado]);
        var c = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out _));
        // Leitura 1: todos os discos; leitura 2: o disco avaliado foi removido.
        var servico = new ServicoEmFila(respostas);
        var vm = new JanelaPrincipalViewModel(servico, c.Dialogos, c.Arquivos, new RelogioFalso(Cenas.Agora), c.Avaliacao, c.Idioma)
        {
            EsperaDaMudanca = TimeSpan.Zero,
        };
        await vm.InicializarAsync();
        Cenas.Escolher(vm, Seagate2Tb);
        var clique = vm.AvaliarCommand.ExecuteAsync(null);
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;

        await vm.DiscosMudaramAsync();

        Assert.DoesNotContain(vm.Discos, d => d.Modelo == Seagate2Tb);
        Assert.All(vm.Discos, d => Assert.Null(d.Capturado?.Avaliacao));
    }

    [Fact]
    public async Task Com_um_arquivo_aberto_a_lista_nao_troca_sozinha()
    {
        var c = Cenas.ComRelatorio("hd2.txt");
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        var lista = c.Vm.Discos;
        var chamadas = c.Servico.Chamadas;

        await c.Vm.DiscosMudaramAsync();

        Assert.Equal(chamadas, c.Servico.Chamadas);
        Assert.Same(lista, c.Vm.Discos);
        Assert.True(c.Vm.VendoArquivo);
    }

    [Fact]
    public async Task Se_a_leitura_automatica_falha_a_lista_fica_e_uma_faixa_ensina_o_botao()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.DevolvendoEDepoisLancando(
            CapturaDeTeste.Carregar("rodada-3.json"), new InvalidOperationException("falhou")));
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        await c.Vm.InicializarAsync();
        var lista = c.Vm.Discos;

        await c.Vm.DiscosMudaramAsync();

        Assert.Same(lista, c.Vm.Discos);
        Assert.Empty(c.Dialogos.Erros);   // ninguem pediu a leitura: sem janela de erro
        Assert.Equal("Um disco foi conectado ou removido, mas a lista não pôde ser atualizada sozinha. Clique em Atualizar lista.",
            c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        Assert.False(c.Vm.Ocupado);
    }

    [Fact]
    public async Task Um_aviso_que_chega_durante_uma_leitura_faz_ler_de_novo_quando_ela_termina()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        c.Vm.EsperaDaMudanca = TimeSpan.Zero;
        var primeira = c.Vm.InicializarAsync();
        Assert.True(c.Vm.Ocupado);

        await c.Vm.DiscosMudaramAsync();
        Assert.Equal(1, c.Servico.Chamadas);

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await primeira;
        Assert.Equal(2, c.Servico.Chamadas);
    }

    [Theory]
    [InlineData(0x0219, 0x8000, 5, true)]    // disco conectado
    [InlineData(0x0219, 0x8004, 5, true)]    // disco removido
    [InlineData(0x0219, 0x8000, 2, false)]   // volume montado (letra de unidade): nao e o disco
    [InlineData(0x0219, 0x0007, null, false)] // mudanca generica de aparelhos (mouse, teclado...)
    [InlineData(0x0219, 0x8003, 5, false)]   // remocao ainda pendente
    [InlineData(0x0010, 0x8000, 5, false)]   // outra mensagem
    public void So_disco_que_entra_ou_sai_conta_como_mudanca(int mensagem, int evento, int? tipo, bool esperado) =>
        Assert.Equal(esperado, AvisoDeDiscos.EhMudancaDeDisco(mensagem, evento, tipo));

    /// <summary>
    /// A janela recebe centenas de mensagens (mouse, teclado, tamanho) cujo ultimo parametro e um numero, nao um
    /// endereco. Ler esse numero como endereco fechou o programa em 08/12/2026 (AccessViolationException).
    /// </summary>
    [Theory]
    [InlineData(0x0219, 0x8000, 0x1000, true)]    // disco conectado: traz os dados do aparelho
    [InlineData(0x0219, 0x8004, 0x1000, true)]    // disco removido
    [InlineData(0x0219, 0x8000, 0, false)]        // aviso sem dados
    [InlineData(0x0219, 0x0007, 0x1000, false)]   // mudanca generica: o parametro nao e um endereco
    [InlineData(0x0200, 0x0000, 0x00C80064, false)] // movimento do mouse: o parametro e a posicao
    [InlineData(0x0005, 0x8000, 0x02580320, false)] // tamanho da janela, mesmo com o primeiro parametro igual
    public void So_le_os_dados_do_aparelho_no_aviso_de_que_ele_chegou_ou_saiu(int mensagem, int evento, int dados, bool esperado) =>
        Assert.Equal(esperado, AvisoDeDiscos.TrazAparelho(mensagem, evento, dados));

    /// <summary>Servico de leitura que devolve as capturas da fila, uma por leitura.</summary>
    private sealed class ServicoEmFila(Queue<LaudoDisco.Core.Capturas.Captura> respostas) : IServicoDeLeitura
    {
        public Task<LeituraFeita> LerAsync(IProgress<string> andamento, CancellationToken ct) =>
            Task.FromResult(new LeituraFeita(respostas.Dequeue(), ArquivoGuardado: true));
    }
}
