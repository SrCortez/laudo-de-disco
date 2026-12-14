using LaudoDisco.App.Errors;
using LaudoDisco.App.Services;
using LaudoDisco.App.ViewModels;
using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Capturas;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Tests.Fakes;

/// <summary>Servico de leitura de teste: devolve uma captura pronta, espera o teste liberar, ou lanca.</summary>
public sealed class ServicoDeLeituraFalso : IServicoDeLeitura
{
    private readonly Func<IProgress<string>, CancellationToken, Task<Captura>> _faz;

    private ServicoDeLeituraFalso(Func<IProgress<string>, CancellationToken, Task<Captura>> faz) => _faz = faz;

    /// <summary>Falso: o arquivo da leitura nao pode ser guardado em Documentos.</summary>
    public bool SemGuardarOArquivo { get; set; }

    public int Chamadas { get; private set; }

    public CancellationToken UltimoToken { get; private set; }

    public static ServicoDeLeituraFalso Devolvendo(Captura captura) => new((_, _) => Task.FromResult(captura));

    /// <summary>So termina quando o teste completa o <paramref name="pendente"/>.</summary>
    public static ServicoDeLeituraFalso Pendente(out TaskCompletionSource<Captura> pendente)
    {
        var tcs = pendente = new TaskCompletionSource<Captura>();
        return new((_, _) => tcs.Task);
    }

    /// <summary>A primeira leitura devolve a captura; as seguintes lancam.</summary>
    public static ServicoDeLeituraFalso DevolvendoEDepoisLancando(Captura captura, Exception excecao)
    {
        var primeira = true;
        return new((_, _) =>
        {
            if (!primeira) return Task.FromException<Captura>(excecao);
            primeira = false;
            return Task.FromResult(captura);
        });
    }

    /// <summary>A primeira leitura devolve a captura na hora; as seguintes so terminam quando o teste completa o <paramref name="pendente"/>.</summary>
    public static ServicoDeLeituraFalso ProntaDepoisPendente(Captura captura, out TaskCompletionSource<Captura> pendente)
    {
        var tcs = pendente = new TaskCompletionSource<Captura>();
        var primeira = true;
        return new((_, _) =>
        {
            if (!primeira) return tcs.Task;
            primeira = false;
            return Task.FromResult(captura);
        });
    }

    public static ServicoDeLeituraFalso Lancando(Exception excecao) => new((_, _) => Task.FromException<Captura>(excecao));

    /// <summary>Como a leitura de verdade: relata o andamento e depois espera o teste liberar.</summary>
    public static ServicoDeLeituraFalso RelatandoDepoisPendente(string[] mensagens, out TaskCompletionSource<Captura> pendente)
    {
        var tcs = pendente = new TaskCompletionSource<Captura>();
        return new((andamento, _) =>
        {
            foreach (var m in mensagens) andamento.Report(m);
            return tcs.Task;
        });
    }

    public async Task<LeituraFeita> LerAsync(IProgress<string> andamento, CancellationToken ct)
    {
        Chamadas++;
        UltimoToken = ct;
        return new LeituraFeita(await _faz(andamento, ct), ArquivoGuardado: !SemGuardarOArquivo);
    }
}

public sealed class DialogosFalsos : IDialogos
{
    public string? ArquivoParaAbrir { get; set; }
    public string? ArquivoParaSalvar { get; set; }
    public string? NomeSugerido { get; private set; }
    public List<Explicacao> Ajudas { get; } = [];
    public List<DiscoViewModel> Itens { get; } = [];
    public List<ErrorInfo> Erros { get; } = [];

    /// <summary>A resposta a "Esconder os numeros de serie?": verdadeiro (o padrao), falso, ou nulo para desistir.</summary>
    public bool? EsconderSeries { get; set; } = true;

    /// <summary>Os pedidos feitos, na ordem (so os de salvar).</summary>
    public List<string> Ordem { get; } = [];

    public string? EscolherArquivoParaAbrir() => ArquivoParaAbrir;

    public bool? PerguntarEsconderSeries()
    {
        Ordem.Add(nameof(PerguntarEsconderSeries));
        return EsconderSeries;
    }

    public string? EscolherArquivoParaSalvar(string nomeSugerido)
    {
        Ordem.Add(nameof(EscolherArquivoParaSalvar));
        NomeSugerido = nomeSugerido;
        return ArquivoParaSalvar;
    }

    public void MostrarAjuda(Explicacao explicacao) => Ajudas.Add(explicacao);
    public void MostrarItens(DiscoViewModel disco) => Itens.Add(disco);
    public void MostrarErro(ErrorInfo info) => Erros.Add(info);

    /// <summary>Os historicos mostrados, na ordem.</summary>
    public List<HistoricoViewModel> Historicos { get; } = [];

    public void MostrarHistorico(HistoricoViewModel historico) => Historicos.Add(historico);

    /// <summary>A resposta a "Avaliar este disco por completo?" (padrao: sim).</summary>
    public bool ConfirmaAvaliacao { get; set; } = true;

    /// <summary>A resposta a "Fechar mesmo assim?" durante a avaliacao (padrao: sim).</summary>
    public bool ConfirmaFechar { get; set; } = true;

    /// <summary>Os nomes de disco das confirmacoes de avaliacao pedidas, na ordem.</summary>
    public List<string> AvaliacoesPerguntadas { get; } = [];

    public int FecharPerguntado { get; private set; }

    public bool ConfirmarAvaliacao(string nomeDoDisco)
    {
        AvaliacoesPerguntadas.Add(nomeDoDisco);
        return ConfirmaAvaliacao;
    }

    public bool ConfirmarFecharDuranteAvaliacao()
    {
        FecharPerguntado++;
        return ConfirmaFechar;
    }

    /// <summary>A resposta a "Reabrir a janela no idioma novo agora?" (padrao: sim).</summary>
    public bool ConfirmaReabrir { get; set; } = true;

    /// <summary>As perguntas de reabrir feitas, na ordem: o idioma novo, o resultado na tela (e se foi guardado) e se a escolha foi guardada.</summary>
    public List<(Idioma Novo, ResultadoNaTela Resultado, bool Guardada)> ReaberturasPerguntadas { get; } = [];

    /// <summary>Quantas vezes o aviso de ingles indisponivel (sem a pasta en) apareceu.</summary>
    public int IdiomaIndisponivelAvisado { get; private set; }

    /// <summary>Os avisos de escolha de idioma nao guardada, na ordem.</summary>
    public List<Idioma> IdiomasNaoGuardados { get; } = [];

    public bool ConfirmarReabrirNoIdioma(Idioma novo, ResultadoNaTela resultado, bool escolhaGuardada)
    {
        ReaberturasPerguntadas.Add((novo, resultado, escolhaGuardada));
        return ConfirmaReabrir;
    }

    public void AvisarIdiomaNaoGuardado(Idioma novo) => IdiomasNaoGuardados.Add(novo);

    public void AvisarInglesIndisponivel() => IdiomaIndisponivelAvisado++;
}

/// <summary>O idioma da janela de teste: guarda (ou nao) a escolha e registra os pedidos de reabrir, sem abrir janela.</summary>
public sealed class IdiomaDaJanelaFalso : IIdiomaDaJanela
{
    /// <summary>O idioma da janela; por padrao, o do programa quando o falso e criado.</summary>
    public Idioma Atual { get; set; } = IdiomaDoPrograma.Atual;

    /// <summary>Falso: nenhum lugar aceita a gravacao.</summary>
    public bool Guarda { get; set; } = true;

    /// <summary>Falso: a pasta en nao esta ao lado do programa.</summary>
    public bool InglesDisponivel { get; set; } = true;

    public List<Idioma> Guardados { get; } = [];
    public List<Idioma> Reabertos { get; } = [];
    public Action? AoGuardar { get; set; }
    public Action? AoReabrir { get; set; }

    public bool Guardar(Idioma idioma)
    {
        AoGuardar?.Invoke();
        Guardados.Add(idioma);
        return Guarda;
    }

    public void Reabrir(Idioma idioma)
    {
        AoReabrir?.Invoke();
        Reabertos.Add(idioma);
    }
}

/// <summary>
/// Servico de avaliacao de teste: guarda o disco, o andamento e o cancelamento recebidos e so termina quando o teste
/// completa <see cref="Pendente"/> (ou lanca o que o teste pedir).
/// </summary>
public sealed class ServicoDeAvaliacaoFalso : IServicoDeAvaliacao
{
    public TaskCompletionSource<AvaliacaoFeita> Pendente { get; } = new();
    public int Chamadas { get; private set; }
    public DiscoCapturado? Disco { get; private set; }
    public IProgress<AndamentoDaAvaliacao>? Andamento { get; private set; }
    public CancellationToken Token { get; private set; }
    public int Pausas { get; private set; }
    public int Continuacoes { get; private set; }

    /// <summary>O que acontece quando a avaliacao e cancelada (por exemplo, devolver o resultado parcial).</summary>
    public Action? AoCancelar { get; set; }

    public Task<AvaliacaoFeita> AvaliarAsync(DiscoCapturado disco, IProgress<AndamentoDaAvaliacao> andamento, CancellationToken ct)
    {
        Chamadas++;
        Disco = disco;
        Andamento = andamento;
        Token = ct;
        ct.Register(() => AoCancelar?.Invoke());
        return Pendente.Task;
    }

    public void Pausar() => Pausas++;
    public void Continuar() => Continuacoes++;

    /// <summary>O arquivo da avaliacao ficou guardado em Documentos (padrao: sim).</summary>
    public bool UltimaFoiGuardada { get; set; } = true;

    /// <summary>Onde o arquivo da avaliacao ficou guardado; nulo quando nao foi (o padrao dos testes).</summary>
    public string? ArquivoDaUltima { get; set; }

    public void Relatar(AndamentoDaAvaliacao a) => Andamento!.Report(a);
}

public sealed class ArquivosFalsos : IArquivos
{
    public Dictionary<string, string> Textos { get; } = [];
    public Dictionary<string, long> Tamanhos { get; } = [];
    public Dictionary<string, string> Gravados { get; } = [];
    public List<string> Lidos { get; } = [];
    public List<string> TamanhosPedidos { get; } = [];
    public int TentativasDeGravar { get; private set; }
    public Exception? FalhaAoGravar { get; set; }
    public Exception? FalhaAoLer { get; set; }

    public string LerTexto(string caminho)
    {
        Lidos.Add(caminho);
        if (FalhaAoLer is not null) throw FalhaAoLer;
        return Textos[caminho];
    }

    public long Tamanho(string caminho)
    {
        TamanhosPedidos.Add(caminho);
        return Tamanhos.TryGetValue(caminho, out var tamanho) ? tamanho : Textos[caminho].Length;
    }

    /// <summary>Em que discos cada caminho fica (o que nao esta aqui fica em disco desconhecido: lista vazia).</summary>
    public Dictionary<string, int[]> DiscosDosCaminhos { get; } = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<int> DiscosDoCaminho(string caminho) =>
        DiscosDosCaminhos.TryGetValue(caminho, out var discos) ? discos : [];

    public void GravarTexto(string caminho, string texto)
    {
        TentativasDeGravar++;
        if (FalhaAoGravar is not null) throw FalhaAoGravar;
        Gravados[caminho] = texto;
    }
}

/// <summary>Relogio parado, por padrao no fuso UTC, para os testes de texto de data.</summary>
public sealed class RelogioFalso(DateTimeOffset agora, TimeZoneInfo? fuso = null) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;

    public override TimeZoneInfo LocalTimeZone => fuso ?? TimeZoneInfo.Utc;
}
