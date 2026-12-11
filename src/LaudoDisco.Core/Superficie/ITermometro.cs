namespace LaudoDisco.Core.Superficie;

/// <summary>Temperatura do disco durante o teste de superficie.</summary>
public interface ITermometro
{
    /// <summary>Graus Celsius; nulo quando nao deu para ler.</summary>
    int? LerTemperatura();
}
