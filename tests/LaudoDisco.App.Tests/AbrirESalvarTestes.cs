using LaudoDisco.App.Services;
using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>Abrir uma leitura salva ou um relatorio do CrystalDiskInfo, e salvar a leitura com ou sem os numeros de serie.</summary>
public sealed class AbrirESalvarTestes
{
    private sealed record Cenario(
        JanelaPrincipalViewModel Vm, ServicoDeLeituraFalso Servico, DialogosFalsos Dialogos, ArquivosFalsos Arquivos);

    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);

    private static Cenario Criar(TimeZoneInfo? fuso = null)
    {
        var servico = ServicoDeLeituraFalso.Devolvendo(CapturaDeTeste.Carregar("rodada-3.json"));
        var dialogos = new DialogosFalsos();
        var arquivos = new ArquivosFalsos();
        return new(new JanelaPrincipalViewModel(servico, dialogos, arquivos, new RelogioFalso(Agora, fuso), null, new IdiomaDaJanelaFalso()), servico, dialogos, arquivos);
    }

    private static async Task<Cenario> LidoAsync()
    {
        var c = Criar();
        await c.Vm.InicializarAsync();
        return c;
    }

    private static string Relatorio(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "relatorios", nome));
    private static string CapturaJson(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Dados", "capturas", nome));

    private static void PreparaAbrir(Cenario c, string caminho, string texto)
    {
        c.Dialogos.ArquivoParaAbrir = caminho;
        c.Arquivos.Textos[caminho] = texto;
    }

    // ---- abrir ----

    [Fact]
    public async Task Abrir_relatorio_do_CrystalDiskInfo_mostra_os_discos_e_a_faixa_de_arquivo()
    {
        // O relatorio traz a hora do computador de quem o gerou: com o fuso local do teste, a hora volta como esta no arquivo.
        var c = Criar(TimeZoneInfo.Local);
        await c.Vm.InicializarAsync();
        PreparaAbrir(c, @"C:\teste\hd2.txt", Relatorio("hd2.txt"));

        c.Vm.AbrirCommand.Execute(null);

        Assert.Equal(4, c.Vm.Discos.Count);
        Assert.Equal(Veredito.NaoUsar, c.Vm.Discos.Single(d => d.Modelo == "ST500VT000-1DK142").Veredito);
        Assert.StartsWith("Relatório do CrystalDiskInfo:", c.Vm.TextoDaOrigem);
        Assert.Equal("Relatório do CrystalDiskInfo: hd2.txt · leitura de 07/12/2026 20:01", c.Vm.TextoDaOrigem);
        Assert.True(c.Vm.VendoArquivo);
        Assert.Contains("Você está vendo um arquivo", c.Vm.TextoDoAvisoDeArquivo);
        Assert.Null(c.Vm.Faixa);
        Assert.All(c.Vm.Discos, d => Assert.Equal("relatório do CrystalDiskInfo", d.CanalDeLeitura));   // julgado como relatorio
        Assert.True(c.Vm.SalvarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Abrir_leitura_da_sonda()
    {
        var c = Criar();
        PreparaAbrir(c, @"C:\teste\rodada-1.json", CapturaJson("rodada-1.json"));

        c.Vm.AbrirCommand.Execute(null);
        await Task.CompletedTask;

        Assert.Equal(5, c.Vm.Discos.Count);
        Assert.Equal("Arquivo: rodada-1.json · leitura de 08/12/2026 02:06", c.Vm.TextoDaOrigem);
        Assert.Equal(Strings.Abrir_VendoArquivo, c.Vm.TextoDoAvisoDeArquivo);
        Assert.Null(c.Vm.TipoDaFaixa);
        Assert.NotNull(c.Vm.DiscoEscolhido);
    }

    [Fact]
    public async Task Abrir_arquivo_qualquer_mantem_a_leitura_anterior_e_explica()
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        var escolhido = c.Vm.DiscoEscolhido;
        var origem = c.Vm.TextoDaOrigem;
        PreparaAbrir(c, @"C:\teste\oi.txt", "oi");

        c.Vm.AbrirCommand.Execute(null);

        Assert.Same(antes, c.Vm.Discos);
        Assert.Same(escolhido, c.Vm.DiscoEscolhido);
        Assert.Equal(origem, c.Vm.TextoDaOrigem);
        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Contains("Editar > Copiar", c.Vm.Faixa);
        Assert.StartsWith(Strings.Abrir_NaoEhLeitura, c.Vm.Faixa);
        Assert.Empty(c.Dialogos.Erros);   // erro esperado: faixa, sem janela
    }

    [Fact]
    public async Task Abrir_leitura_corrompida_mantem_a_leitura_anterior_e_explica()
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        var json = CapturaJson("rodada-1.json");
        PreparaAbrir(c, @"C:\teste\cortado.json", json[..(json.Length / 2)]);

        c.Vm.AbrirCommand.Execute(null);

        Assert.Same(antes, c.Vm.Discos);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal(Strings.Abrir_Corrompido, c.Vm.Faixa);
        Assert.Empty(c.Dialogos.Erros);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n")]
    public async Task Abrir_arquivo_vazio_diz_que_esta_vazio_e_manda_ler_de_novo(string texto)
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        PreparaAbrir(c, @"C:	esteazio.json", texto);

        c.Vm.AbrirCommand.Execute(null);

        Assert.Same(antes, c.Vm.Discos);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal("O arquivo está vazio. Faça a leitura de novo.", c.Vm.Faixa);
        Assert.Empty(c.Dialogos.Erros);
    }

    [Fact]
    public async Task Abrir_arquivo_grande_demais_e_recusado_sem_ler()
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        PreparaAbrir(c, @"C:\teste\grande.json", "{}");
        c.Arquivos.Tamanhos[@"C:\teste\grande.json"] = 30L * 1024 * 1024;

        c.Vm.AbrirCommand.Execute(null);

        Assert.Empty(c.Arquivos.Lidos);
        Assert.Same(antes, c.Vm.Discos);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal(Strings.Abrir_GrandeDemais, c.Vm.Faixa);
    }

    [Theory]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"\\.\C:")]
    [InlineData(@"\\?\GLOBALROOT\Device\Harddisk0\Partition0")]
    [InlineData(@"C:\teste\CON")]
    [InlineData(@"C:\teste\nul.txt")]
    public async Task Abrir_caminho_de_disco_ou_aparelho_e_recusado_sem_tocar_nele(string caminho)
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        PreparaAbrir(c, caminho, "{}");

        c.Vm.AbrirCommand.Execute(null);

        Assert.Empty(c.Arquivos.Lidos);
        Assert.Empty(c.Arquivos.TamanhosPedidos);
        Assert.Same(antes, c.Vm.Discos);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal(Strings.Abrir_Dispositivo, c.Vm.Faixa);
    }

    [Fact]
    public async Task Cancelar_o_dialogo_de_abrir_nao_muda_nada()
    {
        var c = await LidoAsync();
        var antes = c.Vm.Discos;
        var origem = c.Vm.TextoDaOrigem;
        c.Vm.AbrirCommand.Execute(null);   // ArquivoParaAbrir nulo: o usuario cancelou
        Assert.Same(antes, c.Vm.Discos);
        Assert.Equal(origem, c.Vm.TextoDaOrigem);
        Assert.Null(c.Vm.Faixa);
        Assert.Null(c.Vm.TipoDaFaixa);
        Assert.Empty(c.Arquivos.Lidos);
    }

    [Fact]
    public async Task Ler_de_novo_depois_de_abrir_volta_aos_discos_do_computador_e_limpa_a_faixa()
    {
        var c = Criar();
        PreparaAbrir(c, @"C:\teste\rodada-1.json", CapturaJson("rodada-1.json"));
        c.Vm.AbrirCommand.Execute(null);
        Assert.True(c.Vm.VendoArquivo);

        await c.Vm.LerDeNovoCommand.ExecuteAsync(null);

        Assert.Equal(6, c.Vm.Discos.Count);
        Assert.False(c.Vm.VendoArquivo);
        Assert.Null(c.Vm.Faixa);
        Assert.Null(c.Vm.TipoDaFaixa);
        Assert.StartsWith("Lido em ", c.Vm.TextoDaOrigem);
    }

    // ---- salvar ----

    [Fact]
    public async Task Salvar_pergunta_sobre_a_serie_antes_do_dialogo_do_Windows_e_sugere_o_nome()
    {
        var c = await LidoAsync();
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";

        c.Vm.SalvarCommand.Execute(null);

        Assert.Equal(["PerguntarEsconderSeries", "EscolherArquivoParaSalvar"], c.Dialogos.Ordem);
        Assert.Equal("leitura-20261209-103000.json", c.Dialogos.NomeSugerido);
    }

    [Fact]
    public async Task Salvar_sem_serie_grava_a_captura_sem_series()
    {
        // Uma serie falsa do Windows em cada disco: e ela que nao pode sair no arquivo.
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var comSerie = captura with
        {
            Discos = captura.Discos.Select((d, i) => d with { Windows = d.Windows with { Serie = $"SERIE-FALSA-{i:00}XYZ" } }).ToList(),
        };
        var dialogos = new DialogosFalsos { EsconderSeries = true, ArquivoParaSalvar = @"C:\teste\leitura.json" };
        var arquivos = new ArquivosFalsos();
        var vm = new JanelaPrincipalViewModel(ServicoDeLeituraFalso.Devolvendo(comSerie), dialogos, arquivos, new RelogioFalso(Agora), null, new IdiomaDaJanelaFalso());
        await vm.InicializarAsync();

        vm.SalvarCommand.Execute(null);

        var json = Assert.Single(arquivos.Gravados).Value;
        Assert.DoesNotContain("SERIE-FALSA-", json);
        Assert.Contains("SERIE-TROCADA-", json);
        Assert.Equal(6, Captura.DeJson(json).Discos.Count);
        Assert.Equal(@"Leitura salva em C:\teste\leitura.json.", vm.Faixa);
        Assert.Equal(TipoDeFaixa.Sucesso, vm.TipoDaFaixa);
        Assert.False(vm.FaixaEhErro);
    }

    [Fact]
    public async Task Salvar_com_serie_grava_a_captura_inteira()
    {
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var comSerie = captura with
        {
            Discos = captura.Discos.Select((d, i) => d with { Windows = d.Windows with { Serie = $"SERIE-FALSA-{i:00}XYZ" } }).ToList(),
        };
        var dialogos = new DialogosFalsos { EsconderSeries = false, ArquivoParaSalvar = @"C:\teste\leitura.json" };
        var arquivos = new ArquivosFalsos();
        var vm = new JanelaPrincipalViewModel(ServicoDeLeituraFalso.Devolvendo(comSerie), dialogos, arquivos, new RelogioFalso(Agora), null, new IdiomaDaJanelaFalso());
        await vm.InicializarAsync();

        vm.SalvarCommand.Execute(null);

        var json = Assert.Single(arquivos.Gravados).Value;
        Assert.Equal(comSerie.ParaJson(), json);
        Assert.Contains("SERIE-FALSA-00XYZ", json);
        Assert.Equal(TipoDeFaixa.Sucesso, vm.TipoDaFaixa);
    }

    [Fact]
    public async Task Desistir_na_pergunta_da_serie_nao_abre_o_dialogo_nem_grava()
    {
        var c = await LidoAsync();
        c.Dialogos.EsconderSeries = null;
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";

        c.Vm.SalvarCommand.Execute(null);

        Assert.Equal(["PerguntarEsconderSeries"], c.Dialogos.Ordem);
        Assert.Empty(c.Arquivos.Gravados);
        Assert.Null(c.Vm.Faixa);
    }

    [Fact]
    public async Task Cancelar_o_dialogo_de_salvar_nao_grava_nada()
    {
        var c = await LidoAsync();
        c.Vm.SalvarCommand.Execute(null);   // ArquivoParaSalvar nulo
        Assert.Empty(c.Arquivos.Gravados);
        Assert.Null(c.Vm.Faixa);
    }

    [Fact]
    public async Task Falha_ao_salvar_vira_faixa_com_o_que_fazer()
    {
        var c = await LidoAsync();
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";
        c.Arquivos.FalhaAoGravar = new IOException("disk full", unchecked((int)0x80070070));

        c.Vm.SalvarCommand.Execute(null);

        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.StartsWith("Não foi possível salvar a leitura.", c.Vm.Faixa);
        Assert.Contains("sem espaço", c.Vm.Faixa);
        Assert.DoesNotContain("disk full", c.Vm.Faixa);
        Assert.Empty(c.Dialogos.Erros);   // erro esperado: sem janela
        Assert.Contains("disk full", TestErrorLog.Read());   // mas fica no registro
    }

    [Fact]
    public async Task Falha_sem_permissao_ao_salvar_diz_para_escolher_outra_pasta()
    {
        var c = await LidoAsync();
        c.Dialogos.ArquivoParaSalvar = @"C:\Windows\leitura.json";
        c.Arquivos.FalhaAoGravar = new UnauthorizedAccessException("Access denied");

        c.Vm.SalvarCommand.Execute(null);

        Assert.True(c.Vm.FaixaEhErro);
        Assert.Contains("Escolha outra pasta", c.Vm.Faixa);
        Assert.DoesNotContain("Access denied", c.Vm.Faixa);
        Assert.Empty(c.Dialogos.Erros);
    }

    [Theory]
    [InlineData(@"\\.\PhysicalDrive1")]
    [InlineData(@"\\.\E:")]
    [InlineData(@"C:\teste\PRN.json")]
    public async Task Salvar_num_caminho_de_disco_ou_aparelho_e_recusado_sem_gravar(string caminho)
    {
        var c = await LidoAsync();
        c.Dialogos.ArquivoParaSalvar = caminho;

        c.Vm.SalvarCommand.Execute(null);

        Assert.Empty(c.Arquivos.Gravados);
        Assert.Equal(0, c.Arquivos.TentativasDeGravar);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal(Strings.Salvar_Dispositivo, c.Vm.Faixa);
    }

    /// <summary>Decisao de 10/12/2026: o Salvar recusa a pasta que fica no proprio disco analisado, em vez de so avisar.</summary>
    [Fact]
    public async Task Salvar_no_proprio_disco_analisado_e_recusado_sem_gravar()
    {
        var c = await LidoAsync();
        var disco = c.Vm.DiscoEscolhido!;
        c.Dialogos.ArquivoParaSalvar = @"E:\leitura.json";
        c.Arquivos.DiscosDosCaminhos[@"E:\leitura.json"] = [disco.Indice];
        c.Arquivos.DiscosDosCaminhos[Environment.SystemDirectory] = [disco.Indice + 100];

        c.Vm.SalvarCommand.Execute(null);

        Assert.Equal(0, c.Arquivos.TentativasDeGravar);
        Assert.True(c.Vm.FaixaEhErro);
        Assert.Equal(
            $"Esta pasta fica no próprio disco analisado ({disco.NomeCurto}), e o programa não grava nada nele. Clique em "
            + "Salvar leitura de novo e escolha uma pasta em outro disco.", c.Vm.Faixa);
    }

    [Fact]
    public async Task Salvar_no_disco_do_Windows_em_outro_disco_ou_em_lugar_desconhecido_continua_gravando()
    {
        // O disco na tela e o do Windows: recusar impediria salvar em Documentos.
        var c = await LidoAsync();
        var disco = c.Vm.DiscoEscolhido!;
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\leitura.json";
        c.Arquivos.DiscosDosCaminhos[@"C:\teste\leitura.json"] = [disco.Indice];
        c.Arquivos.DiscosDosCaminhos[Environment.SystemDirectory] = [disco.Indice];
        c.Vm.SalvarCommand.Execute(null);
        Assert.Equal(1, c.Arquivos.TentativasDeGravar);

        // Pasta em outro disco, que nao e o da tela.
        c.Dialogos.ArquivoParaSalvar = @"F:\leitura.json";
        c.Arquivos.DiscosDosCaminhos[@"F:\leitura.json"] = [disco.Indice + 50];
        c.Vm.SalvarCommand.Execute(null);
        Assert.Equal(2, c.Arquivos.TentativasDeGravar);

        // Pasta de rede: nao da para saber o disco, entao grava.
        c.Dialogos.ArquivoParaSalvar = @"\\servidor\pasta\leitura.json";
        c.Vm.SalvarCommand.Execute(null);
        Assert.Equal(3, c.Arquivos.TentativasDeGravar);
        Assert.False(c.Vm.FaixaEhErro);
    }

    [Fact]
    public async Task Salvar_relatorio_importado_gera_leitura_que_abre_de_volta()
    {
        var c = Criar(TimeZoneInfo.Local);
        await c.Vm.InicializarAsync();
        PreparaAbrir(c, @"C:\teste\hd2.txt", Relatorio("hd2.txt"));
        c.Vm.AbrirCommand.Execute(null);
        var vereditos = c.Vm.Discos.Select(d => (d.Modelo, d.Veredito, d.MotivoPrincipal)).ToList();
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\convertido.json";

        c.Vm.SalvarCommand.Execute(null);

        var json = c.Arquivos.Gravados[@"C:\teste\convertido.json"];
        Assert.Contains("SERIE-TROCADA-", json);   // a pergunta veio com "esconder"
        PreparaAbrir(c, @"C:\teste\convertido.json", json);
        c.Vm.AbrirCommand.Execute(null);

        Assert.True(c.Vm.VendoArquivo);
        Assert.StartsWith("Arquivo: convertido.json · relatório do CrystalDiskInfo convertido", c.Vm.TextoDaOrigem);
        Assert.Equal(vereditos, c.Vm.Discos.Select(d => (d.Modelo, d.Veredito, d.MotivoPrincipal)).ToList());
        Assert.All(c.Vm.Discos, d => Assert.Equal("relatório do CrystalDiskInfo", d.CanalDeLeitura));
    }

    /// <summary>
    /// O relatorio hd2.txt convertido (importado e gravado como leitura, sem passar pelo Salvar) e julgado como o proprio
    /// relatorio: a regra de origem e a da Captura, a mesma da sonda (ProgramaTestes tem o mesmo caso para o "julgar").
    /// </summary>
    [Fact]
    public async Task O_relatorio_convertido_tem_os_mesmos_vereditos_que_o_relatorio()
    {
        var c = await LidoAsync();
        PreparaAbrir(c, @"C:\teste\hd2.txt", Relatorio("hd2.txt"));
        c.Vm.AbrirCommand.Execute(null);
        var doRelatorio = c.Vm.Discos.Select(d => (d.Modelo, d.Veredito, d.MotivoPrincipal, d.MotivoCompleto)).ToList();

        var convertido = LaudoDisco.Core.Importacao.RelatorioCrystalDiskInfo.Ler(Relatorio("hd2.txt")).ParaJson();
        PreparaAbrir(c, @"C:\teste\hd2.json", convertido);
        c.Vm.AbrirCommand.Execute(null);

        Assert.StartsWith("Arquivo: hd2.json", c.Vm.TextoDaOrigem);
        Assert.Equal(doRelatorio, c.Vm.Discos.Select(d => (d.Modelo, d.Veredito, d.MotivoPrincipal, d.MotivoCompleto)).ToList());
    }

    // ---- o caminho de arquivo ----

    [Theory]
    [InlineData(@"\\.\PhysicalDrive0", true)]
    [InlineData(@"\\.\c:", true)]
    [InlineData(@"//./PhysicalDrive0", true)]
    [InlineData(@"\\?\Volume{12345678-0000-0000-0000-000000000000}\", true)]
    [InlineData(@"\\?\GLOBALROOT\Device\Harddisk0\DR0", true)]
    [InlineData(@"C:\pasta\COM1", true)]
    [InlineData(@"C:\pasta\lpt9.json", true)]
    [InlineData(@"C:\pasta\aux.txt", true)]
    [InlineData(@"C:\pasta\CONIN$", true)]
    [InlineData(@"C:\pasta\leitura.json", false)]
    [InlineData(@"\\?\C:\pasta\leitura.json", false)]
    [InlineData(@"\\?\UNC\servidor\pasta\leitura.json", false)]
    [InlineData(@"\\servidor\pasta\leitura.json", false)]
    [InlineData(@"C:\pasta\console.txt", false)]
    [InlineData(@"C:\pasta\com10.json", false)]
    public void Caminho_de_dispositivo_e_reconhecido(string caminho, bool dispositivo) =>
        Assert.Equal(dispositivo, CaminhoDeArquivo.EhDeDispositivo(caminho));

    [Fact]
    public void Os_filtros_dos_dialogos_de_arquivo()
    {
        Assert.Equal("Leituras e relatórios (*.json;*.txt)|*.json;*.txt|Todos os arquivos (*.*)|*.*", Strings.Abrir_Filtro);
        Assert.Equal("Leitura do Laudo de Disco (*.json)|*.json", Strings.Salvar_Filtro);
    }
}
