using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// O estado da janela que a revisao final pediu: o aviso de que a lista e de um arquivo (que nao some com outra faixa), o
/// arquivo corrompido, o cabecalho do relatorio convertido, o aviso de leitura sem arquivo guardado, a lista vazia e o
/// disco que nao pode ser mostrado.
/// </summary>
public sealed class JanelaEstadoTestes
{
    private static string Relatorio(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", nome));
    private static string CapturaJson(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", nome));

    private static void PreparaAbrir(Cenas.Cena c, string caminho, string texto)
    {
        c.Dialogos.ArquivoParaAbrir = caminho;
        c.Arquivos.Textos[caminho] = texto;
    }

    private static Cenas.Cena ComArquivoAberto(ServicoDeLeituraFalso servico)
    {
        var c = Cenas.Criar(servico);
        PreparaAbrir(c, @"C:\teste\rodada-1.json", CapturaJson("rodada-1.json"));
        c.Vm.AbrirCommand.Execute(null);
        return c;
    }

    // ---- "voce esta vendo um arquivo": estado proprio, calculado do que esta na tela ----

    [Fact]
    public async Task Abrir_um_arquivo_liga_o_aviso_de_arquivo_sem_usar_a_faixa()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Assert.False(c.Vm.VendoArquivo);
        Assert.Equal("", c.Vm.TextoDoAvisoDeArquivo);

        PreparaAbrir(c, @"C:\teste\rodada-1.json", CapturaJson("rodada-1.json"));
        c.Vm.AbrirCommand.Execute(null);

        Assert.True(c.Vm.VendoArquivo);
        Assert.Equal("Você está vendo um arquivo, não os discos deste computador. Clique em Atualizar lista para voltar.",
            c.Vm.TextoDoAvisoDeArquivo);
        Assert.Null(c.Vm.Faixa);
        Assert.Null(c.Vm.TipoDaFaixa);
    }

    [Fact]
    public async Task Leitura_que_falha_depois_de_abrir_mantem_o_aviso_e_os_discos_do_arquivo()
    {
        var c = ComArquivoAberto(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        var doArquivo = c.Vm.Discos;

        await c.Vm.LerDeNovoCommand.ExecuteAsync(null);

        Assert.Single(c.Dialogos.Erros);
        Assert.True(c.Vm.VendoArquivo);
        Assert.Equal(Strings.Abrir_VendoArquivo, c.Vm.TextoDoAvisoDeArquivo);
        Assert.Same(doArquivo, c.Vm.Discos);
        Assert.StartsWith("Arquivo: rodada-1.json", c.Vm.TextoDaOrigem);
    }

    [Fact]
    public void Salvar_vendo_um_arquivo_mostra_o_aviso_e_a_faixa_de_sucesso()
    {
        var c = ComArquivoAberto(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\copia.json";

        c.Vm.SalvarCommand.Execute(null);

        Assert.True(c.Vm.VendoArquivo);
        Assert.Equal(TipoDeFaixa.Sucesso, c.Vm.TipoDaFaixa);
        Assert.Equal(@"Leitura salva em C:\teste\copia.json.", c.Vm.Faixa);
    }

    [Fact]
    public void Segundo_abrir_que_falha_mantem_o_aviso_de_arquivo_e_mostra_o_erro()
    {
        var c = ComArquivoAberto(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        var doArquivo = c.Vm.Discos;
        PreparaAbrir(c, @"C:\teste\oi.txt", "oi");

        c.Vm.AbrirCommand.Execute(null);

        Assert.True(c.Vm.VendoArquivo);
        Assert.Same(doArquivo, c.Vm.Discos);
        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.StartsWith(Strings.Abrir_NaoEhLeitura, c.Vm.Faixa);
    }

    [Fact]
    public async Task Ler_de_novo_que_troca_a_lista_tira_o_aviso_de_arquivo_e_avisa_a_tela()
    {
        var c = ComArquivoAberto(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json")));
        var mudou = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => mudou.Add(e.PropertyName);

        await c.Vm.LerDeNovoCommand.ExecuteAsync(null);

        Assert.False(c.Vm.VendoArquivo);
        Assert.Equal("", c.Vm.TextoDoAvisoDeArquivo);
        Assert.Contains(nameof(c.Vm.VendoArquivo), mudou);
        Assert.Contains(nameof(c.Vm.TextoDoAvisoDeArquivo), mudou);
    }

    // ---- arquivo que nao abre ----

    [Theory]
    [InlineData(true)]    // JSON cortado no meio
    [InlineData(false)]   // JSON inteiro, mas sem o que uma leitura precisa (o Core diz o campo que falta)
    public async Task Leitura_corrompida_diz_so_que_esta_corrompida_e_o_que_fazer(bool cortada)
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        var antes = c.Vm.Discos;
        var json = cortada ? CapturaJson("rodada-1.json")[..2000] : "{\"programa\":\"x\",\"discos\":[{}]}";
        PreparaAbrir(c, @"C:\teste\leitura.json", json);

        c.Vm.AbrirCommand.Execute(null);

        Assert.Same(antes, c.Vm.Discos);
        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.Equal(
            "Este arquivo de leitura está corrompido ou incompleto. Faça a leitura de novo ou peça o arquivo de novo a " +
            "quem mandou.", c.Vm.Faixa);
        Assert.False(c.Vm.VendoArquivo);
    }

    [Fact]
    public async Task Arquivo_que_o_Windows_nao_deixa_ler_diz_o_que_fazer()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        PreparaAbrir(c, @"C:\teste\leitura.json", "{}");
        c.Arquivos.FalhaAoLer = new UnauthorizedAccessException("Access denied");

        c.Vm.AbrirCommand.Execute(null);

        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.Equal(Strings.Abrir_NaoAbriuArquivo + " " + Strings.Error_DoNoPermission, c.Vm.Faixa);
        Assert.DoesNotContain("Access denied", c.Vm.Faixa);
    }

    // ---- cabecalho ----

    [Fact]
    public void O_cabecalho_do_relatorio_convertido_diz_que_ele_foi_convertido()
    {
        // O relatorio traz a hora do computador de quem o gerou: com o fuso local, a hora volta como esta no arquivo.
        var dialogos = new DialogosFalsos();
        var arquivos = new ArquivosFalsos();
        var vm = new JanelaPrincipalViewModel(ServicoDeLeituraFalso.Lancando(new IOException("x")), dialogos, arquivos,
            new RelogioFalso(Cenas.Agora, TimeZoneInfo.Local), null, new IdiomaDaJanelaFalso());
        var convertido = LaudoDisco.Core.Importacao.RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt"));
        dialogos.ArquivoParaAbrir = @"C:\teste\hd2.json";
        arquivos.Textos[@"C:\teste\hd2.json"] = convertido.ParaJson();

        vm.AbrirCommand.Execute(null);

        Assert.Equal("Arquivo: hd2.json · relatório do CrystalDiskInfo convertido · leitura de 07/12/2026 20:01", vm.TextoDaOrigem);

        dialogos.ArquivoParaAbrir = @"C:\teste\sem-data.json";
        arquivos.Textos[@"C:\teste\sem-data.json"] = (convertido with { LidoEm = DateTimeOffset.MinValue }).ParaJson();
        vm.AbrirCommand.Execute(null);

        Assert.Equal("Arquivo: sem-data.json · relatório do CrystalDiskInfo convertido · leitura sem data", vm.TextoDaOrigem);
    }

    // ---- disco nao lido vindo de um arquivo ----

    [Fact]
    public void Disco_nao_lido_de_um_arquivo_pede_uma_leitura_nova_sem_conselho_de_cabo()
    {
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var semIdentidade = captura with
        {
            Discos = captura.Discos.Select(d => d.Windows.Indice == 4 ? d with { Identify = null } : d).ToList(),
        };
        var c = Cenas.Criar(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        PreparaAbrir(c, @"C:\teste\leitura.json", semIdentidade.ParaJson());

        c.Vm.AbrirCommand.Execute(null);

        var disco = c.Vm.Discos.Single(d => d.Indice == 4);
        Assert.Equal(
            "Não foi possível ler este disco. Este arquivo não traz a leitura deste disco. " +
            "Faça a leitura de novo no computador onde o disco está ligado.",
            disco.MotivoCompleto);
    }

    // ---- a leitura foi feita, mas o arquivo dela nao foi guardado ----

    [Fact]
    public async Task Leitura_sem_o_arquivo_guardado_avisa_numa_faixa()
    {
        var servico = ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json"));
        servico.SemGuardarOArquivo = true;
        var c = Cenas.Criar(servico);

        await c.Vm.InicializarAsync();

        Assert.Equal(6, c.Vm.Discos.Count);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        Assert.Equal(
            "A leitura foi feita, mas não foi possível guardar o arquivo dela. Use Salvar leitura para guardar em outra pasta.",
            c.Vm.Faixa);
        Assert.False(c.Vm.FaixaEhErro);
    }

    [Fact]
    public async Task Leitura_com_o_arquivo_guardado_nao_mostra_faixa()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Assert.Null(c.Vm.Faixa);
    }

    // ---- lista vazia ----

    [Fact]
    public async Task Leitura_sem_nenhum_disco_desliga_salvar_e_ver_itens_com_o_motivo()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Devolvendo(Captura.Nova("teste", Cenas.Agora, [])));
        await c.Vm.InicializarAsync();

        Assert.False(c.Vm.SalvarCommand.CanExecute(null));
        Assert.Equal("Não há leitura para salvar.", c.Vm.SalvarDisabledReason);
        Assert.False(c.Vm.MostrarItensCommand.CanExecute(null));
        Assert.Equal("Não há disco para mostrar.", c.Vm.MostrarItensDisabledReason);
    }

    // ---- ver todos os itens: tambem para o aparelho com erros gravados ----

    [Fact]
    public async Task Ver_todos_os_itens_vale_para_aparelho_com_detalhes_da_leitura()
    {
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var pendrive = captura.Discos.Single(d => d.Windows.Produto == "Cruzer Blade");
        var c = Cenas.Criar(ServicoDeLeituraFalso.Devolvendo(captura with
        {
            Discos = [pendrive, pendrive with { Windows = pendrive.Windows with { Indice = 9 }, Erros = [] }],
        }));
        await c.Vm.InicializarAsync();

        c.Vm.DiscoEscolhido = c.Vm.Discos[0];
        Assert.True(c.Vm.MostrarItensCommand.CanExecute(null));
        Assert.Equal("", c.Vm.MostrarItensDisabledReason);

        c.Vm.DiscoEscolhido = c.Vm.Discos[1];
        Assert.False(c.Vm.MostrarItensCommand.CanExecute(null));
        Assert.Equal(Strings.Reason_SemItens, c.Vm.MostrarItensDisabledReason);
    }

    // ---- um disco que nao pode ser mostrado nao derruba a lista ----

    private static readonly ArquivoDeRegras Regras = ArquivoDeRegras.Padrao();

    private static DiscoViewModel QuebraNoQuatro(DiscoCapturado d, OrigemDaLeitura origem, bool deArquivo) =>
        d.Windows.Indice == 4
            ? throw new InvalidOperationException("quebrou-ao-montar-o-disco-4")
            : new DiscoViewModel(d, origem, Regras, TextosDeAjuda.Padrao(), deArquivo);

    [Fact]
    public async Task Leitura_com_um_disco_que_nao_pode_ser_mostrado_lista_os_outros()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json")));
        c.Vm.CriarDisco = QuebraNoQuatro;

        await c.Vm.InicializarAsync();

        Assert.Equal(6, c.Vm.Discos.Count);
        var quebrado = c.Vm.Discos.Single(d => d.Indice == 4);
        Assert.Equal("Não foi possível mostrar", quebrado.MotivoCurto);
        Assert.Contains("InvalidOperationException", quebrado.DetalhesDaLeitura);
        Assert.Equal(5, c.Vm.Discos.Count(d => d.MotivoCurto != "Não foi possível mostrar"));
        Assert.Empty(c.Dialogos.Erros);
        Assert.Contains("quebrou-ao-montar-o-disco-4", TestErrorLog.Read());
    }

    [Fact]
    public void Arquivo_com_um_disco_que_nao_pode_ser_mostrado_mostra_os_outros()
    {
        var c = Cenas.Criar(ServicoDeLeituraFalso.Lancando(new IOException("x")));
        c.Vm.CriarDisco = QuebraNoQuatro;
        PreparaAbrir(c, @"C:\teste\rodada-3.json", CapturaJson("rodada-3.json"));

        c.Vm.AbrirCommand.Execute(null);

        Assert.True(c.Vm.VendoArquivo);
        Assert.Equal(6, c.Vm.Discos.Count);
        Assert.Equal("Não foi possível mostrar", c.Vm.Discos.Single(d => d.Indice == 4).MotivoCurto);
        Assert.Contains(c.Vm.Discos, d => d.TemVeredito);
        Assert.Null(c.Vm.Faixa);
    }
}
