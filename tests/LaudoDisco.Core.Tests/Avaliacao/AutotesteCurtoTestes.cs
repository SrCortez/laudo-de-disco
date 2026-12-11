using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Leitura;
using RelogioQueAnda = LaudoDisco.Core.Tests.Superficie.RelogioFalso;

namespace LaudoDisco.Core.Tests.Avaliacao;

public class AutotesteCurtoTestes
{
    readonly RelogioQueAnda _relogio = new();

    /// <summary>Bloco SMART com os campos do autoteste: byte 363 (codigo e percentual), 367 (suporte) e 372 (minutos).</summary>
    static byte[] Bloco(int codigo, int faltaEmDezenas = 0, bool suporta = true, byte minutos = 2)
    {
        var b = new byte[BlocoSmart.Tamanho];
        b[363] = (byte)((codigo << 4) | faltaEmDezenas);
        if (suporta) b[367] = 0x10;
        b[372] = minutos;
        return b;
    }

    sealed class CanalDeAutoteste(bool nvme, params byte[][] respostas) : ICanalDeDisco
    {
        int _proxima;
        public int Disparos { get; private set; }
        public int Leituras { get; private set; }
        public List<ComandoAta> Enviados { get; } = [];
        public Exception? FalhaAoDisparar { get; init; }
        public Exception? FalhaAoLer { get; init; }
        public Action? AoLer { get; init; }
        public string Nome => "falso";
        public bool EhNvme => nvme;

        public byte[] LerBlocoAta(ComandoAta comando)
        {
            comando.Validar();
            Enviados.Add(comando);
            Leituras++;
            AoLer?.Invoke();
            if (FalhaAoLer is not null && Disparos > 0) throw FalhaAoLer;
            return respostas[Math.Min(_proxima++, respostas.Length - 1)];
        }

        public void DispararAutotesteCurto()
        {
            if (nvme) throw new NotSupportedException();
            Enviados.Add(ComandoAta.SmartAutotesteCurto);
            Disparos++;
            if (FalhaAoDisparar is not null) throw FalhaAoDisparar;
        }

        public LeituraDeEstado LerEstadoGeral() => throw new NotSupportedException();
        public byte[] LerIdentidadeNvme() => throw new NotSupportedException();
        public byte[] LerSaudeNvme() => throw new NotSupportedException();
        public void Dispose() { }
    }

    /// <summary>Anda o relogio falso de temporizador em temporizador ate a tarefa terminar.</summary>
    ResultadoDoAutoteste Rodar(ICanalDeDisco canal, IProgress<int>? percentual = null)
    {
        var tarefa = new AutotesteCurto(canal, _relogio).RodarAsync(percentual, CancellationToken.None);
        for (var passos = 0; !tarefa.IsCompleted; passos++)
        {
            if (passos > 10_000 || !_relogio.AvancarAteOProximo())
                throw new InvalidOperationException("O teste parou esperando algo que nao e o relogio.");
        }
        return tarefa.GetAwaiter().GetResult();
    }

    [Fact]
    public void O_bloco_traz_suporte_codigo_percentual_e_minutos()
    {
        var b = Bloco(codigo: 15, faltaEmDezenas: 7, suporta: true, minutos: 2);
        Assert.True(BlocoSmart.SuportaAutoteste(b));
        Assert.Equal(15, BlocoSmart.CodigoDoAutoteste(b));
        Assert.Equal(70, BlocoSmart.PercentualQueFaltaDoAutoteste(b));
        Assert.Equal(2, BlocoSmart.MinutosDoAutotesteCurto(b));
        Assert.False(BlocoSmart.SuportaAutoteste(Bloco(0, suporta: false)));
    }

    [Fact]
    public void Disco_sem_suporte_nao_recebe_o_comando()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0, suporta: false));
        Assert.Equal(ResultadoDoAutoteste.NaoSuportado, Rodar(canal));
        Assert.Equal(0, canal.Disparos);
        Assert.DoesNotContain(ComandoAta.SmartAutotesteCurto, canal.Enviados);
    }

    [Fact]
    public void Nvme_nao_recebe_o_comando()
    {
        var canal = new CanalDeAutoteste(true);
        Assert.Equal(ResultadoDoAutoteste.NaoSuportado, Rodar(canal));
        Assert.Empty(canal.Enviados);
    }

    [Fact]
    public void Autoteste_que_termina_com_zero_passou()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 5), Bloco(0));
        Assert.Equal(ResultadoDoAutoteste.Passou, Rodar(canal));
        Assert.Equal(1, canal.Disparos);
        Assert.Equal(1, canal.Enviados.Count(c => c == ComandoAta.SmartAutotesteCurto));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(8)]
    public void Codigos_de_falha_reprovam(int codigo)
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(codigo));
        Assert.Equal(ResultadoDoAutoteste.Falhou, Rodar(canal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Autoteste_interrompido_pelo_disco_vira_interrompido(int codigo)
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(codigo));
        Assert.Equal(ResultadoDoAutoteste.Interrompido, Rodar(canal));
    }

    [Fact]
    public void Sem_prova_de_que_rodou_zero_nao_e_passou()
    {
        // Inicial 0 e toda leitura 0, nunca 15: o disco pode nunca ter comecado.
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(0));
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Fact]
    public void Zero_depois_de_andamento_e_passou()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 8), Bloco(0));
        Assert.Equal(ResultadoDoAutoteste.Passou, Rodar(canal));
    }

    [Fact]
    public void Zero_depois_de_um_codigo_antigo_diferente_de_zero_e_passou()
    {
        var canal = new CanalDeAutoteste(false, Bloco(5), Bloco(0));
        Assert.Equal(ResultadoDoAutoteste.Passou, Rodar(canal));
    }

    [Fact]
    public void Codigo_de_falha_antigo_que_nunca_andou_nao_e_resultado_desta_rodada()
    {
        var canal = new CanalDeAutoteste(false, Bloco(5), Bloco(5));
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Fact]
    public void Falha_depois_de_andamento_reprova_mesmo_igual_ao_codigo_inicial()
    {
        var canal = new CanalDeAutoteste(false, Bloco(5), Bloco(15, 5), Bloco(5));
        Assert.Equal(ResultadoDoAutoteste.Falhou, Rodar(canal));
    }

    [Fact]
    public void A_primeira_leitura_depois_do_disparo_e_aos_2_segundos_e_as_outras_a_cada_10()
    {
        var instantes = new List<TimeSpan>();
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 5), Bloco(15, 3), Bloco(0))
        {
            AoLer = () => instantes.Add(_relogio.Decorrido),
        };
        Assert.Equal(ResultadoDoAutoteste.Passou, Rodar(canal));
        Assert.Equal(
            [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(22)], instantes);
    }

    [Fact]
    public void Autoteste_que_nao_sai_do_andamento_vira_nao_terminou_no_limite()
    {
        // 2 minutos declarados: o limite e o dobro (4 min), mas o minimo e 5 minutos.
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 9));
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
        Assert.InRange(_relogio.Decorrido, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5.5));
    }

    [Fact]
    public void O_limite_e_o_dobro_do_tempo_declarado_quando_passa_de_cinco_minutos()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0, minutos: 10), Bloco(15, 9, minutos: 10));
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
        Assert.InRange(_relogio.Decorrido, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(20.5));
    }

    [Fact]
    public void Falha_ao_disparar_vira_nao_terminou_e_nao_lanca()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0))
        {
            FalhaAoDisparar = new ErroDeLeitura("SmartAutotesteCurto", 0, "recusou"),
        };
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Fact]
    public void Falha_ao_ler_o_andamento_vira_nao_terminou_e_nao_lanca()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0))
        {
            FalhaAoLer = new ErroDeLeitura("SmartLerValores", 31, "falhou"),
        };
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Fact]
    public void Bloco_de_tamanho_errado_antes_do_disparo_vira_nao_terminou_e_nao_lanca()
    {
        var canal = new CanalDeAutoteste(false, new byte[100]);
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
        Assert.Equal(0, canal.Disparos);
    }

    [Fact]
    public void Bloco_de_tamanho_errado_no_andamento_vira_nao_terminou_e_nao_lanca()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), new byte[100]);
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    public static TheoryData<Exception> FalhasForaDoContrato() =>
    [
        new NotSupportedException("o adaptador nao aceita"),
        new IOException("o Windows recusou"),
        new ArgumentException("bloco estranho"),
        new UnauthorizedAccessException(),
    ];

    [Theory]
    [MemberData(nameof(FalhasForaDoContrato))]
    public void Qualquer_falha_ao_ler_o_andamento_vira_nao_terminou(Exception falha)
    {
        var canal = new CanalDeAutoteste(false, Bloco(0)) { FalhaAoLer = falha };
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Theory]
    [MemberData(nameof(FalhasForaDoContrato))]
    public void Qualquer_falha_ao_disparar_vira_nao_terminou(Exception falha)
    {
        var canal = new CanalDeAutoteste(false, Bloco(0)) { FalhaAoDisparar = falha };
        Assert.Equal(ResultadoDoAutoteste.NaoTerminou, Rodar(canal));
    }

    [Fact]
    public async Task Cancelar_devolve_interrompido_sem_enviar_outro_comando()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 5));
        using var cts = new CancellationTokenSource();
        var tarefa = new AutotesteCurto(canal, _relogio).RodarAsync(null, cts.Token);
        _relogio.AvancarAteOProximo();   // primeira espera de 10 s
        Assert.False(tarefa.IsCompleted);
        cts.Cancel();
        _relogio.Avancar(TimeSpan.FromSeconds(30));

        Assert.Equal(ResultadoDoAutoteste.Interrompido, await tarefa);
        Assert.Equal(1, canal.Disparos);
        // So a leitura inicial, o disparo e a leitura depois da primeira espera: nada de abortar.
        Assert.All(canal.Enviados, c => Assert.True(
            c == ComandoAta.SmartLerValores || c == ComandoAta.SmartAutotesteCurto));
        Assert.Equal(1, canal.Enviados.Count(c => c == ComandoAta.SmartAutotesteCurto));
    }

    [Fact]
    public void O_percentual_relatado_sobe_de_0_a_100()
    {
        var canal = new CanalDeAutoteste(false, Bloco(0), Bloco(15, 9), Bloco(15, 5), Bloco(15, 1), Bloco(0));
        var relatados = new List<int>();
        Assert.Equal(ResultadoDoAutoteste.Passou, Rodar(canal, new ProgressoSincrono(relatados.Add)));
        Assert.Equal([0, 10, 50, 90, 100], relatados);
    }

    sealed class ProgressoSincrono(Action<int> acao) : IProgress<int>
    {
        public void Report(int valor) => acao(valor);
    }
}
