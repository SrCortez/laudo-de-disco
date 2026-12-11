using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Tests.Superficie;

public class TesteDeSuperficieTestes
{
    // Disco falso de 40 blocos de 4096 bytes e mapa de 10 celulas: cada celula cobre 4 blocos.
    const int B = 4096;
    const long Bytes = 40 * B;
    static readonly OpcoesDeSuperficie Pequenas = new(BytesPorBloco: B, CelulasDoMapa: 10);

    readonly RelogioFalso _relogio = new();

    TesteDeSuperficie Teste(FonteFalsa fonte, ITermometro? termometro = null, OpcoesDeSuperficie? opcoes = null) =>
        new(fonte, termometro, _relogio, opcoes ?? Pequenas);

    /// <summary>Roda o teste andando o relogio falso de temporizador em temporizador ate terminar.</summary>
    async Task<ResultadoDaSuperficie> Rodar(TesteDeSuperficie teste, IProgress<AndamentoDaSuperficie>? andamento = null,
        CancellationToken ct = default)
    {
        var tarefa = teste.RodarAsync(andamento, ct);
        for (int passos = 0; !tarefa.IsCompleted; passos++)
            if (passos > 100_000 || !_relogio.AvancarAteOProximo())
                throw new InvalidOperationException("O teste parou esperando algo que nao e o relogio.");
        return await tarefa;
    }

    [Fact]
    public async Task Disco_bom_termina_completo_com_o_mapa_todo_bom()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento);

        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.True(r.Completa);
        Assert.Equal(Bytes, r.BytesDoDisco);
        Assert.Equal(Bytes, r.BytesLidos);
        Assert.Equal(0, r.BytesPulados);
        Assert.Equal(100, r.PercentualLido);
        Assert.Equal(10, r.Mapa.Count);
        Assert.All(r.Mapa, e => Assert.Equal(EstadoDoBloco.Bom, e));
        Assert.Equal((0, 0, 0), (r.BlocosLentos, r.BlocosComErro, r.BlocosSemResposta));
        Assert.False(r.TemperaturaVigiada);
        Assert.Null(r.MaiorTemperatura);
        // Do comeco ao fim, um bloco por vez; o primeiro duas vezes.
        Assert.Equal([0L, .. Enumerable.Range(0, 40).Select(i => (long)i * B)], fonte.Leituras.Select(l => l.Posicao));
        Assert.All(fonte.Leituras, l => Assert.Equal(B, l.Quantos));
        // Tudo no mesmo instante: um relato depois do primeiro bloco e o do fim, sempre.
        Assert.Equal(2, andamento.Relatos.Count);
        Assert.Equal(Bytes, andamento.Relatos[^1].Andamento.BytesLidos);
    }

    [Fact]
    public async Task Bloco_que_demora_um_segundo_e_lento_e_o_de_meio_segundo_nao()
    {
        var fonte = new FonteFalsa(_relogio, Bytes)
            .Com(2 * B, new Comportamento.Demora(1))
            .Com(5 * B, new Comportamento.Demora(0.5));

        var r = await Rodar(Teste(fonte));

        Assert.Equal(1, r.BlocosLentos);
        Assert.Equal(EstadoDoBloco.Lento, r.Mapa[0]);
        Assert.Equal(EstadoDoBloco.Bom, r.Mapa[1]);
        Assert.True(r.Completa);
    }

    [Fact]
    public async Task Erro_de_leitura_marca_o_bloco_e_o_teste_segue()
    {
        var fonte = new FonteFalsa(_relogio, Bytes).Com(5 * B, new Comportamento.Erro());

        var r = await Rodar(Teste(fonte));

        Assert.Equal(1, r.BlocosComErro);
        Assert.Equal(EstadoDoBloco.ComErro, r.Mapa[1]);
        Assert.Equal(EstadoDoBloco.Bom, r.Mapa[2]);
        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.Equal(Bytes, r.BytesLidos);
        Assert.Equal(39L * B, fonte.Leituras[^1].Posicao);
    }

    [Fact]
    public async Task Bloco_sem_resposta_e_cancelado_no_tempo_limite_e_o_teste_segue()
    {
        var fonte = new FonteFalsa(_relogio, Bytes).Com(5 * B, new Comportamento.NuncaResponde());

        var r = await Rodar(Teste(fonte));

        Assert.Equal(1, r.BlocosSemResposta);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[1]);
        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.Equal(20, r.SegundosDeTeste);
        Assert.Equal(39L * B, fonte.Leituras[^1].Posicao);
    }

    [Fact]
    public async Task Tres_falhas_seguidas_pulam_para_a_proxima_celula_e_contam_bytes_pulados()
    {
        // Celula 1 = blocos 4 a 7. Falham 4, 5 e 6: o 7 e pulado e o teste segue no 8.
        var fonte = new FonteFalsa(_relogio, Bytes)
            .Com(4 * B, new Comportamento.Erro())
            .Com(5 * B, new Comportamento.NuncaResponde())
            .Com(6 * B, new Comportamento.Erro());

        var r = await Rodar(Teste(fonte));

        Assert.DoesNotContain(fonte.Leituras, l => l.Posicao == 7 * B);
        Assert.Contains(fonte.Leituras, l => l.Posicao == 8 * B);
        Assert.Equal(B, r.BytesPulados);
        Assert.Equal(Bytes - B, r.BytesLidos);
        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.False(r.Completa);
        Assert.Equal(97, r.PercentualLido);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[1]);
        Assert.Equal(EstadoDoBloco.Bom, r.Mapa[2]);
    }

    [Fact]
    public async Task Trinta_sem_resposta_param_o_teste()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 1; i < 40; i++) fonte.Com((long)i * B, new Comportamento.NuncaResponde());

        var r = await Rodar(Teste(fonte, opcoes: Pequenas with { FalhasSeguidasParaPular = 1000 }));

        Assert.Equal(FimDaSuperficie.ParadaPorExcessoDeFalhas, r.Fim);
        Assert.Equal(30, r.BlocosSemResposta);
        Assert.Equal(30L * B, fonte.Leituras[^2].Posicao);
        Assert.Equal(0L, fonte.Leituras[^1].Posicao);   // a prova: relê o ultimo bloco bom antes de parar
        Assert.False(r.Completa);
    }

    [Fact]
    public async Task Trinta_com_erro_de_leitura_param_o_teste()
    {
        // Disco ruim de verdade: cada trecho ilegivel volta com erro (quase no tempo limite), nao como sem resposta.
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 1; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Erro());

        var r = await Rodar(Teste(fonte, opcoes: Pequenas with { FalhasSeguidasParaPular = 1000 }));

        Assert.Equal(FimDaSuperficie.ParadaPorExcessoDeFalhas, r.Fim);
        Assert.Equal(30, r.BlocosComErro);
        Assert.Equal(0, r.BlocosSemResposta);
        Assert.Equal(30L * B, fonte.Leituras[^2].Posicao);
        Assert.Equal(0L, fonte.Leituras[^1].Posicao);   // a prova: relê o ultimo bloco bom antes de parar
        Assert.False(r.Completa);
    }

    [Fact]
    public async Task Vinte_com_erro_e_dez_sem_resposta_param_o_teste()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 1; i < 40; i++)
            fonte.Com((long)i * B, i % 3 == 0 ? new Comportamento.NuncaResponde() : new Comportamento.Erro());

        var r = await Rodar(Teste(fonte, opcoes: Pequenas with { FalhasSeguidasParaPular = 1000 }));

        Assert.Equal(FimDaSuperficie.ParadaPorExcessoDeFalhas, r.Fim);
        Assert.Equal(20, r.BlocosComErro);
        Assert.Equal(10, r.BlocosSemResposta);
        Assert.Equal(30L * B, fonte.Leituras[^2].Posicao);
        Assert.Equal(0L, fonte.Leituras[^1].Posicao);   // a prova: relê o ultimo bloco bom antes de parar
    }

    [Fact]
    public async Task Vinte_e_nove_trechos_sem_leitura_no_total_nao_param_o_teste()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 1; i <= 29; i++)
            fonte.Com((long)i * B, i % 3 == 0 ? new Comportamento.NuncaResponde() : new Comportamento.Erro());

        var r = await Rodar(Teste(fonte, opcoes: Pequenas with { FalhasSeguidasParaPular = 1000 }));

        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.Equal(29, r.BlocosComErro + r.BlocosSemResposta);
        Assert.Equal(Bytes, r.BytesLidos);
    }

    [Fact]
    public async Task Fonte_que_nunca_responde_nem_ao_cancelamento_termina_como_disco_parou_de_responder()
    {
        var fonte = new FonteFalsa(_relogio, Bytes).Com(5 * B, new Comportamento.NuncaRespondeNemAoCancelamento());

        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento);

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.False(r.Completa);
        Assert.Equal(5L * B, fonte.Leituras[^1].Posicao);
        Assert.Equal(TimeSpan.FromSeconds(20 + 30), _relogio.Decorrido);   // tempo limite + desistencia
        // O bloco abandonado aparece no mapa, mas nao conta como trecho sem leitura: o fato e o Fim.
        Assert.Equal(0, r.BlocosSemResposta);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[1]);
        Assert.Equal(0, andamento.Relatos[^1].Andamento.BlocosSemResposta);
        Assert.Equal(EstadoDoBloco.SemResposta, andamento.Relatos[^1].Andamento.Mapa[1]);
    }

    [Fact]
    public async Task Disco_que_sumiu_para_na_hora_como_parou_de_responder_sem_contar_trecho_falso()
    {
        // Um trecho ilegivel de verdade no bloco 2; o disco some no bloco 5 e toda leitura dali em diante falha na hora.
        var fonte = new FonteFalsa(_relogio, Bytes).Com(2 * B, new Comportamento.Erro());
        for (int i = 5; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Sumiu());
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento);

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Equal(5L * B, fonte.Leituras[^1].Posicao);   // parou no primeiro bloco do disco sumido
        Assert.Equal(TimeSpan.Zero, _relogio.Decorrido);    // sem esperar tempo limite
        Assert.Equal(1, r.BlocosComErro);                   // o trecho ilegivel de antes continua contando
        Assert.Equal(0, r.BlocosSemResposta);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[1]); // mostra onde parou
        Assert.Equal(1, andamento.Relatos[^1].Andamento.BlocosComErro);
        Assert.Equal(0, andamento.Relatos[^1].Andamento.BlocosSemResposta);
        Assert.False(r.Completa);
    }

    [Fact]
    public async Task Erro_colado_na_queda_do_disco_nao_conta_como_trecho_ilegivel()
    {
        // Visto no Seagate 500 GB em adaptador USB (08/12/2026): a queda chega primeiro como erro de leitura e so o
        // bloco seguinte e reconhecido como disco sumido. O erro de antes (bloco 2, com leitura boa depois) continua.
        var fonte = new FonteFalsa(_relogio, Bytes).Com(2 * B, new Comportamento.Erro())
            .Com(7 * B, new Comportamento.Erro()).Com(8 * B, new Comportamento.Erro());
        for (int i = 9; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Sumiu());
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento);

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Equal(1, r.BlocosComErro);
        Assert.Equal(0, r.BlocosSemResposta);
        Assert.Equal(1, r.Mapa.Count(c => c == EstadoDoBloco.ComErro));   // so a celula do bloco 2
        Assert.Contains(EstadoDoBloco.SemResposta, r.Mapa);              // mostra onde parou
        Assert.Equal(1, andamento.Relatos[^1].Andamento.BlocosComErro);
    }

    [Fact]
    public async Task Disco_que_para_de_responder_devolvendo_erro_nao_vira_trecho_ilegivel()
    {
        // Visto no Hitachi 160 GB em adaptador USB (08/12/2026): depois de um reset do adaptador toda leitura volta
        // com erro comum, ate a de um bloco que ja tinha sido lido bem. Nao sao trechos ruins: o disco caiu.
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 5; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Erro());
        fonte.AoLer = posicao => { if (posicao == 5L * B) fonte.Com(4L * B, new Comportamento.Erro()); };

        var r = await Rodar(Teste(fonte));

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Equal(0, r.BlocosComErro);
        Assert.Equal(0, r.BlocosSemResposta);
        Assert.DoesNotContain(EstadoDoBloco.ComErro, r.Mapa);
        Assert.Contains(EstadoDoBloco.SemResposta, r.Mapa);   // mostra onde parou
        Assert.Equal(4L * B, fonte.Leituras[^1].Posicao);     // parou na prova, sem esperar 30 falhas
    }

    [Fact]
    public async Task Trecho_ruim_com_o_disco_respondendo_continua_contando_e_o_teste_segue()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 5; i < 8; i++) fonte.Com((long)i * B, new Comportamento.Erro());

        var r = await Rodar(Teste(fonte));

        Assert.Equal(FimDaSuperficie.Completa, r.Fim);
        Assert.Equal(3, r.BlocosComErro);
    }

    [Fact]
    public async Task Erro_seguido_de_leitura_boa_continua_contando_mesmo_que_o_disco_caia_depois()
    {
        var fonte = new FonteFalsa(_relogio, Bytes).Com(7 * B, new Comportamento.Erro());
        for (int i = 9; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Sumiu());

        var r = await Rodar(Teste(fonte));

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Equal(1, r.BlocosComErro);
    }

    [Fact]
    public async Task Disco_que_sumiu_na_primeira_leitura_para_sem_ler_nada()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 0; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Sumiu());

        var r = await Rodar(Teste(fonte));

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Single(fonte.Leituras);
        Assert.Equal((0, 0, 0), (r.BlocosLentos, r.BlocosComErro, r.BlocosSemResposta));
        Assert.Equal(0, r.BytesLidos);
    }

    [Fact]
    public async Task Bloco_que_voltou_do_cancelamento_antes_de_o_disco_parar_continua_contando_como_sem_resposta()
    {
        var fonte = new FonteFalsa(_relogio, Bytes)
            .Com(2 * B, new Comportamento.NuncaResponde())
            .Com(9 * B, new Comportamento.NuncaRespondeNemAoCancelamento());
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento);

        Assert.Equal(FimDaSuperficie.DiscoParouDeResponder, r.Fim);
        Assert.Equal(1, r.BlocosSemResposta);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[0]);
        Assert.Equal(EstadoDoBloco.SemResposta, r.Mapa[2]);
        Assert.Equal(1, andamento.Relatos[^1].Andamento.BlocosSemResposta);
    }

    [Fact]
    public async Task Acima_de_55_graus_pausa_e_volta_em_50()
    {
        var fonte = BlocosDeMeioSegundo();
        var termometro = new TermometroFalso(40, 58, 54, 50, 45);
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte, termometro, Pequenas with { SegundosEntreTemperaturas = 2 }), andamento);

        // 40 graus ao comecar; 58 aos 2 s pausa; 54 aos 4 s continua pausado; 50 aos 6 s volta.
        Assert.Equal(4, r.SegundosPausadoPorTemperatura);
        Assert.Equal(58, r.MaiorTemperatura);
        Assert.True(r.TemperaturaVigiada);
        Assert.True(r.Completa);
        // A mudanca de pausa sai na hora, mesmo com um relato de andamento no mesmo instante (aos 2 s).
        var entrou = Assert.Single(andamento.Relatos, a => a.Andamento.PausadoPorTemperatura && a.Andamento.Temperatura == 58);
        Assert.Equal(TimeSpan.FromSeconds(2), entrou.Quando);
        Assert.Contains(andamento.Relatos, a => a.Andamento.PausadoPorTemperatura && a.Andamento.Temperatura == 54);
        Assert.Contains(andamento.Relatos,
            a => a.Quando == TimeSpan.FromSeconds(6) && !a.Andamento.PausadoPorTemperatura && a.Andamento.Temperatura == 50);
        Assert.False(andamento.Relatos[^1].Andamento.PausadoPorTemperatura);
    }

    [Fact]
    public async Task Disco_que_nunca_informa_a_temperatura_roda_sem_vigia_e_segue_tentando()
    {
        var termometro = new TermometroFalso((int?)null);
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(BlocosDeMeioSegundo(), termometro, Pequenas with { SegundosEntreTemperaturas = 2 }), andamento);

        Assert.False(r.TemperaturaVigiada);
        Assert.True(termometro.Leituras > 5);   // tenta de novo a cada intervalo, nao desiste na primeira
        Assert.Null(r.MaiorTemperatura);
        Assert.Equal(0, r.SegundosPausadoPorTemperatura);
        Assert.True(r.Completa);
        Assert.All(andamento.Relatos, a => Assert.Null(a.Andamento.Temperatura));
    }

    [Fact]
    public async Task Temperatura_que_so_aparece_depois_do_comeco_liga_a_vigia()
    {
        // Sem leitura aos 0 s e aos 2 s; 58 graus aos 4 s pausa; 50 aos 6 s volta.
        var termometro = new TermometroFalso(null, null, 58, 50, 45);

        var r = await Rodar(Teste(BlocosDeMeioSegundo(), termometro, Pequenas with { SegundosEntreTemperaturas = 2 }));

        Assert.True(r.TemperaturaVigiada);
        Assert.Equal(58, r.MaiorTemperatura);
        Assert.Equal(2, r.SegundosPausadoPorTemperatura);
        Assert.True(r.Completa);
    }

    [Fact]
    public async Task Na_pausa_por_calor_tres_leituras_seguidas_sem_temperatura_retomam_o_teste()
    {
        // 40 ao comecar; 58 aos 2 s pausa. Na pausa: nada aos 4 e 6 s, 57 aos 8 s (a conta recomeca), nada aos 10, 12
        // e 14 s: na terceira seguida o teste volta, sem esperar a temperatura que talvez nao venha mais.
        var termometro = new TermometroFalso(40, 58, null, null, 57, null, null, null, 40);
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(BlocosDeMeioSegundo(), termometro, Pequenas with { SegundosEntreTemperaturas = 2 }), andamento);

        Assert.Equal(12, r.SegundosPausadoPorTemperatura);
        Assert.True(r.TemperaturaVigiada);
        Assert.True(r.Completa);
        Assert.Contains(andamento.Relatos,
            a => a.Quando == TimeSpan.FromSeconds(14) && !a.Andamento.PausadoPorTemperatura);
        // Leitura que falha nao apaga a ultima temperatura conhecida: a janela continua mostrando 57.
        Assert.Contains(andamento.Relatos, a => a.Quando == TimeSpan.FromSeconds(12) && a.Andamento.Temperatura == 57);
    }

    [Fact]
    public async Task Termometro_que_falha_no_meio_nao_derruba_o_teste()
    {
        var termometro = new TermometroFalso(40, 40, null, 41) { Falhas = { 1 } };

        var r = await Rodar(Teste(BlocosDeMeioSegundo(), termometro, Pequenas with { SegundosEntreTemperaturas = 2 }));

        Assert.True(r.Completa);
        Assert.True(r.TemperaturaVigiada);
        Assert.Equal(41, r.MaiorTemperatura);
        Assert.True(termometro.Leituras > 3);
        Assert.Equal(0, r.SegundosPausadoPorTemperatura);
    }

    [Fact]
    public async Task Pausar_para_no_proximo_bloco_e_continuar_retoma_do_mesmo_ponto()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        TesteDeSuperficie teste = Teste(fonte);
        fonte.AoLer = p => { if (p == 3 * B) teste.Pausar(); };
        var andamento = new AndamentoGuardado(_relogio);

        var tarefa = teste.RodarAsync(andamento, CancellationToken.None);

        Assert.False(tarefa.IsCompleted);
        Assert.Equal(3L * B, fonte.Leituras[^1].Posicao);   // o bloco em andamento terminou; o proximo nao comecou
        // Tudo no instante 0: o relato do primeiro bloco ja saiu, e mesmo assim a pausa e relatada na hora.
        Assert.True(andamento.Relatos[^1].Andamento.PausadoPeloUsuario);
        Assert.Equal(4L * B, andamento.Relatos[^1].Andamento.BytesLidos);
        int lidas = fonte.Leituras.Count;
        _relogio.Avancar(TimeSpan.FromSeconds(100));
        Assert.Equal(lidas, fonte.Leituras.Count);

        teste.Continuar();
        var r = await tarefa.WaitAsync(TimeSpan.FromSeconds(10));

        // A volta tambem sai na hora: o relato seguinte ao da pausa ja nao esta pausado, antes do bloco 4.
        int pausa = andamento.Relatos.FindIndex(a => a.Andamento.PausadoPeloUsuario);
        Assert.False(andamento.Relatos[pausa + 1].Andamento.PausadoPeloUsuario);
        Assert.Equal(4L * B, andamento.Relatos[pausa + 1].Andamento.BytesLidos);
        Assert.True(r.Completa);
        Assert.Equal([0L, .. Enumerable.Range(0, 40).Select(i => (long)i * B)], fonte.Leituras.Select(l => l.Posicao));
    }

    [Fact]
    public async Task Cancelar_devolve_resultado_parcial_sem_lancar()
    {
        using var cts = new CancellationTokenSource();
        var fonte = new FonteFalsa(_relogio, Bytes);
        fonte.AoLer = p => { if (p == 10 * B) cts.Cancel(); };
        var andamento = new AndamentoGuardado(_relogio);

        var r = await Rodar(Teste(fonte), andamento, cts.Token);

        Assert.Equal(FimDaSuperficie.Cancelada, r.Fim);
        Assert.False(r.Completa);
        Assert.Equal(10L * B, r.BytesLidos);
        Assert.Equal(25, r.PercentualLido);
        Assert.True(r.PercentualLido < 100);
        Assert.Equal(EstadoDoBloco.Bom, r.Mapa[1]);
        Assert.Equal(EstadoDoBloco.NaoLido, r.Mapa[3]);
        Assert.Equal(10L * B, andamento.Relatos[^1].Andamento.BytesLidos);
    }

    [Fact]
    public async Task Cancelar_com_o_teste_pausado_tambem_devolve_resultado_parcial()
    {
        using var cts = new CancellationTokenSource();
        var fonte = new FonteFalsa(_relogio, Bytes);
        TesteDeSuperficie teste = Teste(fonte);
        fonte.AoLer = p => { if (p == 3 * B) teste.Pausar(); };
        var tarefa = teste.RodarAsync(null, cts.Token);

        await cts.CancelAsync();
        var r = await tarefa.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(FimDaSuperficie.Cancelada, r.Fim);
        Assert.Equal(4L * B, r.BytesLidos);
    }

    [Fact]
    public async Task Ultimo_bloco_menor_e_lido_ate_o_fim_do_ultimo_setor()
    {
        // 10 blocos, mais 3 setores de 512, mais 100 bytes que nao fecham um setor.
        var fonte = new FonteFalsa(_relogio, 10 * B + 3 * 512 + 100);

        var r = await Rodar(Teste(fonte));

        Assert.Equal((10L * B, 3 * 512), fonte.Leituras[^1]);
        Assert.Equal(10L * B + 3 * 512, r.BytesDoDisco);
        Assert.Equal(r.BytesDoDisco, r.BytesLidos);
        Assert.Equal(100, r.PercentualLido);
        Assert.True(r.Completa);
        Assert.All(r.Mapa, e => Assert.Equal(EstadoDoBloco.Bom, e));
    }

    [Fact]
    public async Task O_primeiro_bloco_nao_conta_o_tempo_de_partida()
    {
        // O disco parado leva 5 s para girar na primeira leitura; a segunda e imediata.
        var fonte = new FonteFalsa(_relogio, Bytes).Com(0, new Comportamento.Demora(5), new Comportamento.Demora(0));

        var r = await Rodar(Teste(fonte));

        Assert.Equal((0L, 0L), (fonte.Leituras[0].Posicao, fonte.Leituras[1].Posicao));
        Assert.Equal(0, r.BlocosLentos);
        Assert.Equal(EstadoDoBloco.Bom, r.Mapa[0]);
        Assert.Equal(5, r.SegundosDeTeste);
        Assert.Equal(Bytes, r.BytesLidos);
    }

    [Fact]
    public async Task Andamento_sai_no_maximo_uma_vez_por_segundo_com_velocidade_e_tempo_que_falta()
    {
        // 80 blocos de 1/4 de segundo: 16384 bytes por segundo, 20 s de leitura.
        var fonte = new FonteFalsa(_relogio, 80 * B);
        for (int i = 0; i < 80; i++) fonte.Com((long)i * B, new Comportamento.Demora(0.25));
        var andamento = new AndamentoGuardado(_relogio);

        await Rodar(Teste(fonte), andamento);

        var relatos = andamento.Relatos;
        for (int i = 1; i < relatos.Count - 1; i++)
            Assert.True(relatos[i].Quando - relatos[i - 1].Quando >= TimeSpan.FromSeconds(1), $"relato {i}");
        Assert.Equal(80L * B, relatos[^1].Andamento.BytesLidos);
        Assert.Equal(80L * B, relatos[^1].Andamento.BytesDoDisco);
        // A medida comeca depois da partida (0,25 s): antes de 10 s medidos, nao ha tempo que falta.
        Assert.All(relatos.Where(a => a.Quando < TimeSpan.FromSeconds(10.25)), a => Assert.Null(a.Andamento.SegundosQueFaltam));
        var aos10 = relatos.First(a => a.Quando >= TimeSpan.FromSeconds(10.25));
        Assert.Equal(16384, aos10.Andamento.BytesPorSegundo, 3);
        Assert.Equal((80 * B - aos10.Andamento.BytesLidos) / 16384.0, aos10.Andamento.SegundosQueFaltam!.Value, 3);
    }

    [Fact]
    public void Disco_de_tamanho_zero_e_recusado()
    {
        var vazia = new FonteFalsa(_relogio, 0);
        var menorQueUmSetor = new FonteFalsa(_relogio, 511);

        Assert.Throws<ArgumentException>(() => Teste(vazia));
        Assert.Throws<ArgumentException>(() => Teste(menorQueUmSetor));
        Assert.Empty(vazia.Leituras);
        Assert.Empty(menorQueUmSetor.Leituras);
    }

    FonteFalsa BlocosDeMeioSegundo()
    {
        var fonte = new FonteFalsa(_relogio, Bytes);
        for (int i = 0; i < 40; i++) fonte.Com((long)i * B, new Comportamento.Demora(0.5));
        return fonte;
    }
}
