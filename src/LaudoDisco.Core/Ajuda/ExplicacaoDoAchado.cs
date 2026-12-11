using LaudoDisco.Core.Idiomas;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.Core.Ajuda;

/// <summary>A explicacao completa do "?": titulo, o que e, por que importa e o que vale para este disco.</summary>
public sealed record Explicacao(string Titulo, string OQueE, string PorQueImporta, string NesteDisco);

/// <summary>
/// Monta a explicacao de um achado do laudo ou de um numero do disco. Nao julga nada: so junta textos (do catalogo, no
/// idioma do programa, com os numeros no formato desse idioma).
/// </summary>
public static class ExplicacaoDoAchado
{
    static readonly Dictionary<string, string> NomesDosNumeros = new(StringComparer.Ordinal)
    {
        ["horas-ligado"] = nameof(Chaves.Numero_HorasLigado),
        ["vezes-ligado"] = nameof(Chaves.Numero_VezesLigado),
        ["temperatura-atual"] = nameof(Chaves.Numero_TemperaturaAtual),
        ["temperatura-maxima"] = nameof(Chaves.Numero_TemperaturaMaxima),
        ["vida-usada"] = nameof(Chaves.Numero_VidaUsada),
    };

    public static Explicacao Para(Achado achado, ArquivoDeRegras regras, TextosDeAjuda textos)
    {
        var texto = textos.DaRegra(achado.RegraId);
        return new Explicacao(
            regras.Regra(achado.RegraId).Titulo, texto.OQueE, texto.PorQueImporta,
            achado.Motivo + " " + FraseDoNivel(achado.Nivel));
    }

    public static Explicacao ParaNumero(string chave, long? valor, TextosDeAjuda textos)
    {
        var texto = textos.DoNumero(chave);
        var neste = valor is { } v
            ? Texto.De(nameof(Chaves.Explicacao_NesteDisco), Formatar(chave, v))
            : Texto.De(nameof(Chaves.Explicacao_NaoInformado));
        return new Explicacao(NomeDoNumero(chave), texto.OQueE, texto.PorQueImporta, neste);
    }

    /// <summary>Nome do numero na tela; lanca <see cref="KeyNotFoundException"/> para chave que nao existe.</summary>
    public static string NomeDoNumero(string chave) =>
        NomesDosNumeros.TryGetValue(chave, out var nome)
            ? Texto.De(nome)
            : throw new KeyNotFoundException($"O número \"{chave}\" não existe.");

    static string Formatar(string chave, long valor)
    {
        var numero = IdiomaDoPrograma.Numero(valor);
        if (chave.StartsWith("temperatura-", StringComparison.Ordinal)) return numero + " °C";
        if (chave == "vida-usada") return numero + "%";
        return numero;
    }

    static string FraseDoNivel(Nivel nivel) => nivel switch
    {
        Nivel.NaoUsar => Texto.De(nameof(Chaves.Explicacao_NivelNaoUsar)),
        Nivel.Ressalva => Texto.De(nameof(Chaves.Explicacao_NivelRessalva)),
        Nivel.Informativo => Texto.De(nameof(Chaves.Explicacao_NivelInformativo)),
        Nivel.SemDados => Texto.De(nameof(Chaves.Explicacao_NivelSemDados)),
        _ => throw new ArgumentOutOfRangeException(nameof(nivel), nivel, "Nível desconhecido."),
    };
}
