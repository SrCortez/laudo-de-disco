using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Tests.Superficie;
using RelogioQueAnda = LaudoDisco.Core.Tests.Superficie.RelogioFalso;

namespace LaudoDisco.Core.Tests.Avaliacao;

/// <summary>A avaliacao completa em sequencia, com fabricas falsas de canal e de fonte e relogio falso.</summary>
public class AvaliacaoCompletaTestes
{
    const long MiB = 1024 * 1024;

    readonly RelogioQueAnda _relogio = new();

    /// <summary>Canal que serve os blocos de um disco capturado. Depois do disparo, o autoteste anda pelos codigos dados.</summary>
    sealed class CanalDoDisco(DiscoCapturado disco, FabricaDeTeste dona) : ICanalDeDisco
    {
        bool _disparado;
        int _lidasDepoisDoDisparo;

        public bool Fechado { get; private set; }
        public string Nome => disco.Canal ?? "sat12";
        public bool EhNvme => disco.NvmeIdentify is not null;

        public byte[] LerBlocoAta(ComandoAta comando)
        {
            comando.Validar();
            if (EhNvme) throw new NotSupportedException();
            if (comando == ComandoAta.Identificar) return Bloco(disco.Identify, "Identificar");
            if (comando == ComandoAta.SmartLerLimites) return Bloco(disco.SmartLimites, "SmartLerLimites");
            if (comando != ComandoAta.SmartLerValores) throw new InvalidOperationException("Comando inesperado.");
            var valores = Bloco(disco.SmartValores, "SmartLerValores");
            if (_disparado)
            {
                var codigos = dona.CodigosDoAutoteste;
                valores[363] = codigos[Math.Min(_lidasDepoisDoDisparo++, codigos.Length - 1)];
            }
            return valores;
        }

        public LeituraDeEstado LerEstadoGeral() =>
            EhNvme ? throw new NotSupportedException() : new LeituraDeEstado(disco.EstadoGeral, null);

        public void DispararAutotesteCurto()
        {
            if (EhNvme) throw new NotSupportedException();
            dona.Disparos++;
            _disparado = true;
        }

        public byte[] LerIdentidadeNvme() =>
            EhNvme ? Bloco(disco.NvmeIdentify, "NvmeIdentidade") : throw new NotSupportedException();

        public byte[] LerSaudeNvme() => EhNvme ? Bloco(disco.NvmeSaude, "NvmeSaude") : throw new NotSupportedException();

        public void Dispose() => Fechado = true;

        static byte[] Bloco(string? hex, string etapa) =>
            hex is null ? throw new ErroDeLeitura(etapa, 31, "Falha simulada.") : Convert.FromHexString(hex);
    }

    /// <summary>Discos por indice; trocar o disco de um indice no meio do teste simula a troca de disco.</summary>
    sealed class FabricaDeTeste : IFabricaDeCanais
    {
        public Dictionary<int, DiscoCapturado> Discos { get; } = [];
        /// <summary>Byte 363 dos valores SMART lidos depois do disparo: em andamento (15), depois passou (0).</summary>
        public byte[] CodigosDoAutoteste { get; set; } = [0xF5, 0x00];
        public List<CanalDoDisco> Abertos { get; } = [];
        public int Disparos { get; set; }
        public bool TodosFechados => Abertos.All(c => c.Fechado);

        public FabricaDeTeste Com(DiscoCapturado disco)
        {
            Discos[disco.Windows.Indice] = disco;
            return this;
        }

        public IReadOnlyList<DescritorWindows> Listar() => [.. Discos.Values.Select(d => d.Windows)];

        public IReadOnlyList<ICanalDeDisco> Abrir(DescritorWindows disco)
        {
            if (!Discos.TryGetValue(disco.Indice, out var d)) throw new ErroDeLeitura("Abrir", 2, "Falha simulada.");
            var canal = new CanalDoDisco(d, this);
            Abertos.Add(canal);
            return [canal];
        }
    }

    sealed class FonteFechavel(IFonteDeBlocos fonte) : IFonteDeBlocos
    {
        public bool Fechada { get; private set; }
        public long Bytes => fonte.Bytes;
        public int BytesPorSetor => fonte.BytesPorSetor;
        public ValueTask LerAsync(long posicao, int quantos, CancellationToken ct) => fonte.LerAsync(posicao, quantos, ct);

        public ValueTask DisposeAsync()
        {
            Fechada = true;
            return fonte.DisposeAsync();
        }
    }

    sealed class FontesDeTeste(FonteFalsa fonte) : IFabricaDeFontes
    {
        public List<FonteFechavel> Abertas { get; } = [];

        public IFonteDeBlocos Abrir(DescritorWindows disco)
        {
            var aberta = new FonteFechavel(fonte);
            Abertas.Add(aberta);
            return aberta;
        }
    }

    sealed class AndamentoDeTeste(Action<AndamentoDaAvaliacao>? aoRelatar = null) : IProgress<AndamentoDaAvaliacao>
    {
        public List<AndamentoDaAvaliacao> Relatos { get; } = [];

        public void Report(AndamentoDaAvaliacao value)
        {
            Relatos.Add(value);
            aoRelatar?.Invoke(value);
        }

        /// <summary>Os passos relatados, sem repetir o mesmo passo seguido.</summary>
        public List<PassoDaAvaliacao> Passos()
        {
            var passos = new List<PassoDaAvaliacao>();
            foreach (var r in Relatos)
                if (passos.Count == 0 || passos[^1] != r.Passo) passos.Add(r.Passo);
            return passos;
        }
    }

    /// <summary>O Hitachi 160 de teste, estado geral Bom, com os pendentes pedidos.</summary>
    static DiscoCapturado Hitachi(ulong pendentes = 0) =>
        DiscoDeTeste.Com(DiscoDeTeste.Hitachi160() with { EstadoGeral = EstadoGeralSmart.Bom }, 0xC5, bruto: pendentes);

    /// <summary>O NVMe X15 de teste com a temperatura dada no registro de saude.</summary>
    static DiscoCapturado X15(int graus)
    {
        var d = DiscoDeTeste.X15();
        var saude = Convert.FromHexString(d.NvmeSaude!);
        var kelvin = graus + 273;
        saude[1] = (byte)kelvin;
        saude[2] = (byte)(kelvin >> 8);
        return d with { NvmeSaude = Convert.ToHexString(saude) };
    }

    FonteFalsa Fonte(long bytes = 10 * MiB) => new(_relogio, bytes);

    AvaliacaoCompleta Avaliacao(FabricaDeTeste canais, IFabricaDeFontes fontes) =>
        new(canais, fontes, new LeitorDeDiscos(canais, _relogio), _relogio, new OpcoesDeSuperficie())
        {
            // A leitura de depois roda na propria linha: o relogio falso nao pode vencer o prazo antes de ela terminar.
            ForaDaLinha = NaLinha,
        };

    static Task<DiscoCapturado> NaLinha(Func<DiscoCapturado> leitura) => Task.FromResult(leitura());

    /// <summary>O disco como a tela o leu antes de pedir a avaliacao.</summary>
    DiscoCapturado DaTela(FabricaDeTeste canais, int indice) =>
        new LeitorDeDiscos(canais, _relogio).LerDisco(canais.Listar().Single(d => d.Indice == indice));

    /// <summary>Anda o relogio falso de temporizador em temporizador ate a avaliacao terminar.</summary>
    AvaliacaoFeita Rodar(AvaliacaoCompleta avaliacao, DiscoCapturado daTela, bool soSuperficie = false,
        IProgress<AndamentoDaAvaliacao>? andamento = null, CancellationToken ct = default)
    {
        var tarefa = avaliacao.RodarAsync(daTela, soSuperficie, andamento, ct);
        for (var passos = 0; !tarefa.IsCompleted; passos++)
        {
            if (passos > 10_000 || !_relogio.AvancarAteOProximo())
                throw new InvalidOperationException("O teste parou esperando algo que nao e o relogio.");
        }
        return tarefa.GetAwaiter().GetResult();
    }

    [Fact]
    public void Disco_bom_passa_pelos_cinco_passos_em_ordem_e_sai_com_a_avaliacao()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte();
        var fontes = new FontesDeTeste(fonte);
        var andamento = new AndamentoDeTeste();
        var daTela = DaTela(canais, 1);

        var feita = Rodar(Avaliacao(canais, fontes), daTela, andamento: andamento);

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        Assert.Equal(
            [PassoDaAvaliacao.LeituraDeAntes, PassoDaAvaliacao.Autoteste, PassoDaAvaliacao.Superficie,
             PassoDaAvaliacao.LeituraDeDepois, PassoDaAvaliacao.Pronto],
            andamento.Passos());
        Assert.Contains(andamento.Relatos, r => r.Passo == PassoDaAvaliacao.Autoteste && r.PercentualDoAutoteste == 50);
        Assert.Contains(andamento.Relatos, r => r.Passo == PassoDaAvaliacao.Superficie && r.Superficie is not null);
        Assert.All(andamento.Relatos.Where(r => r.Passo >= PassoDaAvaliacao.Superficie),
            r => Assert.Equal(ResultadoDoAutoteste.Passou, r.Autoteste));

        var disco = Assert.IsType<DiscoCapturado>(feita.Disco);
        var avaliacao = Assert.IsType<ResultadoDaAvaliacao>(disco.Avaliacao);
        Assert.Equal(ResultadoDoAutoteste.Passou, avaliacao.Autoteste);
        Assert.Equal(1, canais.Disparos);
        var superficie = Assert.IsType<ResultadoDaSuperficie>(avaliacao.Superficie);
        Assert.True(superficie.Completa);
        Assert.Equal(37, superficie.MaiorTemperatura);   // a temperatura do Hitachi de teste, lida durante o teste
        Assert.Empty(avaliacao.Variacoes);
        Assert.False(avaliacao.DiscoTrocado);
        Assert.Equal(_relogio.GetUtcNow(), avaliacao.TerminouEm);
        Assert.True(AntesEDepois.MesmoDisco(daTela, disco));
        Assert.Equal(10 * MiB - MiB, fonte.Leituras.Max(l => l.Posicao));

        Assert.True(Assert.Single(fontes.Abertas).Fechada);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Indice_que_agora_e_outro_disco_e_recusado_sem_ler_a_superficie()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fontes = new FontesDeTeste(Fonte());
        var daTela = DaTela(canais, 1);
        canais.Com(DiscoDeTeste.ComPalavraDaIdentidade(Hitachi(), 10, 0x5858));   // outra serie no mesmo indice

        var feita = Rodar(Avaliacao(canais, fontes), daTela);

        Assert.Equal(RecusaDaAvaliacao.DiscoMudou, feita.Recusa);
        Assert.Null(feita.Disco);
        Assert.Empty(fontes.Abertas);
        Assert.Equal(0, canais.Disparos);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Disco_que_sumiu_e_recusado()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fontes = new FontesDeTeste(Fonte());
        var daTela = DaTela(canais, 1);
        canais.Discos.Clear();

        var feita = Rodar(Avaliacao(canais, fontes), daTela);

        Assert.Equal(RecusaDaAvaliacao.DiscoSumiu, feita.Recusa);
        Assert.Null(feita.Disco);
        Assert.Empty(fontes.Abertas);
    }

    [Fact]
    public void Aparelho_que_nao_e_disco_e_recusado()
    {
        var pendrive = new DescritorWindows(3, Barramento.Usb, "SanDisk", "Cruzer Blade", "", 8_002_732_032UL, true);
        var canais = new FabricaFalsa().ComDescritor(pendrive, CanalFalso.QueRecusa("sat12"));
        var fontes = new FontesDeTeste(Fonte());
        var leitor = new LeitorDeDiscos(canais, _relogio);
        var daTela = leitor.LerDisco(pendrive);
        var avaliacao = new AvaliacaoCompleta(canais, fontes, leitor, _relogio, new OpcoesDeSuperficie()) { ForaDaLinha = NaLinha };

        var feita = Rodar(avaliacao, daTela);

        Assert.Equal(RecusaDaAvaliacao.NaoEhDisco, feita.Recusa);
        Assert.Null(feita.Disco);
        Assert.Empty(fontes.Abertas);
    }

    [Fact]
    public void Leitura_incoerente_e_recusada()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fontes = new FontesDeTeste(Fonte());
        var daTela = DaTela(canais, 1);
        // Mesmo disco, mas com valores de outro aparelho misturados: a leitura nao confere.
        canais.Com(Hitachi() with { SmartValores = Convert.ToHexString(LeitorHex.Ler("terceiro-valores.hex")) });

        var feita = Rodar(Avaliacao(canais, fontes), daTela);

        Assert.Equal(RecusaDaAvaliacao.LeituraIncoerente, feita.Recusa);
        Assert.Empty(fontes.Abertas);
    }

    [Fact]
    public void Disco_trocado_durante_a_superficie_sai_marcado_e_sem_comparacao()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte();
        fonte.AoLer = p =>
        {
            // Outro disco no lugar, com outra serie e pendentes que subiram: nada disso pode ser comparado.
            if (p == 3 * MiB) canais.Com(DiscoDeTeste.ComPalavraDaIdentidade(Hitachi(pendentes: 8), 10, 0x5858));
        };
        var fontes = new FontesDeTeste(fonte);

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1));

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.True(avaliacao.DiscoTrocado);
        Assert.Empty(avaliacao.Variacoes);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Leitura_de_depois_que_nao_volta_no_prazo_termina_a_avaliacao_sem_ela()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var daTela = DaTela(canais, 1);
        var presa = new TaskCompletionSource<DiscoCapturado>();   // o disco prendeu a leitura e nunca devolve
        var avaliacao = new AvaliacaoCompleta(
            canais, new FontesDeTeste(Fonte()), new LeitorDeDiscos(canais, _relogio), _relogio, new OpcoesDeSuperficie())
        {
            ForaDaLinha = _ => presa.Task,
        };
        var antesDoFim = _relogio.Decorrido;
        var andamento = new AndamentoDeTeste(r =>
        {
            if (r.Passo == PassoDaAvaliacao.LeituraDeDepois) antesDoFim = _relogio.Decorrido;
        });

        var feita = Rodar(avaliacao, daTela, andamento: andamento);

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        Assert.Null(feita.ErroInesperado);
        var disco = Assert.IsType<DiscoCapturado>(feita.Disco);
        var resultado = Assert.IsType<ResultadoDaAvaliacao>(disco.Avaliacao);
        Assert.True(resultado.SemLeituraDeDepois);
        Assert.False(resultado.DiscoTrocado);
        Assert.Empty(resultado.Variacoes);
        Assert.True(resultado.Superficie!.Completa);   // o que foi lido antes continua valendo
        Assert.Equal(AvaliacaoCompleta.PrazoDaLeituraDeDepois, _relogio.Decorrido - antesDoFim);
        Assert.Equal(PassoDaAvaliacao.Pronto, andamento.Relatos[^1].Passo);
    }

    [Fact]
    public void Cancelamento_que_nao_veio_de_quem_pediu_a_avaliacao_vai_como_erro_inesperado()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var falha = new OperationCanceledException("cancelado por dentro");

        var feita = Rodar(Avaliacao(canais, new FontesQueNaoAbrem(falha)), DaTela(canais, 1));

        Assert.Same(falha, feita.ErroInesperado);
        Assert.Null(feita.Disco!.Avaliacao!.Superficie);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Disco_que_nao_responde_a_leitura_de_depois_nao_e_disco_trocado()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte().Com(2 * MiB, new Comportamento.Erro());   // um trecho ilegivel antes de o disco sumir
        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) canais.Discos.Remove(1);   // o disco some: a leitura de depois nao tem identidade
        };
        var fontes = new FontesDeTeste(fonte);
        var daTela = DaTela(canais, 1);

        var feita = Rodar(Avaliacao(canais, fontes), daTela);

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        var disco = Assert.IsType<DiscoCapturado>(feita.Disco);
        var avaliacao = Assert.IsType<ResultadoDaAvaliacao>(disco.Avaliacao);
        Assert.True(avaliacao.SemLeituraDeDepois);
        Assert.False(avaliacao.DiscoTrocado);
        Assert.Empty(avaliacao.Variacoes);
        Assert.Equal(1, avaliacao.Superficie!.BlocosComErro);
        Assert.Equal(ResultadoDoAutoteste.Passou, avaliacao.Autoteste);
        // Sem leitura de depois, o disco devolvido e a leitura de antes, que tem identidade e valores.
        Assert.True(AntesEDepois.MesmoDisco(daTela, disco));
        Assert.NotNull(disco.SmartValores);
        Assert.True(Assert.Single(fontes.Abertas).Fechada);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Pendentes_que_subiram_durante_o_teste_aparecem_nas_variacoes()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte();
        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) canais.Com(Hitachi(pendentes: 8));
        };

        var feita = Rodar(Avaliacao(canais, new FontesDeTeste(fonte)), DaTela(canais, 1));

        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.False(avaliacao.DiscoTrocado);
        Assert.Equal([new Variacao("pendentes", 0, 8)], avaliacao.Variacoes);
    }

    [Fact]
    public void Cancelar_na_superficie_ainda_le_o_depois_e_fecha_a_fonte()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        using var cts = new CancellationTokenSource();
        var fonte = Fonte();
        fonte.AoLer = p =>
        {
            if (p != 3 * MiB) return;
            canais.Com(Hitachi(pendentes: 8));   // so a leitura de depois ve os pendentes
            cts.Cancel();
        };
        var fontes = new FontesDeTeste(fonte);
        var andamento = new AndamentoDeTeste();

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1), andamento: andamento, ct: cts.Token);

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.Equal(ResultadoDoAutoteste.Passou, avaliacao.Autoteste);
        var superficie = Assert.IsType<ResultadoDaSuperficie>(avaliacao.Superficie);
        Assert.Equal(FimDaSuperficie.Cancelada, superficie.Fim);
        Assert.False(superficie.Completa);
        Assert.Equal([new Variacao("pendentes", 0, 8)], avaliacao.Variacoes);
        Assert.Contains(PassoDaAvaliacao.LeituraDeDepois, andamento.Passos());
        Assert.True(Assert.Single(fontes.Abertas).Fechada);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Cancelar_no_autoteste_pula_a_superficie_e_ainda_le_o_depois()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        using var cts = new CancellationTokenSource();
        var andamento = new AndamentoDeTeste(r =>
        {
            if (r.PercentualDoAutoteste is not null) cts.Cancel();
        });
        var fontes = new FontesDeTeste(Fonte());

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1), andamento: andamento, ct: cts.Token);

        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.Equal(ResultadoDoAutoteste.Interrompido, avaliacao.Autoteste);
        Assert.Null(avaliacao.Superficie);
        Assert.Empty(fontes.Abertas);
        Assert.Contains(PassoDaAvaliacao.LeituraDeDepois, andamento.Passos());
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Erro_inesperado_na_fonte_fecha_tudo_e_devolve_a_avaliacao_com_o_erro()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        canais.CodigosDoAutoteste = [0xF5, 0x70];   // o autoteste falha antes da superficie
        var fonte = Fonte();
        var falha = new InvalidOperationException("falha simulada fora do contrato");
        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) throw falha;
        };
        var fontes = new FontesDeTeste(fonte);
        var andamento = new AndamentoDeTeste();

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1), andamento: andamento);

        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        Assert.Same(falha, feita.ErroInesperado);
        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.Equal(ResultadoDoAutoteste.Falhou, avaliacao.Autoteste);
        Assert.Null(avaliacao.Superficie);
        Assert.False(avaliacao.DiscoTrocado);
        Assert.Contains(PassoDaAvaliacao.LeituraDeDepois, andamento.Passos());
        Assert.True(Assert.Single(fontes.Abertas).Fechada);
        Assert.True(canais.TodosFechados);
    }

    sealed class FontesQueNaoAbrem(Exception erro) : IFabricaDeFontes
    {
        public int Tentativas { get; private set; }

        public IFonteDeBlocos Abrir(DescritorWindows disco)
        {
            Tentativas++;
            throw erro;
        }
    }

    [Fact]
    public void Fonte_que_nao_abre_nao_joga_fora_o_autoteste_que_falhou()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        canais.CodigosDoAutoteste = [0xF5, 0x70];
        var fontes = new FontesQueNaoAbrem(new ErroDeLeitura("Superficie", 32, "O disco esta em uso por outro programa."));
        var andamento = new AndamentoDeTeste();

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1), andamento: andamento);

        Assert.Equal(1, fontes.Tentativas);
        Assert.Equal(RecusaDaAvaliacao.Nenhuma, feita.Recusa);
        Assert.Null(feita.ErroInesperado);   // erro do contrato da fonte: esperado, nao e defeito do programa
        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.Equal(ResultadoDoAutoteste.Falhou, avaliacao.Autoteste);
        Assert.Null(avaliacao.Superficie);
        Assert.Contains(PassoDaAvaliacao.LeituraDeDepois, andamento.Passos());
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Erro_inesperado_ao_abrir_a_fonte_vai_no_resultado()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var falha = new InvalidOperationException("quebrou ao abrir");
        var feita = Rodar(Avaliacao(canais, new FontesQueNaoAbrem(falha)), DaTela(canais, 1));

        Assert.Same(falha, feita.ErroInesperado);
        Assert.Equal(ResultadoDoAutoteste.Passou, feita.Disco!.Avaliacao!.Autoteste);
        Assert.Null(feita.Disco.Avaliacao.Superficie);
        Assert.True(canais.TodosFechados);
    }

    [Fact]
    public void Disco_de_tamanho_impossivel_vira_erro_inesperado_e_fecha_a_fonte()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fontes = new FontesDeTeste(new FonteFalsa(_relogio, bytes: 100, bytesPorSetor: 512));   // menos que um setor

        var feita = Rodar(Avaliacao(canais, fontes), DaTela(canais, 1));

        Assert.IsType<ArgumentException>(feita.ErroInesperado);
        Assert.Null(feita.Disco!.Avaliacao!.Superficie);
        Assert.True(Assert.Single(fontes.Abertas).Fechada);
    }

    [Fact]
    public void So_superficie_nao_dispara_o_autoteste()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var andamento = new AndamentoDeTeste();

        var feita = Rodar(Avaliacao(canais, new FontesDeTeste(Fonte())), DaTela(canais, 1), soSuperficie: true,
            andamento: andamento);

        var avaliacao = feita.Disco!.Avaliacao!;
        Assert.Equal(ResultadoDoAutoteste.NaoRodou, avaliacao.Autoteste);
        Assert.True(avaliacao.Superficie!.Completa);
        Assert.Equal(0, canais.Disparos);
        Assert.DoesNotContain(PassoDaAvaliacao.Autoteste, andamento.Passos());
    }

    [Fact]
    public void Nvme_usa_o_limite_de_temperatura_de_70()
    {
        // 68 graus: acima do limite padrao (55), abaixo do do NVMe (70). Nao pausa.
        var canais = new FabricaDeTeste().Com(X15(68));
        var feita = Rodar(Avaliacao(canais, new FontesDeTeste(Fonte())), DaTela(canais, 1));
        var superficie = feita.Disco!.Avaliacao!.Superficie!;
        Assert.Equal(ResultadoDoAutoteste.NaoSuportado, feita.Disco.Avaliacao.Autoteste);
        Assert.True(superficie.Completa);
        Assert.Equal(68, superficie.MaiorTemperatura);
        Assert.Equal(0, superficie.SegundosPausadoPorTemperatura);
    }

    [Fact]
    public async Task Nvme_acima_de_70_pausa_e_volta_em_65()
    {
        var canais = new FabricaDeTeste().Com(X15(71));
        var avaliacao = Avaliacao(canais, new FontesDeTeste(Fonte()));

        var tarefa = avaliacao.RodarAsync(DaTela(canais, 1), soSuperficie: false, null, CancellationToken.None);
        Assert.False(tarefa.IsCompleted);   // pausado para esfriar

        canais.Com(X15(66));
        _relogio.Avancar(TimeSpan.FromSeconds(60));
        Assert.False(tarefa.IsCompleted);   // 66 ainda nao basta

        canais.Com(X15(65));
        _relogio.Avancar(TimeSpan.FromSeconds(60));
        var feita = await tarefa;
        var superficie = feita.Disco!.Avaliacao!.Superficie!;
        Assert.True(superficie.Completa);
        Assert.Equal(120, superficie.SegundosPausadoPorTemperatura);
    }

    [Fact]
    public async Task Pausar_antes_da_superficie_vale_quando_ela_comeca()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte();
        var andamento = new AndamentoDeTeste();
        var avaliacao = Avaliacao(canais, new FontesDeTeste(fonte));

        avaliacao.Pausar();
        var tarefa = avaliacao.RodarAsync(DaTela(canais, 1), soSuperficie: true, andamento, CancellationToken.None);

        Assert.False(tarefa.IsCompleted);
        Assert.Empty(fonte.Leituras);
        Assert.True(andamento.Relatos[^1].Superficie?.PausadoPeloUsuario);

        avaliacao.Continuar();
        var feita = await tarefa;
        Assert.True(feita.Disco!.Avaliacao!.Superficie!.Completa);
    }

    [Fact]
    public async Task Pausar_e_continuar_vao_para_a_superficie_em_andamento_e_sem_ela_nao_fazem_nada()
    {
        var canais = new FabricaDeTeste().Com(Hitachi());
        var fonte = Fonte();
        var avaliacao = Avaliacao(canais, new FontesDeTeste(fonte));

        // Sem superficie rodando: nao lanca, e continuar desfaz a pausa pedida antes.
        avaliacao.Continuar();
        avaliacao.Pausar();
        avaliacao.Continuar();

        fonte.AoLer = p =>
        {
            if (p == 3 * MiB) avaliacao.Pausar();
        };
        var tarefa = avaliacao.RodarAsync(DaTela(canais, 1), soSuperficie: true, null, CancellationToken.None);
        Assert.False(tarefa.IsCompleted);
        Assert.Equal(3 * MiB, fonte.Leituras.Max(l => l.Posicao));   // parou depois do bloco em 3 MiB

        avaliacao.Continuar();
        var feita = await tarefa;
        Assert.True(feita.Disco!.Avaliacao!.Superficie!.Completa);
        Assert.Equal(10 * MiB - MiB, fonte.Leituras.Max(l => l.Posicao));
    }
}
