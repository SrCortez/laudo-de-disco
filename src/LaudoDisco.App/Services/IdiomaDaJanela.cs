using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Services;

/// <summary>
/// O idioma de verdade: a escolha vai para o <c>idioma.txt</c> da pasta do programa (ou da reserva) e reabrir e pedido ao
/// programa, que e quem monta as janelas.
/// </summary>
/// <param name="reabrir">O que o programa faz para reabrir a janela no idioma (o <c>App.Reabrir</c>).</param>
public sealed class IdiomaDaJanela(Action<Idioma> reabrir, string pastaDoPrograma, string pastaReserva) : IIdiomaDaJanela
{
    /// <summary>Com as pastas de verdade: a do programa e %LOCALAPPDATA%\LaudoDisco.</summary>
    public IdiomaDaJanela(Action<Idioma> reabrir)
        : this(reabrir, AppContext.BaseDirectory, PreferenciaDeIdioma.PastaReservaPadrao)
    {
    }

    public Idioma Atual => IdiomaDoPrograma.Atual;

    public bool InglesDisponivel => Texto.TemOsTextosIngleses(Strings.ResourceManager);

    public bool Guardar(Idioma idioma) => PreferenciaDeIdioma.Gravar(idioma, pastaDoPrograma, pastaReserva);

    public void Reabrir(Idioma idioma) => reabrir(idioma);
}
