using System.Runtime.CompilerServices;
using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.App.Tests.Fakes;

/// <summary>Os testes rodam em portugues, salvo os que pedem <see cref="Ingles"/> (so para o fluxo do teste).</summary>
internal static class IdiomaDeTeste
{
    [ModuleInitializer]
    internal static void Iniciar() => IdiomaDoPrograma.Definir(Idioma.Portugues);

    public static IDisposable Ingles() => IdiomaDoPrograma.Escopo(Idioma.Ingles);
}
