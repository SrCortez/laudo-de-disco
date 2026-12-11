namespace LaudoDisco.Core.Tests.Superficie;

/// <summary>
/// Relogio que so anda quando o teste manda. Os temporizadores disparam dentro de <see cref="Avancar"/>, na ordem
/// do vencimento, entao <c>CancellationTokenSource(tempo, relogio)</c> e <c>Task.Delay(tempo, relogio)</c> funcionam
/// sem espera real.
/// </summary>
public sealed class RelogioFalso : TimeProvider
{
    static readonly DateTimeOffset Origem = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    readonly Lock _trava = new();
    readonly List<TemporizadorFalso> _temporizadores = [];
    long _agora;
    long _ordem;

    public override DateTimeOffset GetUtcNow() => Origem.AddTicks(Interlocked.Read(ref _agora));
    public override long GetTimestamp() => Interlocked.Read(ref _agora);
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <summary>Tempo andado desde a criacao.</summary>
    public TimeSpan Decorrido => TimeSpan.FromTicks(Interlocked.Read(ref _agora));

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var temporizador = new TemporizadorFalso(this, callback, state);
        temporizador.Change(dueTime, period);
        return temporizador;
    }

    /// <summary>Anda o relogio, disparando cada temporizador vencido no instante em que vence.</summary>
    public void Avancar(TimeSpan quanto)
    {
        long alvo = Interlocked.Read(ref _agora) + quanto.Ticks;
        while (true)
        {
            TemporizadorFalso? proximo;
            lock (_trava)
                proximo = _temporizadores.Where(t => t.Vence <= alvo).MinBy(t => (t.Vence, t.Ordem));
            if (proximo is null) break;
            Interlocked.Exchange(ref _agora, Math.Max(Interlocked.Read(ref _agora), proximo.Vence));
            // Sem contexto de sincronizacao (o do xUnit impede), as continuacoes rodam aqui mesmo, em ordem.
            var contexto = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                proximo.Disparar();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(contexto);
            }
        }
        Interlocked.Exchange(ref _agora, alvo);
    }

    /// <summary>Anda ate o proximo temporizador e o dispara. Falso quando nao ha nenhum pendente.</summary>
    public bool AvancarAteOProximo()
    {
        long? vence;
        lock (_trava)
            vence = _temporizadores.Count == 0 ? null : _temporizadores.Min(t => t.Vence);
        if (vence is null) return false;
        Avancar(TimeSpan.FromTicks(Math.Max(0, vence.Value - Interlocked.Read(ref _agora))));
        return true;
    }

    sealed class TemporizadorFalso(RelogioFalso relogio, TimerCallback callback, object? state) : ITimer
    {
        public long Vence { get; private set; }
        public long Ordem { get; private set; }
        TimeSpan _periodo;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (relogio._trava)
            {
                relogio._temporizadores.Remove(this);
                _periodo = period;
                if (dueTime == Timeout.InfiniteTimeSpan) return true;
                Vence = Interlocked.Read(ref relogio._agora) + dueTime.Ticks;
                Ordem = ++relogio._ordem;
                relogio._temporizadores.Add(this);
            }
            return true;
        }

        public void Disparar()
        {
            lock (relogio._trava)
            {
                relogio._temporizadores.Remove(this);
                if (_periodo > TimeSpan.Zero && _periodo != Timeout.InfiniteTimeSpan)
                {
                    Vence += _periodo.Ticks;
                    Ordem = ++relogio._ordem;
                    relogio._temporizadores.Add(this);
                }
            }
            callback(state);
        }

        public void Dispose()
        {
            lock (relogio._trava) relogio._temporizadores.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
