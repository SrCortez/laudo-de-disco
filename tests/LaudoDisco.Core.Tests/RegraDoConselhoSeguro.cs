using System.Text.RegularExpressions;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// A regra do conselho seguro, uma so para as duas travas: os textos de src/ (<see cref="ConselhoSeguroTestes"/>) e o
/// ajuda.json (TextosDeAjudaTestes). Ligar um disco na placa-mae com o computador ligado pode estraga-lo, puxar o cabo USB
/// com o disco em uso pode perder arquivos, e leigo nao mexe na fonte de energia.
/// <list type="bullet">
/// <item>Texto que fala de mexer dentro do computador (placa-mae, cabo de dentro, disco interno) manda desligar o
/// computador, tirar da tomada e pedir ajuda.</item>
/// <item>Texto que manda tirar, trocar ou conferir um cabo ou adaptador e cita USB manda usar "Remover com seguranca"
/// antes; se nao cita USB nem o lado de dentro, nao diz de que cabo fala, e isso tambem reprova.</item>
/// <item>Nenhum texto fala da fonte de energia como peca.</item>
/// </list>
/// </summary>
internal static partial class RegraDoConselhoSeguro
{
    /// <summary>Frases de mexer dentro do computador.</summary>
    public static readonly string[] Interno =
        ["placa-mãe", "placa mãe", "ligue o disco", "dentro do computador", "cabo de dentro", "interno", "abra o computador"];

    /// <summary>Frases de tirar, trocar ou conferir um cabo ou adaptador.</summary>
    public static readonly string[] Cabo =
    [
        "desconecte", "reconecte", "tire o cabo", "troque de porta", "troque o cabo", "conecte de novo", "confira o cabo",
        "outro cabo", "outro adaptador", "verifique o cabo", "troque o adaptador", "outra porta",
    ];

    /// <summary>A fonte de energia como peca do computador ("confira a fonte", "fonte de energia").</summary>
    [GeneratedRegex(@"\b(a|da|na|pela|à|sua) fonte\b(?! (pública|publica|de dados))|\bfonte de (energia|alimentação)\b")]
    private static partial Regex FonteDeEnergia();

    public static string Normalizar(string texto) => Regex.Replace(texto, @"\s+", " ").Trim().ToLowerInvariant();

    static int PrimeiroDe(string texto, string[] termos)
    {
        var menor = -1;
        foreach (var termo in termos)
        {
            var i = texto.IndexOf(termo, StringComparison.Ordinal);
            if (i >= 0 && (menor < 0 || i < menor)) menor = i;
        }
        return menor;
    }

    /// <summary>Verdadeiro quando o texto e conselho de mexer em cabo, adaptador ou dentro do computador.</summary>
    public static bool EhConselho(string texto)
    {
        var t = Normalizar(texto);
        return PrimeiroDe(t, Interno) >= 0 || PrimeiroDe(t, Cabo) >= 0 || FonteDeEnergia().IsMatch(t);
    }

    /// <summary>O que falta no texto para seguir a regra; vazio quando segue.</summary>
    public static IReadOnlyList<string> Problemas(string texto)
    {
        var t = Normalizar(texto);
        var problemas = new List<string>();
        if (FonteDeEnergia().IsMatch(t)) problemas.Add("fala em mexer na fonte de energia (leigo não mexe nela)");

        var interno = PrimeiroDe(t, Interno);
        if (interno >= 0)
        {
            if (!t.Contains("desligue", StringComparison.Ordinal) && !t.Contains("desligado", StringComparison.Ordinal))
                problemas.Add("não manda desligar o computador");
            if (!t.Contains("tomada", StringComparison.Ordinal)) problemas.Add("não manda tirar da tomada");
            if (!t.Contains("ajuda", StringComparison.Ordinal)) problemas.Add("não manda pedir ajuda a quem nunca fez");
        }

        var cabo = PrimeiroDe(t, Cabo);
        if (cabo >= 0)
        {
            if (t.Contains("usb", StringComparison.Ordinal))
            {
                var remover = t.IndexOf("remover com segurança", StringComparison.Ordinal);
                if (remover < 0 || remover > cabo)
                    problemas.Add("não manda usar \"Remover com segurança\" antes de mexer no cabo USB");
            }
            else if (interno < 0)
            {
                problemas.Add("manda mexer num cabo sem dizer se é USB ou de dentro do computador");
            }
        }
        return problemas;
    }
}
