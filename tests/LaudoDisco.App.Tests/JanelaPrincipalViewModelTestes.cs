using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

public sealed class JanelaPrincipalViewModelTestes
{
    private sealed record Cenario(
        JanelaPrincipalViewModel Vm, ServicoDeLeituraFalso Servico, DialogosFalsos Dialogos, ArquivosFalsos Arquivos);

    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    private static Cenario Criar(ServicoDeLeituraFalso servico, TimeZoneInfo? fuso = null)
    {
        var dialogos = new DialogosFalsos();
        var arquivos = new ArquivosFalsos();
        return new(new JanelaPrincipalViewModel(servico, dialogos, arquivos, new RelogioFalso(Agora, fuso), null, new IdiomaDaJanelaFalso()), servico, dialogos, arquivos);
    }

    private static JanelaPrincipalViewModel Criar(Captura captura) => Criar(ServicoDeLeituraFalso.Devolvendo(captura)).Vm;

    private static Captura SemOsDiscos(Captura c, params string[] produtos) =>
        c with { Discos = c.Discos.Where(d => !produtos.Contains(d.Windows.Produto)).ToList() };

    [Fact]
    public async Task Ao_abrir_le_os_discos_e_escolhe_o_primeiro_que_e_disco()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        Assert.Equal(6, vm.Discos.Count);
        Assert.True(vm.DiscoEscolhido!.EhDisco);
        Assert.Equal("ST2000DM008-2UB102", vm.DiscoEscolhido.Modelo);
        Assert.StartsWith("Lido em ", vm.TextoDaOrigem);
        Assert.Equal("Lido em 08/12/2026 02:10", vm.TextoDaOrigem);
        Assert.False(vm.Ocupado);
        Assert.Null(vm.Faixa);
    }

    [Fact]
    public async Task Seagate_500_mostra_veredito_numeros_e_grupos()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        var d = vm.Discos.Single(x => x.Modelo == "ST500VT000-1DK142");
        Assert.Equal(Veredito.NaoUsar, d.Veredito);
        Assert.Equal("Não usar", d.TextoDoSelo);
        Assert.Equal("NÃO USAR para guardar dados nem vender", d.TextoDoVeredito);
        Assert.Equal("Erros incorrigíveis registrados: 4.149.", d.MotivoPrincipal);
        Assert.Equal(new[] { "8.138", "4.618", "33 °C", "64 °C" }, d.Numeros.Select(n => n.Valor));
        Assert.Equal(2, d.Defeito.Count);
        Assert.Empty(d.Uso);
        Assert.Equal(2, d.Trato.Count);
        Assert.Equal("Seagate 500 GB", d.NomeCurto);
    }

    [Fact]
    public async Task Disco_aprovado_mostra_numeros_e_nada_a_apontar()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        var d = vm.Discos.Single(x => x.Modelo == "ST2000DM008-2UB102");
        Assert.Equal("Pode usar", d.TextoDoSelo);
        Assert.Equal("Nenhum problema encontrado nos dados que o disco informa.", d.MotivoPrincipal);
        Assert.Equal(4, d.Numeros.Count);
        Assert.DoesNotContain(d.Numeros, n => n.Valor == "não informado");
        Assert.Empty(d.Defeito);
        Assert.Empty(d.Uso);
        // O item "para saber" do Seagate aparece no grupo dele sem virar motivo do veredito.
        Assert.Equal("Voos altos da cabeça de gravação: 566.", Assert.Single(d.Trato).Motivo);
    }

    [Fact]
    public async Task Nvme_troca_a_maxima_por_vida_usada()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        var d = vm.Discos.Single(x => x.Modelo == "X15 Lite SSD 512GB");
        Assert.Equal(["Horas ligado", "Vezes ligado", "Temperatura", "Vida usada"], d.Numeros.Select(n => n.Rotulo));
        Assert.Equal("17%", d.Numeros[3].Valor);
    }

    [Fact]
    public async Task WD_mostra_maxima_nao_informada()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-1.json"));
        await vm.InicializarAsync();
        var d = vm.Discos.Single(x => x.Modelo == "WDC WD2500BEVT-75ZCT2");
        Assert.Equal("não informado", d.Numeros[3].Valor);
    }

    [Fact]
    public async Task Aparelho_que_nao_e_disco_fica_na_lista_sem_veredito()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        var d = vm.Discos.Single(x => x.Modelo == "BR25 UDISK");
        Assert.False(d.EhDisco);
        Assert.Null(d.Veredito);
        Assert.Equal("Sem disco reconhecido", d.MotivoCurto);
    }

    [Fact]
    public async Task Durante_a_leitura_fica_ocupado_e_os_comandos_dizem_por_que()
    {
        var c = Criar(ServicoDeLeituraFalso.RelatandoDepoisPendente(["Lendo ST2000DM008-2UB102…"], out var pendente));
        var leitura = c.Vm.InicializarAsync();

        Assert.True(c.Vm.Ocupado);
        Assert.Equal("Lendo ST2000DM008-2UB102…", c.Vm.Andamento);
        Assert.False(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.False(c.Vm.AbrirCommand.CanExecute(null));
        Assert.Equal("Aguarde a leitura terminar.", c.Vm.LerDeNovoDisabledReason);
        Assert.Equal("Aguarde a leitura terminar.", c.Vm.AbrirDisabledReason);
        Assert.Equal("", c.Vm.TextoDaListaVazia);

        pendente.SetResult(CapturaDeTeste.Carregar("rodada-1.json"));
        await leitura;

        Assert.False(c.Vm.Ocupado);
        Assert.Equal("", c.Vm.Andamento);
        Assert.True(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.Equal("", c.Vm.LerDeNovoDisabledReason);
        Assert.Equal(5, c.Vm.Discos.Count);
    }

    [Fact]
    public async Task Falha_na_leitura_mostra_erro_e_mantem_a_lista_anterior()
    {
        var fila = new Queue<Func<Task<Captura>>>(
        [
            () => Task.FromResult(CapturaDeTeste.Carregar("rodada-3.json")),
            () => Task.FromException<Captura>(new InvalidOperationException("quebrou-de-verdade")),
        ]);
        var dialogos = new DialogosFalsos();
        var vm = new JanelaPrincipalViewModel(new ServicoEmFila(fila), dialogos, new ArquivosFalsos(), new RelogioFalso(Agora), null, new IdiomaDaJanelaFalso());
        await vm.InicializarAsync();
        var antes = vm.Discos;

        await vm.LerDeNovoCommand.ExecuteAsync(null);

        var erro = Assert.Single(dialogos.Erros);
        Assert.Equal("Não foi possível ler os discos.", erro.What);
        Assert.Contains("quebrou-de-verdade", erro.Details);
        Assert.DoesNotContain("quebrou-de-verdade", erro.Do);
        Assert.Same(antes, vm.Discos);
        Assert.False(vm.Ocupado);
        Assert.Equal("", vm.Andamento);
    }

    [Fact]
    public async Task Falha_na_primeira_leitura_deixa_a_lista_vazia_dizendo_o_que_fazer()
    {
        var c = Criar(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        await c.Vm.InicializarAsync();
        Assert.Single(c.Dialogos.Erros);
        Assert.Empty(c.Vm.Discos);
        Assert.Equal("Os discos não foram lidos. Clique em Atualizar lista.", c.Vm.TextoDaListaVazia);
    }

    [Fact]
    public async Task Ler_de_novo_mantem_o_disco_escolhido_quando_ele_ainda_existe()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        vm.DiscoEscolhido = vm.Discos.Single(d => d.Modelo == "ST500VT000-1DK142");

        await vm.LerDeNovoCommand.ExecuteAsync(null);

        Assert.Equal("ST500VT000-1DK142", vm.DiscoEscolhido!.Modelo);
        Assert.Contains(vm.DiscoEscolhido, vm.Discos);
    }

    [Fact]
    public async Task Ler_de_novo_quando_o_disco_escolhido_sumiu_escolhe_outro_sem_falhar()
    {
        var original = CapturaDeTeste.Carregar("rodada-3.json");
        var fila = new Queue<Func<Task<Captura>>>(
        [
            () => Task.FromResult(original),
            () => Task.FromResult(original with { Discos = original.Discos.Where(d => d.Windows.Indice != 4).ToList() }),
        ]);
        var vm = new JanelaPrincipalViewModel(new ServicoEmFila(fila), new DialogosFalsos(), new ArquivosFalsos(), new RelogioFalso(Agora), null, new IdiomaDaJanelaFalso());
        await vm.InicializarAsync();
        vm.DiscoEscolhido = vm.Discos.Single(d => d.Modelo == "ST500VT000-1DK142");

        await vm.LerDeNovoCommand.ExecuteAsync(null);

        Assert.Equal(5, vm.Discos.Count);
        Assert.Equal("ST2000DM008-2UB102", vm.DiscoEscolhido!.Modelo);
    }

    [Fact]
    public async Task Nenhum_disco_mostra_o_texto_da_lista_vazia()
    {
        var vm = Criar(Captura.Nova("teste", Agora, []));
        Assert.Equal("", vm.TextoDaListaVazia);   // antes da primeira leitura nada e dito
        await vm.InicializarAsync();
        Assert.Empty(vm.Discos);
        Assert.Null(vm.DiscoEscolhido);
        Assert.Equal("Nenhum disco encontrado. Confira se o disco está conectado e clique em Atualizar lista.", vm.TextoDaListaVazia);
    }

    [Fact]
    public async Task So_aparelhos_que_nao_sao_disco_escolhe_o_primeiro_da_lista()
    {
        var c = CapturaDeTeste.Carregar("rodada-3.json");
        var vm = Criar(c with { Discos = c.Discos.Where(d => d.Windows.Removivel).ToList() });
        await vm.InicializarAsync();
        Assert.False(vm.DiscoEscolhido!.EhDisco);
        Assert.Same(vm.Discos[0], vm.DiscoEscolhido);
    }

    [Fact]
    public async Task Cada_comando_principal_tem_motivo_coerente_com_o_CanExecute()
    {
        void Confere(JanelaPrincipalViewModel vm)
        {
            Assert.Equal(vm.LerDeNovoCommand.CanExecute(null), vm.LerDeNovoDisabledReason == "");
            Assert.Equal(vm.AbrirCommand.CanExecute(null), vm.AbrirDisabledReason == "");
            Assert.Equal(vm.SalvarCommand.CanExecute(null), vm.SalvarDisabledReason == "");
            Assert.Equal(vm.MostrarItensCommand.CanExecute(null), vm.MostrarItensDisabledReason == "");
            Assert.Equal(vm.AvaliarCommand.CanExecute(null), vm.AvaliarDisabledReason == "");
        }

        // 1) antes de ler
        var c = Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        Confere(c.Vm);
        Assert.Equal("Não há leitura para salvar.", c.Vm.SalvarDisabledReason);
        Assert.Equal("Não há disco para mostrar.", c.Vm.MostrarItensDisabledReason);

        // 2) lendo
        var leitura = c.Vm.InicializarAsync();
        Confere(c.Vm);
        Assert.Equal("Aguarde a leitura terminar.", c.Vm.SalvarDisabledReason);

        // 3) lido, com um disco escolhido
        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        Confere(c.Vm);
        Assert.True(c.Vm.SalvarCommand.CanExecute(null));
        Assert.True(c.Vm.MostrarItensCommand.CanExecute(null));

        // 4) um aparelho que nao e disco escolhido: so tem o que mostrar se a leitura gravou erros dele
        foreach (var aparelho in c.Vm.Discos.Where(d => !d.EhDisco))
        {
            c.Vm.DiscoEscolhido = aparelho;
            Confere(c.Vm);
            Assert.Equal(aparelho.TemDetalhesDaLeitura, c.Vm.MostrarItensCommand.CanExecute(null));
        }
    }

    [Fact]
    public async Task Os_motivos_avisam_a_tela_quando_mudam()
    {
        var c = Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var mudou = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => mudou.Add(e.PropertyName);
        var leitura = c.Vm.InicializarAsync();
        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        Assert.Contains(nameof(c.Vm.LerDeNovoDisabledReason), mudou);
        Assert.Contains(nameof(c.Vm.AbrirDisabledReason), mudou);
        Assert.Contains(nameof(c.Vm.SalvarDisabledReason), mudou);
        Assert.Contains(nameof(c.Vm.MostrarItensDisabledReason), mudou);
        Assert.Contains(nameof(c.Vm.AvaliarDisabledReason), mudou);
        Assert.Contains(nameof(c.Vm.TextoDaListaVazia), mudou);
    }

    [Fact]
    public async Task O_ponto_de_interrogacao_abre_a_explicacao_do_achado()
    {
        var c = Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json")));
        await c.Vm.InicializarAsync();
        var seagate = c.Vm.Discos.Single(x => x.Modelo == "ST500VT000-1DK142");

        Assert.True(c.Vm.MostrarAjudaCommand.CanExecute(seagate.Defeito[0].Explicacao));
        c.Vm.MostrarAjudaCommand.Execute(seagate.Defeito[0].Explicacao);

        Assert.Equal("Erros incorrigíveis registrados", Assert.Single(c.Dialogos.Ajudas).Titulo);
        Assert.False(c.Vm.MostrarAjudaCommand.CanExecute(null));
    }

    [Fact]
    public async Task Ver_todos_os_itens_entrega_o_disco_escolhido()
    {
        var c = Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json")));
        await c.Vm.InicializarAsync();
        c.Vm.MostrarItensCommand.Execute(null);
        Assert.Same(c.Vm.DiscoEscolhido, Assert.Single(c.Dialogos.Itens));
    }

    [Fact]
    public async Task Fechar_a_janela_durante_a_leitura_cancela_o_token()
    {
        var c = Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var leitura = c.Vm.InicializarAsync();
        Assert.False(c.Servico.UltimoToken.IsCancellationRequested);

        c.Vm.CancelarLeitura();

        Assert.True(c.Servico.UltimoToken.IsCancellationRequested);
        pendente.SetCanceled(c.Servico.UltimoToken);
        await leitura;
        Assert.False(c.Vm.Ocupado);
        Assert.Empty(c.Dialogos.Erros);   // cancelar nao e erro
    }

    [Fact]
    public async Task Cancelar_sem_leitura_em_andamento_nao_faz_nada()
    {
        var vm = Criar(CapturaDeTeste.Carregar("rodada-3.json"));
        await vm.InicializarAsync();
        Assert.Null(Record.Exception(vm.CancelarLeitura));
    }

    /// <summary>Entrega uma resposta diferente a cada leitura, na ordem.</summary>
    private sealed class ServicoEmFila(Queue<Func<Task<Captura>>> fila) : LaudoDisco.App.Services.IServicoDeLeitura
    {
        public async Task<LaudoDisco.App.Services.LeituraFeita> LerAsync(IProgress<string> andamento, CancellationToken ct) =>
            new(await fila.Dequeue()(), ArquivoGuardado: true);
    }
}
