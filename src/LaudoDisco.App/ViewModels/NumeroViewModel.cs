using LaudoDisco.Core.Ajuda;

namespace LaudoDisco.App.ViewModels;

/// <summary>Um dos quatro numeros do disco; <paramref name="Valor"/> ja vem formatado em pt-BR, com a unidade.</summary>
public sealed record NumeroViewModel(string Rotulo, string Valor, Explicacao Explicacao)
{
    /// <summary>O que o leitor de tela diz do cartao: "Horas ligado: 26.417".</summary>
    public override string ToString() => $"{Rotulo}: {Valor}";
}
