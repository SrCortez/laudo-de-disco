using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Services;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Importacao;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Superficie;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.ViewModels;

/// <summary>
/// A janela: a lista de aparelhos, o escolhido, a leitura em andamento e os comandos. Nao decide nada sobre a saude dos
/// discos (isso vem pronto nos <see cref="DiscoViewModel"/>) e nunca fala com o Dispatcher: o servico avisa o andamento
/// por <see cref="IProgress{T}"/> e este tipo so troca propriedades.
/// </summary>
public sealed partial class JanelaPrincipalViewModel : ObservableObject
{
    private const long MaiorArquivoParaAbrir = 20L * 1024 * 1024;

    private readonly IServicoDeLeitura _leitura;
    private readonly IServicoDeAvaliacao _avaliador;
    private readonly IDialogos _dialogos;
    private readonly IArquivos _arquivos;
    private readonly TimeProvider _relogio;
    private readonly IIdiomaDaJanela _idioma;
    private readonly DiarioDeAvaliacoes? _historico;
    private OpcaoDeIdioma _idiomaEscolhido;
    private readonly ArquivoDeRegras _regras = ArquivoDeRegras.Padrao();
    private readonly TextosDeAjuda _textos = TextosDeAjuda.Padrao();

    private CancellationTokenSource? _cancelamento;
    private Captura? _captura;
    private bool _jaLeu;
    private bool _ultimaLeituraFalhou;
    private Task<AvaliacaoFeita>? _tarefaDaAvaliacao;

    /// <summary>O Windows avisou que um disco entrou ou saiu e a lista ainda nao foi lida de novo.</summary>
    private bool _mudancaPendente;

    /// <summary>Conta os avisos de mudanca: so o ultimo de uma rajada le a lista.</summary>
    private int _avisosDeMudanca;

    /// <summary>A pergunta de comecar a avaliacao esta na tela: a lista nao troca por baixo dela.</summary>
    private bool _perguntando;

    /// <summary>A janela fechou: nada mais comeca (ver <see cref="JanelaFechou"/>).</summary>
    private bool _fechada;

    /// <summary>A reabertura em outro idioma foi pedida e ainda nao aconteceu: a lista nao se atualiza sozinha.</summary>
    private bool _reabrindo;

    /// <summary>A ultima escolha de idioma foi guardada (vale na proxima abertura).</summary>
    private bool _ultimaEscolhaGuardada = true;

    /// <summary>
    /// Uma avaliacao completa terminou sem guardar o arquivo dela em Documentos e o resultado ainda nao foi gravado com
    /// Salvar leitura: reabrir a janela perde esse resultado.
    /// </summary>
    private bool _avaliacaoNaoGuardada;

    /// <summary>
    /// Quanto a janela espera o motor devolver depois de cancelar, ao fechar: o tempo que o motor leva para desistir de
    /// um disco que nao responde, com uma folga. Passado isso, a janela fecha mesmo assim.
    /// </summary>
    public static readonly TimeSpan EsperaPadraoAoFechar = TimeSpan.FromSeconds(new OpcoesDeSuperficie().SegundosParaDesistir + 5);

    /// <param name="avaliador">A avaliacao completa; nulo para a de verdade.</param>
    /// <param name="idioma">O idioma em que a janela esta, guardar a escolha e reabrir em outro idioma.</param>
    /// <param name="historico">
    /// O diario das avaliacoes completas (o mesmo em que o servico de avaliacao anota), para o aviso de avaliacao que nao
    /// terminou e para a tela de historico; nulo para uma janela sem historico.
    /// </param>
    public JanelaPrincipalViewModel(
        IServicoDeLeitura leitura, IDialogos dialogos, IArquivos arquivos, TimeProvider relogio, IServicoDeAvaliacao? avaliador,
        IIdiomaDaJanela idioma, DiarioDeAvaliacoes? historico = null)
    {
        _historico = historico;
        _leitura = leitura;
        _avaliador = avaliador ?? new ServicoDeAvaliacao();
        _dialogos = dialogos;
        _arquivos = arquivos;
        _relogio = relogio;
        _idioma = idioma;
        _idiomaEscolhido = Idiomas.FirstOrDefault(o => o.Idioma == idioma.Atual) ?? Idiomas[0];
        CriarDisco = (d, origem, deArquivo) => new DiscoViewModel(d, origem, _regras, _textos, deArquivo,
            semPermissao: !deArquivo && !Environment.IsPrivilegedProcess, fuso: _relogio.LocalTimeZone);
        LerDeNovoCommand = new AsyncRelayCommand(LerAsync, () => !_fechada && !Ocupado && Avaliacao is null);
        AbrirCommand = new RelayCommand(Abrir, () => !_fechada && !Ocupado && Avaliacao is null);
        AvaliarCommand = new AsyncRelayCommand(AvaliarAsync, () => !_fechada && AvaliarDisabledReason == "");
        SalvarCommand = new RelayCommand(Salvar, () => !Ocupado && TemLeituraParaSalvar);
        MostrarAjudaCommand = new RelayCommand<Explicacao>(e => _dialogos.MostrarAjuda(e!), e => e is not null);
        MostrarItensCommand = new RelayCommand(() => _dialogos.MostrarItens(DiscoEscolhido!), () => DiscoTemItens);
        HistoricoCommand = new RelayCommand(MostrarHistorico, () => !_fechada);
    }

    /// <summary>Como cada aparelho vira item da lista; os testes trocam para provar que um item que falha nao derruba os outros.</summary>
    internal Func<DiscoCapturado, OrigemDaLeitura, bool, DiscoViewModel> CriarDisco { get; set; }

    /// <summary>Os aparelhos da leitura que esta na tela; a lista inteira troca a cada leitura.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDaListaVazia))]
    public partial IReadOnlyList<DiscoViewModel> Discos { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAvaliacao), nameof(AvisoDeAvaliacaoEmOutroDisco), nameof(TemAvisoDeAvaliacaoEmOutroDisco))]
    public partial DiscoViewModel? DiscoEscolhido { get; set; }

    /// <summary>A avaliacao completa em andamento; nula quando nao ha.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAvaliacao), nameof(AvisoDeAvaliacaoEmOutroDisco), nameof(TemAvisoDeAvaliacaoEmOutroDisco))]
    public partial AvaliacaoViewModel? Avaliacao { get; private set; }

    /// <summary>O disco que esta sendo avaliado (os outros podem ser olhados enquanto isso); nulo quando nao ha avaliacao.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarAvaliacao), nameof(AvisoDeAvaliacaoEmOutroDisco), nameof(TemAvisoDeAvaliacaoEmOutroDisco))]
    public partial DiscoViewModel? DiscoEmAvaliacao { get; private set; }

    /// <summary>O painel do andamento aparece: ha avaliacao e o disco escolhido e o que esta sendo avaliado.</summary>
    public bool MostrarAvaliacao => Avaliacao is not null && DiscoEscolhido is not null && ReferenceEquals(DiscoEscolhido, DiscoEmAvaliacao);

    /// <summary>
    /// Com a avaliacao rodando num disco e outro escolhido na lista, o painel diz que ela continua e em qual disco; vazio
    /// nos outros casos (sem isso, so os botoes desligados mostravam que havia algo em andamento).
    /// </summary>
    public string AvisoDeAvaliacaoEmOutroDisco =>
        Avaliacao is not null && DiscoEmAvaliacao is { } avaliado && DiscoEscolhido is { } escolhido && !ReferenceEquals(escolhido, avaliado)
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_EmOutroDisco, avaliado.NomeCurto)
            : "";

    public bool TemAvisoDeAvaliacaoEmOutroDisco => AvisoDeAvaliacaoEmOutroDisco.Length > 0;

    /// <summary>Quanto esperar o motor ao fechar (os testes encurtam).</summary>
    internal TimeSpan EsperaAoFechar { get; set; } = EsperaPadraoAoFechar;

    /// <summary>
    /// Quanto esperar depois do aviso do Windows antes de ler a lista (os testes zeram): conectar um disco gera varios
    /// avisos seguidos, e o disco leva um instante para responder.
    /// </summary>
    internal TimeSpan EsperaDaMudanca { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Verdadeiro enquanto os discos estao sendo lidos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDaListaVazia))]
    public partial bool Ocupado { get; private set; }

    /// <summary>O que esta sendo lido agora ("Lendo ST500VT0…"); vazio quando nao ha leitura.</summary>
    [ObservableProperty]
    public partial string Andamento { get; private set; } = "";

    /// <summary>De onde vem o que esta na tela; vazio antes da primeira leitura.</summary>
    [ObservableProperty]
    public partial string TextoDaOrigem { get; private set; } = "";

    /// <summary>
    /// A lista mostra os discos de um arquivo aberto, nao os deste computador. Calculado do que esta na tela: liga ao abrir
    /// um arquivo e so desliga quando uma leitura nova troca a lista (uma leitura que falha deixa o arquivo na tela).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDoAvisoDeArquivo))]
    public partial bool VendoArquivo { get; private set; }

    /// <summary>O aviso fixo, acima do painel, enquanto a lista e de um arquivo; vazio nos outros casos.</summary>
    public string TextoDoAvisoDeArquivo => VendoArquivo ? Strings.Abrir_VendoArquivo : "";

    /// <summary>Aviso, erro esperado ou sucesso do momento, mostrado abaixo do aviso de arquivo; nulo quando nao ha.</summary>
    [ObservableProperty]
    public partial string? Faixa { get; private set; }

    /// <summary>Que faixa e (a tela escolhe a cor por isto); nulo quando nao ha faixa.</summary>
    [ObservableProperty]
    public partial TipoDeFaixa? TipoDaFaixa { get; private set; }

    /// <summary>A faixa e de erro.</summary>
    [ObservableProperty]
    public partial bool FaixaEhErro { get; private set; }

    /// <summary>O que a lista diz enquanto esta vazia (e a leitura terminou); vazio nos outros casos.</summary>
    public string TextoDaListaVazia =>
        Discos.Count > 0 || Ocupado || !_jaLeu ? ""
        : _ultimaLeituraFalhou ? Strings.Lista_Falhou
        : Strings.Lista_Vazia;

    public IAsyncRelayCommand LerDeNovoCommand { get; }
    public IRelayCommand AbrirCommand { get; }
    public IRelayCommand SalvarCommand { get; }

    /// <summary>Parametro: a <see cref="Explicacao"/> do achado ou do numero.</summary>
    public IRelayCommand<Explicacao> MostrarAjudaCommand { get; }

    public IRelayCommand MostrarItensCommand { get; }

    /// <summary>
    /// A tela de historico das avaliacoes completas. Funciona a qualquer momento (tambem durante a leitura e a
    /// avaliacao): so mostra o que o diario guarda.
    /// </summary>
    public IRelayCommand HistoricoCommand { get; }

    /// <summary>A avaliacao completa do disco escolhido: confirmacao, andamento e o resultado no lugar dele na lista.</summary>
    public IAsyncRelayCommand AvaliarCommand { get; }

    /// <summary>Ha uma leitura com algum aparelho para gravar.</summary>
    private bool TemLeituraParaSalvar => _captura is { Discos.Count: > 0 };

    /// <summary>O escolhido tem o que mostrar na janela tecnica: os itens do disco lido ou os erros que a leitura gravou.</summary>
    private bool DiscoTemItens => DiscoEscolhido is { } d && (d.EhDisco || d.TemDetalhesDaLeitura);

    // ---- por que um botao esta desligado: as mesmas condicoes do CanExecute (vazio quando o comando funciona) ----

    public string LerDeNovoDisabledReason =>
        Ocupado ? Strings.Reason_Aguarde : Avaliacao is not null ? Strings.Reason_AguardeAvaliacao : "";

    public string AbrirDisabledReason =>
        Ocupado ? Strings.Reason_Aguarde : Avaliacao is not null ? Strings.Reason_AguardeAvaliacao : "";

    /// <summary>So disco lido agora deste computador, coerente e que e disco; um de cada vez.</summary>
    public string AvaliarDisabledReason =>
        Ocupado ? Strings.Reason_Aguarde
        : Avaliacao is not null ? Strings.Reason_AvaliacaoEmAndamento
        : DiscoEscolhido is not { } d ? (Discos.Count == 0 ? Strings.Reason_SemDisco : Strings.Reason_EscolhaUmDisco)
        : VendoArquivo || !d.LidoDireto ? Strings.Reason_ArquivoNaoTesta
        : !d.EhDisco || d.Capturado is null ? Strings.Reason_NaoEhDisco
        : !d.Coerente ? Strings.Reason_LeituraIncoerente
        : "";

    public string SalvarDisabledReason =>
        Ocupado ? Strings.Reason_Aguarde : !TemLeituraParaSalvar ? Strings.Reason_SemLeitura : "";

    public string MostrarItensDisabledReason =>
        DiscoTemItens ? ""
        : Discos.Count == 0 ? Strings.Reason_SemDisco
        : DiscoEscolhido is null ? Strings.Reason_EscolhaUmDisco
        : Strings.Reason_SemItens;

    // ---- o seletor de idioma ----

    /// <summary>Os idiomas do seletor, cada nome escrito no proprio idioma, sempre (Idioma_NomePortugues, Idioma_NomeIngles).</summary>
    public IReadOnlyList<OpcaoDeIdioma> Idiomas { get; } =
    [
        new(Idioma.Portugues, Strings.Idioma_NomePortugues),
        new(Idioma.Ingles, Strings.Idioma_NomeIngles),
    ];

    /// <summary>Nulo quando o seletor funciona; o motivo enquanto ha leitura ou avaliacao (reabrir perderia o trabalho).</summary>
    public string? IdiomaDisabledReason =>
        Ocupado ? Strings.Reason_Aguarde : Avaliacao is not null ? Strings.Reason_AguardeAvaliacao : null;

    /// <summary>O seletor de idioma esta ligado (as mesmas condicoes de <see cref="IdiomaDisabledReason"/>).</summary>
    public bool IdiomaLigado => IdiomaDisabledReason is null;

    /// <summary>
    /// O idioma escolhido: o da janela ao abrir; depois, o que foi escolhido por ultimo (e guardado), mesmo que a janela
    /// continue no idioma de antes ate fechar. Escolher outro guarda a escolha, avisa se nao deu para guardar e pergunta,
    /// no idioma novo, se reabre agora. Com leitura ou avaliacao em andamento, a troca e recusada.
    /// </summary>
    public OpcaoDeIdioma IdiomaEscolhido
    {
        get => _idiomaEscolhido;
        set
        {
            if (value is null || value.Idioma == _idiomaEscolhido.Idioma) return;
            if (!IdiomaLigado || _fechada || _reabrindo)
            {
                // A tela volta a mostrar o idioma de antes.
                OnPropertyChanged();
                return;
            }
            TrocarIdioma(value);
        }
    }

    /// <summary>
    /// O que reabrir tira da tela: um arquivo aberto (que continua no disco), o resultado de uma avaliacao completa (que
    /// se perde se nao foi guardado em arquivo) ou nada que se perca.
    /// </summary>
    private ResultadoNaTela OQueSaiDaTela =>
        VendoArquivo ? ResultadoNaTela.Guardado
        : _captura is { } c && c.Discos.Any(d => d.Avaliacao is not null)
            ? _avaliacaoNaoGuardada ? ResultadoNaTela.NaoGuardado : ResultadoNaTela.Guardado
            : ResultadoNaTela.Nenhum;

    private void TrocarIdioma(OpcaoDeIdioma opcao)
    {
        var novo = opcao.Idioma;
        if (novo == Idioma.Ingles && !_idioma.InglesDisponivel)
        {
            // Sem a pasta en, nada se guarda nem reabre: o aviso diz por que e o que fazer, e o seletor volta.
            _dialogos.AvisarInglesIndisponivel();
            OnPropertyChanged(nameof(IdiomaEscolhido));
            return;
        }
        SetProperty(ref _idiomaEscolhido, opcao, nameof(IdiomaEscolhido));
        var guardada = _ultimaEscolhaGuardada = _idioma.Guardar(novo);
        if (!guardada) _dialogos.AvisarIdiomaNaoGuardado(novo);
        // De volta ao idioma em que a janela ja esta: so a escolha guardada muda.
        if (novo == _idioma.Atual) return;

        bool reabrir;
        _perguntando = true;   // a lista nao troca por baixo da pergunta
        try
        {
            reabrir = _dialogos.ConfirmarReabrirNoIdioma(novo, OQueSaiDaTela, guardada);
        }
        finally
        {
            _perguntando = false;
        }
        if (reabrir && !_fechada)
        {
            // Ate a janela nova abrir (ou o programa desistir), a lista nao se atualiza sozinha.
            _reabrindo = true;
            _idioma.Reabrir(novo);
            return;
        }
        // "Agora nao": a escolha nao guardada nao vale nem agora nem depois; o seletor volta ao idioma da janela.
        if (!guardada) VoltarAoIdiomaDaJanela();
        _ = AtualizarSePendenteAsync();
    }

    partial void OnOcupadoChanged(bool value) => AtualizarComandos();

    partial void OnDiscoEscolhidoChanged(DiscoViewModel? value) => AtualizarVerItens();

    partial void OnDiscosChanged(IReadOnlyList<DiscoViewModel> value) => AtualizarVerItens();

    private void AtualizarVerItens()
    {
        MostrarItensCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(MostrarItensDisabledReason));
        AtualizarAvaliar();
    }

    private void AtualizarAvaliar()
    {
        AvaliarCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(AvaliarDisabledReason));
    }

    private void AtualizarComandos()
    {
        LerDeNovoCommand.NotifyCanExecuteChanged();
        AbrirCommand.NotifyCanExecuteChanged();
        SalvarCommand.NotifyCanExecuteChanged();
        HistoricoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(LerDeNovoDisabledReason));
        OnPropertyChanged(nameof(AbrirDisabledReason));
        OnPropertyChanged(nameof(SalvarDisabledReason));
        OnPropertyChanged(nameof(IdiomaDisabledReason));
        OnPropertyChanged(nameof(IdiomaLigado));
        AtualizarAvaliar();
    }

    /// <summary>
    /// A primeira leitura, quando a janela abre. Antes dela, o diario e conferido: a avaliacao completa que ficou "em
    /// andamento" (o computador desligou ou o programa foi fechado a forca) vira "interrompida", e a faixa de aviso conta
    /// qual foi e onde parou, depois da leitura. Nao ha como continuar de onde parou: o disco pode ter mudado e um
    /// resultado parcial antigo nao e confiavel; so fazendo a avaliacao de novo.
    /// </summary>
    public async Task InicializarAsync()
    {
        var aviso = AvisoDeAvaliacaoQueNaoTerminou();
        await LerAsync();
        if (aviso is null || _fechada) return;
        // Uma faixa que a leitura deixou (o arquivo dela nao foi guardado) continua valendo, depois do aviso.
        DefinirFaixa(Faixa is { Length: > 0 } outra ? aviso + " " + outra : aviso, TipoDeFaixa.Aviso);
    }

    /// <summary>
    /// Fecha no diario as avaliacoes que nao terminaram e devolve o aviso sobre a mais recente; nulo quando nao ha
    /// nenhuma (ou nao ha diario). Nunca lanca: o diario nao pode impedir a janela de abrir.
    /// </summary>
    private string? AvisoDeAvaliacaoQueNaoTerminou()
    {
        if (_historico is null) return null;
        try
        {
            var interrompidas = _historico.FecharInterrompidas(falha => ErrorReporter.Record(falha, Strings.Historico_NaoGravou));
            if (interrompidas.Count == 0) return null;
            var ultima = interrompidas[0];
            var nome = ItemDoHistorico.NomeDoDisco(ultima);
            var inicio = ItemDoHistorico.DataEHora(ultima.IniciadaEm, _relogio.LocalTimeZone);
            return ultima.PercentualDaSuperficie is { } lido
                ? string.Format(IdiomaDoPrograma.Cultura, Strings.Historico_NaoTerminouNaSuperficie, nome, inicio, lido)
                : string.Format(IdiomaDoPrograma.Cultura, Strings.Historico_NaoTerminouAntesDaSuperficie, nome, inicio);
        }
        catch (Exception e)
        {
            ErrorReporter.Record(e, Strings.Historico_NaoGravou);
            return null;
        }
    }

    private void MostrarHistorico() =>
        _dialogos.MostrarHistorico(new HistoricoViewModel(_historico?.Listar() ?? [], _relogio.LocalTimeZone));

    /// <summary>A janela vai fechar: nao comeca outro disco. O disco que ja esta sendo lido termina sozinho.</summary>
    public void CancelarLeitura() => _cancelamento?.Cancel();

    /// <summary>A janela deste view model fechou: ele nao comeca mais nada.</summary>
    public bool Fechada => _fechada;

    /// <summary>
    /// A janela fechou (o programa pode continuar aberto, com outra janela, depois da troca de idioma). Daqui em diante
    /// nada comeca: nem leitura (pedida, automatica ou pelo aviso de disco que ja estava esperando), nem avaliacao, nem
    /// troca de idioma. A leitura em andamento e cancelada.
    /// </summary>
    public void JanelaFechou()
    {
        _fechada = true;
        _mudancaPendente = false;
        _cancelamento?.Cancel();
        AtualizarComandos();
    }

    /// <summary>
    /// Chamado pelo programa logo antes de montar a janela nova: verdadeiro se ainda pode reabrir. Se uma leitura ou uma
    /// avaliacao comecou depois do "sim", desiste (<see cref="DesistirDaReabertura"/>) e a janela fica no idioma dela.
    /// </summary>
    public bool ConfirmarReabertura()
    {
        if (_fechada) return false;
        if (IdiomaLigado) return true;
        DesistirDaReabertura();
        return false;
    }

    /// <summary>
    /// A reabertura nao vai acontecer: a janela segue no idioma dela, a lista volta a se atualizar sozinha e o seletor
    /// mostra a escolha guardada (ou volta ao idioma da janela, se a escolha nao pode ser guardada).
    /// </summary>
    public void DesistirDaReabertura()
    {
        if (_fechada) return;
        _reabrindo = false;
        if (!_ultimaEscolhaGuardada) VoltarAoIdiomaDaJanela();
        _ = AtualizarSePendenteAsync();
    }

    private void VoltarAoIdiomaDaJanela() =>
        SetProperty(ref _idiomaEscolhido, Idiomas.FirstOrDefault(o => o.Idioma == _idioma.Atual) ?? Idiomas[0], nameof(IdiomaEscolhido));

    /// <summary>
    /// O Windows avisou que um disco foi conectado ou removido: depois de uma espera curta, a lista e lida de novo
    /// sozinha. Com uma leitura ou uma avaliacao em andamento (ou a pergunta de comecar uma na tela), a leitura fica para
    /// quando terminar. Com um arquivo aberto na tela, nada troca: o usuario volta aos discos pelo botao.
    /// </summary>
    public async Task DiscosMudaramAsync()
    {
        if (_fechada) return;
        _mudancaPendente = true;
        var meu = ++_avisosDeMudanca;
        await Task.Delay(EsperaDaMudanca, _relogio);
        if (meu != _avisosDeMudanca) return;   // chegou outro aviso depois: ele cuida
        await AtualizarSePendenteAsync();
    }

    private Task AtualizarSePendenteAsync()
    {
        if (_fechada || _reabrindo || !_mudancaPendente || Ocupado || Avaliacao is not null || _perguntando) return Task.CompletedTask;
        if (VendoArquivo)
        {
            _mudancaPendente = false;
            return Task.CompletedTask;
        }
        return LerAsync(sozinha: true);
    }

    private Task LerAsync() => LerAsync(sozinha: false);

    /// <param name="sozinha">
    /// A leitura que a propria janela comeca quando um disco entra ou sai: nao apaga a faixa que esta na tela (o resultado
    /// de uma avaliacao, por exemplo) e, se falhar, avisa numa faixa em vez de abrir a janela de erro.
    /// </param>
    private async Task LerAsync(bool sozinha)
    {
        if (_fechada || Ocupado || Avaliacao is not null) return;
        _mudancaPendente = false;
        Ocupado = true;
        Andamento = sozinha ? Strings.Leitura_DiscosMudaram : Strings.Leitura_Procurando;
        if (!sozinha) LimparFaixa();
        using var cancelamento = _cancelamento = new CancellationTokenSource();
        try
        {
            var leitura = await _leitura.LerAsync(new AndamentoDireto(s => { if (Ocupado) Andamento = s; }), cancelamento.Token);
            _ultimaLeituraFalhou = false;
            MostrarCaptura(leitura.Captura, arquivo: null, manterEscolha: true);
            if (!leitura.ArquivoGuardado && (!sozinha || Faixa is null)) DefinirFaixa(Strings.Leitura_NaoGuardou, TipoDeFaixa.Aviso);
        }
        catch (OperationCanceledException) when (cancelamento.IsCancellationRequested)
        {
            // A janela esta fechando: nada a mostrar.
        }
        catch (Exception e) when (sozinha)
        {
            // Ninguem pediu esta leitura: a lista anterior fica, o registro guarda a falha e a faixa ensina o botao.
            ErrorReporter.Record(e, Strings.Erro_NaoLeu);
            if (Faixa is null) DefinirFaixa(Strings.Lista_NaoAtualizou, TipoDeFaixa.Aviso);
        }
        catch (Exception e)
        {
            // A lista anterior continua na tela (e, se era de um arquivo, o aviso de arquivo tambem).
            _ultimaLeituraFalhou = true;
            ErrorReporter.Show(_dialogos, e, Strings.Erro_NaoLeu);
        }
        finally
        {
            _cancelamento = null;
            _jaLeu = true;
            Ocupado = false;
            Andamento = "";
            OnPropertyChanged(nameof(TextoDaListaVazia));
        }
        // Um disco entrou ou saiu enquanto esta leitura rodava: le de novo.
        await AtualizarSePendenteAsync();
    }

    /// <param name="arquivo">O arquivo aberto; nulo para a leitura dos discos deste computador.</param>
    private void MostrarCaptura(Captura captura, ArquivoDeOrigem? arquivo, bool manterEscolha)
    {
        var anterior = DiscoEscolhido;
        if (arquivo is null) captura = ComAsAvaliacoesFeitas(captura);
        var lista = captura.Discos.Select(d => Item(d, captura.Origem, deArquivo: arquivo is not null)).ToList();
        _captura = captura;
        Discos = lista;
        DiscoEscolhido =
            (manterEscolha && anterior is not null
                ? lista.FirstOrDefault(d => d.Indice == anterior.Indice && d.Modelo == anterior.Modelo)
                : null)
            ?? lista.FirstOrDefault(d => d.EhDisco)
            ?? lista.FirstOrDefault();
        TextoDaOrigem = TextoDaOrigemDe(captura, arquivo);
        VendoArquivo = arquivo is not null;
        // Abrir um arquivo tira da memoria as avaliacoes feitas (a volta aos discos le de novo, sem elas).
        if (arquivo is not null) _avaliacaoNaoGuardada = false;
        _jaLeu = true;
        OnPropertyChanged(nameof(TextoDaListaVazia));
        AtualizarComandos();
    }

    /// <summary>
    /// A leitura nova dos discos deste computador, com a avaliacao completa ja feita de cada disco que continua
    /// conectado: atualizar a lista nao apaga da tela o resultado de uma avaliacao. O disco e reconhecido pelo que ele
    /// mesmo informa (<see cref="AntesEDepois.MesmoDisco"/>); os numeros mostrados sao os da leitura nova.
    /// </summary>
    private Captura ComAsAvaliacoesFeitas(Captura nova)
    {
        if (VendoArquivo || _captura is null) return nova;
        var avaliados = _captura.Discos.Where(d => d.Avaliacao is not null).ToList();
        if (avaliados.Count == 0) return nova;
        return nova with
        {
            Discos = nova.Discos
                .Select(d => d.Avaliacao is null && avaliados.FirstOrDefault(a => AntesEDepois.MesmoDisco(a, d)) is { } feito
                    ? d with { Avaliacao = feito.Avaliacao }
                    : d)
                .ToList(),
        };
    }

    /// <summary>
    /// Um aparelho da lista. De onde veio a leitura (relatorio do CrystalDiskInfo, convertido ou nao, ou leitura direta)
    /// e a regra da Captura. Se montar o item falhar, ele vira "nao foi possivel mostrar este disco" e os outros seguem.
    /// </summary>
    private DiscoViewModel Item(DiscoCapturado disco, OrigemDaLeitura origem, bool deArquivo)
    {
        try
        {
            return CriarDisco(disco, origem, deArquivo);
        }
        catch (Exception e)
        {
            ErrorReporter.Record(e, Strings.Disco_NaoMostrado);
            return DiscoViewModel.NaoMostrado(disco, e);
        }
    }

    private string TextoDaOrigemDe(Captura captura, ArquivoDeOrigem? arquivo)
    {
        var data = DataLocal(captura);
        if (arquivo is null)
            return data is null ? Strings.Origem_LidoSemData : string.Format(IdiomaDoPrograma.Cultura, Strings.Origem_Lido, data);
        var (comData, semData) =
            arquivo.Relatorio ? (Strings.Origem_Relatorio, Strings.Origem_RelatorioSemData)
            : captura.Origem == OrigemDaLeitura.RelatorioImportado ? (Strings.Origem_Convertido, Strings.Origem_ConvertidoSemData)
            : (Strings.Origem_Arquivo, Strings.Origem_ArquivoSemData);
        return data is null
            ? string.Format(IdiomaDoPrograma.Cultura, semData, arquivo.Nome)
            : string.Format(IdiomaDoPrograma.Cultura, comData, arquivo.Nome, data);
    }

    /// <summary>Data e hora no formato do idioma (pt "08/12/2026 14:30", en "8 Dec 2026 14:30") na hora do computador; nulo quando a leitura nao tem data.</summary>
    private string? DataLocal(Captura captura)
    {
        if (captura.LidoEm == DateTimeOffset.MinValue) return null;
        try
        {
            return IdiomaDoPrograma.DataEHora(TimeZoneInfo.ConvertTime(captura.LidoEm, _relogio.LocalTimeZone));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private void DefinirFaixa(string texto, TipoDeFaixa tipo)
    {
        Faixa = texto;
        TipoDaFaixa = tipo;
        FaixaEhErro = tipo == TipoDeFaixa.Erro;
    }

    private void LimparFaixa()
    {
        Faixa = null;
        TipoDaFaixa = null;
        FaixaEhErro = false;
    }

    /// <summary>
    /// Avaliacao completa do disco escolhido: pergunta antes, mostra o andamento e, no fim, troca o disco da lista pela
    /// leitura de depois, julgada com a avaliacao. Recusa e disco que some viram faixa com o que fazer; erro inesperado
    /// vira a janela de erro. Em todo caminho a lista fica como estava (ou com o disco novo), os comandos voltam e o
    /// servico ja liberou o computador para suspender.
    /// </summary>
    private async Task AvaliarAsync()
    {
        if (_fechada || AvaliarDisabledReason != "" || DiscoEscolhido is not { Capturado: { } capturado } disco) return;
        bool confirmou;
        _perguntando = true;
        try
        {
            confirmou = _dialogos.ConfirmarAvaliacao(disco.NomeCurto);
        }
        finally
        {
            _perguntando = false;
        }
        if (!confirmou || _fechada)
        {
            await AtualizarSePendenteAsync();
            return;
        }

        LimparFaixa();
        var avaliacao = new AvaliacaoViewModel(_avaliador);
        DiscoEmAvaliacao = disco;
        Avaliacao = avaliacao;
        // A marca no cartao da lista, com o percentual assim que a superficie comeca a ser lida.
        void Marcar() => disco.MarcaDaAvaliacao = avaliacao.Percentual > 0
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Cartao_EmAvaliacaoPercentual, avaliacao.Percentual)
            : Strings.Cartao_EmAvaliacao;
        void AoMudar(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AvaliacaoViewModel.Percentual)) Marcar();
        }
        avaliacao.PropertyChanged += AoMudar;
        Marcar();
        AtualizarComandos();
        try
        {
            var tarefa = _tarefaDaAvaliacao = avaliacao.RodarAsync(capturado);
            MostrarResultado(await tarefa, disco, avaliacao);
        }
        catch (OperationCanceledException) when (avaliacao.Cancelando)
        {
            DefinirFaixa(Strings.Avaliacao_CanceladaSemSuperficie, TipoDeFaixa.Aviso);
        }
        catch (ErroDeLeitura e)
        {
            // O disco nao pode ser listado ou aberto (desligado entre um passo e outro): esperado, com o que fazer.
            ErrorReporter.Record(e, Strings.Avaliacao_SemContatoComODisco);
            DefinirFaixa(Strings.Avaliacao_SemContatoComODisco, TipoDeFaixa.Erro);
        }
        catch (Exception e)
        {
            ErrorReporter.Show(_dialogos, e, Strings.Avaliacao_Erro);
        }
        finally
        {
            avaliacao.PropertyChanged -= AoMudar;
            disco.MarcaDaAvaliacao = "";
            _tarefaDaAvaliacao = null;
            Avaliacao = null;
            DiscoEmAvaliacao = null;
            AtualizarComandos();
        }
        // Um disco entrou ou saiu durante a avaliacao: a lista se atualiza agora (a faixa do resultado fica).
        await AtualizarSePendenteAsync();
    }

    private void MostrarResultado(AvaliacaoFeita feita, DiscoViewModel antigo, AvaliacaoViewModel avaliacao)
    {
        switch (feita.Recusa)
        {
            case RecusaDaAvaliacao.NaoEhDisco:
                DefinirFaixa(Strings.Avaliacao_NaoEhDisco, TipoDeFaixa.Erro);
                return;
            case RecusaDaAvaliacao.LeituraIncoerente:
                DefinirFaixa(Strings.Avaliacao_LeituraIncoerente, TipoDeFaixa.Erro);
                return;
            case RecusaDaAvaliacao.Nenhuma when feita.Disco is not null:
                break;
            default:
                // DiscoMudou, DiscoSumiu (e um resultado sem disco, que o motor nao devolve)
                DefinirFaixa(Strings.Avaliacao_DiscoMudou, TipoDeFaixa.Erro);
                return;
        }

        var depois = feita.Disco;
        TrocarNaLista(antigo, depois);
        // Defeito do programa no passo da superficie: vai para o registro, e o resto da avaliacao vale.
        if (feita.ErroInesperado is { } erro) ErrorReporter.Record(erro, Strings.Avaliacao_ErroInterno);
        // O veredito vale mesmo sem o arquivo em Documentos; a faixa avisa e ensina a guardar com Salvar leitura.
        var guardada = _avaliador.UltimaFoiGuardada;
        if (!guardada && depois.Avaliacao is not null) _avaliacaoNaoGuardada = true;
        // Guardada no proprio disco avaliado (o disco do Windows, com a pasta Documentos nele): vale uma copia fora dele.
        var naoGuardou = !guardada ? " " + Strings.Avaliacao_NaoGuardou
            : GuardadaNoDiscoAvaliado(antigo) ? " " + Strings.Avaliacao_GuardadaNoMesmoDisco
            : "";
        var superficie = depois.Avaliacao?.Superficie;
        if (depois.Avaliacao is { DiscoTrocado: true })
            DefinirFaixa(Strings.Avaliacao_DiscoTrocado + naoGuardou, TipoDeFaixa.Aviso);
        else if (depois.Avaliacao is { SemLeituraDeDepois: true })
            DefinirFaixa(Strings.Avaliacao_SemLeituraDeDepois + naoGuardou, TipoDeFaixa.Aviso);
        else if (feita.ErroInesperado is not null)
            DefinirFaixa(Strings.Avaliacao_ErroInterno + naoGuardou, TipoDeFaixa.Aviso);
        else if (avaliacao.Cancelando && superficie is not { Completa: true })
            DefinirFaixa((superficie is null
                ? Strings.Avaliacao_CanceladaSemSuperficie
                : string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Cancelada, superficie.PercentualLido)) + naoGuardou, TipoDeFaixa.Aviso);
        // A faixa verde so quando a superficie foi lida por inteiro; senao, um aviso com o motivo.
        else if (superficie is null)
            DefinirFaixa(Strings.Avaliacao_ConcluidaSemSuperficie + naoGuardou, TipoDeFaixa.Aviso);
        else if (DiscoViewModel.MotivoDoFim(superficie) is { } motivo)
            // Parada por trechos ilegiveis demais nao pede repeticao: o motivo ja diz por que parou. Nos outros casos
            // (disco que parou de responder e voltou, trechos pulados) a faixa diz como testar o que faltou.
            DefinirFaixa(string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_ConcluidaEmParte, superficie.PercentualLido, motivo)
                + (superficie.Fim == FimDaSuperficie.ParadaPorExcessoDeFalhas ? "" : " " + Strings.Avaliacao_TesteOResto)
                + naoGuardou, TipoDeFaixa.Aviso);
        else if (!guardada)
            DefinirFaixa(Strings.Avaliacao_ConcluidaSemArquivo, TipoDeFaixa.Aviso);
        else
            DefinirFaixa(Strings.Avaliacao_Concluida + naoGuardou, TipoDeFaixa.Sucesso);
    }

    /// <summary>
    /// O arquivo que o servico guardou com a avaliacao ficou no proprio disco avaliado. Quando nao da para saber em que
    /// disco a pasta fica, falso.
    /// </summary>
    private bool GuardadaNoDiscoAvaliado(DiscoViewModel avaliado)
    {
        if (avaliado.Indice < 0 || _avaliador.ArquivoDaUltima is not { Length: > 0 } caminho) return false;
        try
        {
            return _arquivos.DiscosDoCaminho(caminho).Contains(avaliado.Indice);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>O disco avaliado da lista (e da leitura que Salvar grava) e trocado pela leitura de depois; os outros ficam.</summary>
    private void TrocarNaLista(DiscoViewModel antigo, DiscoCapturado depois)
    {
        var origem = _captura?.Origem ?? OrigemDaLeitura.Direta;
        var novo = Item(depois, origem, deArquivo: false);
        var escolhidoEraEle = ReferenceEquals(DiscoEscolhido, antigo);
        if (_captura is not null)
            _captura = _captura with
            {
                Discos = _captura.Discos.Select(d => ReferenceEquals(d, antigo.Capturado) ? depois : d).ToList(),
            };
        Discos = Discos.Select(d => ReferenceEquals(d, antigo) ? novo : d).ToList();
        if (escolhidoEraEle) DiscoEscolhido = novo;
    }

    /// <summary>
    /// A janela quer fechar. Sem avaliacao: pode. Com avaliacao: pergunta (a nao ser que ja esteja sendo cancelada); "nao"
    /// deixa aberta; "sim" cancela e espera o motor devolver, no maximo <see cref="EsperaAoFechar"/>, e entao pode fechar
    /// mesmo que ele nao tenha devolvido.
    /// </summary>
    public async Task<bool> PodeFecharAsync()
    {
        if (Avaliacao is not { } avaliacao) return true;
        if (!avaliacao.Cancelando && !_dialogos.ConfirmarFecharDuranteAvaliacao()) return false;
        var tarefa = _tarefaDaAvaliacao;
        avaliacao.Cancelar();
        if (tarefa is not null) await Task.WhenAny(tarefa, Task.Delay(EsperaAoFechar, _relogio));
        return true;
    }

    /// <summary>
    /// Abre uma leitura salva (.json) ou um relatorio do CrystalDiskInfo. Caminho de aparelho e arquivo grande demais
    /// sao recusados sem ler nada. Qualquer recusa deixa na tela a leitura que estava e diz o que fazer numa faixa.
    /// </summary>
    private void Abrir()
    {
        var caminho = _dialogos.EscolherArquivoParaAbrir();
        if (caminho is null) return;
        if (CaminhoDeArquivo.EhDeDispositivo(caminho))
        {
            DefinirFaixa(Strings.Abrir_Dispositivo, TipoDeFaixa.Erro);
            return;
        }

        string texto;
        try
        {
            if (_arquivos.Tamanho(caminho) > MaiorArquivoParaAbrir)
            {
                DefinirFaixa(Strings.Abrir_GrandeDemais, TipoDeFaixa.Erro);
                return;
            }
            texto = _arquivos.LerTexto(caminho);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            DefinirFaixa(ErrorReporter.Banner(e, Strings.Abrir_NaoAbriuArquivo, Ocasiao.AbrirArquivo), TipoDeFaixa.Erro);
            return;
        }

        if (string.IsNullOrWhiteSpace(texto))
        {
            DefinirFaixa(Strings.Abrir_Vazio, TipoDeFaixa.Erro);
            return;
        }

        // Uma leitura salva (JSON) nunca e tomada por relatorio de texto, nem a convertida de um relatorio (Core).
        var relatorio = RelatorioCrystalDiskInfo.Parece(texto);
        var json = texto.TrimStart('﻿', ' ', '\t', '\r', '\n').StartsWith('{');
        try
        {
            var captura = relatorio ? RelatorioCrystalDiskInfo.Ler(texto) : Captura.DeJson(texto);
            LimparFaixa();
            MostrarCaptura(captura, new ArquivoDeOrigem(Path.GetFileName(caminho), relatorio), manterEscolha: false);
        }
        catch (Exception e) when (json && e is JsonException or FormatException or ArgumentException or NotSupportedException)
        {
            // Leitura do programa que nao carrega: so o que fazer, sem os nomes de campo e de bloco que o Core cita.
            ErrorReporter.Record(e, Strings.Abrir_Corrompido, Ocasiao.AbrirArquivo);
            DefinirFaixa(Strings.Abrir_Corrompido, TipoDeFaixa.Erro);
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException or NotSupportedException)
        {
            // Texto que nao e leitura: o relatorio do CrystalDiskInfo cortado explica o que falta (texto nosso).
            DefinirFaixa(ErrorReporter.Banner(e, Strings.Abrir_NaoEhLeitura, Ocasiao.AbrirArquivo), TipoDeFaixa.Erro);
        }
        catch (Exception e)
        {
            ErrorReporter.Show(_dialogos, e, Strings.Abrir_NaoEhLeitura, Ocasiao.AbrirArquivo);
        }
    }

    /// <summary>
    /// Pergunta se esconde os numeros de serie (padrao: sim), depois pede o arquivo ao Windows (que pergunta antes de
    /// trocar um arquivo que ja existe) e grava a leitura no formato da sonda, tambem quando ela veio de um relatorio.
    /// </summary>
    private void Salvar()
    {
        if (_captura is null) return;
        if (_dialogos.PerguntarEsconderSeries() is not { } esconder) return;
        var local = TimeZoneInfo.ConvertTime(_relogio.GetUtcNow(), _relogio.LocalTimeZone);
        var caminho = _dialogos.EscolherArquivoParaSalvar(
            string.Format(IdiomaDoPrograma.Cultura, Strings.Salvar_NomeSugerido, local.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)));
        if (caminho is null) return;
        if (CaminhoDeArquivo.EhDeDispositivo(caminho))
        {
            DefinirFaixa(Strings.Salvar_Dispositivo, TipoDeFaixa.Erro);
            return;
        }
        if (DiscoAnalisadoNoCaminho(caminho) is { } analisado)
        {
            DefinirFaixa(string.Format(IdiomaDoPrograma.Cultura, Strings.Salvar_NoDiscoAnalisado, analisado.NomeCurto), TipoDeFaixa.Erro);
            return;
        }
        try
        {
            _arquivos.GravarTexto(caminho, (esconder ? _captura.SemSeries() : _captura).ParaJson());
            // A leitura gravada leva as avaliacoes feitas: o resultado da tela agora esta em arquivo.
            _avaliacaoNaoGuardada = false;
            DefinirFaixa(string.Format(IdiomaDoPrograma.Cultura, Strings.Salvar_Gravado, caminho), TipoDeFaixa.Sucesso);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                      or FormatException)
        {
            DefinirFaixa(ErrorReporter.Banner(e, Strings.Salvar_NaoGravou, Ocasiao.SalvarArquivo), TipoDeFaixa.Erro);
        }
        catch (Exception e)
        {
            ErrorReporter.Show(_dialogos, e, Strings.Salvar_NaoGravou, Ocasiao.SalvarArquivo);
        }
    }

    /// <summary>
    /// O disco analisado em que o arquivo ficaria, ou nulo quando pode gravar. Disco analisado e o que esta na tela, o que
    /// esta em avaliacao e os que ja tem avaliacao completa nesta leitura, lidos desta maquina. O disco onde o Windows
    /// esta instalado fica de fora: o Windows ja grava nele o tempo todo, e recusar impediria salvar em Documentos.
    /// Quando nao da para saber em que disco a pasta fica (pasta de rede, por exemplo), grava.
    /// </summary>
    private DiscoViewModel? DiscoAnalisadoNoCaminho(string caminho)
    {
        var analisados = Discos
            .Where(d => d is { Indice: >= 0, LidoDireto: true }
                && (ReferenceEquals(d, DiscoEscolhido) || ReferenceEquals(d, DiscoEmAvaliacao) || d.Capturado?.Avaliacao is not null))
            .ToList();
        if (analisados.Count == 0) return null;
        try
        {
            var destino = _arquivos.DiscosDoCaminho(caminho);
            if (destino.Count == 0) return null;
            var doWindows = _arquivos.DiscosDoCaminho(Environment.SystemDirectory);
            return analisados.FirstOrDefault(d => destino.Contains(d.Indice) && !doWindows.Contains(d.Indice));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>O nome do arquivo aberto e se ele e um relatorio do CrystalDiskInfo de texto (para o texto de onde veio).</summary>
    private sealed record ArquivoDeOrigem(string Nome, bool Relatorio);

    /// <summary>Entrega o andamento direto: quem faz o servico voltar para a thread da tela e o servico, nao este tipo.</summary>
    private sealed class AndamentoDireto(Action<string> aplicar) : IProgress<string>
    {
        public void Report(string value) => aplicar(value);
    }
}

/// <summary>Um idioma do seletor, com o nome escrito no proprio idioma. Valor: o seletor e o view model comparam pelo conteudo.</summary>
public sealed record OpcaoDeIdioma(Idioma Idioma, string Nome);
