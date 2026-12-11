namespace LaudoDisco.Core.Julgamento;

/// <summary>A que se refere uma regra: defeito do disco, desgaste de uso, trato que ele recebeu ou a qualidade da leitura.</summary>
public enum Grupo { Defeito, Uso, Trato, Leitura }

/// <summary>Peso de um achado no veredito.</summary>
public enum Nivel { Informativo, Ressalva, NaoUsar, SemDados }

public enum Veredito { PodeUsar, UsarComRessalvas, NaoUsar, SemDadosSuficientes }

/// <summary>Um motivo do laudo: qual regra disparou, em que grupo, com que peso e o texto para o usuario.</summary>
public sealed record Achado(string RegraId, Grupo Grupo, Nivel Nivel, string Motivo);

/// <param name="SuperficieTestada">Se a superficie do disco foi testada; sem isso o veredito nao diz "pode usar" sem ressalva.</param>
/// <param name="NaoAvaliados">O que nao foi possivel avaliar, em texto para o usuario.</param>
/// <param name="VersaoDasRegras">Versao do arquivo de regras que produziu este laudo.</param>
/// <param name="PercentualDaSuperficie">
/// Quanto da superficie o teste leu, em porcentagem arredondada para baixo; nulo quando nao houve teste de superficie.
/// 100 nao basta para <paramref name="SuperficieTestada"/>: trecho pulado ou teste interrompido deixam a superficie
/// sem teste completo.
/// </param>
public sealed record Laudo(
    Veredito Veredito, bool SuperficieTestada, IReadOnlyList<Achado> Achados, IReadOnlyList<string> NaoAvaliados,
    string VersaoDasRegras, int? PercentualDaSuperficie = null);
