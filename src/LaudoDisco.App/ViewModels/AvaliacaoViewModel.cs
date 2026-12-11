using System.Windows.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaudoDisco.App.Services;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.ViewModels;

public enum SituacaoDoPasso { Aguardando, EmAndamento, Feito, Pulado }

/// <summary>Uma parte da legenda do mapa: o estado (para a amostra da cor) e o texto com o numero ("Bom: 368").</summary>
public sealed record ParteDaLegenda(EstadoDoBloco Estado, string Texto)
{
    /// <summary>O que o leitor de tela diz do item: o texto, nao o nome do tipo.</summary>
    public override string ToString() => Texto;
}

/// <summary>Uma linha dos quatro passos: o nome fixo e a situacao, com o texto que a tela mostra.</summary>
public sealed partial class PassoDaAvaliacaoViewModel(string nome) : ObservableObject
{
    public string Nome { get; } = nome;

    [ObservableProperty]
    public partial SituacaoDoPasso Situacao { get; internal set; }

    /// <summary>"aguardando", "em andamento (40%)", "feito (passou)", "37%", "pulado"...</summary>
    [ObservableProperty]
    public partial string TextoDaSituacao { get; internal set; } = Strings.Avaliacao_Aguardando;

    internal void Trocar(SituacaoDoPasso situacao, string texto)
    {
        Situacao = situacao;
        TextoDaSituacao = texto;
    }

    /// <summary>O que o leitor de tela diz do item: "3. Leitura da superfície: 37%", nao o nome do tipo.</summary>
    public override string ToString() => Nome + ": " + TextoDaSituacao;
}

/// <summary>
/// Uma avaliacao completa em andamento: os quatro passos, o percentual, a velocidade, a temperatura, o mapa, a pausa e o
/// cancelamento. So mostra o que o motor relata; nada aqui julga o disco. Uma instancia por avaliacao: a janela a cria ao
/// comecar e a descarta ao terminar (um relato atrasado so mexe na instancia descartada).
/// </summary>
public sealed partial class AvaliacaoViewModel : ObservableObject
{
    private readonly IServicoDeAvaliacao _servico;
    private readonly CancellationTokenSource _cancelamento = new();
    private PassoDaAvaliacao _passo = PassoDaAvaliacao.LeituraDeAntes;
    private AndamentoDaSuperficie? _superficie;
    private bool _superficieComecou;
    private string _velocidade = "";

    public AvaliacaoViewModel(IServicoDeAvaliacao servico)
    {
        _servico = servico;
        Passos =
        [
            new(Strings.Avaliacao_Passo1), new(Strings.Avaliacao_Passo2), new(Strings.Avaliacao_Passo3), new(Strings.Avaliacao_Passo4),
        ];
        Mapa = Enumerable.Repeat(EstadoDoBloco.NaoLido, new OpcoesDeSuperficie().CelulasDoMapa).ToList();
        Legenda = LegendaDe(Mapa, emAndamento: true);
        PartesDaLegenda = PartesDe(Mapa, emAndamento: true);
        PausarOuContinuarCommand = new RelayCommand(PausarOuContinuar, () => PausarOuContinuarDisabledReason == "");
        CancelarCommand = new RelayCommand(Cancelar, () => CancelarDisabledReason == "");
    }

    /// <summary>Leitura do disco, autoteste, leitura da superficie, nova leitura e comparacao.</summary>
    public IReadOnlyList<PassoDaAvaliacaoViewModel> Passos { get; }

    /// <summary>Quanto da superficie ja foi lido (0 a 100); 0 antes de o teste de superficie comecar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FracaoNaBarra))]
    public partial int Percentual { get; private set; }

    /// <summary>"96 MB/s · falta cerca de 1 h 12 min"; vazio fora do teste de superficie.</summary>
    [ObservableProperty]
    public partial string TextoDaVelocidade { get; private set; } = "";

    /// <summary>A temperatura, a pausa por calor ou o aviso de que o disco nao informa a temperatura; vazio antes da superficie.</summary>
    [ObservableProperty]
    public partial string TextoDaTemperatura { get; private set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<EstadoDoBloco> Mapa { get; private set; }

    /// <summary>Os cinco numeros do mapa em texto: o estado nunca depende so da cor. Tambem e o nome do mapa para o leitor de tela.</summary>
    [ObservableProperty]
    public partial string Legenda { get; private set; }

    /// <summary>A legenda em cinco partes, cada uma ao lado da amostra da sua cor.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ParteDaLegenda> PartesDaLegenda { get; private set; }

    /// <summary>O usuario pausou.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDePausarOuContinuar), nameof(EstadoNaBarra))]
    public partial bool Pausado { get; private set; }

    /// <summary>O motor pausou sozinho porque o disco esquentou.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstadoNaBarra))]
    public partial bool PausadoPorTemperatura { get; private set; }

    /// <summary>O usuario pediu para cancelar; o motor ainda termina o passo e faz a leitura de depois.</summary>
    [ObservableProperty]
    public partial bool Cancelando { get; private set; }

    public string TextoDePausarOuContinuar => Pausado ? Strings.Avaliacao_Continuar : Strings.Avaliacao_Pausar;

    /// <summary>A barra de tarefas: amarela quando pausada (pelo usuario ou pelo calor), verde andando.</summary>
    public TaskbarItemProgressState EstadoNaBarra => Pausado || PausadoPorTemperatura ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;

    public double FracaoNaBarra => Percentual / 100.0;

    public IRelayCommand PausarOuContinuarCommand { get; }
    public IRelayCommand CancelarCommand { get; }

    public string PausarOuContinuarDisabledReason =>
        Cancelando ? Strings.Reason_Cancelando
        : _passo >= PassoDaAvaliacao.LeituraDeDepois ? Strings.Reason_SuperficieTerminou
        : "";

    public string CancelarDisabledReason => Cancelando ? Strings.Reason_Cancelando : "";

    /// <summary>Roda a avaliacao no servico; o andamento chega pela thread de quem chamou e so troca propriedades daqui.</summary>
    internal Task<AvaliacaoFeita> RodarAsync(DiscoCapturado disco) =>
        _servico.AvaliarAsync(disco, new AndamentoDireto(Aplicar), _cancelamento.Token);

    /// <summary>Pede o cancelamento (tambem usado pela janela ao fechar). Pedir de novo nao faz nada.</summary>
    internal void Cancelar()
    {
        if (Cancelando) return;
        Cancelando = true;
        _cancelamento.Cancel();
        AtualizarComandos();
    }

    private void PausarOuContinuar()
    {
        if (Pausado)
        {
            Pausado = false;
            _servico.Continuar();
        }
        else
        {
            Pausado = true;
            _servico.Pausar();
        }
        AtualizarSuperficie();
    }

    private void AtualizarComandos()
    {
        PausarOuContinuarCommand.NotifyCanExecuteChanged();
        CancelarCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(PausarOuContinuarDisabledReason));
        OnPropertyChanged(nameof(CancelarDisabledReason));
    }

    /// <summary>Um relato do motor: troca a situacao dos passos e, no teste de superficie, os numeros e o mapa.</summary>
    internal void Aplicar(AndamentoDaAvaliacao a)
    {
        var indice = Indice(a.Passo);
        // Passos anteriores: o que estava andando terminou; o que nunca comecou foi pulado.
        for (var i = 0; i < Math.Min(indice, Passos.Count); i++)
        {
            var passo = Passos[i];
            if (passo.Situacao == SituacaoDoPasso.EmAndamento) Terminar(i, a);
            else if (passo.Situacao == SituacaoDoPasso.Aguardando) passo.Trocar(SituacaoDoPasso.Pulado, Strings.Avaliacao_Pulado);
        }

        if (a.Passo == PassoDaAvaliacao.Superficie)
        {
            _superficieComecou = true;
            if (a.Superficie is { } s) MostrarSuperficie(s);
        }
        if (indice < Passos.Count)
        {
            if (a.Passo == PassoDaAvaliacao.Superficie) AtualizarSuperficie();
            else
                Passos[indice].Trocar(SituacaoDoPasso.EmAndamento, a.PercentualDoAutoteste is { } p
                    ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_EmAndamentoPercentual, p)
                    : a.Passo == PassoDaAvaliacao.LeituraDeDepois ? Strings.Avaliacao_LendoDepois : Strings.Avaliacao_EmAndamento);
        }

        if (_passo != a.Passo)
        {
            _passo = a.Passo;
            if (a.Passo >= PassoDaAvaliacao.LeituraDeDepois)
            {
                // Depois da superficie nao ha mais o que pausar: a barra volta a andar ate o fim.
                Pausado = false;
                PausadoPorTemperatura = false;
                TextoDaVelocidade = "";
            }
            AtualizarComandos();
        }
    }

    private static int Indice(PassoDaAvaliacao passo) => passo switch
    {
        PassoDaAvaliacao.LeituraDeAntes => 0,
        PassoDaAvaliacao.Autoteste => 1,
        PassoDaAvaliacao.Superficie => 2,
        PassoDaAvaliacao.LeituraDeDepois => 3,
        _ => 4,
    };

    /// <summary>O passo <paramref name="i"/> terminou: o autoteste diz o resultado, a superficie ate onde chegou.</summary>
    private void Terminar(int i, AndamentoDaAvaliacao a)
    {
        var passo = Passos[i];
        if (i == 1)
        {
            var (situacao, texto) = a.Autoteste switch
            {
                ResultadoDoAutoteste.Passou => (SituacaoDoPasso.Feito, Strings.Avaliacao_AutotestePassou),
                ResultadoDoAutoteste.Falhou => (SituacaoDoPasso.Feito, Strings.Avaliacao_AutotesteFalhou),
                ResultadoDoAutoteste.NaoTerminou => (SituacaoDoPasso.Feito, Strings.Avaliacao_AutotesteSemResultado),
                ResultadoDoAutoteste.NaoSuportado => (SituacaoDoPasso.Pulado, Strings.Avaliacao_AutotesteNaoSuportado),
                ResultadoDoAutoteste.Interrompido => (SituacaoDoPasso.Pulado, Strings.Avaliacao_Interrompido),
                ResultadoDoAutoteste.NaoRodou => (SituacaoDoPasso.Pulado, Strings.Avaliacao_Pulado),
                _ => (SituacaoDoPasso.Feito, Strings.Avaliacao_Feito),
            };
            passo.Trocar(situacao, texto);
        }
        else if (i == 2 && Percentual < 100)
        {
            passo.Trocar(SituacaoDoPasso.Feito, string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_SuperficieParada, Percentual));
        }
        else
        {
            passo.Trocar(SituacaoDoPasso.Feito, Strings.Avaliacao_Feito);
        }
    }

    private void MostrarSuperficie(AndamentoDaSuperficie s)
    {
        _superficie = s;
        Percentual = s.BytesDoDisco <= 0 ? 0 : (int)Math.Clamp(s.BytesLidos * 100 / s.BytesDoDisco, 0, 100);
        PausadoPorTemperatura = s.PausadoPorTemperatura;
        var mbs = (s.BytesPorSegundo / 1_000_000).ToString("N0", IdiomaDoPrograma.Cultura);
        _velocidade = s.SegundosQueFaltam is { } faltam
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Velocidade, mbs, Tempo(faltam))
            : string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_VelocidadeSemTempo, mbs);
        TextoDaTemperatura =
            s.PausadoPorTemperatura
                ? s.Temperatura is { } quente
                    ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_PausadoQuente, quente)
                    : Strings.Avaliacao_PausadoQuenteSemNumero
            : s.Temperatura is { } t ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Temperatura, t)
            : Strings.Avaliacao_SemTemperatura;
        if (s.Mapa.Count > 0)
        {
            Mapa = s.Mapa;
            Legenda = LegendaDe(s.Mapa, emAndamento: true);
            PartesDaLegenda = PartesDe(s.Mapa, emAndamento: true);
        }
    }

    /// <summary>A linha do passo da superficie enquanto ele anda: percentual, pausado ou esfriando.</summary>
    private void AtualizarSuperficie()
    {
        if (!_superficieComecou || _passo > PassoDaAvaliacao.Superficie) return;
        // Parado (pelo usuario ou pelo calor) nao ha velocidade nem tempo que falta para mostrar.
        TextoDaVelocidade = Pausado || PausadoPorTemperatura ? "" : _velocidade;
        var texto =
            Pausado ? Strings.Avaliacao_SuperficiePausada
            : PausadoPorTemperatura ? Strings.Avaliacao_SuperficieEsfriando
            : _superficie is null ? null
            : Strings.Avaliacao_SuperficiePercentual;
        Passos[2].Trocar(SituacaoDoPasso.EmAndamento,
            texto is null ? Strings.Avaliacao_EmAndamento : string.Format(IdiomaDoPrograma.Cultura, texto, Percentual));
    }

    /// <summary>"1 h 12 min", "10 min" ou "menos de 1 min", arredondado ao minuto.</summary>
    private static string Tempo(double segundos)
    {
        var minutos = (long)Math.Round(Math.Max(0, segundos) / 60, MidpointRounding.AwayFromZero);
        if (minutos < 1) return Strings.Avaliacao_MenosDeUmMinuto;
        return minutos < 60
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Minutos, minutos)
            : string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_HorasEMinutos, minutos / 60, minutos % 60);
    }

    /// <summary>
    /// "Regiões boas: 368 · Regiões lentas: 2 · Regiões com erro: 0 · Regiões sem resposta: 0 · Regiões ainda não lidas: 630"
    /// (no idioma do programa): quantas celulas do mapa ha em cada estado. Depois do teste, o que ficou sem ler e
    /// "Regiões não lidas".
    /// </summary>
    public static string LegendaDe(IReadOnlyList<EstadoDoBloco> mapa, bool emAndamento) =>
        string.Join(Strings.Legenda_Separador, PartesDe(mapa, emAndamento).Select(p => p.Texto));

    /// <summary>As cinco partes da legenda, cada uma com o estado (a tela poe a amostra da cor ao lado do texto).</summary>
    public static IReadOnlyList<ParteDaLegenda> PartesDe(IReadOnlyList<EstadoDoBloco> mapa, bool emAndamento)
    {
        ParteDaLegenda Parte(EstadoDoBloco estado, string formato) =>
            new(estado, string.Format(IdiomaDoPrograma.Cultura, formato, mapa.Count(x => x == estado)));
        return
        [
            Parte(EstadoDoBloco.Bom, Strings.Legenda_Bom),
            Parte(EstadoDoBloco.Lento, Strings.Legenda_Lento),
            Parte(EstadoDoBloco.ComErro, Strings.Legenda_ComErro),
            Parte(EstadoDoBloco.SemResposta, Strings.Legenda_SemResposta),
            Parte(EstadoDoBloco.NaoLido, emAndamento ? Strings.Legenda_AindaNaoLido : Strings.Legenda_NaoLido),
        ];
    }

    /// <summary>Entrega o relato direto: quem volta para a thread da tela e o servico, nao este tipo.</summary>
    private sealed class AndamentoDireto(Action<AndamentoDaAvaliacao> aplicar) : IProgress<AndamentoDaAvaliacao>
    {
        public void Report(AndamentoDaAvaliacao value) => aplicar(value);
    }
}
