using CommunityToolkit.Mvvm.ComponentModel;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Julgamento;
using LaudoDisco.Core.Leitura;
using LaudoDisco.Core.Nvme;
using LaudoDisco.Core.Superficie;
using LaudoDisco.App.Errors;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.ViewModels;

/// <summary>
/// Um aparelho da lista, pronto para a tela. Tudo e calculado aqui no construtor e nada muda depois, a nao ser a marca
/// de avaliacao em andamento (<see cref="MarcaDaAvaliacao"/>), que a janela poe e tira. Quem julga e o
/// <see cref="Julgador"/> e os numeros vem do <see cref="ResumoDoDisco"/>: este tipo so escolhe textos. Aparelho que nao
/// e disco (pendrive, adaptador vazio, disco que nao respondeu) fica na lista sem veredito, com o motivo.
/// </summary>
public sealed partial class DiscoViewModel : ObservableObject
{
    private const string Separador = " · ";
    /// <summary>Cada unidade de dados do registro de saude NVMe vale 1000 x 512 bytes.</summary>
    private const double BytesPorUnidadeNvme = 512_000;

    private static readonly IReadOnlyList<AchadoViewModel> Nenhum = [];

    /// <param name="deArquivo">
    /// A leitura veio de um arquivo aberto (nao dos discos deste computador): o disco que nao foi lido nao recebe conselho
    /// de cabo, recebe o pedido de uma leitura nova.
    /// </param>
    /// <param name="semPermissao">
    /// O programa esta lendo os discos sem a permissao de administrador: o disco que nao foi lido recebe esse motivo, e
    /// nao o conselho de cabo.
    /// </param>
    /// <param name="fuso">O fuso das datas mostradas (a da avaliacao); nulo para o do computador.</param>
    public DiscoViewModel(
        DiscoCapturado disco, OrigemDaLeitura origem, ArquivoDeRegras regras, TextosDeAjuda textos, bool deArquivo = false,
        bool semPermissao = false, TimeZoneInfo? fuso = null)
    {
        var leitura = LeituraDeDisco.De(disco, origem);
        Capturado = disco;
        LidoDireto = origem == OrigemDaLeitura.Direta && !deArquivo;
        Coerente = leitura.Coerente;
        var situacao = SituacaoDoAparelhoExt.De(disco, leitura);
        var identidade = SituacaoDoAparelhoExt.Identidade(disco);
        var naoInformado = Strings.Disco_NaoInformado;
        var ligacao = TextoDaLigacao(disco.Windows.Barramento);

        Indice = disco.Windows.Indice;
        // Sem identidade, o modelo e o nome que o Windows guarda, e alguns adaptadores poem a serie nele.
        Modelo = string.IsNullOrWhiteSpace(leitura.Modelo) ? Strings.Disco_SemNome : SerieEscondida.Em(leitura.Modelo, disco.Windows.Serie);
        NomeCurto = NomeCurtoDoDisco.Para(Modelo, leitura.Familia, leitura.Bytes);
        EhNvme = leitura.Tipo == TipoDeDisco.Nvme;
        Firmware = identidade?.Firmware.Trim() is { Length: > 0 } firmware ? firmware : naoInformado;
        Serie = identidade?.Serie.Trim() is { Length: > 0 } serie ? serie : naoInformado;
        Capacidade = TextoDoLaudo.Tamanho(leitura) ?? naoInformado;
        Ligacao = ligacao ?? naoInformado;
        CanalDeLeitura = origem == OrigemDaLeitura.RelatorioImportado ? Strings.Disco_CanalRelatorio
            : string.IsNullOrWhiteSpace(disco.Canal) ? naoInformado : TextoDoCanal(disco.Canal);
        EhDisco = situacao == SituacaoDoAparelho.Disco;
        DetalhesDaLeitura = TextoDosErros(disco.Erros);

        if (!EhDisco)
        {
            MotivoCurto = situacao switch
            {
                SituacaoDoAparelho.SemMidia => Strings.Motivo_SemDisco,
                SituacaoDoAparelho.Pendrive => Strings.Motivo_ParecePendrive,
                _ => Strings.Motivo_NaoFoiPossivelLer,
            };
            MotivoCompleto = situacao == SituacaoDoAparelho.NaoLido
                ? MotivoDoDiscoNaoLido(disco.Windows.Barramento, origem, deArquivo, semPermissao)
                : situacao.Motivo();
            Subtitulo = ligacao ?? "";
            TipoELigacao = "";
            Numeros = [];
            Defeito = Uso = Trato = Leitura = Nenhum;
            ItensTecnicos = [];
            return;
        }

        var tipo = TextoDoLaudo.Tipo(leitura);
        Subtitulo = string.Join(Separador, new[] { tipo, TextoDoLaudo.Tamanho(leitura), ligacao }.OfType<string>());
        TipoELigacao = disco.Windows.Barramento == Barramento.Usb ? tipo + Separador + Strings.Ligacao_UsbCurto : tipo;
        // Marca desconhecida: o nome curto e o codigo do modelo, que nao diz o tamanho; o tamanho vai na linha de baixo.
        if (NomeCurto == Modelo && NomeCurtoDoDisco.Capacidade(leitura.Bytes) is { } tamanhoCurto)
            TipoELigacao += Separador + tamanhoCurto;

        var laudo = Julgar(leitura, regras, disco.Avaliacao, out var falhou);
        Veredito = laudo.Veredito;
        TextoDoVeredito = TextoDoLaudo.TextoDoVeredito(laudo);
        TextoDoSelo = laudo.Veredito switch
        {
            Core.Julgamento.Veredito.PodeUsar => Strings.Selo_PodeUsar,
            Core.Julgamento.Veredito.UsarComRessalvas => Strings.Selo_ComRessalvas,
            Core.Julgamento.Veredito.NaoUsar => Strings.Selo_NaoUsar,
            _ => Strings.Selo_SemDados,
        };
        // O item "para saber" nao e motivo de nada: num disco sem defeito nem ressalva, a faixa continua dizendo que
        // nenhum problema foi encontrado, e o item aparece so no grupo dele.
        var principal = laudo.Achados.FirstOrDefault(a => a.Nivel != Nivel.Informativo);
        MotivoPrincipal = falhou ? Strings.Disco_FalhaAoAvaliar : principal?.Motivo ?? Strings.Disco_NenhumProblema;
        TemMotivoPrincipal = falhou || principal is not null;

        AchadoViewModel Linha(Achado a) =>
            new(TextoDoNivel(a.Nivel), a.Nivel, a.Motivo, ExplicacaoDoAchado.Para(a, regras, textos));
        IReadOnlyList<AchadoViewModel> DoGrupo(Grupo g) => laudo.Achados.Where(a => a.Grupo == g).Select(Linha).ToList();
        Defeito = DoGrupo(Grupo.Defeito);
        Uso = DoGrupo(Grupo.Uso);
        Trato = DoGrupo(Grupo.Trato);
        Leitura = DoGrupo(Grupo.Leitura);
        NaoAvaliados = laudo.NaoAvaliados.Count > 0
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Disco_NaoAvaliado, string.Join("; ", laudo.NaoAvaliados))
            : null;
        // A superficie so aparece quando o julgador a levou em conta (disco trocado ou leitura incoerente: nao conta).
        var data = disco.Avaliacao is { } feita ? DataLocal(feita.TerminouEm, fuso ?? TimeZoneInfo.Local) : "";
        // Junto do resultado vai tambem a hora: a avaliacao termina horas depois da leitura que o topo da janela cita.
        var dataEHora = disco.Avaliacao is { } terminada ? DataLocal(terminada.TerminouEm, fuso ?? TimeZoneInfo.Local, comHora: true) : "";
        // Lida por inteiro, mas sem a leitura final: "em parte (100%)" diria o contrario do que aconteceu.
        var semLeituraFinal = disco.Avaliacao is { SemLeituraDeDepois: true, Superficie.Completa: true };
        Rodape =
            laudo.SuperficieTestada ? string.Format(IdiomaDoPrograma.Cultura, Strings.Disco_RodapeComSuperficie, laudo.VersaoDasRegras, data)
            : semLeituraFinal && laudo.PercentualDaSuperficie is not null ? string.Format(IdiomaDoPrograma.Cultura, Strings.Disco_RodapeSemLeituraFinal, laudo.VersaoDasRegras)
            : laudo.PercentualDaSuperficie is { } parte ? string.Format(IdiomaDoPrograma.Cultura, Strings.Disco_RodapeEmParte, laudo.VersaoDasRegras, parte)
            : string.Format(IdiomaDoPrograma.Cultura, Strings.Disco_RodapeSemSuperficie, laudo.VersaoDasRegras);
        if (laudo.PercentualDaSuperficie is { } lido && disco.Avaliacao?.Superficie is { } superficie)
        {
            TemSuperficie = true;
            MapaDaSuperficie = superficie.Mapa;
            LegendaDaSuperficie = AvaliacaoViewModel.LegendaDe(superficie.Mapa, emAndamento: false);
            PartesDaLegendaDaSuperficie = AvaliacaoViewModel.PartesDe(superficie.Mapa, emAndamento: false);
            var frases = new List<string>
            {
                MotivoDoFim(superficie) is { } motivo
                    ? string.Format(IdiomaDoPrograma.Cultura, Strings.Superficie_EmParte, lido, dataEHora, motivo)
                    : string.Format(IdiomaDoPrograma.Cultura, Strings.Superficie_Completa, dataEHora),
            };
            // Quando o motivo do fim ja disse que o disco parou de responder, a segunda frase nao repete.
            if (disco.Avaliacao.SemLeituraDeDepois)
                frases.Add(superficie.Fim == FimDaSuperficie.DiscoParouDeResponder
                    ? Strings.Superficie_TambemSemLeituraDeDepois
                    : Strings.Superficie_SemLeituraDeDepois);
            if (!superficie.TemperaturaVigiada) frases.Add(Strings.Superficie_SemTemperatura);
            TextoDaSuperficie = string.Join(" ", frases);
        }

        Numeros = MontarNumeros(leitura, ResumoDoDisco.De(leitura), textos);
        ItensTecnicos = EhNvme ? ItensDoNvme(leitura.Saude) : ItensDoAta(leitura);
    }

    /// <summary>
    /// O aparelho que nao pode ser mostrado (montar o item falhou): fica na lista com o aviso, para os outros discos
    /// continuarem a vista; o tipo do erro fica so nos detalhes da janela tecnica.
    /// </summary>
    public static DiscoViewModel NaoMostrado(DiscoCapturado? disco, Exception erro) => new(disco?.Windows, erro);

    private DiscoViewModel(DescritorWindows? windows, Exception erro)
    {
        var naoInformado = Strings.Disco_NaoInformado;
        Indice = windows?.Indice ?? -1;
        var nome = windows is null ? "" : SerieEscondida.Em($"{windows.Fabricante} {windows.Produto}".Trim(), windows.Serie);
        Modelo = NomeCurto = nome.Length > 0 ? nome : Strings.Disco_SemNome;
        Subtitulo = TipoELigacao = "";
        MotivoCurto = Strings.Motivo_NaoMostrado;
        MotivoCompleto = Strings.Disco_NaoMostrado;
        Numeros = [];
        Defeito = Uso = Trato = Leitura = Nenhum;
        ItensTecnicos = [];
        Firmware = Serie = Capacidade = Ligacao = CanalDeLeitura = naoInformado;
        DetalhesDaLeitura = string.Format(IdiomaDoPrograma.Cultura, Strings.Itens_FalhaAoMostrar, erro.GetType().Name);
    }

    /// <summary>O aparelho como foi lido (o que a avaliacao recebe); nulo quando o item nao pode ser mostrado.</summary>
    public DiscoCapturado? Capturado { get; }

    /// <summary>Lido agora deste computador (nao de um arquivo nem de um relatorio): so assim pode ser avaliado.</summary>
    public bool LidoDireto { get; }

    /// <summary>A leitura do disco e coerente (nao mistura blocos de discos diferentes).</summary>
    public bool Coerente { get; }

    /// <summary>Ha teste de superficie que conta para o laudo: o grupo "Teste de superficie" aparece.</summary>
    public bool TemSuperficie { get; }

    /// <summary>As celulas do mapa do teste de superficie; vazio quando nao ha.</summary>
    public IReadOnlyList<EstadoDoBloco> MapaDaSuperficie { get; } = [];

    /// <summary>"Bom: 1000 · Lento: 0 · ..."; vazio quando nao ha teste de superficie.</summary>
    public string LegendaDaSuperficie { get; } = "";

    /// <summary>A legenda em cinco partes, cada uma ao lado da amostra da sua cor; vazia quando nao ha teste de superficie.</summary>
    public IReadOnlyList<ParteDaLegenda> PartesDaLegendaDaSuperficie { get; } = [];

    /// <summary>
    /// "Lida por inteiro em 08/12/2026 14:30." ou "Lida em parte (37%) em ...", com a data e a hora em que a avaliacao
    /// terminou e uma frase de como o teste terminou, e, quando
    /// for o caso, que o disco nao respondeu a leitura final e que o teste rodou sem vigiar a temperatura; vazio quando
    /// nao ha.
    /// </summary>
    public string TextoDaSuperficie { get; } = "";

    /// <summary>O indice do disco no Windows; com o modelo, identifica o disco entre uma leitura e outra.</summary>
    public int Indice { get; }

    public string Modelo { get; }

    /// <summary>Por exemplo "Seagate 500 GB"; marca desconhecida: o proprio modelo.</summary>
    public string NomeCurto { get; }

    /// <summary>Por exemplo "HD de 2,5" · 500,1 GB · adaptador USB"; vazio para quem nao e disco.</summary>
    public string Subtitulo { get; }

    /// <summary>Para a lista: "HD de 2,5" · USB", "HD de 3,5"", "SSD NVMe"; vazio para quem nao e disco.</summary>
    public string TipoELigacao { get; }

    public bool EhDisco { get; }

    public bool EhNvme { get; }

    /// <summary>"Sem disco reconhecido", "Parece pendrive" ou "Não foi possível ler"; nulo para disco.</summary>
    public string? MotivoCurto { get; }

    /// <summary>A explicacao inteira do motivo, com o que fazer; nulo para disco.</summary>
    public string? MotivoCompleto { get; }

    /// <summary>Nulo quando o aparelho nao e disco: nada foi julgado.</summary>
    public Veredito? Veredito { get; }

    public bool TemVeredito => Veredito is not null;

    /// <summary>
    /// "Avaliação completa em andamento · 37%" enquanto a avaliacao completa deste disco roda; vazio fora disso. Quem poe
    /// e tira e a janela.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmAvaliacao), nameof(MostrarSelo), nameof(TextoParaLeitorDeTela))]
    public partial string MarcaDaAvaliacao { get; internal set; } = "";

    public bool EmAvaliacao => MarcaDaAvaliacao.Length > 0;

    /// <summary>O selo do veredito aparece no cartao: ha veredito e a avaliacao completa nao esta rodando (a marca fica no lugar).</summary>
    public bool MostrarSelo => TemVeredito && !EmAvaliacao;

    public string? TextoDoVeredito { get; }

    /// <summary>"Pode usar", "Com ressalvas", "Não usar" ou "Sem dados".</summary>
    public string? TextoDoSelo { get; }

    /// <summary>
    /// O primeiro achado do laudo que pesa no veredito (os "para saber" nao contam), ou o texto de que nada foi encontrado;
    /// nulo para quem nao e disco.
    /// </summary>
    public string? MotivoPrincipal { get; }

    /// <summary>Ha um achado que pesa (ou a avaliacao falhou): so entao o rotulo "Motivo principal" aparece acima da frase.</summary>
    public bool TemMotivoPrincipal { get; }

    /// <summary>Quatro numeros: horas ligado, vezes ligado, temperatura e (HD) a maxima ou (NVMe) a vida usada.</summary>
    public IReadOnlyList<NumeroViewModel> Numeros { get; }

    public IReadOnlyList<AchadoViewModel> Defeito { get; }
    public IReadOnlyList<AchadoViewModel> Uso { get; }
    public IReadOnlyList<AchadoViewModel> Trato { get; }
    public IReadOnlyList<AchadoViewModel> Leitura { get; }

    /// <summary>"Não avaliado: a; b"; nulo quando tudo foi avaliado.</summary>
    public string? NaoAvaliados { get; }

    public IReadOnlyList<ItemTecnicoViewModel> ItensTecnicos { get; }

    /// <summary>
    /// Os erros que a leitura gravou (etapa, canal, codigo, detalhe e a mensagem como foi gravada), uma linha por campo,
    /// para a secao recolhida "Detalhes da leitura" da janela tecnica; vazio quando nao ha. Sao dados: um arquivo antigo
    /// traz textos antigos, por isso nunca aparecem no painel.
    /// </summary>
    public string DetalhesDaLeitura { get; }

    public bool TemDetalhesDaLeitura => DetalhesDaLeitura.Length > 0;

    /// <summary>
    /// "Superfície não testada · Regras 2026.12.5", "Superfície testada em parte (37%) · ...", "Superfície lida por
    /// inteiro, sem a leitura final · ..." ou "Superfície testada em 08/12/2026 · ..."; nulo para quem nao e disco.
    /// </summary>
    public string? Rodape { get; }

    // So para a janela tecnica ("Ver todos os itens").
    public string Firmware { get; }

    /// <summary>Numero de serie: aparece so na janela tecnica.</summary>
    public string Serie { get; }

    public string Capacidade { get; }
    public string Ligacao { get; }
    public string CanalDeLeitura { get; }

    /// <summary>
    /// O "Copiar tudo" da janela tecnica: a identificacao e a tabela, colunas separadas por tabulacao (cola certo numa
    /// planilha). Nunca leva o numero de serie: o texto copiado costuma ir para um anuncio ou uma conversa.
    /// </summary>
    public string TextoParaCopiar
    {
        get
        {
            var linhas = new List<string>
            {
                Strings.Itens_Modelo + "\t" + Modelo,
                Strings.Itens_Firmware + "\t" + Firmware,
                Strings.Itens_Capacidade + "\t" + Capacidade,
                Strings.Itens_Ligacao + "\t" + Ligacao,
                Strings.Itens_Canal + "\t" + CanalDeLeitura,
                "",
            };
            if (EhNvme)
            {
                linhas.Add(Strings.Itens_ColNome + "\t" + Strings.Itens_ColValor);
                linhas.AddRange(ItensTecnicos.Select(i => i.Nome + "\t" + i.Atual));
            }
            else
            {
                linhas.Add(string.Join('\t', Strings.Itens_ColCodigo, Strings.Itens_ColNome, Strings.Itens_ColAtual,
                    Strings.Itens_ColPior, Strings.Itens_ColLimite, Strings.Itens_ColBruto));
                linhas.AddRange(ItensTecnicos.Select(i => string.Join('\t', i.Codigo, i.Nome, i.Atual, i.Pior, i.Limite, i.Bruto)));
            }
            return string.Join(Environment.NewLine, linhas);
        }
    }

    /// <summary>
    /// O que o leitor de tela diz do cartao na lista: nome, tipo e selo (ou a marca de avaliacao em andamento), ou nome e
    /// motivo (sem a serie).
    /// </summary>
    public string TextoParaLeitorDeTela =>
        string.Join(", ", new[] { NomeCurto, TipoELigacao, EmAvaliacao ? MarcaDaAvaliacao : TextoDoSelo ?? MotivoCurto }
            .Where(t => !string.IsNullOrEmpty(t)));

    private static Laudo Julgar(LeituraDeDisco leitura, ArquivoDeRegras regras, Core.Avaliacao.ResultadoDaAvaliacao? avaliacao, out bool falhou)
    {
        try
        {
            falhou = false;
            return new Julgador(regras).Julgar(leitura, avaliacao);
        }
        catch (Exception e)
        {
            // O disco continua na lista: sem dados suficientes, nunca "pode usar".
            ErrorReporter.Record(e, Strings.Disco_FalhaAoAvaliar);
            falhou = true;
            return new Laudo(Core.Julgamento.Veredito.SemDadosSuficientes, false, [], [], regras.Versao);
        }
    }

    /// <summary>
    /// Por que a superficie nao foi lida por inteiro, numa frase (cancelada, parada por trechos demais, disco que parou
    /// de responder, trecho pulado); nulo quando foi lida por inteiro. So descreve o que o motor relatou: o numero de
    /// trechos vem do resultado, nunca de um limite escrito aqui.
    /// </summary>
    public static string? MotivoDoFim(ResultadoDaSuperficie s) => s.Fim switch
    {
        FimDaSuperficie.Cancelada => Strings.Superficie_FimCancelada,
        FimDaSuperficie.ParadaPorExcessoDeFalhas => string.Format(IdiomaDoPrograma.Cultura, Strings.Superficie_FimExcessoDeFalhas,
            Inteiro((long)s.BlocosComErro + s.BlocosSemResposta)),
        FimDaSuperficie.DiscoParouDeResponder => Strings.Superficie_FimParouDeResponder,
        _ => s.Completa ? null : Strings.Superficie_FimComPulos,
    };

    /// <summary>
    /// A data no formato do idioma (pt "08/12/2026", en "8 Dec 2026") no fuso dado, com a hora ("08/12/2026 14:30") se
    /// pedido; vazio quando a data nao cabe no fuso.
    /// </summary>
    private static string DataLocal(DateTimeOffset quando, TimeZoneInfo fuso, bool comHora = false)
    {
        try
        {
            var local = TimeZoneInfo.ConvertTime(quando, fuso);
            return comHora ? IdiomaDoPrograma.DataEHora(local) : IdiomaDoPrograma.Data(local);
        }
        catch (ArgumentOutOfRangeException)
        {
            return "";
        }
    }

    private static string? TextoDaLigacao(Barramento barramento) => barramento switch
    {
        Barramento.Usb => Strings.Ligacao_Usb,
        Barramento.Sata or Barramento.Nvme => Strings.Ligacao_PlacaMae,
        _ => null,
    };

    private static string TextoDoNivel(Nivel nivel) => nivel switch
    {
        Nivel.NaoUsar => Strings.Nivel_NaoUsar,
        Nivel.Ressalva => Strings.Nivel_Ressalva,
        Nivel.SemDados => Strings.Nivel_SemDados,
        _ => Strings.Nivel_Informativo,
    };

    /// <summary>
    /// Disco que nao foi lido: frase fixa e o que fazer, conforme de onde veio a leitura e como o disco esta ligado.
    /// Nunca o texto gravado na leitura (que pode ser antigo ou de outro programa).
    /// </summary>
    private static string MotivoDoDiscoNaoLido(Barramento barramento, OrigemDaLeitura origem, bool deArquivo, bool semPermissao) =>
        Strings.Disco_NaoLido + " " + (origem == OrigemDaLeitura.RelatorioImportado ? Julgador.PecaDeNovo
            : deArquivo ? Strings.Disco_NaoLidoArquivo
            : semPermissao ? Strings.Disco_NaoLidoSemPermissao
            : barramento == Barramento.Usb ? Strings.Disco_NaoLidoUsb
            : Strings.Disco_NaoLidoInterno);

    /// <summary>O canal de leitura com nome de gente; canal que o programa nao conhece aparece como veio.</summary>
    private static string TextoDoCanal(string canal) => canal switch
    {
        "ata" => Strings.Canal_Ata,
        "sat12" or "sat16" => Strings.Canal_Sat,
        "nvme" => Strings.Canal_Nvme,
        _ => canal,
    };

    private static string TextoDosErros(IReadOnlyList<ErroRegistrado> erros)
    {
        var linhas = new List<string>();
        foreach (var e in erros)
        {
            if (linhas.Count > 0) linhas.Add("");
            linhas.Add(string.Format(IdiomaDoPrograma.Cultura, Strings.Itens_ErroRegistrado, e.Etapa,
                string.IsNullOrWhiteSpace(e.Canal) ? Strings.Item_SemLimite : e.Canal, e.CodigoWindows));
            if (!string.IsNullOrWhiteSpace(e.Detalhe)) linhas.Add(string.Format(IdiomaDoPrograma.Cultura, Strings.Itens_ErroDetalhe, e.Detalhe));
            var mensagem = e.MensagemNoIdioma();
            if (!string.IsNullOrWhiteSpace(mensagem)) linhas.Add(string.Format(IdiomaDoPrograma.Cultura, Strings.Itens_ErroMensagem, mensagem.Trim()));
        }
        return string.Join(Environment.NewLine, linhas);
    }

    private static string Inteiro(long valor) => valor.ToString("N0", IdiomaDoPrograma.Cultura);

    private static NumeroViewModel Numero(string rotulo, string chave, long? valor, TextosDeAjuda textos, string formato) =>
        new(rotulo, valor is { } v ? string.Format(IdiomaDoPrograma.Cultura, formato, Inteiro(v)) : Strings.Disco_NaoInformado,
            ExplicacaoDoAchado.ParaNumero(chave, valor, textos));

    private static IReadOnlyList<NumeroViewModel> MontarNumeros(LeituraDeDisco leitura, ResumoDoDisco r, TextosDeAjuda textos)
    {
        var lista = new List<NumeroViewModel>
        {
            Numero(Strings.Numero_HorasLigado, "horas-ligado", r.HorasLigado, textos, "{0}"),
            Numero(Strings.Numero_VezesLigado, "vezes-ligado", r.VezesLigado, textos, "{0}"),
            Numero(Strings.Numero_Temperatura, "temperatura-atual", r.TemperaturaAtual, textos, Strings.Formato_Graus),
        };
        lista.Add(leitura.Tipo == TipoDeDisco.Nvme
            ? Numero(Strings.Numero_VidaUsada, "vida-usada", r.VidaUsadaPercentual, textos, Strings.Formato_Percentual)
            : Numero(Strings.Numero_Maxima, "temperatura-maxima", r.TemperaturaMaxima, textos, Strings.Formato_Graus));
        return lista;
    }

    private static IReadOnlyList<ItemTecnicoViewModel> ItensDoAta(LeituraDeDisco leitura) =>
        leitura.Itens.Select(i => new ItemTecnicoViewModel(
            i.Codigo.ToString("X2"), NomesDosItens.Nome(i.Codigo), i.Atual.ToString(IdiomaDoPrograma.Cultura), i.Pior.ToString(IdiomaDoPrograma.Cultura),
            i.Limite?.ToString(IdiomaDoPrograma.Cultura) ?? Strings.Item_SemLimite, i.Bruto.ToString("N0", IdiomaDoPrograma.Cultura))).ToList();

    private static IReadOnlyList<ItemTecnicoViewModel> ItensDoNvme(SaudeNvme? s)
    {
        if (s is null) return [];
        static ItemTecnicoViewModel Linha(string nome, string valor) => new("", nome, valor, "", "", "");
        static string Contagem(UInt128 v) => v.ToString("N0", IdiomaDoPrograma.Cultura);
        static string Dados(UInt128 unidades)
        {
            var bytes = (double)unidades * BytesPorUnidadeNvme;
            return bytes >= 1e12
                ? string.Format(IdiomaDoPrograma.Cultura, Strings.Capacidade_TB, (bytes / 1e12).ToString("0.0", IdiomaDoPrograma.Cultura))
                : string.Format(IdiomaDoPrograma.Cultura, Strings.Capacidade_GB, (bytes / 1e9).ToString("N0", IdiomaDoPrograma.Cultura));
        }
        return
        [
            Linha(Strings.Nvme_AvisoCritico, s.AvisoCritico.ToString(IdiomaDoPrograma.Cultura)),
            Linha(Strings.Nvme_Temperatura, string.Format(IdiomaDoPrograma.Cultura, Strings.Formato_Graus, s.TemperaturaCelsius.ToString("N0", IdiomaDoPrograma.Cultura))),
            Linha(Strings.Nvme_Reserva, string.Format(IdiomaDoPrograma.Cultura, Strings.Formato_Percentual, s.ReservaPercentual)),
            Linha(Strings.Nvme_LimiteDaReserva, string.Format(IdiomaDoPrograma.Cultura, Strings.Formato_Percentual, s.LimiteDaReserva)),
            Linha(Strings.Nvme_VidaUsada, string.Format(IdiomaDoPrograma.Cultura, Strings.Formato_Percentual, s.VidaUsadaPercentual)),
            Linha(Strings.Nvme_HorasLigado, Contagem(s.HorasLigadas)),
            Linha(Strings.Nvme_VezesLigado, Contagem(s.CiclosDeEnergia)),
            Linha(Strings.Nvme_DesligamentosSemAviso, Contagem(s.DesligamentosInseguros)),
            Linha(Strings.Nvme_ErrosDeMidia, Contagem(s.ErrosDeMidia)),
            Linha(Strings.Nvme_EntradasNoRegistro, Contagem(s.EntradasNoLogDeErros)),
            Linha(Strings.Nvme_DadosLidos, Dados(s.UnidadesLidas)),
            Linha(Strings.Nvme_DadosGravados, Dados(s.UnidadesEscritas)),
        ];
    }
}
