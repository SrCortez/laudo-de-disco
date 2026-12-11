using LaudoDisco.Core.Ajuda;
using LaudoDisco.Core.Julgamento;

namespace LaudoDisco.App.ViewModels;

/// <summary>Uma linha dos grupos do laudo: o peso em texto, o motivo e a explicacao do "?".</summary>
public sealed record AchadoViewModel(string TextoDoNivel, Nivel Nivel, string Motivo, Explicacao Explicacao)
{
    /// <summary>O que o leitor de tela diz da linha: "Ressalva: Tempos esgotados de comando: 50.".</summary>
    public override string ToString() => $"{TextoDoNivel}: {Motivo}";
}
