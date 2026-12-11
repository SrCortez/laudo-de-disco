using LaudoDisco.Core.Ata;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Julgamento;

/// <summary>
/// O laudo de um disco como texto para o usuario: cabecalho, veredito e os motivos por pergunta. Textos do catalogo e
/// numeros no formato do idioma do programa.
/// </summary>
public static class TextoDoLaudo
{
    const string Separador = " · ";

    static readonly Grupo[] OrdemDosGrupos = [Grupo.Defeito, Grupo.Uso, Grupo.Trato, Grupo.Leitura];

    /// <summary>Linhas separadas por '\n', sem '\n' no fim. Grupo sem achado nao aparece.</summary>
    public static string Escrever(LeituraDeDisco leitura, Laudo laudo, ArquivoDeRegras regras)
    {
        var linhas = new List<string> { Cabecalho(leitura), TextoDoVeredito(laudo) };

        var corpo = new List<string>();
        foreach (var grupo in OrdemDosGrupos)
        {
            var doGrupo = laudo.Achados.Where(a => a.Grupo == grupo).ToList();
            if (doGrupo.Count == 0) continue;
            corpo.Add("  " + Pergunta(grupo));
            corpo.AddRange(doGrupo.Select(a => "    " + Prefixo(a.Nivel) + " " + a.Motivo));
        }
        if (laudo.NaoAvaliados.Count > 0)
            corpo.Add("  " + Texto.De(nameof(Chaves.TextoDoLaudo_NaoAvaliado), string.Join("; ", laudo.NaoAvaliados)));

        if (corpo.Count > 0)
        {
            linhas.Add("");
            linhas.AddRange(corpo);
        }
        return string.Join('\n', linhas);
    }

    public static string Rodape(ArquivoDeRegras regras) => Texto.De(nameof(Chaves.TextoDoLaudo_Rodape), regras.Versao);

    /// <summary>"Modelo · tipo · tamanho"; sem tamanho quando ele nao e conhecido.</summary>
    static string Cabecalho(LeituraDeDisco l)
    {
        var partes = new List<string> { l.Modelo, Tipo(l) };
        if (Tamanho(l) is { } tamanho) partes.Add(tamanho);
        return string.Join(Separador, partes);
    }

    /// <summary>Tamanho em GB decimais ("500,1 GB", em ingles "500.1 GB"); nulo quando o tamanho nao e conhecido.</summary>
    public static string? Tamanho(LeituraDeDisco l) =>
        l.Bytes > 0 ? (l.Bytes / 1_000_000_000.0).ToString("0.0", IdiomaDoPrograma.Cultura) + " GB" : null;

    /// <summary>Tipo do disco: HD de 2,5 ou 3,5 polegadas, HD, SSD SATA ou SSD NVMe.</summary>
    public static string Tipo(LeituraDeDisco l) => Texto.De(l.Tipo switch
    {
        TipoDeDisco.SsdSata => nameof(Chaves.TextoDoLaudo_TipoSsdSata),
        TipoDeDisco.Nvme => nameof(Chaves.TextoDoLaudo_TipoNvme),
        _ => l.Formato switch
        {
            FormatoFisico.Polegadas25 => nameof(Chaves.TextoDoLaudo_TipoHd25),
            FormatoFisico.Polegadas35 => nameof(Chaves.TextoDoLaudo_TipoHd35),
            _ => nameof(Chaves.TextoDoLaudo_TipoHd),
        },
    });

    /// <summary>
    /// A linha do veredito ("NAO USAR para guardar dados nem vender", ...). "Pode usar" sem a superficie testada por
    /// inteiro diz quanto dela foi lido, quando o teste chegou a comecar.
    /// </summary>
    public static string TextoDoVeredito(Laudo laudo) => laudo.Veredito switch
    {
        Veredito.PodeUsar => laudo.SuperficieTestada ? Texto.De(nameof(Chaves.TextoDoLaudo_PodeUsar))
            : laudo.PercentualDaSuperficie is { } lido ? Texto.De(nameof(Chaves.TextoDoLaudo_PodeUsarSuperficieParcial), lido)
            : Texto.De(nameof(Chaves.TextoDoLaudo_PodeUsarSemSuperficie)),
        Veredito.UsarComRessalvas => Texto.De(nameof(Chaves.TextoDoLaudo_UsarComRessalvas)),
        Veredito.NaoUsar => Texto.De(nameof(Chaves.TextoDoLaudo_NaoUsar)),
        _ => Texto.De(nameof(Chaves.TextoDoLaudo_SemDados)),
    };

    static string Pergunta(Grupo g) => Texto.De(g switch
    {
        Grupo.Defeito => nameof(Chaves.TextoDoLaudo_PerguntaDefeito),
        Grupo.Uso => nameof(Chaves.TextoDoLaudo_PerguntaUso),
        Grupo.Trato => nameof(Chaves.TextoDoLaudo_PerguntaTrato),
        _ => nameof(Chaves.TextoDoLaudo_PerguntaLeitura),
    });

    static string Prefixo(Nivel n) => Texto.De(n switch
    {
        Nivel.NaoUsar => nameof(Chaves.TextoDoLaudo_PrefixoNaoUsar),
        Nivel.SemDados => nameof(Chaves.TextoDoLaudo_PrefixoFaltou),
        Nivel.Ressalva => nameof(Chaves.TextoDoLaudo_PrefixoRessalva),
        _ => nameof(Chaves.TextoDoLaudo_PrefixoParaSaber),
    });
}
