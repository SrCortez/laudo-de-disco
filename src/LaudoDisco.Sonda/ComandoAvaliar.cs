using System.Globalization;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;

namespace LaudoDisco.Sonda;

/// <summary>
/// sonda avaliar &lt;indice&gt; [--so-superficie] [--ate &lt;percentual&gt;] [--saida &lt;pasta&gt;] [--sem-serie] (em ingles:
/// check, --surface-only, --until, --output, --no-serial): a avaliacao
/// completa (<see cref="AvaliacaoCompleta"/>): confere que o disco ainda e o mesmo, roda o autoteste curto do proprio
/// disco (pulado com --so-superficie), le a superficie do comeco ao fim (somente leitura) e le o disco de novo para
/// comparar. Mostra o andamento numa linha que se atualiza; Ctrl+C interrompe e mostra o que ja foi feito. Grava a
/// captura com a avaliacao como o "ler" (mesma pasta, mesmo --sem-serie) e mostra o laudo. Nunca mostra a serie.
/// Codigo de saida 0 so com a superficie lida por inteiro, sem bloco com erro ou sem resposta, e o disco de depois
/// lido e igual ao de antes; 1 nos outros casos (inclusive superficie que nao comecou ou erro do programa nela); 2 uso errado, pasta com problema ou disco recusado.
/// </summary>
internal static class ComandoAvaliar
{
    static string Uso => MensagemDaSonda.De(nameof(ChavesDaSonda.Uso_Avaliar));
    const string NomeDoPrograma = "sonda";

    public static int Executar(string[] args, IFabricaDeCanais fabrica, IFabricaDeFontes fontes,
        Func<bool> ehAdministrador, TextWriter saida, TimeProvider relogio)
    {
        if (!LerArgumentos(args, saida, out var pedido)) return 2;
        var (indice, ate, soSuperficie, pasta, semSerie) = pedido;
        if (!ehAdministrador())
        {
            saida.WriteLine(Programa.PrecisaDeAdministrador);
            return 2;
        }

        DescritorWindows? descritor;
        try
        {
            descritor = fabrica.Listar().FirstOrDefault(d => d.Indice == indice);
        }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoListouOsDiscos), ex.GetType().Name));
            return 1;
        }
        if (descritor is null)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_NaoEncontrei), indice));
            return 2;
        }

        ArquivoDeCaptura arquivo;
        try
        {
            arquivo = ArquivoDeCaptura.Reservar(pasta, relogio.GetLocalNow());
        }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoGravouNaPasta), pasta, ex.GetType().Name));
            return 2;
        }

        // A leitura que a tela mostra: da o nome do disco e e a referencia de "mesmo disco". Nunca mostra a serie.
        var lidoEm = relogio.GetUtcNow();
        var leitor = new LeitorDeDiscos(fabrica, relogio);
        var daTela = leitor.LerDisco(descritor);
        var leitura = LeituraDeDisco.De(daTela, OrigemDaLeitura.Direta);
        Escrever(saida, descritor.Bytes == 0
            ? MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_Avaliando), indice, leitura.Modelo)
            : MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_AvaliandoComTamanho), indice, leitura.Modelo, Gb((long)Math.Min(descritor.Bytes, long.MaxValue))));
        Escrever(saida, soSuperficie
            ? MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_SemAutoteste))
            : MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_ComAutoteste)));
        Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_NadaEGravado)));
        Escrever(saida, MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_SeraGravada), arquivo.Caminho));

        using var cancelar = new CancellationTokenSource();
        var medidas = new FontesMedidas(fontes, relogio, ate, cancelar);
        long? pedidoDeParar = null;
        void AoCtrlC(object? _, ConsoleCancelEventArgs e)
        {
            if (cancelar.IsCancellationRequested) return;   // segundo Ctrl+C: fecha de vez
            e.Cancel = true;
            pedidoDeParar = relogio.GetTimestamp();
            cancelar.Cancel();
        }

        AvaliacaoFeita feita;
        var tela = new TelaDaAvaliacao(saida);
        Console.CancelKeyPress += AoCtrlC;
        try
        {
            var avaliacao = new AvaliacaoCompleta(fabrica, medidas, leitor, relogio, new OpcoesDeSuperficie());
            feita = avaliacao.RodarAsync(daTela, soSuperficie, tela, cancelar.Token).GetAwaiter().GetResult();
            tela.Terminar();
        }
        catch (ErroDeLeitura e)
        {
            // Falha ao listar ou ler o disco fora do passo da superficie (a superficie nunca derruba a avaliacao).
            tela.Terminar();
            arquivo.DescartarSeVazio();
            saida.WriteLine(e.Message);
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= AoCtrlC;
        }

        if (feita.Recusa != RecusaDaAvaliacao.Nenhuma || feita.Disco?.Avaliacao is null)
        {
            arquivo.DescartarSeVazio();
            saida.WriteLine(Recusa(feita.Recusa, indice));
            return 2;
        }

        var disco = feita.Disco;
        var resultado = disco.Avaliacao;
        double? segundosAteParar = pedidoDeParar is long p ? relogio.GetElapsedTime(p).TotalSeconds : null;
        saida.WriteLine(Autoteste(resultado.Autoteste));
        if (resultado.Superficie is { } superficie)
        {
            Resumir(superficie, medidas.Aberta, ate, segundosAteParar, saida);
        }
        else
        {
            saida.WriteLine(SemSuperficie(feita.ErroInesperado, medidas.FalhaAoAbrir, cancelar.IsCancellationRequested,
                indice));
        }
        if (resultado.DiscoTrocado)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_DiscoTrocado)));
        }
        else if (resultado.SemLeituraDeDepois)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_SemLeituraDeDepois), ConselhoDeCabo.ConfiraOCabo));
        }

        var falha = arquivo.Gravar(Captura.Nova(NomeDoPrograma, lidoEm, [disco]), semSerie);
        EscreverLaudo(disco, saida);
        if (falha is not null)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.NaoGravouNaPasta), pasta, falha.GetType().Name));
            return 2;
        }
        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_Gravada), arquivo.Caminho));
        return resultado.Superficie is { Completa: true, BlocosComErro: 0, BlocosSemResposta: 0 }
               && !resultado.DiscoTrocado && !resultado.SemLeituraDeDepois
            ? 0
            : 1;
    }

    /// <summary>Por que o teste de superficie nao foi feito, com o que fazer.</summary>
    static string SemSuperficie(Exception? erroInesperado, string? falhaAoAbrir, bool cancelada, int indice) =>
        erroInesperado switch
        {
            ArgumentException => MensagemDaSonda.De(nameof(ChavesDaSonda.SemSuperficie_TamanhoInvalido), indice),
            { } erro => MensagemDaSonda.De(nameof(ChavesDaSonda.SemSuperficie_ErroDoPrograma), erro.GetType().Name),
            null when falhaAoAbrir is not null => MensagemDaSonda.De(nameof(ChavesDaSonda.SemSuperficie_NaoAbriu), falhaAoAbrir),
            null when cancelada => MensagemDaSonda.De(nameof(ChavesDaSonda.SemSuperficie_Interrompida)),
            null => MensagemDaSonda.De(nameof(ChavesDaSonda.SemSuperficie_NaoComecou)),
        };

    /// <summary>Por que a avaliacao nao comecou, com o que fazer.</summary>
    static string Recusa(RecusaDaAvaliacao recusa, int indice) => recusa switch
    {
        RecusaDaAvaliacao.DiscoSumiu => MensagemDaSonda.De(nameof(ChavesDaSonda.Recusa_DiscoSumiu), indice),
        RecusaDaAvaliacao.DiscoMudou => MensagemDaSonda.De(nameof(ChavesDaSonda.Recusa_DiscoMudou), indice),
        RecusaDaAvaliacao.NaoEhDisco => MensagemDaSonda.De(nameof(ChavesDaSonda.Recusa_NaoEhDisco), indice),
        _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Recusa_LeituraIncoerente), indice, ConselhoDeCabo.ConfiraOCabo),
    };

    static string Autoteste(ResultadoDoAutoteste resultado) => resultado switch
    {
        ResultadoDoAutoteste.NaoRodou => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_Pulado)),
        ResultadoDoAutoteste.NaoSuportado => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_NaoSuportado)),
        ResultadoDoAutoteste.Passou => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_Passou)),
        ResultadoDoAutoteste.Falhou => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_Falhou)),
        ResultadoDoAutoteste.Interrompido => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_Interrompido)),
        _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Autoteste_NaoTerminou)),
    };

    /// <summary>O laudo da leitura de depois com a avaliacao, e o rodape das regras. Nunca lanca.</summary>
    static void EscreverLaudo(DiscoCapturado disco, TextWriter saida)
    {
        saida.WriteLine();
        try
        {
            var regras = ArquivoDeRegras.Padrao();
            var leitura = LeituraDeDisco.De(disco, OrigemDaLeitura.Direta);
            if (leitura.NaoEhDisco)
            {
                saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_LaudoNaoEhDisco)));
                return;
            }
            var laudo = new Julgador(regras).Julgar(leitura, disco.Avaliacao);
            foreach (var linha in TextoDoLaudo.Escrever(leitura, laudo, regras).Split('\n')) saida.WriteLine(linha);
            saida.WriteLine();
            saida.WriteLine(TextoDoLaudo.Rodape(regras));
        }
        catch (Exception ex)
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_LaudoFalhou), ex.GetType().Name));
        }
    }

    static void Resumir(ResultadoDaSuperficie r, FonteMedida? medida, int? ate, double? segundosAteParar, TextWriter saida)
    {
        var onde = $"{r.PercentualLido}%";
        saida.WriteLine(r.Fim switch
        {
            FimDaSuperficie.Completa when r.BytesPulados == 0 => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_LidaPorInteiro)),
            FimDaSuperficie.Completa => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_PulouTrechos), Gb(r.BytesPulados)),
            FimDaSuperficie.Cancelada when medida is { ParouNoLimite: true } => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_ParadoNoLimite), onde, ate),
            FimDaSuperficie.Cancelada => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_Interrompido), onde),
            FimDaSuperficie.ParadaPorExcessoDeFalhas => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_FalhasDemais), onde, ConselhoDeCabo.ConfiraOCabo),
            _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_ParouDeResponder), onde, ConselhoDeCabo.ConfiraOCabo),
        });
        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_Blocos), r.BlocosLentos, r.BlocosComErro, r.BlocosSemResposta));

        var segundosLendo = Math.Max(0, r.SegundosDeTeste - r.SegundosPausadoPorTemperatura);
        var velocidade = segundosLendo > 0 ? r.BytesLidos / segundosLendo / 1_000_000 : 0;
        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_Lido), Gb(r.BytesLidos), Gb(r.BytesDoDisco), Duracao(r.SegundosDeTeste), velocidade));

        var tempos = medida?.Tempos() ?? (0, 0, 0, 0);
        saida.WriteLine(tempos.Blocos switch
        {
            0 => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_NenhumBloco)),
            1 => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_TempoDeUmBloco), Ms(tempos.Mediano), Ms(tempos.Pior), tempos.Blocos, Ms(tempos.Primeira)),
            _ => MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_TempoDosBlocos), Ms(tempos.Mediano), Ms(tempos.Pior), tempos.Blocos, Ms(tempos.Primeira)),
        });

        if (r.TemperaturaVigiada && r.MaiorTemperatura is int graus)
        {
            saida.WriteLine(r.SegundosPausadoPorTemperatura > 0
                ? MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_TemperaturaComPausa), graus, Duracao(r.SegundosPausadoPorTemperatura))
                : MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_Temperatura), graus));
        }
        else
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_SemTemperatura)));
        }

        if (segundosAteParar is double s)
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Superficie_ParouDepoisDoCtrlC), s));
    }

    /// <summary>O que o usuario pediu na linha de comando.</summary>
    readonly record struct Pedido(int Indice, int? Ate, bool SoSuperficie, string Pasta, bool SemSerie);

    static bool LerArgumentos(string[] args, TextWriter saida, out Pedido pedido)
    {
        pedido = default;
        if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_FaltouONumero), Uso));
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_ComoVerONumero)));
            return false;
        }
        if (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var indice))
        {
            saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_NumeroInvalido), args[1], Uso));
            return false;
        }
        int? ate = null;
        var soSuperficie = false;
        var semSerie = false;
        var pasta = Programa.PastaDasCapturas();
        for (var i = 2; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--so-superficie" or "--surface-only":
                    soSuperficie = true;
                    break;
                case "--sem-serie" or "--no-serial":
                    semSerie = true;
                    break;
                case "--ate" or "--until":
                    if (i + 1 >= args.Length
                        || !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var p)
                        || p is < 1 or > 99)
                    {
                        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_PercentualInvalido), args[i], Uso));
                        return false;
                    }
                    ate = p;
                    i++;
                    break;
                case "--saida" or "--output":
                    if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.FaltouAPasta), args[i], Uso));
                        return false;
                    }
                    pasta = args[++i];
                    if (Programa.EhDispositivo(pasta))
                    {
                        saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.PastaQueEDispositivo)));
                        return false;
                    }
                    break;
                default:
                    saida.WriteLine(MensagemDaSonda.De(nameof(ChavesDaSonda.OpcaoDesconhecida), args[i], Uso));
                    return false;
            }
        }
        pedido = new Pedido(indice, ate, soSuperficie, pasta, semSerie);
        return true;
    }

    static void Escrever(TextWriter saida, string linha)
    {
        saida.WriteLine(linha);
        saida.Flush();
    }

    /// <summary>"160,0 GB" ou, abaixo de 1 GB, "512,0 MB" (unidades decimais, uma casa, no idioma em uso).</summary>
    static string Gb(long bytes) =>
        bytes >= 1_000_000_000
            ? (bytes / 1_000_000_000.0).ToString("0.0", IdiomaDoPrograma.Cultura) + " GB"
            : (Math.Max(0, bytes) / 1_000_000.0).ToString("0.0", IdiomaDoPrograma.Cultura) + " MB";

    static string Ms(double ms) => ms.ToString("0.0", IdiomaDoPrograma.Cultura) + " ms";

    /// <summary>"1 h 02 min", "3 min 05 s" ou "12 s".</summary>
    static string Duracao(double segundos)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, Math.Round(segundos)));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min"
            : t.TotalMinutes >= 1 ? $"{t.Minutes} min {t.Seconds:00} s"
            : $"{t.Seconds} s";
    }

    /// <summary>
    /// O andamento da avaliacao na tela: uma linha de titulo quando o passo muda e, no autoteste e na superficie, uma
    /// linha so, reescrita no lugar.
    /// </summary>
    sealed class TelaDaAvaliacao(TextWriter saida) : IProgress<AndamentoDaAvaliacao>
    {
        readonly LinhaDeAndamento _linha = new(saida);
        PassoDaAvaliacao? _passo;

        public void Report(AndamentoDaAvaliacao a)
        {
            if (a.Passo != _passo)
            {
                _linha.Terminar();
                _passo = a.Passo;
                if (Titulo(a.Passo) is { } titulo) Escrever(saida, titulo);
            }
            if (a.PercentualDoAutoteste is int pct) _linha.Escrever(MensagemDaSonda.De(nameof(ChavesDaSonda.Andamento_Autoteste), pct));
            if (a.Superficie is { } superficie) _linha.Report(superficie);
        }

        /// <summary>Fecha a linha do andamento, para o resumo comecar na linha de baixo.</summary>
        public void Terminar() => _linha.Terminar();

        static string? Titulo(PassoDaAvaliacao passo) => passo switch
        {
            PassoDaAvaliacao.LeituraDeAntes => MensagemDaSonda.De(nameof(ChavesDaSonda.Passo_LeituraDeAntes)),
            PassoDaAvaliacao.Autoteste => MensagemDaSonda.De(nameof(ChavesDaSonda.Passo_Autoteste)),
            PassoDaAvaliacao.Superficie => MensagemDaSonda.De(nameof(ChavesDaSonda.Passo_Superficie)),
            PassoDaAvaliacao.LeituraDeDepois => MensagemDaSonda.De(nameof(ChavesDaSonda.Passo_LeituraDeDepois)),
            _ => null,
        };
    }

    /// <summary>
    /// O andamento numa linha so, reescrita no lugar (retorno de carro). Recebe os relatos na linha do motor, que
    /// ja os limita a um por segundo.
    /// </summary>
    sealed class LinhaDeAndamento(TextWriter saida) : IProgress<AndamentoDaSuperficie>
    {
        int _tamanho;

        public void Report(AndamentoDaSuperficie a)
        {
            var pct = a.BytesDoDisco <= 0 ? 0 : (int)(a.BytesLidos * 100 / a.BytesDoDisco);
            var partes = new List<string>
            {
                $"{pct}%",
                MensagemDaSonda.De(nameof(ChavesDaSonda.Andamento_LidoDoTotal), Gb(a.BytesLidos), Gb(a.BytesDoDisco)),
                $"{(a.BytesPorSegundo / 1_000_000).ToString("0.0", IdiomaDoPrograma.Cultura)} MB/s",
            };
            if (a.SegundosQueFaltam is double faltam) partes.Add(MensagemDaSonda.De(nameof(ChavesDaSonda.Andamento_Faltam), Duracao(faltam)));
            if (a.Temperatura is int graus) partes.Add($"{graus} °C");
            partes.Add(MensagemDaSonda.De(nameof(ChavesDaSonda.Andamento_Blocos), a.BlocosLentos, a.BlocosComErro, a.BlocosSemResposta));
            if (a.PausadoPorTemperatura) partes.Add(MensagemDaSonda.De(nameof(ChavesDaSonda.Andamento_Pausado)));
            Escrever(string.Join(" · ", partes));
        }

        /// <summary>Reescreve a linha no lugar.</summary>
        public void Escrever(string linha)
        {
            saida.Write("\r" + linha.PadRight(_tamanho));
            _tamanho = linha.Length;
            saida.Flush();
        }

        /// <summary>Fecha a linha do andamento, se houver uma aberta.</summary>
        public void Terminar()
        {
            if (_tamanho > 0) saida.WriteLine();
            _tamanho = 0;
            saida.Flush();
        }
    }

    /// <summary>
    /// A fabrica de fontes real, devolvendo cada fonte dentro da <see cref="FonteMedida"/> (guardada para o resumo).
    /// Falha ao abrir que nao e nossa vira <see cref="ErroDeLeitura"/> com texto nosso, no idioma em uso, e o que fazer.
    /// </summary>
    sealed class FontesMedidas(IFabricaDeFontes real, TimeProvider relogio, int? ate, CancellationTokenSource cancelar)
        : IFabricaDeFontes
    {
        public FonteMedida? Aberta { get; private set; }

        /// <summary>A mensagem da falha ao abrir a fonte (texto nosso, com o que fazer); nula quando abriu.</summary>
        public string? FalhaAoAbrir { get; private set; }

        public IFonteDeBlocos Abrir(DescritorWindows disco)
        {
            IFonteDeBlocos fonte;
            try
            {
                fonte = real.Abrir(disco);
            }
            catch (ErroDeLeitura ex)
            {
                FalhaAoAbrir = ex.Message;
                throw;
            }
            catch (Exception ex)
            {
                var erro = new ErroDeLeitura("AbrirFonte", 0,
                    MensagemDaSonda.De(nameof(ChavesDaSonda.Avaliar_NaoAbriuParaOTeste), disco.Indice, ex.GetType().Name));
                FalhaAoAbrir = erro.Message;
                throw erro;
            }
            return Aberta = new FonteMedida(fonte, relogio, ate, cancelar);
        }
    }

    /// <summary>
    /// A fonte real com duas coisas a mais, sem mudar o motor: mede o tempo de cada bloco lido (para a medicao) e,
    /// com --ate, cancela o teste ao chegar no percentual, como um Ctrl+C (o resultado sai "cancelado", nunca
    /// "completo"). Repassa o cancelamento e as falhas como vieram.
    /// </summary>
    sealed class FonteMedida(IFonteDeBlocos real, TimeProvider relogio, int? ate, CancellationTokenSource cancelar)
        : IFonteDeBlocos
    {
        readonly long _limite = ate is int p ? (long)Math.Ceiling(real.Bytes * (p / 100.0)) : long.MaxValue;
        readonly Lock _trava = new();
        readonly List<double> _tempos = [];
        double? _primeira;

        public long Bytes => real.Bytes;
        public int BytesPorSetor => real.BytesPorSetor;
        public bool ParouNoLimite { get; private set; }

        public ValueTask LerAsync(long posicao, int quantos, CancellationToken ct)
        {
            if (posicao >= _limite)
            {
                ParouNoLimite = true;
                cancelar.Cancel();
                if (ct.IsCancellationRequested) return ValueTask.FromCanceled(ct);
            }
            return MedirAsync(posicao, quantos, ct);
        }

        async ValueTask MedirAsync(long posicao, int quantos, CancellationToken ct)
        {
            var inicio = relogio.GetTimestamp();
            await real.LerAsync(posicao, quantos, ct).ConfigureAwait(false);
            var ms = relogio.GetElapsedTime(inicio).TotalMilliseconds;
            lock (_trava)
            {
                if (_primeira is null) _primeira = ms;
                else _tempos.Add(ms);
            }
        }

        /// <summary>Mediano e pior dos blocos lidos certos, sem contar a primeira leitura (partida do disco).</summary>
        public (int Blocos, double Mediano, double Pior, double Primeira) Tempos()
        {
            double[] tempos;
            double primeira;
            lock (_trava)
            {
                tempos = [.. _tempos];
                primeira = _primeira ?? 0;
            }
            if (tempos.Length == 0) return (0, 0, 0, primeira);
            Array.Sort(tempos);
            return (tempos.Length, tempos[tempos.Length / 2], tempos[^1], primeira);
        }

        public ValueTask DisposeAsync() => real.DisposeAsync();
    }
}
