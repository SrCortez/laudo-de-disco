using LaudoDisco.Core.Idiomas;

namespace LaudoDisco.Core.Leitura;

/// <summary>
/// O conselho de mexer no cabo depois de uma falha de leitura, num lugar so (canais do Windows, leitor e sonda). Regra do
/// projeto (teste ConselhoSeguroTestes): cabo USB so depois de "Remover com seguranca"; cabo de dentro so com o computador
/// desligado e fora da tomada, e com ajuda para quem nunca fez. O texto vem do catalogo, no idioma do programa.
/// </summary>
public static class ConselhoDeCabo
{
    public static string ConfiraOCabo => Texto.De(nameof(Chaves.ConselhoDeCabo_ConfiraOCabo));
}
