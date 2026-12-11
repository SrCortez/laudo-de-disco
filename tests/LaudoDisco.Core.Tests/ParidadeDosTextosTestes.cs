using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Trava de paridade dos catalogos de texto: todo .resx de src/ tem o irmao .en.resx com as mesmas chaves, nenhum valor
/// vazio, as mesmas lacunas {n} e inclusoes {@Chave} que apontam para chave existente e sem outra inclusao dentro.
/// </summary>
public partial class ParidadeDosTextosTestes
{
    /// <summary>Os pares esperados (caminho de src/ sem extensao).</summary>
    static readonly string[] ParesEsperados =
    [
        "LaudoDisco.App/Strings",
        "LaudoDisco.Core/Textos",
        "LaudoDisco.Sonda/Mensagens",
    ];

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Lacuna();

    [GeneratedRegex(@"\{@([A-Za-z0-9_]+)\}")]
    private static partial Regex Inclusao();

    static string Src()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "LaudoDisco.sln")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        return Path.Combine(pasta.FullName, "src");
    }

    static string Chave(string src, string arquivo) =>
        Path.GetRelativePath(src, arquivo).Replace('\\', '/')[..^".resx".Length];

    static bool EmPastaDeConstrucao(string caminho) =>
        caminho.Split('/', '\\').Any(p => p is "bin" or "obj");

    static List<string> ResxNeutros(string src) =>
        Directory.EnumerateFiles(src, "*.resx", SearchOption.AllDirectories)
            .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f)) && !f.EndsWith(".en.resx", StringComparison.OrdinalIgnoreCase))
            .ToList();

    static Dictionary<string, string> Valores(string arquivo) =>
        XDocument.Load(arquivo).Descendants("data")
            .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")?.Value ?? "");

    /// <summary>As lacunas {n} do valor; "{{" e "}}" sao chaves escritas, nao lacunas.</summary>
    static string Lacunas(string valor) =>
        string.Join(",", Lacuna().Matches(valor.Replace("{{", "", StringComparison.Ordinal).Replace("}}", "", StringComparison.Ordinal))
            .Select(m => int.Parse(m.Groups[1].Value)).Distinct().Order());

    /// <summary>
    /// Os valores que sao iguais nos dois idiomas de proposito, cada um com o motivo. Todo outro valor em ingles tem de
    /// ser diferente do portugues: um valor sem traduzir e sem acento ("Pausar") passaria pelas outras travas.
    /// </summary>
    static readonly (string Par, string Chave, string Motivo)[] IguaisDeProposito =
    [
        ("LaudoDisco.Core/Textos", "Julgador_Contador", "so lacunas e pontuacao"),
        ("LaudoDisco.Sonda/Mensagens", "Resumo_NaoEhDisco", "so lacunas e espacos"),
        ("LaudoDisco.Sonda/Mensagens", "Resumo_UmItem", "\"item\" se escreve igual nos dois idiomas"),
        ("LaudoDisco.Sonda/Mensagens", "Resumo_Nvme", "so lacunas e espacos"),
        ("LaudoDisco.App/Strings", "Marca_Seagate", "marca"),
        ("LaudoDisco.App/Strings", "Marca_WesternDigital", "marca"),
        ("LaudoDisco.App/Strings", "Marca_Hitachi", "marca"),
        ("LaudoDisco.App/Strings", "Marca_Toshiba", "marca"),
        ("LaudoDisco.App/Strings", "Capacidade_GB", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Capacidade_TB", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Formato_Graus", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Formato_Percentual", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Avaliacao_SuperficiePercentual", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Avaliacao_HorasEMinutos", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Avaliacao_Minutos", "unidade, a mesma nos dois idiomas"),
        ("LaudoDisco.App/Strings", "Ligacao_UsbCurto", "sigla"),
        ("LaudoDisco.App/Strings", "Canal_Nvme", "sigla"),
        ("LaudoDisco.App/Strings", "Itens_Firmware", "a palavra e a mesma em ingles"),
        ("LaudoDisco.App/Strings", "Item_SemLimite", "so o travessao"),
        ("LaudoDisco.App/Strings", "Legenda_Separador", "so o separador"),
        ("LaudoDisco.App/Strings", "Idioma_Rotulo", "o rotulo do seletor e escrito nos dois idiomas, sempre"),
        ("LaudoDisco.App/Strings", "Idioma_NomePortugues", "cada idioma tem o nome escrito nele mesmo, sempre"),
        ("LaudoDisco.App/Strings", "Idioma_NomeIngles", "cada idioma tem o nome escrito nele mesmo, sempre"),
    ];

    [Fact]
    public void Todo_resx_esta_na_lista_de_pares_esperados()
    {
        var src = Src();
        var achados = ResxNeutros(src).Select(f => Chave(src, f)).Order().ToList();
        var permitidos = ParesEsperados.Order().ToList();
        Assert.Equal(permitidos, achados);
    }

    [Fact]
    public void Todo_par_esperado_tem_o_irmao_em_ingles()
    {
        var src = Src();
        foreach (var par in ParesEsperados)
            Assert.True(File.Exists(Path.Combine(src, par + ".en.resx")), $"Falta {par}.en.resx.");
    }

    [Fact]
    public void Todo_en_resx_tem_o_irmao_em_portugues()
    {
        var src = Src();
        var orfaos = Directory.EnumerateFiles(src, "*.en.resx", SearchOption.AllDirectories)
            .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f)))
            .Where(f => !File.Exists(f[..^".en.resx".Length] + ".resx"))
            .Select(f => Path.GetRelativePath(src, f))
            .ToList();
        Assert.True(orfaos.Count == 0, "Sem o .resx em portugues ao lado: " + string.Join(", ", orfaos));
    }

    [Theory]
    [InlineData("{0} de {1}", "0,1")]
    [InlineData("chave {{0}} escrita e lacuna {1}", "1")]
    [InlineData("{{literal}}", "")]
    [InlineData("{0:N0} e {2,5}", "0,2")]
    public void Lacunas_nao_contam_chave_escrita(string valor, string esperado) => Assert.Equal(esperado, Lacunas(valor));

    [Fact]
    public void Todo_valor_em_ingles_e_diferente_do_portugues_salvo_os_iguais_de_proposito()
    {
        var src = Src();
        var falhas = new List<string>();
        foreach (var par in ParesEsperados)
        {
            var pt = Valores(Path.Combine(src, par + ".resx"));
            var en = Valores(Path.Combine(src, par + ".en.resx"));
            var permitidas = IguaisDeProposito.Where(i => i.Par == par).Select(i => i.Chave).ToHashSet();
            foreach (var chave in permitidas.Where(c => !pt.ContainsKey(c)))
                falhas.Add($"{par}: {chave} esta na lista dos iguais de proposito e nao existe mais; tire-a da lista.");
            foreach (var (chave, valor) in pt)
                if (en.TryGetValue(chave, out var ingles) && ingles == valor && !permitidas.Contains(chave))
                    falhas.Add($"{par}: {chave} e igual nos dois idiomas (\"{valor}\"); traduza ou ponha na lista com o motivo.");
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    [Fact]
    public void Os_pares_tem_as_mesmas_chaves_sem_valor_vazio_e_as_mesmas_lacunas()
    {
        var src = Src();
        var falhas = new List<string>();
        foreach (var par in ParesEsperados)
        {
            var pt = Valores(Path.Combine(src, par + ".resx"));
            var en = Valores(Path.Combine(src, par + ".en.resx"));
            falhas.AddRange(pt.Keys.Except(en.Keys).Select(c => $"{par}: a chave {c} falta no .en.resx."));
            falhas.AddRange(en.Keys.Except(pt.Keys).Select(c => $"{par}: a chave {c} sobra no .en.resx."));
            foreach (var (chave, valor) in pt)
            {
                if (string.IsNullOrWhiteSpace(valor)) falhas.Add($"{par}: {chave} esta vazia em portugues.");
                if (!en.TryGetValue(chave, out var ingles)) continue;
                if (string.IsNullOrWhiteSpace(ingles)) falhas.Add($"{par}: {chave} esta vazia em ingles.");
                else if (Lacunas(valor) != Lacunas(ingles))
                    falhas.Add($"{par}: {chave} tem lacunas {{{Lacunas(valor)}}} em portugues e {{{Lacunas(ingles)}}} em ingles.");
            }
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    [Fact]
    public void Toda_inclusao_aponta_para_chave_que_existe_e_nao_tem_inclusao_dentro()
    {
        var src = Src();
        var falhas = new List<string>();
        foreach (var arquivo in ParesEsperados.SelectMany(p => new[] { p + ".resx", p + ".en.resx" }))
        {
            var valores = Valores(Path.Combine(src, arquivo));
            foreach (var (chave, valor) in valores)
                foreach (Match m in Inclusao().Matches(valor))
                {
                    var alvo = m.Groups[1].Value;
                    if (!valores.TryGetValue(alvo, out var dentro)) falhas.Add($"{arquivo}: {chave} inclui {alvo}, que nao existe.");
                    else if (Inclusao().IsMatch(dentro)) falhas.Add($"{arquivo}: {chave} inclui {alvo}, que tem outra inclusao dentro (so um nivel).");
                }
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }
}
