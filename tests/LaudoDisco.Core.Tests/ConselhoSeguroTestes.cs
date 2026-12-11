using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Trava de seguranca para todo texto que o usuario pode ler: varre os literais de texto de todo .cs e os valores de todo
/// .resx e .xaml de src/, os textos do regras.json e os paragrafos do LEIA-ME.txt, e confere cada conselho pela
/// <see cref="RegraDoConselhoSeguro"/> (a mesma do ajuda.json, em TextosDeAjudaTestes).
/// </summary>
public partial class ConselhoSeguroTestes
{
    /// <summary>Textos que citam um dos termos sem mandar fazer nada. Cada um entre aspas por inteiro, com o motivo.</summary>
    static readonly (string Texto, string Motivo)[] NaoSaoConselho =
    [
        ("ligado na placa-mãe", "legenda do tipo de ligacao do disco (Strings.resx, Ligacao_PlacaMae); descreve, nao manda fazer"),
    ];

    static string RaizDoRepositorio()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !Directory.Exists(Path.Combine(pasta.FullName, "src", "LaudoDisco.Core")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        return pasta.FullName;
    }

    static bool EmPastaDeConstrucao(string caminho) =>
        caminho.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(p => p is "bin" or "obj");

    /// <summary>Cada texto de usuario de src/: literais .cs vizinhos ligados por "+" viram um so, e cada valor de .resx.</summary>
    static IEnumerable<(string Onde, string Texto)> TextosDoSrc()
    {
        var src = Path.Combine(RaizDoRepositorio(), "src");
        foreach (var arquivo in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
        {
            foreach (var texto in LiteraisDeCodigo.Do(arquivo))
                yield return (Path.GetRelativePath(src, arquivo), texto);
        }

        // So os catalogos em portugues: os .en.resx, o ajuda.en.json e o README.txt passam pela regra em ingles.
        foreach (var arquivo in Directory.EnumerateFiles(src, "*.resx", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f)) && !f.EndsWith(".en.resx", StringComparison.OrdinalIgnoreCase)))
        foreach (var (chave, valor) in ValoresDoResx(arquivo))
            yield return ($"{Path.GetRelativePath(src, arquivo)}[{chave}]", valor);

        // XAML: todo valor de atributo e todo texto solto (o que e nome de classe ou de recurso nunca e conselho).
        foreach (var arquivo in Directory.EnumerateFiles(src, "*.xaml", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
        foreach (var elemento in XDocument.Load(arquivo).Descendants())
        {
            var onde = Path.GetRelativePath(src, arquivo);
            foreach (var atributo in elemento.Attributes()) yield return ($"{onde}[{elemento.Name.LocalName}.{atributo.Name.LocalName}]", atributo.Value);
            foreach (var texto in elemento.Nodes().OfType<XText>()) yield return ($"{onde}[{elemento.Name.LocalName}]", texto.Value);
        }

        // regras.json: todo texto de string, em qualquer nivel.
        var regras = Path.Combine(src, "LaudoDisco.Core", "Julgamento", "regras.json");
        using (var json = JsonDocument.Parse(File.ReadAllText(regras)))
            foreach (var texto in TextosDoJson(json.RootElement)) yield return ("LaudoDisco.Core/Julgamento/regras.json", texto);

        // LEIA-ME.txt: cada paragrafo (linhas vizinhas, separados por linha em branco) e um texto.
        var leiame = Path.Combine(RaizDoRepositorio(), "docs", "portatil", "LEIA-ME.txt");
        foreach (var paragrafo in Regex.Split(File.ReadAllText(leiame), @"\r?\n\s*\r?\n"))
            yield return ("docs/portatil/LEIA-ME.txt", paragrafo);
    }

    [GeneratedRegex(@"\{@([A-Za-z0-9_]+)\}")]
    private static partial Regex Inclusao();

    /// <summary>Cada valor do .resx com as inclusoes "{@OutraChave}" trocadas pelo valor dessa chave (um nivel so).</summary>
    static IEnumerable<(string Chave, string Valor)> ValoresDoResx(string arquivo)
    {
        var valores = XDocument.Load(arquivo).Descendants("data")
            .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")?.Value ?? "");
        foreach (var (chave, valor) in valores)
            yield return (chave, Inclusao().Replace(valor, m => valores.TryGetValue(m.Groups[1].Value, out var outro) ? outro : m.Value));
    }

    /// <summary>Textos em ingles de src/ (.en.resx), o ajuda.en.json e o README.txt, quando existirem.</summary>
    static IEnumerable<(string Onde, string Texto)> TextosEmInglesDoSrc()
    {
        var raiz = RaizDoRepositorio();
        var src = Path.Combine(raiz, "src");
        foreach (var arquivo in Directory.EnumerateFiles(src, "*.en.resx", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
        foreach (var (chave, valor) in ValoresDoResx(arquivo))
            yield return ($"{Path.GetRelativePath(src, arquivo)}[{chave}]", valor);

        foreach (var arquivo in Directory.EnumerateFiles(src, "ajuda.en.json", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(arquivo));
            foreach (var texto in TextosDoJson(json.RootElement)) yield return (Path.GetRelativePath(src, arquivo), texto);
        }

        var leia = Path.Combine(raiz, "docs", "portatil", "README.txt");
        if (File.Exists(leia))
            foreach (var paragrafo in Regex.Split(File.ReadAllText(leia), @"\r?\n\s*\r?\n"))
                yield return ("docs/portatil/README.txt", paragrafo);
    }

    static IEnumerable<string> TextosDoJson(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String:
                yield return e.GetString() ?? "";
                break;
            case JsonValueKind.Array:
                foreach (var item in e.EnumerateArray())
                foreach (var texto in TextosDoJson(item)) yield return texto;
                break;
            case JsonValueKind.Object:
                foreach (var campo in e.EnumerateObject())
                foreach (var texto in TextosDoJson(campo.Value)) yield return texto;
                break;
        }
    }

    [Fact]
    public void A_varredura_inclui_os_XAML_o_regras_json_e_o_LEIA_ME()
    {
        var ondes = TextosDoSrc().Select(t => t.Onde).ToList();
        Assert.Contains(ondes, o => o.StartsWith("LaudoDisco.App", StringComparison.Ordinal) && o.Contains(".xaml[", StringComparison.Ordinal));
        Assert.Contains("LaudoDisco.Core/Julgamento/regras.json", ondes);
        Assert.Contains("docs/portatil/LEIA-ME.txt", ondes);
    }

    [Fact]
    public void Todo_texto_de_usuario_que_manda_mexer_no_disco_diz_como_fazer_com_seguranca()
    {
        var permitidos = NaoSaoConselho.Select(n => RegraDoConselhoSeguro.Normalizar(n.Texto)).ToList();
        var usados = new HashSet<string>();
        var falhas = new List<string>();
        var conferidos = 0;

        foreach (var (onde, original) in TextosDoSrc())
        {
            if (!RegraDoConselhoSeguro.EhConselho(original)) continue;
            var texto = RegraDoConselhoSeguro.Normalizar(original);
            if (permitidos.Contains(texto))
            {
                usados.Add(texto);
                continue;
            }

            conferidos++;
            falhas.AddRange(RegraDoConselhoSeguro.Problemas(original).Select(p => $"{onde}: \"{original}\" - {p}."));
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
        Assert.True(conferidos >= 8, $"Só {conferidos} textos conferidos; a varredura deixou de achar os conselhos.");
        Assert.True(usados.Count == permitidos.Count, "Há texto na lista de exceções que não existe mais em src/; tire-o da lista.");
    }

    // ---- a propria regra: o que ela reprova e o que ela aceita ----

    [Theory]
    [InlineData("Confira o cabo e clique em Atualizar lista.")]
    [InlineData("Confira o cabo e a conexão e tente de novo.")]
    [InlineData("Confira o cabo. Se for USB, use a opção \"Remover com segurança\" do Windows.")]
    [InlineData("Troque o cabo USB e leia de novo.")]
    [InlineData("Reconecte o adaptador USB.")]
    [InlineData("Ligue o disco direto na placa-mãe.")]
    [InlineData("Desligue o computador e ligue o disco na placa-mãe.")]
    [InlineData("O cabo de dentro do computador pode estar solto: confira.")]
    [InlineData("A demora pode vir do cabo ou da fonte de energia.")]
    [InlineData("Confira o cabo e a fonte.")]
    [InlineData("Verifique o cabo e leia de novo.")]
    [InlineData("Troque o adaptador e leia de novo.")]
    [InlineData("Tente outra porta do computador.")]
    [InlineData("Abra o computador e confira o disco.")]
    public void A_regra_reprova_conselho_sem_cuidado(string texto) =>
        Assert.NotEmpty(RegraDoConselhoSeguro.Problemas(texto));

    [Theory]
    [InlineData("Use a opção \"Remover com segurança\" do Windows, confira o cabo USB do adaptador e clique em Atualizar lista.")]
    [InlineData("Clique em Atualizar lista. Se continuar assim, o cabo de dentro do computador pode estar solto: desligue o computador, tire da tomada e peça ajuda a quem entende para conferir.")]
    [InlineData("Ligue o disco na placa-mãe com o computador desligado e fora da tomada; se nunca fez isso, peça ajuda a quem entende.")]
    [InlineData("Sem fonte pública do fabricante.")]
    public void A_regra_aceita_conselho_com_cuidado(string texto) =>
        Assert.Empty(RegraDoConselhoSeguro.Problemas(texto));

    // ---- a regra em ingles ----

    /// <summary>
    /// Quantos conselhos em ingles a varredura precisa achar: em 09/12/2026 ela conferiu 41 (resx em ingles, ajuda.en.json
    /// e README.txt); o minimo deixa uma folga pequena para texto que for reescrito sem conselho.
    /// </summary>
    const int MinimoDeConselhosEmIngles = 38;

    [Theory]
    [InlineData("Use Safely Remove Hardware in Windows, then unplug the USB cable and plug it back in.", 0)]
    [InlineData("Unplug the USB cable and plug it back in.", 1)] // sem Safely Remove
    [InlineData("Check the cable and read again.", 1)] // nao diz qual cabo
    [InlineData("Connect the drive to the motherboard.", 3)] // faltam as tres cautelas
    [InlineData("Connect the drive directly to the motherboard with the computer turned off and unplugged from the wall outlet; if you have never done this, ask someone experienced for help.", 0)]
    [InlineData("Check the power supply.", 1)]
    [InlineData("This drive is OK to use.", 0)]
    [InlineData("Get the drive connected again.", 1)] // reconectar sem dizer qual cabo
    [InlineData("Get the drive connected again and run the scan once more.", 1)]
    [InlineData("Once the drive is connected again, run the scan again.", 1)]
    [InlineData("Get it plugged in again through the USB adapter.", 1)] // sem Safely Remove
    public void Regra_em_ingles(string texto, int problemas) =>
        Assert.Equal(problemas, RegraDoConselhoSeguroEmIngles.Problemas(texto).Count);

    [Theory]
    [InlineData("Try a different USB port.", 1)]
    [InlineData("Use Safely Remove Hardware, then try a different USB port.", 0)]
    [InlineData("Replace the USB cable and read again.", 1)]
    [InlineData("Swap the USB cable. Use Safely Remove Hardware first.", 1)] // Safely Remove vem depois do cabo
    [InlineData("Check the SATA cable.", 3)]
    [InlineData("Reseat the SATA cable.", 3)]
    [InlineData("Turn off the computer, unplug it from the wall and ask someone experienced for help; then check the SATA cable.", 0)]
    [InlineData("Open your computer and check the cable inside.", 3)]
    [InlineData("The cable inside your PC may be loose.", 3)]
    [InlineData("Install it as an internal SSD.", 3)]
    [InlineData("Install it as an internal hard drive.", 3)]
    [InlineData("Remove the cable and connect it again.", 1)]
    [InlineData("Pull out the cable and read again.", 1)]
    [InlineData("Switch ports and read again.", 1)]
    [InlineData("Plug the drive into another computer.", 3)]
    [InlineData("Use Safely Remove Hardware, then pull out the USB cable and connect it again.", 0)]
    [InlineData("Connect the drive to the main board.", 3)] // o sinonimo nao escapa da regra
    [InlineData("Connect the drive to the mainboard.", 3)]
    public void Regra_em_ingles_pega_mais_formas(string texto, int problemas) =>
        Assert.Equal(problemas, RegraDoConselhoSeguroEmIngles.Problemas(texto).Count);

    [Fact]
    public void O_nome_do_tipo_SATA_SSD_nao_e_conselho_mas_o_cabo_SATA_e()
    {
        Assert.False(RegraDoConselhoSeguroEmIngles.EhConselho("SATA SSD"));
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas("Samsung 860 EVO · SATA SSD · 500.1 GB"));
        Assert.NotEmpty(RegraDoConselhoSeguroEmIngles.Problemas("Check the SATA cable."));
        Assert.NotEmpty(RegraDoConselhoSeguroEmIngles.Problemas("Use the SATA port."));
        Assert.NotEmpty(RegraDoConselhoSeguroEmIngles.Problemas("Plug in the SATA power cable."));
    }

    [Fact]
    public void A_cautela_da_tomada_nao_conta_como_cabo()
    {
        const string texto = "Turn off the computer, unplug it from the wall and ask someone experienced for help before touching the motherboard.";
        Assert.True(RegraDoConselhoSeguroEmIngles.EhConselho(texto));
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas(texto));
        Assert.False(RegraDoConselhoSeguroEmIngles.EhConselho("Turn off the computer and unplug it from the wall."));
    }

    [Theory]
    [InlineData("connected to the motherboard")]
    [InlineData("3.5\" hard drive · 2,000 GB · connected to the motherboard")]
    [InlineData("NVMe is a type of drive made only of memory chips, usually fitted straight onto the computer's motherboard.")]
    public void Frase_descritiva_sozinha_nao_e_conselho(string texto)
    {
        Assert.True(RegraDoConselhoSeguroEmIngles.EhConselho(texto)); // sem a excecao, a regra acusaria
        var conferir = RegraDoConselhoSeguroEmIngles.SemDescricoes(texto);
        Assert.False(RegraDoConselhoSeguroEmIngles.EhConselho(conferir));
        Assert.Empty(RegraDoConselhoSeguroEmIngles.Problemas(conferir));
    }

    [Theory]
    [InlineData("This drive is connected to the motherboard. Unplug the USB cable and plug it back in.", 4)]
    [InlineData("It is connected to the motherboard. Connect the drive to the motherboard.", 3)]
    [InlineData("Make sure the drive is connected to the motherboard.", 3)]
    [InlineData("connected to the motherboard. Then read again.", 3)]
    [InlineData("Usually fitted straight onto the computer's motherboard. Open the case and reseat the drive.", 3)]
    public void A_excecao_descritiva_nao_deixa_passar_conselho_ao_lado(string texto, int problemas) =>
        Assert.Equal(problemas, RegraDoConselhoSeguroEmIngles.Problemas(RegraDoConselhoSeguroEmIngles.SemDescricoes(texto)).Count);

    [Fact]
    public void As_frases_descritivas_em_ingles_existem_nos_textos()
    {
        var todos = TextosEmInglesDoSrc().Select(t => RegraDoConselhoSeguroEmIngles.Normalizar(t.Texto)).ToList();
        foreach (var (frase, _) in RegraDoConselhoSeguroEmIngles.Descricoes)
            Assert.True(todos.Any(t => t.Contains(RegraDoConselhoSeguroEmIngles.Normalizar(frase), StringComparison.Ordinal)),
                $"\"{frase}\" esta na lista de frases descritivas e nao aparece mais em nenhum texto em ingles; tire-a da lista.");
        foreach (var (rotulo, _) in RegraDoConselhoSeguroEmIngles.Rotulos)
            Assert.True(todos.Contains(RegraDoConselhoSeguroEmIngles.Normalizar(rotulo)),
                $"\"{rotulo}\" esta na lista de rotulos e nao e mais o valor inteiro de nenhum texto em ingles; tire-a da lista.");
    }

    [Fact]
    public void Cada_isento_por_chave_existe_e_seria_acusado_sem_a_isencao()
    {
        var textos = TextosEmInglesDoSrc().ToList();
        foreach (var (arquivo, chave, _) in RegraDoConselhoSeguroEmIngles.IsentosPorChave)
        {
            var achados = textos.Where(t => t.Onde.EndsWith($"{arquivo}[{chave}]", StringComparison.Ordinal)).ToList();
            var (onde, texto) = Assert.Single(achados);
            Assert.True(RegraDoConselhoSeguroEmIngles.Isento(onde));
            var conferir = RegraDoConselhoSeguroEmIngles.SemDescricoes(texto);
            Assert.True(RegraDoConselhoSeguroEmIngles.EhConselho(conferir) && RegraDoConselhoSeguroEmIngles.Problemas(conferir).Count > 0,
                $"{arquivo}[{chave}] esta na lista de isentos e a regra nao acusa mais o texto dele; tire-o da lista.");
        }
    }

    [Fact]
    public void A_varredura_em_ingles_inclui_o_README()
    {
        Assert.Contains("docs/portatil/README.txt", TextosEmInglesDoSrc().Select(t => t.Onde));
    }

    [Fact]
    public void Todo_texto_em_ingles_que_manda_mexer_no_disco_diz_como_fazer_com_seguranca()
    {
        var falhas = new List<string>();
        var conferidos = 0;
        foreach (var (onde, original) in TextosEmInglesDoSrc())
        {
            if (RegraDoConselhoSeguroEmIngles.Isento(onde)) continue;
            var conferir = RegraDoConselhoSeguroEmIngles.SemDescricoes(original);
            if (!RegraDoConselhoSeguroEmIngles.EhConselho(conferir)) continue;
            conferidos++;
            falhas.AddRange(RegraDoConselhoSeguroEmIngles.Problemas(conferir).Select(p => $"{onde}: \"{original}\" - {p}."));
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
        Assert.True(conferidos >= MinimoDeConselhosEmIngles, $"Só {conferidos} conselhos em inglês conferidos; a varredura deixou de achá-los.");
    }
}
