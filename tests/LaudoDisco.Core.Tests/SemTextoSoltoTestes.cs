using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Nenhum texto em portugues solto no codigo: literal com letra acentuada ou cedilha so entra na lista de excecoes, e as
/// chaves do catalogo so se usam por <c>nameof(Chaves.X)</c>. Tambem: o ingles (.en.resx e ajuda.en.json) nao tem letra acentuada.
/// </summary>
public partial class SemTextoSoltoTestes
{
    /// <summary>Projetos varridos; cresce a cada tarefa: Task 4 Core, Task 6 Leitura, Task 7 Sonda, Task 8 App.</summary>
    static readonly string[] ProjetosVarridos = ["LaudoDisco.Core", "LaudoDisco.Leitura", "LaudoDisco.Sonda", "LaudoDisco.App"];

    /// <summary>Arquivos fora da varredura de literais, com o motivo (hoje nenhum).</summary>
    static readonly (string Arquivo, string Motivo)[] ArquivosForaDaVarredura = [];

    /// <summary>
    /// Arquivos que usam a classe Chaves (ou ChavesDaSonda) direto, com o motivo (fora disso, so nameof(Chaves.X) ou
    /// nameof(ChavesDaSonda.X)).
    /// </summary>
    static readonly (string Arquivo, string Motivo)[] UsamChavesDireto =
    [
        ("src/LaudoDisco.Core/Idiomas/Texto.cs", "e quem busca no catalogo: precisa do Chaves.ResourceManager"),
        ("src/LaudoDisco.Sonda/MensagemDaSonda.cs", "e quem busca no catalogo da sonda: precisa do ChavesDaSonda.ResourceManager"),
    ];

    const string SoProgramadorVe = "mensagem de validacao ou excecao interna que so programador ve (desenho 6.3)";
    const string ValidacaoDasRegras = "validacao do regras.json embutido; so aparece se o arquivo do programa for adulterado (desenho 6.3)";
    const string ValidacaoDaAjuda = "validacao do ajuda.json embutido; so aparece se o arquivo do programa for adulterado (desenho 6.3)";

    /// <summary>Literais com acento permitidos, cada um por inteiro, com o motivo ao lado.</summary>
    static readonly (string Texto, string Motivo)[] ExcecoesDeLiteral =
    [
        // ExplicacaoDoAchado.cs
        ("O número \"{chave}\" não existe.", SoProgramadorVe),
        ("Nível desconhecido.", SoProgramadorVe),
        // TextosDeAjuda.cs
        ("o número", SoProgramadorVe),
        ("Não há texto de ajuda para {oque} \"{chave}\".", SoProgramadorVe),
        ("O arquivo de textos de ajuda que vem com o programa não foi encontrado. Reinstale o programa.", ValidacaoDaAjuda),
        ("O arquivo de textos de ajuda está ilegível (não é um JSON válido). Use o arquivo que vem com o programa.", ValidacaoDaAjuda),
        ("O arquivo de textos de ajuda não está no formato esperado. Use o arquivo que vem com o programa.", ValidacaoDaAjuda),
        ("a seção \"{nome}\"", ValidacaoDaAjuda),
        ("No arquivo de textos de ajuda, {onde} não é um objeto. Use o arquivo que vem com o programa.", ValidacaoDaAjuda),
        ("No arquivo de textos de ajuda, {onde} tem a chave \"{propriedade.Name}\", que este programa não conhece. Remova-a.", ValidacaoDaAjuda),
        ("No arquivo de textos de ajuda, {onde} repete a chave \"{propriedade.Name}\". Deixe uma só.", ValidacaoDaAjuda),
        ("No arquivo de textos de ajuda, {onde} não traz: ", ValidacaoDaAjuda),
        ("O texto de ajuda \"{chave}.{parte}\" está vazio. Escreva o texto.", ValidacaoDaAjuda),
        ("O texto de ajuda \"{chave}.{parte}\" tem {texto.Length} caracteres; o máximo é {TamanhoMaximo}. Encurte o texto.", ValidacaoDaAjuda),
        // ArquivoDeRegras.cs
        ("A regra \"{id}\" não existe no arquivo de regras.", SoProgramadorVe),
        ("O arquivo de regras que vem com o programa não foi encontrado. Reinstale o programa.", ValidacaoDasRegras),
        ("O arquivo de regras está ilegível (não é um JSON no formato esperado). Use o arquivo de regras que vem com o programa.", ValidacaoDasRegras),
        ("O arquivo de regras está sem versão. Preencha o campo \"versao\".", ValidacaoDasRegras),
        ("O arquivo de regras tem a regra \"{regra.Id}\", que este programa não conhece. Remova-a ou atualize o programa.", ValidacaoDasRegras),
        ("O arquivo de regras não traz: ", ValidacaoDasRegras),
        ("O arquivo de regras está sem a lista \"{PropriedadeForaDoPassado}\" (ou ela não é uma lista). Inclua a lista de códigos de item, por exemplo [\"BE\", \"C2\"].", ValidacaoDasRegras),
        ("A lista \"{PropriedadeForaDoPassado}\" tem uma entrada que não é um código de item com dois dígitos hexadecimais (como \"BE\"): {mostrada}. Corrija a entrada.", ValidacaoDasRegras),
        ("A lista \"{PropriedadeForaDoPassado}\" repete o item \"{texto.ToUpperInvariant()}\". Deixe cada item uma vez só.", ValidacaoDasRegras),
        ("Há uma regra sem \"id\" no arquivo de regras. Preencha o id.", ValidacaoDasRegras),
        ("A regra \"{id}\" tem o grupo \"{texto}\", que não existe. Use Defeito, Uso, Trato ou Leitura.", ValidacaoDasRegras),
        ("A regra \"{id}\" está sem fonte. Preencha o campo \"fonte\".", ValidacaoDasRegras),
        ("A regra \"{id}\" tem o limite de ressalva ({ressalva}) igual ou maior que o de não usar ({naoUsar}). A ressalva precisa ser menor.", ValidacaoDasRegras),
        ("A regra \"{id}\" está sem título. Preencha o campo \"{campo}\".", ValidacaoDasRegras),
        ("A regra \"{id}\" tem o campo \"{campo}\" que não é um número inteiro.", ValidacaoDasRegras),
        // Julgador.cs
        ("Este aparelho não é um disco.", SoProgramadorVe),
        // ClassificadorDeAparelho.cs
        ("Não foi possível ler a identidade do disco.", "frase gravada pelas leituras antigas; so serve para reconhece-las, nunca vai para a tela (desenho 6.4)"),
        // CanalAta.cs, CanalSat.cs, CanalNvme.cs (LaudoDisco.Leitura)
        ("Este comando não devolve bloco de dados.", SoProgramadorVe),
        ("O canal ATA não lê NVMe.", SoProgramadorVe),
        ("O canal SAT não lê NVMe.", SoProgramadorVe),
        ("O canal NVMe não envia comandos ATA.", SoProgramadorVe),
    ];

    /// <summary>Valores do ingles com letra acentuada permitidos, com o motivo.</summary>
    static readonly (string Texto, string Motivo)[] ExcecoesDoIngles =
    [
        ("Português", "Idioma_NomePortugues: no seletor de idioma cada nome fica escrito no proprio idioma, sempre (desenho 6.2)"),
    ];

    [GeneratedRegex(@"[À-ÿ]")]
    private static partial Regex Acentuada();

    [GeneratedRegex(@"(?<!nameof\()\b(Chaves|ChavesDaSonda)\.")]
    private static partial Regex ChavesSolta();

    static bool TemLetraAcentuada(string texto) => Acentuada().Matches(texto).Any(m => m.Value is not ("×" or "÷"));

    static string Raiz()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "LaudoDisco.sln")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        return pasta.FullName;
    }

    static bool EmPastaDeConstrucao(string caminho) =>
        caminho.Split('/', '\\').Any(p => p is "bin" or "obj");

    static string Relativo(string raiz, string arquivo) => Path.GetRelativePath(raiz, arquivo).Replace('\\', '/');

    static IEnumerable<string> ArquivosCs(string raiz) =>
        ProjetosVarridos.SelectMany(projeto => Directory.EnumerateFiles(Path.Combine(raiz, "src", projeto), "*.cs", SearchOption.AllDirectories)
            .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(raiz, f))));

    /// <summary>Os literais acentuados do arquivo que nao estao na lista de excecoes.</summary>
    static IEnumerable<string> LiteraisSoltos(string arquivo, IReadOnlySet<string> permitidos) =>
        LiteraisDeCodigo.Do(arquivo).Where(l => TemLetraAcentuada(l) && !permitidos.Contains(l));

    /// <summary>Os numeros (de 1) das linhas que usam Chaves fora de nameof, sem contar comentario.</summary>
    static IEnumerable<int> LinhasComChavesSolta(IReadOnlyList<string> linhas) =>
        Enumerable.Range(0, linhas.Count)
            .Where(i => !linhas[i].TrimStart().StartsWith("//", StringComparison.Ordinal) && ChavesSolta().IsMatch(linhas[i]))
            .Select(i => i + 1);

    [Fact]
    public void As_deteccoes_acusam_o_que_devem()
    {
        // Controle positivo: sem ele, uma varredura que nao acha nada passaria sem acusar.
        var amostra = Path.Combine(Path.GetTempPath(), $"amostra-{Guid.NewGuid():N}.cs");
        try
        {
            File.WriteAllLines(amostra,
            [
                "var a = \"Não leu o disco.\";",
                "var b = \"Read the drive.\";",
                "var c = Texto.De(nameof(Chaves.Item_05));",
                "var d = Chaves.Item_05;",
                "// var e = Chaves.Item_05; \"Não\"",
                "var f = MensagemDaSonda.De(nameof(ChavesDaSonda.Uso));",
                "var g = ChavesDaSonda.Uso;",
            ]);
            Assert.Equal(["Não leu o disco."], LiteraisSoltos(amostra, new HashSet<string>()).ToList());
            Assert.Empty(LiteraisSoltos(amostra, new HashSet<string> { "Não leu o disco." }));
            Assert.Equal([4, 7], LinhasComChavesSolta(File.ReadAllLines(amostra)).ToList());
        }
        finally
        {
            File.Delete(amostra);
        }
        Assert.True(TemLetraAcentuada("coração"));
        Assert.False(TemLetraAcentuada("2 × 3 ÷ 4"));
    }

    [Fact]
    public void As_listas_de_excecoes_nao_tem_sobra()
    {
        var raiz = Raiz();
        foreach (var (arquivo, _) in ArquivosForaDaVarredura.Concat(UsamChavesDireto))
            Assert.True(File.Exists(Path.Combine(raiz, arquivo)), $"{arquivo} esta numa lista de excecoes e nao existe mais.");
        var literais = ArquivosCs(raiz).SelectMany(LiteraisDeCodigo.Do).ToHashSet();
        foreach (var (texto, _) in ExcecoesDeLiteral)
            Assert.True(literais.Contains(texto), $"\"{texto}\" esta na lista de excecoes e nao existe mais no codigo; tire-o da lista.");
    }

    [Fact]
    public void Nenhum_literal_com_acento_fora_da_lista_de_excecoes()
    {
        var raiz = Raiz();
        var permitidos = ExcecoesDeLiteral.Select(e => e.Texto).ToHashSet();
        var fora = ArquivosForaDaVarredura.Select(a => a.Arquivo).ToHashSet();
        var falhas = new List<string>();
        foreach (var arquivo in ArquivosCs(raiz).Where(a => !fora.Contains(Relativo(raiz, a))))
            foreach (var literal in LiteraisSoltos(arquivo, permitidos))
                falhas.Add($"{Path.GetRelativePath(raiz, arquivo)}: \"{literal}\" - texto em portugues solto; mova para o catalogo.");

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    [Fact]
    public void Chaves_so_aparece_dentro_de_nameof()
    {
        var raiz = Raiz();
        var diretos = UsamChavesDireto.Select(a => a.Arquivo).ToHashSet();
        var falhas = new List<string>();
        foreach (var arquivo in ArquivosCs(raiz).Where(a => !diretos.Contains(Relativo(raiz, a))))
            foreach (var linha in LinhasComChavesSolta(File.ReadAllLines(arquivo)))
                falhas.Add($"{Path.GetRelativePath(raiz, arquivo)}:{linha}: use nameof(Chaves.X) com Texto.De (na sonda, nameof(ChavesDaSonda.X) com MensagemDaSonda.De), nao a propriedade direto.");

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    [Fact]
    public void O_ingles_nao_tem_letra_acentuada()
    {
        var raiz = Raiz();
        var src = Path.Combine(raiz, "src");
        var permitidos = ExcecoesDoIngles.Select(e => e.Texto).ToHashSet();
        var falhas = new List<string>();

        foreach (var arquivo in Directory.EnumerateFiles(src, "*.en.resx", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
            foreach (var dado in XDocument.Load(arquivo).Descendants("data"))
            {
                var valor = dado.Element("value")?.Value ?? "";
                if (TemLetraAcentuada(valor) && !permitidos.Contains(valor))
                    falhas.Add($"{Path.GetRelativePath(raiz, arquivo)}[{dado.Attribute("name")?.Value}]: \"{valor}\"");
            }

        foreach (var arquivo in Directory.EnumerateFiles(src, "ajuda.en.json", SearchOption.AllDirectories)
                     .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f))))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(arquivo));
            foreach (var texto in Textos(json.RootElement).Where(t => TemLetraAcentuada(t) && !permitidos.Contains(t)))
                falhas.Add($"{Path.GetRelativePath(raiz, arquivo)}: \"{texto}\"");
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    static IEnumerable<string> Textos(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String:
                yield return e.GetString() ?? "";
                break;
            case JsonValueKind.Array:
                foreach (var item in e.EnumerateArray())
                foreach (var texto in Textos(item)) yield return texto;
                break;
            case JsonValueKind.Object:
                foreach (var campo in e.EnumerateObject())
                foreach (var texto in Textos(campo.Value)) yield return texto;
                break;
        }
    }
}
