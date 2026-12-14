using LaudoDisco.Core.Avaliacao;
using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.App.ViewModels;

/// <summary>
/// A tela de historico: as avaliacoes completas do diario, da mais recente para a mais antiga, cada uma ja em texto.
/// Nada muda depois de montado. Nao ha numero de serie aqui: o diario nao o guarda.
/// </summary>
public sealed class HistoricoViewModel
{
    /// <param name="registros">Os registros do diario, ja na ordem (<see cref="DiarioDeAvaliacoes.Listar"/>).</param>
    /// <param name="fuso">O fuso das datas mostradas.</param>
    public HistoricoViewModel(IReadOnlyList<RegistroDeAvaliacao> registros, TimeZoneInfo fuso) =>
        Itens = registros.Select(r => new ItemDoHistorico(r, fuso)).ToList();

    public IReadOnlyList<ItemDoHistorico> Itens { get; }

    /// <summary>Nenhuma avaliacao completa foi feita ainda: a tela mostra o texto no lugar da lista.</summary>
    public bool Vazio => Itens.Count == 0;

    public bool TemItens => !Vazio;
}

/// <summary>Uma linha do historico: quando comecou, que disco, como terminou, quanto durou e o arquivo da leitura.</summary>
public sealed class ItemDoHistorico
{
    private const string Separador = " · ";

    public ItemDoHistorico(RegistroDeAvaliacao registro, TimeZoneInfo fuso)
    {
        Inicio = DataEHora(registro.IniciadaEm, fuso);
        Disco = TextoDoDisco(registro);
        Resultado = TextoDoResultado(registro);
        Duracao = registro.TerminadaEm is { } fim && fim >= registro.IniciadaEm ? TextoDaDuracao(fim - registro.IniciadaEm) : "";
        Arquivo = registro.ArquivoDaLeitura ?? "";
    }

    /// <summary>Data e hora em que a avaliacao comecou, no formato do idioma; vazio quando a data nao cabe no fuso.</summary>
    public string Inicio { get; }

    /// <summary>"ST500VT000-1DK142 · 500,1 GB"; sem o tamanho quando ele nao e conhecido.</summary>
    public string Disco { get; }

    /// <summary>"Concluída: Pode usar", "Concluída em parte (37% lido)", "Cancelada em 12%", "Interrompida em 42%", "Erro"...</summary>
    public string Resultado { get; }

    /// <summary>"3 h 12 min"; vazio quando a avaliacao nao teve fim (interrompida ou ainda em andamento).</summary>
    public string Duracao { get; }

    /// <summary>So o nome do arquivo da leitura guardada; vazio quando nao houve.</summary>
    public string Arquivo { get; }

    /// <summary>O nome do disco como o historico o mostra, tambem na faixa de avaliacao que nao terminou.</summary>
    internal static string NomeDoDisco(RegistroDeAvaliacao registro) =>
        string.IsNullOrWhiteSpace(registro.Modelo) ? Strings.Disco_SemNome : registro.Modelo.Trim();

    /// <summary>Data e hora no fuso dado, no formato do idioma; vazio quando a data nao cabe no fuso.</summary>
    internal static string DataEHora(DateTimeOffset quando, TimeZoneInfo fuso)
    {
        try
        {
            return IdiomaDoPrograma.DataEHora(TimeZoneInfo.ConvertTime(quando, fuso));
        }
        catch (ArgumentOutOfRangeException)
        {
            return "";
        }
    }

    private static string TextoDoDisco(RegistroDeAvaliacao registro)
    {
        var nome = NomeDoDisco(registro);
        return registro.TamanhoEmBytes > 0
            ? nome + Separador + string.Format(IdiomaDoPrograma.Cultura, Strings.Capacidade_GB,
                (registro.TamanhoEmBytes / 1_000_000_000.0).ToString("0.0", IdiomaDoPrograma.Cultura))
            : nome;
    }

    private static string TextoDoResultado(RegistroDeAvaliacao r) => r.Estado switch
    {
        EstadoDoRegistro.Concluida => TextoDoVeredito(r.Veredito) is { } veredito
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Historico_Concluida, veredito)
            : Strings.Historico_ConcluidaSemVeredito,
        EstadoDoRegistro.ConcluidaEmParte => ComPercentual(r, Strings.Historico_EmParte, Strings.Historico_EmParteSemSuperficie),
        EstadoDoRegistro.Cancelada => ComPercentual(r, Strings.Historico_Cancelada, Strings.Historico_CanceladaAntes),
        EstadoDoRegistro.Interrompida => ComPercentual(r, Strings.Historico_Interrompida, Strings.Historico_InterrompidaAntes),
        EstadoDoRegistro.EmAndamento => Strings.Historico_EmAndamento,
        _ => Strings.Historico_Erro,
    };

    private static string ComPercentual(RegistroDeAvaliacao r, string comPercentual, string semSuperficie) =>
        r.PercentualDaSuperficie is { } lido ? string.Format(IdiomaDoPrograma.Cultura, comPercentual, lido) : semSuperficie;

    /// <summary>O veredito com as mesmas palavras do selo da lista; nulo quando o registro nao tem veredito.</summary>
    private static string? TextoDoVeredito(Veredito? veredito) => veredito switch
    {
        null => null,
        Veredito.PodeUsar => Strings.Selo_PodeUsar,
        Veredito.UsarComRessalvas => Strings.Selo_ComRessalvas,
        Veredito.NaoUsar => Strings.Selo_NaoUsar,
        _ => Strings.Selo_SemDados,
    };

    /// <summary>"1 h 12 min", "10 min" ou "menos de 1 min", arredondado ao minuto (como o andamento da avaliacao).</summary>
    private static string TextoDaDuracao(TimeSpan duracao)
    {
        var minutos = (long)Math.Round(Math.Max(0, duracao.TotalSeconds) / 60, MidpointRounding.AwayFromZero);
        if (minutos < 1) return Strings.Avaliacao_MenosDeUmMinuto;
        return minutos < 60
            ? string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_Minutos, minutos)
            : string.Format(IdiomaDoPrograma.Cultura, Strings.Avaliacao_HorasEMinutos, minutos / 60, minutos % 60);
    }
}
