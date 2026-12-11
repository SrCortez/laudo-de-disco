using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Services;

/// <summary>O idioma da janela: em qual ela esta, guardar a escolha e reabrir a janela em outro idioma.</summary>
public interface IIdiomaDaJanela
{
    /// <summary>O idioma em que a janela foi montada.</summary>
    Idioma Atual { get; }

    /// <summary>Os textos em ingles (a pasta en que vem com o programa) estao ao lado do programa.</summary>
    bool InglesDisponivel { get; }

    /// <summary>Guarda a escolha (ao lado do programa, ou na pasta reserva). Falso se nenhum dos dois lugares aceitou.</summary>
    bool Guardar(Idioma idioma);

    /// <summary>Troca o idioma do programa, abre uma janela nova nele (no mesmo processo) e fecha a antiga.</summary>
    void Reabrir(Idioma idioma);
}
