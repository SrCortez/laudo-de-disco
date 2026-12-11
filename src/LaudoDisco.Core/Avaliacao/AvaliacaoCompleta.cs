using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Core.Avaliacao;

public enum PassoDaAvaliacao { LeituraDeAntes, Autoteste, Superficie, LeituraDeDepois, Pronto }

/// <summary>
/// Andamento da avaliacao completa. <see cref="PercentualDoAutoteste"/> so vem durante o autoteste;
/// <see cref="Autoteste"/> e o resultado dele, a partir do passo seguinte; <see cref="Superficie"/> e o andamento do
/// teste de superficie, durante ele.
/// </summary>
public sealed record AndamentoDaAvaliacao(
    PassoDaAvaliacao Passo, int? PercentualDoAutoteste, ResultadoDoAutoteste? Autoteste, AndamentoDaSuperficie? Superficie);

/// <summary>Por que a avaliacao nao comecou; <see cref="Nenhuma"/> quando ela foi feita.</summary>
public enum RecusaDaAvaliacao { Nenhuma, NaoEhDisco, DiscoMudou, LeituraIncoerente, DiscoSumiu }

/// <summary>
/// O que a avaliacao devolve. <see cref="Disco"/> e a leitura <b>de depois</b>, com
/// <see cref="DiscoCapturado.Avaliacao"/> preenchida; nulo quando a avaliacao foi recusada. Excecao: quando o disco nao
/// respondeu a leitura de depois (<see cref="ResultadoDaAvaliacao.SemLeituraDeDepois"/>), <see cref="Disco"/> e a
/// leitura <b>de antes</b>, a ultima que o disco respondeu, com a avaliacao.
/// <see cref="ErroInesperado"/> e o erro de programa (nao do disco) que deixou a superficie sem teste; nulo nos outros
/// casos. A avaliacao vale do mesmo jeito: quem chama registra o erro e avisa.
/// </summary>
public sealed record AvaliacaoFeita(RecusaDaAvaliacao Recusa, DiscoCapturado? Disco, Exception? ErroInesperado = null);

/// <summary>
/// A avaliacao completa de um disco, em sequencia: le de novo e confere que e o mesmo disco que a tela mostrou; roda
/// o autoteste curto do proprio disco (pulado com <c>soSuperficie</c>); le a superficie inteira, somente leitura;
/// le de novo e compara com a leitura de antes. Nunca escreve no disco.
/// <para>Cancelada em qualquer passo, ainda faz a leitura de depois e devolve o que tem: cancelada no autoteste, a
/// superficie nao roda (fica nula); cancelada na superficie, fica o resultado parcial dela. A fonte de blocos e os
/// canais abertos aqui sao fechados em todos os caminhos.</para>
/// <para>Nada que aconteca no passo da superficie joga fora a avaliacao: se a fonte nao abre (<see cref="ErroDeLeitura"/>)
/// ou o motor lanca, a superficie fica nula, a leitura de depois e feita e o resultado do autoteste fica. Erro que nao e
/// <see cref="ErroDeLeitura"/> nem cancelamento (defeito do programa) vai em <see cref="AvaliacaoFeita.ErroInesperado"/>,
/// para quem chama registrar e avisar.</para>
/// </summary>
public sealed class AvaliacaoCompleta(
    IFabricaDeCanais canais, IFabricaDeFontes fontes, LeitorDeDiscos leitor, TimeProvider relogio, OpcoesDeSuperficie opcoes)
{
    /// <summary>
    /// Limites de temperatura do NVMe, que trabalha mais quente que o HD: a unica troca de limite feita fora de
    /// <see cref="OpcoesDeSuperficie"/>.
    /// </summary>
    const int PausarAcimaDeNvme = 70;
    const int VoltarEmNvme = 65;

    /// <summary>
    /// Quanto a avaliacao espera pela leitura de depois. Um disco que responde leva menos de um segundo; um que parou de
    /// responder prende cada comando ate o tempo limite dele, em cada canal, e a tela ficava minutos parada. Passado o
    /// prazo, a avaliacao termina sem a leitura de depois (<see cref="ResultadoDaAvaliacao.SemLeituraDeDepois"/>) e a
    /// leitura presa termina sozinha, fora da linha, sem ninguem esperando por ela.
    /// </summary>
    public static readonly TimeSpan PrazoDaLeituraDeDepois = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Como a leitura de depois roda fora da linha da avaliacao (para poder ser deixada para tras quando o prazo vence).
    /// Os testes trocam por uma execucao na propria linha.
    /// </summary>
    public Func<Func<DiscoCapturado>, Task<DiscoCapturado>> ForaDaLinha { get; init; } = Task.Run;

    readonly Lock _trava = new();
    TesteDeSuperficie? _superficie;
    bool _pausaPedida;

    /// <summary>
    /// Pausa o teste de superficie a partir do proximo bloco. Pedida antes de a superficie comecar (na leitura de antes
    /// ou no autoteste), vale quando ela comecar: o primeiro bloco ja espera o <see cref="Continuar"/>. Nao pausa o
    /// autoteste, que o proprio disco roda.
    /// </summary>
    public void Pausar()
    {
        lock (_trava)
        {
            _pausaPedida = true;
            _superficie?.Pausar();
        }
    }

    /// <summary>Retoma a superficie pausada e desfaz a pausa pedida antes de ela comecar. Sem pausa, nao faz nada.</summary>
    public void Continuar()
    {
        lock (_trava)
        {
            _pausaPedida = false;
            _superficie?.Continuar();
        }
    }

    /// <param name="daTela">O disco como a tela o leu: a avaliacao so comeca se o disco no mesmo indice ainda for ele.</param>
    /// <param name="soSuperficie">Pula o autoteste (resultado <see cref="ResultadoDoAutoteste.NaoRodou"/>).</param>
    public async Task<AvaliacaoFeita> RodarAsync(DiscoCapturado daTela, bool soSuperficie,
        IProgress<AndamentoDaAvaliacao>? andamento, CancellationToken ct)
    {
        andamento?.Report(new(PassoDaAvaliacao.LeituraDeAntes, null, null, null));
        var descritor = canais.Listar().FirstOrDefault(d => d.Indice == daTela.Windows.Indice);
        if (descritor is null) return new AvaliacaoFeita(RecusaDaAvaliacao.DiscoSumiu, null);

        var antes = leitor.LerDisco(descritor);
        var leituraDeAntes = LeituraDeDisco.De(antes, OrigemDaLeitura.Direta);
        var recusa = Conferir(daTela, antes, leituraDeAntes);
        if (recusa != RecusaDaAvaliacao.Nenhuma) return new AvaliacaoFeita(recusa, null);

        var autoteste = ResultadoDoAutoteste.NaoRodou;
        if (!soSuperficie)
        {
            andamento?.Report(new(PassoDaAvaliacao.Autoteste, null, null, null));
            autoteste = await RodarAutotesteAsync(descritor, antes, andamento, ct).ConfigureAwait(false);
        }

        ResultadoDaSuperficie? superficie = null;
        Exception? erroInesperado = null;
        if (!ct.IsCancellationRequested)
        {
            andamento?.Report(new(PassoDaAvaliacao.Superficie, null, autoteste, null));
            try
            {
                superficie = await RodarSuperficieAsync(descritor, leituraDeAntes, autoteste, andamento, ct)
                    .ConfigureAwait(false);
            }
            catch (ErroDeLeitura)
            {
                // A superficie nao comecou (disco em uso, desligado, tamanho ilegivel): fica sem ela, o resto vale.
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Cancelada por quem pediu a avaliacao antes de a superficie comecar. Um cancelamento que nao veio
                // desse pedido e defeito do programa e cai no caso de baixo.
            }
            catch (Exception ex)
            {
                // Defeito do programa: nao derruba a avaliacao, mas vai junto para ser registrado.
                erroInesperado = ex;
            }
        }

        andamento?.Report(new(PassoDaAvaliacao.LeituraDeDepois, null, autoteste, null));
        var depois = await LerDepoisAsync(descritor).ConfigureAwait(false);
        // Sem identidade na leitura de depois (ou sem a leitura, que passou do prazo), o disco nao respondeu: nao da
        // para comparar, mas tambem nao e outro disco.
        var trocado = depois is not null && !AntesEDepois.MesmoDisco(antes, depois);
        var variacoes = depois is null || trocado
            ? []
            : AntesEDepois.Comparar(leituraDeAntes, LeituraDeDisco.De(depois, OrigemDaLeitura.Direta));
        var avaliacao = new ResultadoDaAvaliacao(
            relogio.GetUtcNow(), autoteste, superficie, variacoes, trocado, SemLeituraDeDepois: depois is null);
        andamento?.Report(new(PassoDaAvaliacao.Pronto, null, autoteste, null));
        return new AvaliacaoFeita(RecusaDaAvaliacao.Nenhuma, (depois ?? antes) with { Avaliacao = avaliacao }, erroInesperado);
    }

    /// <summary>
    /// A leitura de depois, com prazo (<see cref="PrazoDaLeituraDeDepois"/>). Nulo quando o disco nao respondeu: a
    /// leitura veio sem identidade ou nao voltou no prazo.
    /// </summary>
    async Task<DiscoCapturado?> LerDepoisAsync(DescritorWindows descritor)
    {
        try
        {
            var depois = await ForaDaLinha(() => leitor.LerDisco(descritor))
                .WaitAsync(PrazoDaLeituraDeDepois, relogio).ConfigureAwait(false);
            return AntesEDepois.TemIdentidade(depois) ? depois : null;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Aparelho que nao e disco e recusado antes de tudo. Depois, o disco precisa ser o mesmo da tela: com identidade
    /// legivel dos dois lados e diferente, o indice agora e de outro disco; sem identidade legivel nao da para provar,
    /// e a leitura e tida como incoerente, como a leitura que nao confere.
    /// </summary>
    static RecusaDaAvaliacao Conferir(DiscoCapturado daTela, DiscoCapturado antes, LeituraDeDisco leituraDeAntes)
    {
        if (daTela.NaoEhDisco || leituraDeAntes.NaoEhDisco
            || LeituraDeDisco.De(daTela, OrigemDaLeitura.Direta).NaoEhDisco)
            return RecusaDaAvaliacao.NaoEhDisco;
        if (!AntesEDepois.MesmoDisco(daTela, antes))
            return AntesEDepois.TemIdentidade(daTela) && AntesEDepois.TemIdentidade(antes)
                ? RecusaDaAvaliacao.DiscoMudou
                : RecusaDaAvaliacao.LeituraIncoerente;
        return leituraDeAntes.Coerente ? RecusaDaAvaliacao.Nenhuma : RecusaDaAvaliacao.LeituraIncoerente;
    }

    /// <summary>
    /// Abre os canais do disco e roda o autoteste pelo canal que leu a identidade na leitura de antes (o mesmo que o
    /// <see cref="LeitorDeDiscos"/> escolheu). Canal que nao abre vira <see cref="ResultadoDoAutoteste.NaoTerminou"/>.
    /// </summary>
    async Task<ResultadoDoAutoteste> RodarAutotesteAsync(DescritorWindows descritor, DiscoCapturado antes,
        IProgress<AndamentoDaAvaliacao>? andamento, CancellationToken ct)
    {
        IReadOnlyList<ICanalDeDisco> abertos;
        try
        {
            abertos = canais.Abrir(descritor);
        }
        catch (Exception)
        {
            return ResultadoDoAutoteste.NaoTerminou;
        }

        try
        {
            var canal = abertos.FirstOrDefault(c => c.Nome == antes.Canal) ?? abertos.FirstOrDefault();
            if (canal is null) return ResultadoDoAutoteste.NaoTerminou;
            var percentual = new Repasse<int>(p =>
                andamento?.Report(new(PassoDaAvaliacao.Autoteste, p, null, null)));
            return await new AutotesteCurto(canal, relogio).RodarAsync(percentual, ct).ConfigureAwait(false);
        }
        finally
        {
            Fechar(abertos);
        }
    }

    async Task<ResultadoDaSuperficie> RodarSuperficieAsync(DescritorWindows descritor, LeituraDeDisco leituraDeAntes,
        ResultadoDoAutoteste autoteste, IProgress<AndamentoDaAvaliacao>? andamento, CancellationToken ct)
    {
        var opcoesDoDisco = leituraDeAntes.Tipo == TipoDeDisco.Nvme
            ? opcoes with { PausarAcimaDe = PausarAcimaDeNvme, VoltarEm = VoltarEmNvme }
            : opcoes;
        var fonte = fontes.Abrir(descritor);
        try
        {
            var teste = new TesteDeSuperficie(
                fonte, new TermometroDoDisco(canais, descritor, leituraDeAntes), relogio, opcoesDoDisco);
            lock (_trava)
            {
                _superficie = teste;
                if (_pausaPedida) teste.Pausar();
            }
            try
            {
                var repasse = new Repasse<AndamentoDaSuperficie>(a =>
                    andamento?.Report(new(PassoDaAvaliacao.Superficie, null, autoteste, a)));
                return await teste.RodarAsync(repasse, ct).ConfigureAwait(false);
            }
            finally
            {
                lock (_trava) _superficie = null;
            }
        }
        finally
        {
            try { await fonte.DisposeAsync().ConfigureAwait(false); }
            catch (Exception) { /* fechar nao pode trocar o resultado nem o erro original */ }
        }
    }

    static void Fechar(IReadOnlyList<ICanalDeDisco> abertos)
    {
        foreach (var canal in abertos)
        {
            try { canal.Dispose(); } catch (Exception) { /* fechar nao pode derrubar a avaliacao */ }
        }
    }

    /// <summary>Repassa o relato na hora, na mesma linha (o <see cref="Progress{T}"/> mandaria para outro contexto).</summary>
    sealed class Repasse<T>(Action<T> acao) : IProgress<T>
    {
        public void Report(T value) => acao(value);
    }
}
