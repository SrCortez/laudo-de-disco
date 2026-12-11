using LaudoDisco.Core.Leitura;

namespace LaudoDisco.Core.Superficie;

/// <summary>
/// O motor do teste de superficie: le o disco inteiro do comeco ao fim, somente leitura, medindo cada bloco.
/// Tem tempo limite por bloco, pulo de trecho ruim, pausa (do usuario e por temperatura) e cancelamento que devolve
/// o resultado parcial sem lancar. Nao fecha a fonte: quem a abriu fecha.
/// </summary>
public sealed class TesteDeSuperficie
{
    readonly IFonteDeBlocos _fonte;
    readonly ITermometro? _termometro;
    readonly TimeProvider _relogio;
    readonly OpcoesDeSuperficie _opcoes;
    readonly long _fim;   // tamanho arredondado para baixo ao setor
    readonly Lock _trava = new();
    TaskCompletionSource? _retomada;   // nao nulo enquanto o usuario pede pausa

    public TesteDeSuperficie(IFonteDeBlocos fonte, ITermometro? termometro, TimeProvider relogio, OpcoesDeSuperficie opcoes)
    {
        _fonte = fonte;
        _termometro = termometro;
        _relogio = relogio;
        _opcoes = opcoes;
        int setor = fonte.BytesPorSetor;
        if (setor <= 0)
            throw new ArgumentException($"O disco informou setor de {setor} bytes.", nameof(fonte));
        if (fonte.Bytes < setor)
            throw new ArgumentException($"O disco informou {fonte.Bytes} bytes, menos que um setor.", nameof(fonte));
        _fim = fonte.Bytes - fonte.Bytes % setor;
    }

    /// <summary>Roda o teste. Cancelado por <paramref name="ct"/>, termina com <see cref="FimDaSuperficie.Cancelada"/>.</summary>
    public Task<ResultadoDaSuperficie> RodarAsync(IProgress<AndamentoDaSuperficie>? andamento, CancellationToken ct) =>
        new Rodada(this, andamento, ct).RodarAsync();

    /// <summary>Pausa a partir do proximo bloco.</summary>
    public void Pausar()
    {
        lock (_trava)
            _retomada ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Retoma do ponto em que pausou.</summary>
    public void Continuar()
    {
        TaskCompletionSource? retomada;
        lock (_trava)
        {
            retomada = _retomada;
            _retomada = null;
        }
        retomada?.TrySetResult();
    }

    Task? EsperaDoUsuario()
    {
        lock (_trava) return _retomada?.Task;
    }

    /// <summary>
    /// <see cref="Abandonado"/>: a leitura nao voltou nem do cancelamento. <see cref="Sumiu"/>: a fonte disse que o
    /// disco nao esta mais la (<see cref="DiscoSumiu"/>). Os dois param o teste sem contar o bloco.
    /// </summary>
    enum Desfecho { Lido, ComErro, SemResposta, Cancelado, Abandonado, Sumiu }

    /// <summary>Uma execucao do teste, com todo o estado que muda durante ela.</summary>
    sealed class Rodada(TesteDeSuperficie teste, IProgress<AndamentoDaSuperficie>? andamento, CancellationToken ct)
    {
        readonly OpcoesDeSuperficie _o = teste._opcoes;
        readonly TimeProvider _relogio = teste._relogio;
        readonly long _fim = teste._fim;
        readonly int _setor = teste._fonte.BytesPorSetor;
        readonly EstadoDoBloco[] _mapa =
            new EstadoDoBloco[(int)Math.Clamp(teste._fim / teste._fonte.BytesPorSetor, 1, Math.Max(1, teste._opcoes.CelulasDoMapa))];
        readonly Queue<(double Segundos, long Bytes)> _amostras = new();
        readonly long _inicio = teste._relogio.GetTimestamp();
        // Falhas (erro ou sem resposta) contadas desde a ultima leitura boa, e quantas falhas contadas cada celula tem.
        readonly List<(long Posicao, int Quantos, EstadoDoBloco Estado)> _falhasDoFim = [];
        readonly int[] _falhasDaCelula =
            new int[(int)Math.Clamp(teste._fim / teste._fonte.BytesPorSetor, 1, Math.Max(1, teste._opcoes.CelulasDoMapa))];

        long _posicao, _lidos, _pulados;
        (long Posicao, int Quantos)? _ultimoBom;   // ultimo bloco lido bem: a prova de que o disco ainda responde
        int _lentos, _comErro, _semResposta, _falhasSeguidas;
        double _pausadoPorTemperatura, _pausadoPeloUsuario;
        double? _inicioDaMedida;
        long? _ultimoRelato, _ultimaTemperatura;
        bool _vigiada, _esfriando, _esperandoUsuario;
        int? _temperatura, _maiorTemperatura;

        int Bloco => Math.Max(_setor, _o.BytesPorBloco - _o.BytesPorBloco % _setor);

        public async Task<ResultadoDaSuperficie> RodarAsync()
        {
            FimDaSuperficie fim;
            try
            {
                fim = await PercorrerAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                fim = FimDaSuperficie.Cancelada;
            }
            _esfriando = _esperandoUsuario = false;
            Relatar(forcar: true);
            return new ResultadoDaSuperficie(fim, _fim, _lidos, _pulados, _lentos, _comErro, _semResposta, [.. _mapa],
                Segundos(), _pausadoPorTemperatura, _vigiada, _maiorTemperatura);
        }

        async Task<FimDaSuperficie> PercorrerAsync()
        {
            // O disco pode estar parado: a primeira leitura so o faz girar e nao conta.
            await AntesDoBlocoAsync().ConfigureAwait(false);
            var (partida, _) = await LerAsync(0, (int)Math.Min(Bloco, _fim)).ConfigureAwait(false);
            if (partida == Desfecho.Cancelado) return FimDaSuperficie.Cancelada;
            if (partida is Desfecho.Abandonado or Desfecho.Sumiu) return FimDaSuperficie.DiscoParouDeResponder;
            if (partida == Desfecho.Lido) _ultimoBom = (0, (int)Math.Min(Bloco, _fim));
            _inicioDaMedida = SegundosAtivos();
            _amostras.Enqueue((_inicioDaMedida.Value, 0));

            while (_posicao < _fim)
            {
                await AntesDoBlocoAsync().ConfigureAwait(false);
                long posicao = _posicao;
                int quantos = (int)Math.Min(Bloco, _fim - posicao);
                var (desfecho, segundos) = await LerAsync(posicao, quantos).ConfigureAwait(false);
                if (desfecho == Desfecho.Cancelado) return FimDaSuperficie.Cancelada;

                var estado = desfecho switch
                {
                    Desfecho.Lido => segundos >= _o.SegundosDoBlocoLento ? EstadoDoBloco.Lento : EstadoDoBloco.Bom,
                    Desfecho.ComErro => EstadoDoBloco.ComErro,
                    _ => EstadoDoBloco.SemResposta,
                };
                var parou = desfecho is Desfecho.Abandonado or Desfecho.Sumiu;
                Contar(posicao, quantos, estado, abandonado: parou);
                Relatar(forcar: false);

                if (parou)
                {
                    DescontarFalhasColadasNaQueda();
                    return FimDaSuperficie.DiscoParouDeResponder;
                }
                if (desfecho == Desfecho.Lido) _ultimoBom = (posicao, quantos);
                bool vaiParar = _comErro + _semResposta >= _o.LimiteDeBlocosSemLeitura;
                bool vaiPular = _falhasSeguidas >= _o.FalhasSeguidasParaPular;
                // Antes de dar o trecho por ruim, le de novo um bloco que ja foi lido bem. Se nem ele volta, o disco
                // (ou o adaptador USB) parou de responder: as falhas nao sao trechos ruins. Visto em 08/12/2026.
                if ((vaiParar || vaiPular) && _ultimoBom is var (posicaoBoa, quantosBons))
                {
                    var (prova, _) = await LerAsync(posicaoBoa, quantosBons).ConfigureAwait(false);
                    if (prova == Desfecho.Cancelado) return FimDaSuperficie.Cancelada;
                    if (prova != Desfecho.Lido)
                    {
                        DescontarFalhasColadasNaQueda();
                        return FimDaSuperficie.DiscoParouDeResponder;
                    }
                    _falhasDoFim.Clear();   // o disco responde: as falhas sao dele mesmo
                }
                if (vaiParar) return FimDaSuperficie.ParadaPorExcessoDeFalhas;
                if (vaiPular) PularParaAProximaCelula();
            }
            return FimDaSuperficie.Completa;
        }

        /// <summary>
        /// Le com tempo limite. Sem resposta no limite, cancela; se a leitura cancelada nao voltar em
        /// SegundosParaDesistir, ela e abandonada.
        /// </summary>
        async Task<(Desfecho, double Segundos)> LerAsync(long posicao, int quantos)
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(_o.SegundosDeTempoLimite), _relogio);
            using var ligado = CancellationTokenSource.CreateLinkedTokenSource(ct, limite.Token);
            long inicio = _relogio.GetTimestamp();
            Task leitura;
            try
            {
                leitura = teste._fonte.LerAsync(posicao, quantos, ligado.Token).AsTask();
            }
            catch (Exception e)
            {
                leitura = Task.FromException(e);
            }

            if (!leitura.IsCompleted)
            {
                // Sinais por TaskCompletionSource: a continuacao segue na mesma linha que cancelou ou disparou o
                // temporizador (Task.Delay cancelado sempre troca de thread).
                var cancelada = new TaskCompletionSource();
                using (ligado.Token.UnsafeRegister(static s => ((TaskCompletionSource)s!).TrySetResult(), cancelada))
                {
                    await Task.WhenAny(leitura, cancelada.Task).ConfigureAwait(false);
                }
                if (!leitura.IsCompleted)
                {
                    var desistiu = new TaskCompletionSource();
                    using (_relogio.CreateTimer(static s => ((TaskCompletionSource)s!).TrySetResult(), desistiu,
                        TimeSpan.FromSeconds(_o.SegundosParaDesistir), Timeout.InfiniteTimeSpan))
                    {
                        if (await Task.WhenAny(leitura, desistiu.Task).ConfigureAwait(false) != leitura)
                        {
                            // Abandonada: a falha que vier depois nao pode ficar sem dono.
                            _ = leitura.ContinueWith(static t => _ = t.Exception, CancellationToken.None,
                                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                                TaskScheduler.Default);
                            return (Desfecho.Abandonado, 0);
                        }
                    }
                }
            }

            double segundos = _relogio.GetElapsedTime(inicio).TotalSeconds;
            try
            {
                await leitura.ConfigureAwait(false);
                return (Desfecho.Lido, segundos);
            }
            catch (DiscoSumiu)
            {
                return (Desfecho.Sumiu, segundos);
            }
            catch (ErroDeLeitura)
            {
                return (Desfecho.ComErro, segundos);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return (Desfecho.Cancelado, segundos);
            }
            catch (OperationCanceledException)
            {
                return (Desfecho.SemResposta, segundos);
            }
        }

        async Task AntesDoBlocoAsync()
        {
            ct.ThrowIfCancellationRequested();
            await EsperarOUsuarioAsync().ConfigureAwait(false);
            await VigiarTemperaturaAsync().ConfigureAwait(false);
        }

        async Task EsperarOUsuarioAsync()
        {
            var espera = teste.EsperaDoUsuario();
            if (espera is null) return;
            long inicio = _relogio.GetTimestamp();
            _esperandoUsuario = true;
            Relatar(forcar: true);   // mudanca de pausa sai na hora, fora do limite de um relato por segundo
            try
            {
                await espera.WaitAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                _esperandoUsuario = false;
                _pausadoPeloUsuario += _relogio.GetElapsedTime(inicio).TotalSeconds;
            }
            Relatar(forcar: true);
        }

        /// <summary>
        /// Le a temperatura a cada SegundosEntreTemperaturas. Disco que nao a informa e consultado de novo no proximo
        /// intervalo: a vigia liga na primeira leitura que der certo, e TemperaturaVigiada diz se alguma deu.
        /// </summary>
        async Task VigiarTemperaturaAsync()
        {
            if (teste._termometro is null) return;
            if (_ultimaTemperatura is long ultima && _relogio.GetElapsedTime(ultima).TotalSeconds < _o.SegundosEntreTemperaturas)
                return;
            int? graus = LerTemperatura();
            if (graus is null) return;
            _vigiada = true;
            if (graus > _o.PausarAcimaDe) await EsfriarAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Pausa ate a temperatura chegar a VoltarEm. Leitura que falha na pausa mantem a pausa, mas
        /// LeiturasSemTemperaturaParaRetomar falhas seguidas retomam o teste: a temperatura pode nao voltar mais.
        /// </summary>
        async Task EsfriarAsync()
        {
            long inicio = _relogio.GetTimestamp();
            _esfriando = true;
            Relatar(forcar: true);   // mudanca de pausa sai na hora, fora do limite de um relato por segundo
            try
            {
                int semTemperatura = 0;
                while (true)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_o.SegundosEntreTemperaturas), _relogio, ct).ConfigureAwait(false);
                    int? graus = LerTemperatura();
                    if (graus <= _o.VoltarEm) break;
                    semTemperatura = graus is null ? semTemperatura + 1 : 0;
                    if (semTemperatura >= _o.LeiturasSemTemperaturaParaRetomar) break;
                    Relatar(forcar: false);
                }
            }
            finally
            {
                _esfriando = false;
                _pausadoPorTemperatura += _relogio.GetElapsedTime(inicio).TotalSeconds;
            }
            Relatar(forcar: true);
        }

        int? LerTemperatura()
        {
            _ultimaTemperatura = _relogio.GetTimestamp();
            int? graus;
            try
            {
                graus = teste._termometro!.LerTemperatura();
            }
            catch (Exception)
            {
                graus = null;   // termometro que falha nao derruba o teste
            }
            if (graus is int g)
            {
                _temperatura = g;
                _maiorTemperatura = Math.Max(_maiorTemperatura ?? g, g);
            }
            return graus;
        }

        /// <param name="abandonado">
        /// O bloco em que o disco parou de responder (a leitura nao voltou nem do cancelamento, ou a fonte disse que o
        /// disco sumiu): marca a celula do mapa
        /// como <see cref="EstadoDoBloco.SemResposta"/>, para mostrar onde parou, mas nao entra em BlocosSemResposta. Esse
        /// fato vai so no <see cref="FimDaSuperficie.DiscoParouDeResponder"/>; bloco que estourou o tempo e voltou conta.
        /// </param>
        void Contar(long posicao, int quantos, EstadoDoBloco estado, bool abandonado = false)
        {
            _lidos += quantos;
            _posicao = posicao + quantos;
            switch (estado)
            {
                case EstadoDoBloco.Lento: _lentos++; break;
                case EstadoDoBloco.ComErro: _comErro++; break;
                case EstadoDoBloco.SemResposta when !abandonado: _semResposta++; break;
            }
            _falhasSeguidas = estado is EstadoDoBloco.ComErro or EstadoDoBloco.SemResposta ? _falhasSeguidas + 1 : 0;
            bool falhaContada = estado == EstadoDoBloco.ComErro || (estado == EstadoDoBloco.SemResposta && !abandonado);
            if (falhaContada) _falhasDoFim.Add((posicao, quantos, estado));
            else if (!abandonado) _falhasDoFim.Clear();
            for (int c = CelulaDe(posicao); c <= CelulaDe(posicao + quantos - 1); c++)
            {
                if (estado > _mapa[c]) _mapa[c] = estado;
                if (falhaContada) _falhasDaCelula[c]++;
            }

            double agora = SegundosAtivos();
            _amostras.Enqueue((agora, _lidos));
            while (_amostras.Count > 2 && _amostras.ElementAt(1).Segundos <= agora - 30) _amostras.Dequeue();
        }

        /// <summary>
        /// O disco caiu. As falhas sem nenhuma leitura boa depois delas podem ser a propria queda (visto num adaptador
        /// USB: a queda chega primeiro como erro de leitura), entao deixam de contar como trecho que o disco nao
        /// conseguiu ler; no mapa a celula passa a "sem resposta", que mostra onde parou. Falha com leitura boa depois
        /// continua contando.
        /// </summary>
        void DescontarFalhasColadasNaQueda()
        {
            foreach (var (posicao, quantos, estado) in _falhasDoFim)
            {
                if (estado == EstadoDoBloco.ComErro) _comErro--; else _semResposta--;
                for (int c = CelulaDe(posicao); c <= CelulaDe(posicao + quantos - 1); c++)
                    if (--_falhasDaCelula[c] == 0 && _mapa[c] == EstadoDoBloco.ComErro) _mapa[c] = EstadoDoBloco.SemResposta;
            }
            _falhasDoFim.Clear();
        }

        /// <summary>Salta o resto da celula do ultimo bloco lido (a celula ja guarda a falha).</summary>
        void PularParaAProximaCelula()
        {
            _falhasSeguidas = 0;
            int proxima = CelulaDe(_posicao - 1) + 1;
            long alvo = proxima >= _mapa.Length ? _fim : InicioDa(proxima);
            alvo = Math.Min(_fim, (alvo + _setor - 1) / _setor * _setor);
            if (alvo <= _posicao) return;
            _pulados += alvo - _posicao;
            _posicao = alvo;
        }

        int CelulaDe(long posicao) => (int)((Int128)posicao * _mapa.Length / _fim);

        long InicioDa(int celula) => (long)(((Int128)celula * _fim + _mapa.Length - 1) / _mapa.Length);

        double Segundos() => _relogio.GetElapsedTime(_inicio).TotalSeconds;

        double SegundosAtivos() => Segundos() - _pausadoPorTemperatura - _pausadoPeloUsuario;

        void Relatar(bool forcar)
        {
            if (andamento is null) return;
            long agora = _relogio.GetTimestamp();
            if (!forcar && _ultimoRelato is long ultimo && _relogio.GetElapsedTime(ultimo, agora) < TimeSpan.FromSeconds(1))
                return;
            _ultimoRelato = agora;

            double velocidade = 0;
            double? faltam = null;
            if (_amostras.Count >= 2)
            {
                var (t0, b0) = _amostras.Peek();
                var (t1, b1) = _amostras.Last();
                if (t1 > t0) velocidade = (b1 - b0) / (t1 - t0);
                if (t1 - _inicioDaMedida >= 10 && velocidade > 0) faltam = (_fim - _posicao) / velocidade;
            }
            andamento.Report(new AndamentoDaSuperficie(_lidos, _fim, velocidade, faltam, [.. _mapa], _temperatura,
                _esfriando, _esperandoUsuario, _lentos, _comErro, _semResposta));
        }
    }
}
