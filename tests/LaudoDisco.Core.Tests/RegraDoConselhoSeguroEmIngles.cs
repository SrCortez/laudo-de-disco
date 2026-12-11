using System.Text.RegularExpressions;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// A regra do conselho seguro na versao em ingles, com a mesma forma de <see cref="RegraDoConselhoSeguro"/>: texto que fala
/// de mexer dentro do computador manda desligar, tirar da tomada e pedir ajuda; texto que manda mexer em cabo ou adaptador
/// e cita USB manda usar "Safely Remove Hardware" antes; cabo sem dizer qual reprova; fonte de energia reprova sempre.
/// </summary>
internal static partial class RegraDoConselhoSeguroEmIngles
{
    /// <summary>Frases de mexer dentro do computador.</summary>
    public static readonly string[] Interno =
    [
        "motherboard", "inside the computer", "inside the pc", "internal cable", "internal drive", "open the computer",
        "open the case", "sata port", "directly to the",
    ];

    /// <summary>Frases de tirar, trocar ou conferir um cabo ou adaptador.</summary>
    public static readonly string[] Cabo =
    [
        "unplug", "disconnect", "reconnect", "plug it back", "plug it in again", "another cable", "different cable",
        "another adapter", "different adapter", "another port", "different port", "check the cable", "check the usb cable",
        "replace the cable", "swap the cable", "reseat",
    ];

    /// <summary>
    /// Formas de mexer dentro do computador que as frases fixas nao pegam (o "interno" solto do portugues, o SATA). O SATA
    /// so conta com cabo, porta ou conector: "SATA SSD" sozinho e nome do tipo do disco, nao conselho.
    /// </summary>
    [GeneratedRegex(@"\binternal\b|\binside (the|your) (computer|pc|case)\b|\b(open|opening) (the|your|up the|up your) (computer|pc|case)\b|\bsata (cable|port|connector|data cable|power cable)s?\b|\bmother ?board\b|\bmain ?board\b|\b(connect|plug|attach) the drive\b")]
    private static partial Regex InternoPorClasse();

    /// <summary>Formas de tirar, trocar ou conferir cabo, adaptador ou porta que as frases fixas nao pegam.</summary>
    [GeneratedRegex(@"\b(different|another|other|new) (usb |sata )?(cable|port|adapter)s?\b|\b(replace|swap|change|check|verify|remove|pull out|unplug|disconnect|reconnect|reseat) (the|your|a) (usb |sata |power |data )?(cable|adapter)s?\b|\bconnect it again\b|\b(connected|plugged in) again\b|\bget (the|your|it) (drive )?(connected|plugged in)\b|\bplug (it|the drive) (back )?in(to)?\b|\bswitch (usb )?ports?\b|\btry (a|another|the other) (usb )?port\b")]
    private static partial Regex CaboPorClasse();

    static readonly string[] Desligar = ["turn off", "turned off", "shut down", "powered off", "switched off"];
    static readonly string[] Tomada = ["unplug it from the wall", "unplugged from the wall", "wall outlet", "from the mains"];
    static readonly string[] PedirAjuda = ["ask someone", "get help", "ask for help"];

    /// <summary>"Desligue da tomada" contem "unplug", mas nao e conselho de cabo: sai do texto antes de procurar cabos.</summary>
    static readonly string[] CautelaDaTomada = ["unplug it from the wall", "unplugged from the wall"];

    /// <summary>A fonte de energia como peca do computador.</summary>
    [GeneratedRegex(@"\bpower supply\b|\bpsu\b")]
    private static partial Regex FonteDeEnergia();

    /// <summary>
    /// Textos isentos da regra pela chave (arquivo e chave do catalogo), cada um com o motivo. So para conselho que o
    /// portugues da mesma chave tambem da sem cautela; um teste confere que a chave existe e que o texto dela seria acusado
    /// sem a isencao (lista que nao vale mais acusa).
    /// </summary>
    /// <remarks>
    /// Vazia desde 10/12/2026: o Superficie_Fechado, unico isento, ganhou a cautela nos dois idiomas (decisao do autor).
    /// </remarks>
    public static readonly (string Arquivo, string Chave, string Motivo)[] IsentosPorChave = [];

    /// <summary>A chave de catalogo de "onde" ("pasta\Arquivo.en.resx[Chave]") esta na lista de isentos.</summary>
    public static bool Isento(string onde) =>
        IsentosPorChave.Any(i => onde.EndsWith($"{i.Arquivo}[{i.Chave}]", StringComparison.Ordinal));

    /// <summary>
    /// Rotulos que descrevem como o disco esta ligado, sem mandar fazer nada. So saem quando sao o texto inteiro ou um
    /// pedaco inteiro de uma legenda separada por " · " (como a janela os mostra): a mesma frase dentro de uma frase maior
    /// ("Make sure the drive is connected to the motherboard.") continua conferida.
    /// </summary>
    public static readonly (string Texto, string Motivo)[] Rotulos =
    [
        ("connected to the motherboard", "legenda do tipo de ligacao do disco (Strings.en.resx, Ligacao_PlacaMae); descreve, nao manda fazer"),
    ];

    /// <summary>
    /// Frases exatas que descrevem onde o disco esta, sem mandar fazer nada; saem do texto antes da regra (a mesma ideia
    /// do NaoSaoConselho e da frase descritiva do NVMe no portugues). Cada uma com o motivo. So a frase sai: o resto do
    /// texto continua conferido, e um conselho de verdade ao lado dela ainda e acusado.
    /// </summary>
    public static readonly (string Texto, string Motivo)[] Descricoes =
    [
        ("usually fitted straight onto the computer's motherboard", "onde o NVMe costuma ficar (ajuda.en.json, oQueE de nvme-erros-de-midia e nvme-aviso-de-temperatura); descreve, nao manda fazer"),
    ];

    /// <summary>
    /// O texto normalizado sem os <see cref="Rotulos"/> (pedacos inteiros) e sem as <see cref="Descricoes"/>: e o que as
    /// varreduras passam a <see cref="Problemas"/>.
    /// </summary>
    public static string SemDescricoes(string texto)
    {
        var pedacos = Normalizar(texto).Split(" · ")
            .Where(p => !Rotulos.Any(r => p == Normalizar(r.Texto)));
        return Descricoes.Aggregate(string.Join(" · ", pedacos),
            (t, d) => t.Replace(Normalizar(d.Texto), " ", StringComparison.Ordinal));
    }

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

    static int PrimeiroInterno(string t) => Menor(PrimeiroDe(t, Interno), InternoPorClasse().Match(t));

    static int PrimeiroCabo(string t) => Menor(PrimeiroDe(t, Cabo), CaboPorClasse().Match(t));

    static int Menor(int fixa, Match m)
    {
        var porClasse = m.Success ? m.Index : -1;
        return fixa < 0 ? porClasse : porClasse < 0 ? fixa : Math.Min(fixa, porClasse);
    }

    static string SemATomada(string texto) =>
        CautelaDaTomada.Aggregate(texto, (t, frase) => t.Replace(frase, " ", StringComparison.Ordinal));

    /// <summary>Verdadeiro quando o texto e conselho de mexer em cabo, adaptador ou dentro do computador.</summary>
    public static bool EhConselho(string texto)
    {
        var t = Normalizar(texto);
        return PrimeiroInterno(t) >= 0 || PrimeiroCabo(SemATomada(t)) >= 0 || FonteDeEnergia().IsMatch(t);
    }

    /// <summary>O que falta no texto para seguir a regra; vazio quando segue.</summary>
    public static IReadOnlyList<string> Problemas(string texto)
    {
        var t = Normalizar(texto);
        var problemas = new List<string>();
        if (FonteDeEnergia().IsMatch(t)) problemas.Add("fala em mexer na fonte de energia (leigo não mexe nela)");

        var interno = PrimeiroInterno(t);
        if (interno >= 0)
        {
            if (PrimeiroDe(t, Desligar) < 0) problemas.Add("não manda desligar o computador");
            if (PrimeiroDe(t, Tomada) < 0) problemas.Add("não manda tirar da tomada");
            if (PrimeiroDe(t, PedirAjuda) < 0) problemas.Add("não manda pedir ajuda a quem nunca fez");
        }

        var semTomada = SemATomada(t);
        var cabo = PrimeiroCabo(semTomada);
        if (cabo >= 0)
        {
            if (semTomada.Contains("usb", StringComparison.Ordinal))
            {
                var remover = semTomada.IndexOf("safely remove hardware", StringComparison.Ordinal);
                if (remover < 0 || remover > cabo)
                    problemas.Add("não manda usar \"Safely Remove Hardware\" antes de mexer no cabo USB");
            }
            else if (interno < 0)
            {
                problemas.Add("manda mexer num cabo sem dizer se é USB ou de dentro do computador");
            }
        }
        return problemas;
    }
}
