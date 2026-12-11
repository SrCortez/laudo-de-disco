using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Sonda;

/// <summary>
/// Busca de texto da sonda no catalogo do idioma do programa (Mensagens.resx / Mensagens.en.resx), com as mesmas
/// inclusoes e lacunas do <see cref="Texto"/>. A chave se escreve <c>nameof(ChavesDaSonda.X)</c>.
/// </summary>
internal static class MensagemDaSonda
{
    public static string De(string chave, params object?[] lacunas) =>
        Texto.DeRecursos(ChavesDaSonda.ResourceManager, chave, lacunas);

    /// <summary>Os textos em ingles do nucleo e da sonda estao ao lado do programa (a pasta en do pacote).</summary>
    public static bool TemOsTextosIngleses() => Texto.TemOsTextosIngleses(ChavesDaSonda.ResourceManager);
}
