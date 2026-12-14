using LaudoDisco.App.Tests.Fakes;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests;

namespace LaudoDisco.App.Tests;

/// <summary>
/// A avaliacao completa vista pela janela: confirmacao, andamento (passos, percentual, velocidade, temperatura, mapa),
/// pausa, cancelamento, recusas, erro, fechar no meio e o resultado na lista. O servico e falso e controlado pelo teste.
/// </summary>
public sealed partial class AvaliacaoViewModelTestes
{
    private const string Seagate2Tb = "ST2000DM008-2UB102";
    private const long BytesDoDisco = 2_000_000_000_000;
    private static readonly string Versao = ArquivoDeRegras.Padrao().Versao;

    /// <summary>A janela com a rodada 3 lida e o Seagate de 2 TB (pode usar, superficie nao testada) escolhido.</summary>
    private static async Task<Cenas.Cena> ProntaAsync()
    {
        var c = await Cenas.LidaAsync("rodada-3.json");
        Cenas.Escolher(c.Vm, Seagate2Tb);
        return c;
    }

    /// <summary>Clica em "Avaliacao completa" e deixa a avaliacao em andamento (o servico falso so termina quando o teste manda).</summary>
    private static async Task<(Cenas.Cena Cena, Task Clique)> EmAndamentoAsync()
    {
        var c = await ProntaAsync();
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        Assert.NotNull(c.Vm.Avaliacao);
        return (c, clique);
    }

    private static List<EstadoDoBloco> Mapa(int bons, int lentos = 0, int comErro = 0, int semResposta = 0) =>
        Enumerable.Repeat(EstadoDoBloco.Bom, bons).Concat(Enumerable.Repeat(EstadoDoBloco.Lento, lentos))
            .Concat(Enumerable.Repeat(EstadoDoBloco.ComErro, comErro)).Concat(Enumerable.Repeat(EstadoDoBloco.SemResposta, semResposta))
            .Concat(Enumerable.Repeat(EstadoDoBloco.NaoLido, 1000 - bons - lentos - comErro - semResposta)).ToList();

    private static AndamentoDaSuperficie NaSuperficie(int percentual, int? temperatura = 41, double? faltam = 4320,
        bool quente = false, List<EstadoDoBloco>? mapa = null) =>
        new(BytesDoDisco / 100 * percentual, BytesDoDisco, 96_000_000, faltam, mapa ?? Mapa(368, lentos: 2), temperatura,
            quente, false, 2, 0, 0);

    /// <summary>A leitura de depois: o mesmo disco, com a avaliacao (superficie completa, ou cancelada no percentual).</summary>
    private static AvaliacaoFeita Feita(DiscoCapturado disco, int percentual = 100)
    {
        var completa = percentual == 100;
        var superficie = new ResultadoDaSuperficie(
            completa ? FimDaSuperficie.Completa : FimDaSuperficie.Cancelada, BytesDoDisco, BytesDoDisco / 100 * percentual, 0,
            0, 0, 0, Mapa(percentual * 10), 3600, 0, true, 44);
        var avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false);
        return new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with { Avaliacao = avaliacao });
    }

    [Fact]
    public async Task Avaliar_pede_confirmacao_e_sem_ela_nao_comeca()
    {
        var c = await ProntaAsync();
        c.Dialogos.ConfirmaAvaliacao = false;

        await c.Vm.AvaliarCommand.ExecuteAsync(null);

        Assert.Equal(["Seagate 2 TB"], c.Dialogos.AvaliacoesPerguntadas);
        Assert.Equal(0, c.Avaliacao.Chamadas);
        Assert.Null(c.Vm.Avaliacao);
        Assert.Null(c.Vm.DiscoEmAvaliacao);
        Assert.True(c.Vm.AvaliarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Durante_a_avaliacao_ler_de_novo_e_abrir_dizem_por_que_estao_desabilitados()
    {
        var (c, clique) = await EmAndamentoAsync();
        var escolhido = c.Vm.DiscoEscolhido!;

        Assert.Same(escolhido, c.Vm.DiscoEmAvaliacao);
        Assert.Equal(1, c.Avaliacao.Chamadas);
        Assert.Equal(Seagate2Tb, c.Avaliacao.Disco!.Windows.Produto);
        Assert.False(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.False(c.Vm.AbrirCommand.CanExecute(null));
        Assert.Equal("Aguarde a avaliação terminar ou cancele.", c.Vm.LerDeNovoDisabledReason);
        Assert.Equal("Aguarde a avaliação terminar ou cancele.", c.Vm.AbrirDisabledReason);
        Assert.True(c.Vm.SalvarCommand.CanExecute(null));
        Assert.Equal("", c.Vm.SalvarDisabledReason);
        Assert.False(c.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Já há uma avaliação em andamento.", c.Vm.AvaliarDisabledReason);

        // Os outros discos podem ser olhados; o painel de andamento e so do disco em avaliacao.
        Assert.Equal("", c.Vm.AvisoDeAvaliacaoEmOutroDisco);
        Assert.False(c.Vm.TemAvisoDeAvaliacaoEmOutroDisco);
        Cenas.Escolher(c.Vm, "ST500VT000-1DK142");
        Assert.False(c.Vm.MostrarAvaliacao);
        // E o painel do outro disco diz que a avaliacao continua, e em qual disco.
        Assert.Equal("A avaliação completa de Seagate 2 TB continua em andamento. Escolha esse disco na lista para acompanhar.",
            c.Vm.AvisoDeAvaliacaoEmOutroDisco);
        Assert.True(c.Vm.TemAvisoDeAvaliacaoEmOutroDisco);
        Assert.False(c.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Já há uma avaliação em andamento.", c.Vm.AvaliarDisabledReason);
        c.Vm.DiscoEscolhido = escolhido;
        Assert.True(c.Vm.MostrarAvaliacao);
        Assert.Equal("", c.Vm.AvisoDeAvaliacaoEmOutroDisco);

        Cenas.Escolher(c.Vm, "ST500VT000-1DK142");
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco));
        await clique;
        Assert.Equal("", c.Vm.AvisoDeAvaliacaoEmOutroDisco);   // terminou: o aviso sai
        Assert.True(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.True(c.Vm.AbrirCommand.CanExecute(null));
        Assert.Equal("", c.Vm.LerDeNovoDisabledReason);
    }

    [Fact]
    public async Task O_andamento_preenche_passos_percentual_velocidade_e_mapa()
    {
        var (c, clique) = await EmAndamentoAsync();
        var a = c.Vm.Avaliacao!;
        Assert.Equal(["1. Leitura do disco", "2. Autoteste do disco", "3. Leitura da superfície", "4. Nova leitura e comparação"],
            a.Passos.Select(p => p.Nome));
        Assert.All(a.Passos, p => Assert.Equal("aguardando", p.TextoDaSituacao));
        Assert.Equal(1000, a.Mapa.Count);
        Assert.Equal("Regiões boas: 0 · Regiões lentas: 0 · Regiões com erro: 0 · Regiões sem resposta: 0 · Regiões ainda não lidas: 1000", a.Legenda);

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.LeituraDeAntes, null, null, null));
        Assert.Equal(SituacaoDoPasso.EmAndamento, a.Passos[0].Situacao);
        Assert.Equal("em andamento", a.Passos[0].TextoDaSituacao);

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Autoteste, 40, null, null));
        Assert.Equal(SituacaoDoPasso.Feito, a.Passos[0].Situacao);
        Assert.Equal("feito", a.Passos[0].TextoDaSituacao);
        Assert.Equal("em andamento (40%)", a.Passos[1].TextoDaSituacao);

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37)));
        Assert.Equal("feito (passou)", a.Passos[1].TextoDaSituacao);
        Assert.Equal(SituacaoDoPasso.EmAndamento, a.Passos[2].Situacao);
        Assert.Equal("37%", a.Passos[2].TextoDaSituacao);
        Assert.Equal("aguardando", a.Passos[3].TextoDaSituacao);
        Assert.Equal(37, a.Percentual);
        Assert.Equal("96 MB/s · falta cerca de 1 h 12 min", a.TextoDaVelocidade);
        Assert.Equal("Temperatura: 41 °C", a.TextoDaTemperatura);
        Assert.Equal(EstadoDoBloco.Lento, a.Mapa[368]);
        Assert.Equal("Regiões boas: 368 · Regiões lentas: 2 · Regiões com erro: 0 · Regiões sem resposta: 0 · Regiões ainda não lidas: 630", a.Legenda);
        // O leitor de tela diz o texto do item, nao o nome interno do tipo.
        Assert.Equal("3. Leitura da superfície: 37%", a.Passos[2].ToString());
        Assert.Equal(a.PartesDaLegenda[0].Texto, a.PartesDaLegenda[0].ToString());

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37, faltam: 600)));
        Assert.Equal("96 MB/s · falta cerca de 10 min", a.TextoDaVelocidade);
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37, faltam: null)));
        Assert.Equal("96 MB/s · calculando quanto falta", a.TextoDaVelocidade);

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.LeituraDeDepois, null, ResultadoDoAutoteste.Passou, null));
        Assert.Equal("parado em 37%", a.Passos[2].TextoDaSituacao);
        Assert.Equal("em andamento (se o disco não responder, a espera é de até 1 minuto)", a.Passos[3].TextoDaSituacao);
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Pronto, null, ResultadoDoAutoteste.Passou, null));
        Assert.Equal("feito", a.Passos[3].TextoDaSituacao);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
    }

    [Fact]
    public async Task Cancelada_no_autoteste_deixa_a_superficie_como_pulada()
    {
        var (c, clique) = await EmAndamentoAsync();
        var a = c.Vm.Avaliacao!;
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.LeituraDeAntes, null, null, null));
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Autoteste, null, null, null));
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.LeituraDeDepois, null, ResultadoDoAutoteste.Interrompido, null));
        Assert.Equal("interrompido", a.Passos[1].TextoDaSituacao);
        Assert.Equal(SituacaoDoPasso.Pulado, a.Passos[2].Situacao);
        Assert.Equal("pulado", a.Passos[2].TextoDaSituacao);

        var disco = c.Avaliacao.Disco!;
        a.CancelarCommand.Execute(null);
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Interrompido, null, [], false),
        }));
        await clique;
        Assert.Equal("Avaliação cancelada antes do teste de superfície. A superfície não foi testada.", c.Vm.Faixa);
        Assert.Equal("Superfície não testada · Regras " + Versao, c.Vm.DiscoEscolhido!.Rodape);
    }

    [Fact]
    public async Task Disco_sem_temperatura_mostra_o_aviso_de_sem_vigia()
    {
        var (c, clique) = await EmAndamentoAsync();
        var a = c.Vm.Avaliacao!;
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(10, temperatura: null)));
        Assert.Equal("Este disco não informa a temperatura; o teste segue sem essa vigia.", a.TextoDaTemperatura);

        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(10, temperatura: 57, quente: true)));
        Assert.Equal("Pausado: o disco está a 57 °C. O teste volta sozinho quando esfriar.", a.TextoDaTemperatura);
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.Paused, a.EstadoNaBarra);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
    }

    [Fact]
    public async Task Pausar_vira_continuar_e_chama_o_servico()
    {
        var (c, clique) = await EmAndamentoAsync();
        var a = c.Vm.Avaliacao!;
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37)));
        Assert.Equal("Pausar", a.TextoDePausarOuContinuar);
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.Normal, a.EstadoNaBarra);
        Assert.Equal(0.37, a.FracaoNaBarra, 3);

        a.PausarOuContinuarCommand.Execute(null);
        Assert.True(a.Pausado);
        Assert.Equal(1, c.Avaliacao.Pausas);
        Assert.Equal("Continuar", a.TextoDePausarOuContinuar);
        Assert.Equal("pausado em 37%", a.Passos[2].TextoDaSituacao);
        Assert.Equal(System.Windows.Shell.TaskbarItemProgressState.Paused, a.EstadoNaBarra);
        // Parado, nao ha tempo que falta: a linha da velocidade some, mesmo que chegue um relato atrasado do motor.
        Assert.Equal("", a.TextoDaVelocidade);
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.Superficie, null, ResultadoDoAutoteste.Passou, NaSuperficie(37, faltam: 600)));
        Assert.Equal("", a.TextoDaVelocidade);

        a.PausarOuContinuarCommand.Execute(null);
        Assert.False(a.Pausado);
        Assert.Equal("96 MB/s · falta cerca de 10 min", a.TextoDaVelocidade);
        Assert.Equal(1, c.Avaliacao.Continuacoes);
        Assert.Equal("Pausar", a.TextoDePausarOuContinuar);

        // Depois do teste de superficie nao ha o que pausar, e o botao diz por que.
        c.Avaliacao.Relatar(new(PassoDaAvaliacao.LeituraDeDepois, null, ResultadoDoAutoteste.Passou, null));
        Assert.False(a.PausarOuContinuarCommand.CanExecute(null));
        Assert.Equal("O teste da superfície já terminou.", a.PausarOuContinuarDisabledReason);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
    }

    [Fact]
    public async Task Ao_terminar_o_disco_da_lista_ganha_o_novo_veredito_e_o_rodape_de_superficie_testada()
    {
        var (c, clique) = await EmAndamentoAsync();
        var antes = c.Vm.DiscoEscolhido!;
        Assert.Equal("PODE USAR (superfície não testada)", antes.TextoDoVeredito);
        var quantos = c.Vm.Discos.Count;

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;

        Assert.Null(c.Vm.Avaliacao);
        Assert.Null(c.Vm.DiscoEmAvaliacao);
        Assert.Equal("Avaliação concluída.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Sucesso, c.Vm.TipoDaFaixa);
        Assert.Equal(quantos, c.Vm.Discos.Count);
        var depois = c.Vm.DiscoEscolhido!;
        Assert.NotSame(antes, depois);
        Assert.DoesNotContain(antes, c.Vm.Discos);
        Assert.Contains(depois, c.Vm.Discos);
        Assert.Equal(Seagate2Tb, depois.Modelo);
        Assert.Equal("PODE USAR", depois.TextoDoVeredito);
        Assert.Equal("Superfície testada em 09/12/2026 · Regras " + Versao, depois.Rodape);
        Assert.True(depois.TemSuperficie);
        Assert.Equal(1000, depois.MapaDaSuperficie.Count);
        Assert.Equal("Regiões boas: 1000 · Regiões lentas: 0 · Regiões com erro: 0 · Regiões sem resposta: 0 · Regiões não lidas: 0", depois.LegendaDaSuperficie);
        Assert.Equal("Lida por inteiro em 09/12/2026 10:30.", depois.TextoDaSuperficie);
        Assert.True(c.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("", c.Vm.AvaliarDisabledReason);
    }

    [Fact]
    public async Task Salvar_depois_da_avaliacao_grava_a_leitura_com_a_avaliacao()
    {
        var (c, clique) = await EmAndamentoAsync();
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;
        c.Dialogos.ArquivoParaSalvar = @"C:\teste\depois.json";
        c.Vm.SalvarCommand.Execute(null);

        var gravada = Captura.DeJson(c.Arquivos.Gravados[@"C:\teste\depois.json"]);
        Assert.NotNull(gravada.Discos.Single(d => d.Windows.Produto == Seagate2Tb).Avaliacao);
        Assert.Equal(6, gravada.Discos.Count);
    }

    private const string NaoGuardou =
        "Não foi possível guardar o arquivo da avaliação em Documentos. Use Salvar leitura para guardar em outra pasta.";

    [Fact]
    public async Task Avaliacao_concluida_sem_arquivo_guardado_avisa_e_salvar_guarda_a_avaliacao()
    {
        var (c, clique) = await EmAndamentoAsync();
        c.Avaliacao.UltimaFoiGuardada = false;
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!));
        await clique;

        Assert.Equal("A avaliação terminou, mas não foi possível guardar o arquivo dela em Documentos. Use Salvar leitura "
            + "para guardar em outra pasta.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        // O veredito vale: o disco da lista ja tem a avaliacao.
        Assert.Equal("PODE USAR", c.Vm.DiscoEscolhido!.TextoDoVeredito);

        c.Dialogos.ArquivoParaSalvar = @"C:\teste\outra-pasta\avaliacao.json";
        c.Vm.SalvarCommand.Execute(null);
        var gravada = Captura.DeJson(c.Arquivos.Gravados[@"C:\teste\outra-pasta\avaliacao.json"]);
        var superficie = gravada.Discos.Single(d => d.Windows.Produto == Seagate2Tb).Avaliacao!.Superficie!;
        Assert.Equal(FimDaSuperficie.Completa, superficie.Fim);
        Assert.Equal(1000, superficie.Mapa.Count);
    }

    [Fact]
    public async Task Cancelada_sem_arquivo_guardado_diz_o_percentual_e_o_que_fazer()
    {
        var (c, clique) = await EmAndamentoAsync();
        c.Avaliacao.UltimaFoiGuardada = false;
        c.Vm.Avaliacao!.CancelarCommand.Execute(null);
        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!, percentual: 37));
        await clique;

        Assert.Equal("Avaliação cancelada. A superfície foi testada em parte (37%). " + NaoGuardou, c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        Assert.Equal("Superfície testada em parte (37%) · Regras " + Versao, c.Vm.DiscoEscolhido!.Rodape);
    }

    [Fact]
    public async Task Cancelada_mostra_testada_em_parte_e_o_veredito_continua_com_superficie_nao_testada()
    {
        var (c, clique) = await EmAndamentoAsync();
        var a = c.Vm.Avaliacao!;
        a.CancelarCommand.Execute(null);
        Assert.True(c.Avaliacao.Token.IsCancellationRequested);
        Assert.False(a.CancelarCommand.CanExecute(null));
        Assert.Equal("A avaliação está sendo cancelada.", a.CancelarDisabledReason);
        Assert.False(a.PausarOuContinuarCommand.CanExecute(null));
        Assert.Equal("A avaliação está sendo cancelada.", a.PausarOuContinuarDisabledReason);

        c.Avaliacao.Pendente.SetResult(Feita(c.Avaliacao.Disco!, percentual: 37));
        await clique;

        Assert.Equal("Avaliação cancelada. A superfície foi testada em parte (37%).", c.Vm.Faixa);
        var d = c.Vm.DiscoEscolhido!;
        Assert.Equal("PODE USAR (só 37% da superfície testada)", d.TextoDoVeredito);
        Assert.Equal("Superfície testada em parte (37%) · Regras " + Versao, d.Rodape);
        Assert.Equal("Lida em parte (37%) em 09/12/2026 10:30. O teste foi cancelado por você. O resto ficou sem teste.", d.TextoDaSuperficie);
        Assert.Equal("Regiões boas: 370 · Regiões lentas: 0 · Regiões com erro: 0 · Regiões sem resposta: 0 · Regiões não lidas: 630", d.LegendaDaSuperficie);
    }

    /// <summary>A superficie que terminou do jeito dado, com o percentual lido e o pulado do disco de 2 TB.</summary>
    private static ResultadoDaSuperficie Terminou(FimDaSuperficie fim, int percentual, int puladoPercentual = 0,
        int comErro = 0, int semResposta = 0, bool vigiada = true) =>
        new(fim, BytesDoDisco, BytesDoDisco / 100 * percentual, BytesDoDisco / 100 * puladoPercentual, 0, comErro, semResposta,
            Mapa(percentual * 10 - comErro - semResposta, comErro: comErro, semResposta: semResposta), 3600, 0, vigiada,
            vigiada ? 44 : null);

    [Fact]
    public async Task Cada_jeito_de_a_superficie_terminar_tem_uma_frase_e_so_a_completa_da_faixa_verde()
    {
        var casos = new (ResultadoDaSuperficie Superficie, string Texto, string Faixa, TipoDeFaixa Tipo)[]
        {
            (Terminou(FimDaSuperficie.ParadaPorExcessoDeFalhas, 12, comErro: 25, semResposta: 5),
                "Lida em parte (12%) em 09/12/2026 10:30. O teste parou sozinho porque o disco não conseguiu ler 30 trechos, e "
                + "continuar levaria horas. O resto ficou sem teste.",
                "A avaliação terminou, mas a superfície foi testada só em parte (12%). O teste parou sozinho porque o disco "
                + "não conseguiu ler 30 trechos, e continuar levaria horas.", TipoDeFaixa.Aviso),
            (Terminou(FimDaSuperficie.DiscoParouDeResponder, 42),
                "Lida em parte (42%) em 09/12/2026 10:30. O disco parou de responder no meio do teste. O resto ficou sem teste.",
                "A avaliação terminou, mas a superfície foi testada só em parte (42%). O disco parou de responder no meio "
                + "do teste. Para testar o resto, clique em Atualizar lista e faça a avaliação completa outra vez.", TipoDeFaixa.Aviso),
            (Terminou(FimDaSuperficie.Completa, 99, puladoPercentual: 1),
                "Lida em parte (99%) em 09/12/2026 10:30. O teste foi até o fim, mas pulou alguns trechos depois de falhas "
                + "seguidas. O resto ficou sem teste.",
                "A avaliação terminou, mas a superfície foi testada só em parte (99%). O teste foi até o fim, mas pulou "
                + "alguns trechos depois de falhas seguidas. Para testar o resto, clique em Atualizar lista e faça a avaliação completa outra vez.", TipoDeFaixa.Aviso),
            (Terminou(FimDaSuperficie.Completa, 100, vigiada: false),
                "Lida por inteiro em 09/12/2026 10:30. O teste rodou sem vigiar a temperatura, porque o disco não a informou.",
                "Avaliação concluída.", TipoDeFaixa.Sucesso),
        };
        foreach (var (superficie, texto, faixa, tipo) in casos)
        {
            var (c, clique) = await EmAndamentoAsync();
            var disco = c.Avaliacao.Disco!;
            c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
            {
                Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, superficie, [], false),
            }));
            await clique;

            Assert.Equal(texto, c.Vm.DiscoEscolhido!.TextoDaSuperficie);
            Assert.Equal(faixa, c.Vm.Faixa);
            Assert.Equal(tipo, c.Vm.TipoDaFaixa);
        }
    }

    [Fact]
    public async Task Disco_que_parou_na_superficie_e_na_leitura_final_nao_repete_a_mesma_frase()
    {
        var (c, clique) = await EmAndamentoAsync();
        var disco = c.Avaliacao.Disco!;
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou,
                Terminou(FimDaSuperficie.DiscoParouDeResponder, 42), [], false, SemLeituraDeDepois: true),
        }));
        await clique;

        Assert.Equal("Lida em parte (42%) em 09/12/2026 10:30. O disco parou de responder no meio do teste. O resto ficou sem "
            + "teste. O disco também não respondeu à leitura final.", c.Vm.DiscoEscolhido!.TextoDaSuperficie);
    }

    [Fact]
    public async Task Superficie_lida_por_inteiro_sem_a_leitura_final_nao_aparece_como_lida_em_parte()
    {
        var (c, clique) = await EmAndamentoAsync();
        var disco = c.Avaliacao.Disco!;
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou,
                Terminou(FimDaSuperficie.Completa, 100), [], false, SemLeituraDeDepois: true),
        }));
        await clique;

        var d = c.Vm.DiscoEscolhido!;
        Assert.Equal("Superfície lida por inteiro, sem a leitura final · Regras " + Versao, d.Rodape);
        Assert.Equal("Lida por inteiro em 09/12/2026 10:30. O disco parou de responder antes da leitura final, então o teste não "
            + "conta como completo.", d.TextoDaSuperficie);
    }

    [Fact]
    public void A_leitura_gravada_leva_a_mesma_versao_do_programa()
    {
        Assert.StartsWith(AppInfo.Version, Captura.Nova("teste", Cenas.Agora, []).Versao);
    }

    [Fact]
    public async Task Superficie_que_nao_comecou_sem_cancelar_avisa_e_diz_o_que_fazer()
    {
        var (c, clique) = await EmAndamentoAsync();
        var disco = c.Avaliacao.Disco!;
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Passou, null, [], false),
        }));
        await clique;

        Assert.Equal("A avaliação terminou sem o teste de superfície: não foi possível começar a ler o disco. Confira se "
            + "ele continua conectado, clique em Atualizar lista e faça a avaliação outra vez.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
    }

    [Fact]
    public async Task Disco_que_mudou_vira_faixa_com_o_que_fazer_e_nada_muda_na_lista()
    {
        foreach (var recusa in new[] { RecusaDaAvaliacao.DiscoMudou, RecusaDaAvaliacao.DiscoSumiu })
        {
            var (c, clique) = await EmAndamentoAsync();
            var lista = c.Vm.Discos;
            var escolhido = c.Vm.DiscoEscolhido;
            c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(recusa, null));
            await clique;

            Assert.Equal("O disco mudou desde a última leitura. Clique em Atualizar lista e tente outra vez.", c.Vm.Faixa);
            Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
            Assert.Same(lista, c.Vm.Discos);
            Assert.Same(escolhido, c.Vm.DiscoEscolhido);
            Assert.Null(c.Vm.Avaliacao);
            Assert.True(c.Vm.LerDeNovoCommand.CanExecute(null));
        }
    }

    [Fact]
    public async Task As_outras_recusas_tambem_dizem_o_que_fazer()
    {
        var textos = new Dictionary<RecusaDaAvaliacao, string>
        {
            [RecusaDaAvaliacao.NaoEhDisco] = "Este aparelho não é um disco que dê para avaliar. Clique em Atualizar lista e escolha um disco na lista.",
            [RecusaDaAvaliacao.LeituraIncoerente] =
                "A leitura deste disco não veio completa nem coerente, então a avaliação não começou. Clique em Atualizar lista e tente outra vez.",
        };
        foreach (var (recusa, texto) in textos)
        {
            var (c, clique) = await EmAndamentoAsync();
            var lista = c.Vm.Discos;
            c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(recusa, null));
            await clique;
            Assert.Equal(texto, c.Vm.Faixa);
            Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
            Assert.Same(lista, c.Vm.Discos);
        }
    }

    [Fact]
    public async Task Disco_trocado_durante_o_teste_avisa_e_o_veredito_fica_sem_dados()
    {
        var (c, clique) = await EmAndamentoAsync();
        var feita = Feita(c.Avaliacao.Disco!);
        c.Avaliacao.Pendente.SetResult(feita with { Disco = feita.Disco! with { Avaliacao = feita.Disco.Avaliacao! with { DiscoTrocado = true } } });
        await clique;

        Assert.Equal("O disco lido depois do teste não é o mesmo lido antes, então a avaliação não vale. Deixe o disco "
            + "conectado do começo ao fim e faça a avaliação de novo.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        Assert.Equal(Veredito.SemDadosSuficientes, c.Vm.DiscoEscolhido!.Veredito);
        Assert.False(c.Vm.DiscoEscolhido.TemSuperficie);
        Assert.Equal("Superfície não testada · Regras " + Versao, c.Vm.DiscoEscolhido.Rodape);
    }

    [Fact]
    public async Task Disco_que_nao_respondeu_a_leitura_final_avisa_sem_dizer_que_foi_trocado()
    {
        var (c, clique) = await EmAndamentoAsync();
        var feita = Feita(c.Avaliacao.Disco!);
        c.Avaliacao.Pendente.SetResult(feita with
        {
            Disco = feita.Disco! with { Avaliacao = feita.Disco.Avaliacao! with { SemLeituraDeDepois = true } },
        });
        await clique;

        Assert.Equal("O disco parou de responder antes da leitura final, então não deu para comparar com a leitura de "
            + "antes. A causa pode ser o adaptador ou o cabo, e não o próprio disco. Se o disco estiver num adaptador USB, "
            + "use a opção \"Remover com segurança\" do Windows, desconecte o cabo USB e conecte de novo; se o disco for "
            + "interno, desligue o computador e tire-o da tomada antes de mexer no cabo (se nunca fez isso, peça ajuda a "
            + "quem entende). Depois clique em Atualizar lista e faça a avaliação outra vez.", c.Vm.Faixa);
        Assert.DoesNotContain("não é o mesmo", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        var d = c.Vm.DiscoEscolhido!;
        Assert.Equal(Veredito.UsarComRessalvas, d.Veredito);
        Assert.Contains("Comparação antes e depois", d.NaoAvaliados);
        Assert.StartsWith("O disco parou de responder antes da leitura final da avaliação", d.MotivoPrincipal);
    }

    [Fact]
    public async Task Erro_inesperado_mostra_a_janela_de_erro_e_libera_os_comandos()
    {
        var (c, clique) = await EmAndamentoAsync();
        var lista = c.Vm.Discos;
        c.Avaliacao.Pendente.SetException(new InvalidOperationException("quebrou-de-verdade"));
        await clique;

        var erro = Assert.Single(c.Dialogos.Erros);
        Assert.Equal("Não foi possível terminar a avaliação do disco.", erro.What);
        Assert.Contains("quebrou-de-verdade", erro.Details);
        Assert.Same(lista, c.Vm.Discos);
        Assert.Null(c.Vm.Avaliacao);
        Assert.Null(c.Vm.DiscoEmAvaliacao);
        Assert.Null(c.Vm.Faixa);
        Assert.True(c.Vm.LerDeNovoCommand.CanExecute(null));
        Assert.True(c.Vm.AbrirCommand.CanExecute(null));
        Assert.True(c.Vm.AvaliarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Erro_interno_na_superficie_registra_avisa_e_mantem_o_resultado_do_autoteste()
    {
        var (c, clique) = await EmAndamentoAsync();
        var disco = c.Avaliacao.Disco!;
        var marca = "quebrou-na-superficie-" + Guid.NewGuid().ToString("N");
        c.Avaliacao.Pendente.SetResult(new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, disco with
        {
            Avaliacao = new ResultadoDaAvaliacao(Cenas.Agora, ResultadoDoAutoteste.Falhou, null, [], false),
        }, new InvalidOperationException(marca)));
        await clique;

        Assert.Empty(c.Dialogos.Erros);   // nao abre a janela de erro: a avaliacao terminou
        Assert.Equal("A avaliação terminou sem o teste de superfície por causa de um erro do próprio programa. Os detalhes "
            + "foram para o registro de erros. Faça a avaliação de novo.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Aviso, c.Vm.TipoDaFaixa);
        Assert.Contains(marca, TestErrorLog.Read());
        // O autoteste que falhou nao se perde: o disco da lista ja tem o veredito dele.
        Assert.Equal(Veredito.NaoUsar, c.Vm.DiscoEscolhido!.Veredito);
        Assert.Null(c.Vm.Avaliacao);
        Assert.True(c.Vm.AvaliarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Disco_que_parou_de_responder_entre_os_passos_vira_faixa_e_nao_janela_de_erro()
    {
        var (c, clique) = await EmAndamentoAsync();
        var lista = c.Vm.Discos;
        c.Avaliacao.Pendente.SetException(new ErroDeLeitura("Abrir", 2, "Não foi possível abrir o disco 0."));
        await clique;

        Assert.Empty(c.Dialogos.Erros);
        Assert.Equal("A avaliação parou: não foi possível falar com o disco. Confira se ele continua conectado, clique em Atualizar "
            + "lista e tente outra vez.", c.Vm.Faixa);
        Assert.Equal(TipoDeFaixa.Erro, c.Vm.TipoDaFaixa);
        Assert.Same(lista, c.Vm.Discos);
        Assert.Null(c.Vm.Avaliacao);
        Assert.True(c.Vm.LerDeNovoCommand.CanExecute(null));
    }

    [Fact]
    public async Task Fechar_durante_a_avaliacao_pergunta_e_cancela()
    {
        var c = await ProntaAsync();
        Assert.True(await c.Vm.PodeFecharAsync());   // sem avaliacao: fecha sem perguntar
        Assert.Equal(0, c.Dialogos.FecharPerguntado);

        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        c.Dialogos.ConfirmaFechar = false;
        Assert.False(await c.Vm.PodeFecharAsync());
        Assert.Equal(1, c.Dialogos.FecharPerguntado);
        Assert.False(c.Avaliacao.Token.IsCancellationRequested);

        c.Dialogos.ConfirmaFechar = true;
        var disco = c.Avaliacao.Disco!;
        c.Avaliacao.AoCancelar = () => c.Avaliacao.Pendente.TrySetResult(Feita(disco, percentual: 12));
        Assert.True(await c.Vm.PodeFecharAsync());
        Assert.Equal(2, c.Dialogos.FecharPerguntado);
        Assert.True(c.Avaliacao.Token.IsCancellationRequested);
        await clique;
        Assert.Null(c.Vm.Avaliacao);
    }

    [Fact]
    public async Task Fechar_nao_espera_para_sempre_o_motor_que_nao_volta()
    {
        var c = await ProntaAsync();
        var clique = c.Vm.AvaliarCommand.ExecuteAsync(null);
        c.Vm.EsperaAoFechar = TimeSpan.FromMilliseconds(50);
        Assert.True(await c.Vm.PodeFecharAsync());
        Assert.True(c.Avaliacao.Token.IsCancellationRequested);
        Assert.False(clique.IsCompleted);
        // O limite padrao e o tempo de desistencia do motor com uma folga.
        Assert.True(JanelaPrincipalViewModel.EsperaPadraoAoFechar > TimeSpan.FromSeconds(new OpcoesDeSuperficie().SegundosParaDesistir));
    }

    [Fact]
    public async Task Avaliar_fica_desabilitado_para_arquivo_aberto_e_para_aparelho_que_nao_e_disco()
    {
        // Durante a leitura
        var lendo = Cenas.Criar(ServicoDeLeituraFalso.Pendente(out var pendente));
        var leitura = lendo.Vm.InicializarAsync();
        Assert.False(lendo.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Aguarde a leitura terminar.", lendo.Vm.AvaliarDisabledReason);
        pendente.SetResult(CapturaDeTeste.Carregar("rodada-3.json"));
        await leitura;
        Assert.True(lendo.Vm.AvaliarCommand.CanExecute(null));

        // Aparelho que nao e disco
        Cenas.Escolher(lendo.Vm, "BR25 UDISK");
        Assert.False(lendo.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Este aparelho não é um disco.", lendo.Vm.AvaliarDisabledReason);

        // Arquivo aberto
        var arquivo = Cenas.ComRelatorio("hd2.txt");
        Assert.True(arquivo.Vm.DiscoEscolhido!.EhDisco);
        Assert.False(arquivo.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Abra o programa nos discos deste computador: um arquivo não pode ser testado.", arquivo.Vm.AvaliarDisabledReason);

        // Leitura incoerente de um disco
        var captura = CapturaDeTeste.Carregar("rodada-3.json");
        var incoerente = Cenas.Criar(ServicoDeLeituraFalso.Devolvendo(captura with
        {
            Discos = captura.Discos.Select(d => d.Windows.Produto == Seagate2Tb
                ? d with { Coerencia = new Coerencia(false, ["Os blocos vieram de discos diferentes."]) }
                : d).ToList(),
        }));
        await incoerente.Vm.InicializarAsync();
        Cenas.Escolher(incoerente.Vm, Seagate2Tb);
        Assert.False(incoerente.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("A leitura deste disco veio incoerente. Clique em Atualizar lista antes de avaliar.", incoerente.Vm.AvaliarDisabledReason);

        // Nada escolhido
        lendo.Vm.DiscoEscolhido = null;
        Assert.False(lendo.Vm.AvaliarCommand.CanExecute(null));
        Assert.Equal("Escolha um disco na lista.", lendo.Vm.AvaliarDisabledReason);
    }

    [Fact]
    public void O_mapa_tem_legenda_em_texto_com_os_cinco_numeros()
    {
        var mapa = Mapa(500, lentos: 3, comErro: 2, semResposta: 1);
        Assert.Equal("Regiões boas: 500 · Regiões lentas: 3 · Regiões com erro: 2 · Regiões sem resposta: 1 · Regiões ainda não lidas: 494",
            AvaliacaoViewModel.LegendaDe(mapa, emAndamento: true));
        Assert.Equal("Regiões boas: 500 · Regiões lentas: 3 · Regiões com erro: 2 · Regiões sem resposta: 1 · Regiões não lidas: 494",
            AvaliacaoViewModel.LegendaDe(mapa, emAndamento: false));
    }
}
