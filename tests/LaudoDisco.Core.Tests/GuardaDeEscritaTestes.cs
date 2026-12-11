using System.Text.RegularExpressions;

namespace LaudoDisco.Core.Tests;

/// <summary>
/// Travas da regra "o programa nunca escreve no disco analisado", conferidas no texto do codigo de src/: nenhuma
/// chamada de escrita do Windows, nenhum caminho de escrita do .NET no projeto da leitura, a fonte de blocos abre o disco
/// so para leitura (ate a sobrecarga que de fato chama o CreateFileW) e so existem as funcoes nativas da lista abaixo,
/// em qualquer grafia do atributo.
/// </summary>
public partial class GuardaDeEscritaTestes
{
    /// <summary>
    /// As unicas funcoes do Windows que o programa pode declarar. E um teto: SetThreadExecutionState (manter o
    /// computador acordado durante o teste de superficie) ainda pode nao existir. RegisterDeviceNotificationW so pede
    /// ao Windows o aviso de disco conectado ou removido, para a janela atualizar a lista; nao fala com disco nenhum.
    /// IsIconic, ShowWindowAsync e SetForegroundWindow so trazem para a frente a janela do programa que ja esta aberta,
    /// quando ele e aberto pela segunda vez (decisao de 10/12/2026); tambem nao falam com disco nenhum.
    /// </summary>
    static readonly string[] FuncoesNativasPermitidas =
        ["CreateFileW", "DeviceIoControl", "MonitorFromWindow", "GetMonitorInfo", "SetThreadExecutionState",
         "RegisterDeviceNotificationW", "IsIconic", "ShowWindowAsync", "SetForegroundWindow"];

    [GeneratedRegex(@"\bWriteFile\w*\b")]
    private static partial Regex ChamadaDeEscrita();

    /// <summary>
    /// O atributo nativo em qualquer grafia: curto ou com "Attribute", e com ou sem o espaco de nomes
    /// (System.Runtime.InteropServices., global::...).
    /// </summary>
    const string NomeDoAtributoNativo = @"(?:global::)?(?:\w+\s*\.\s*)*(?:DllImport|LibraryImport)(?:Attribute)?";

    [GeneratedRegex(@"\[\s*" + NomeDoAtributoNativo + @"\b")]
    private static partial Regex AtributoNativo();

    /// <summary>Atributo nativo e a declaracao que vem depois dele, ate o parentese dos parametros.</summary>
    [GeneratedRegex(@"\[\s*" + NomeDoAtributoNativo + @"\s*\((?<args>[^\]]*)\)\s*\](?:\s*\[[^\]]*\])*\s*[^;{(]*?\b(?<nome>\w+)\s*\(",
        RegexOptions.Singleline)]
    private static partial Regex DeclaracaoNativa();

    /// <summary>
    /// Caminhos de escrita do .NET que nao passam por WriteFile no texto: escrita por RandomAccess, FileStream,
    /// File.Write/Open/Create/Append, StreamWriter e carregar biblioteca nativa sem declaracao (NativeLibrary).
    /// </summary>
    [GeneratedRegex(@"\bRandomAccess\s*\.\s*Write\w*|\bFileStream\b|\bFile\s*\.\s*(?:Write|Open|Create|Append)\w*|\bStreamWriter\b|\bNativeLibrary\b")]
    private static partial Regex EscritaPeloDotNet();

    [GeneratedRegex(@"EntryPoint\s*=\s*""(?<ponto>\w+)""")]
    private static partial Regex PontoDeEntrada();

    static string RaizDoRepositorio()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !Directory.Exists(Path.Combine(pasta.FullName, "src", "LaudoDisco.Core")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        return pasta.FullName;
    }

    static bool EmPastaDeConstrucao(string caminho) =>
        caminho.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is "bin" or "obj");

    static IEnumerable<(string Arquivo, string Texto)> CodigoDoSrc()
    {
        var src = Path.Combine(RaizDoRepositorio(), "src");
        var arquivos = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(src, f)))
            .ToList();
        Assert.NotEmpty(arquivos);
        foreach (var arquivo in arquivos)
            yield return (Path.GetRelativePath(src, arquivo), File.ReadAllText(arquivo));
    }

    static string Ler(params string[] partes) => File.ReadAllText(Path.Combine([RaizDoRepositorio(), "src", .. partes]));

    [Fact]
    public void Nenhum_arquivo_de_src_chama_WriteFile()
    {
        var achados = CodigoDoSrc()
            .SelectMany(a => ChamadaDeEscrita().Matches(a.Texto).Select(m => $"{a.Arquivo}: {m.Value}"))
            .ToList();
        Assert.Empty(achados);
    }

    [Fact]
    public void A_fonte_de_blocos_abre_o_disco_sem_acesso_de_escrita()
    {
        var nativo = Ler("LaudoDisco.Leitura", "Nativo.cs");
        var inicio = nativo.IndexOf("static SafeFileHandle AbrirSoParaLeitura(", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "Nativo.cs deveria ter o metodo AbrirSoParaLeitura.");
        // O corpo vai ate o proximo membro (comentario de documentacao) ou o fim da classe.
        var fim = nativo.IndexOf("///", inicio, StringComparison.Ordinal);
        var corpo = nativo[inicio..(fim < 0 ? nativo.Length : fim)];
        Assert.Contains("GenericRead", corpo);
        Assert.DoesNotContain("GenericWrite", corpo);
        Assert.DoesNotContain("AbrirParaComandos", corpo);

        // AbrirSoParaLeitura passa o acesso para a sobrecarga privada de TentarAbrir (com os atributos de abertura):
        // ela tambem nao pode acrescentar escrita, e tem de entregar o acesso recebido ao CreateFileW sem mexer nele.
        Assert.Matches(@"TentarAbrir\(\s*indice\s*,\s*GenericRead\s*,[^,]+,\s*out\b", corpo);
        var privada = Corpo(nativo, "static SafeFileHandle? TentarAbrir(int indice, uint acesso, uint atributos,");
        Assert.DoesNotContain("GenericWrite", privada);
        Assert.DoesNotContain("0x40000000", privada);
        Assert.DoesNotMatch(@"\bacesso\s*(?:\|=|=[^=]|\|)", privada);
        Assert.Matches(@"CreateFileW\([^,]+,\s*acesso\s*,", privada);

        // O volume de uma letra (para saber em que disco uma pasta fica) e aberto sem acesso nenhum.
        var volume = Corpo(nativo, "static SafeFileHandle? TentarAbrirVolume(char letra)");
        Assert.Matches(@"CreateFileW\([^,]+,\s*SemAcesso\s*,", volume);
        Assert.DoesNotContain("Generic", volume);

        Assert.Contains("Nativo.AbrirSoParaLeitura(", Ler("LaudoDisco.Leitura", "FonteDeBlocosDoWindows.cs"));
        foreach (var arquivo in new[] { "FonteDeBlocosDoWindows.cs", "FabricaDeFontes.cs" })
        {
            var texto = Ler("LaudoDisco.Leitura", arquivo);
            Assert.DoesNotContain("GenericWrite", texto);
            Assert.DoesNotContain("AbrirParaComandos", texto);
        }
    }

    /// <summary>Do inicio da assinatura ate o proximo comentario de documentacao (o proximo membro) ou o fim do texto.</summary>
    static string Corpo(string texto, string assinatura)
    {
        var inicio = texto.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"Deveria existir: {assinatura}");
        var fim = texto.IndexOf("///", inicio, StringComparison.Ordinal);
        return texto[inicio..(fim < 0 ? texto.Length : fim)];
    }

    [Fact]
    public void Nenhum_arquivo_da_leitura_escreve_por_outro_caminho_do_dotnet()
    {
        var leitura = Path.Combine(RaizDoRepositorio(), "src", "LaudoDisco.Leitura");
        var arquivos = Directory.EnumerateFiles(leitura, "*.cs", SearchOption.AllDirectories)
            .Where(f => !EmPastaDeConstrucao(Path.GetRelativePath(leitura, f)))
            .ToList();
        Assert.NotEmpty(arquivos);
        var achados = arquivos
            .SelectMany(f => EscritaPeloDotNet().Matches(File.ReadAllText(f))
                .Select(m => $"{Path.GetRelativePath(leitura, f)}: {m.Value}"))
            .ToList();
        Assert.Empty(achados);
    }

    [Theory]
    [InlineData("[DllImport(\"kernel32.dll\")] static extern bool WriteFileX(int a);")]
    [InlineData("[DllImportAttribute(\"kernel32.dll\")] static extern bool WriteFileX(int a);")]
    [InlineData("[System.Runtime.InteropServices.DllImport(\"kernel32.dll\")] static extern bool WriteFileX(int a);")]
    [InlineData("[global::System.Runtime.InteropServices.LibraryImportAttribute(\"kernel32.dll\")] static partial bool WriteFileX(int a);")]
    [InlineData("[ DllImport (\"kernel32.dll\", EntryPoint = \"WriteFileX\") ] static extern bool Ler(int a);")]
    public void A_procura_de_funcoes_nativas_acha_o_atributo_em_qualquer_grafia(string declaracao)
    {
        Assert.Single(AtributoNativo().Matches(declaracao));
        var achada = Assert.Single(DeclaracaoNativa().Matches(declaracao));
        var ponto = PontoDeEntrada().Match(achada.Groups["args"].Value);
        Assert.Equal("WriteFileX", ponto.Success ? ponto.Groups["ponto"].Value : achada.Groups["nome"].Value);
    }

    [Theory]
    [InlineData("RandomAccess.Write(h, dados, 0);")]
    [InlineData("await RandomAccess.WriteAsync(h, dados, 0);")]
    [InlineData("using var f = new FileStream(h, FileAccess.Write);")]
    [InlineData("File.WriteAllBytes(caminho, dados);")]
    [InlineData("File.OpenHandle(caminho, FileMode.Open, FileAccess.ReadWrite);")]
    [InlineData("File.Create(caminho);")]
    [InlineData("new StreamWriter(caminho);")]
    [InlineData("NativeLibrary.Load(\"kernel32.dll\");")]
    public void A_procura_de_escrita_pelo_dotnet_acha_cada_caminho(string linha) =>
        Assert.Single(EscritaPeloDotNet().Matches(linha));

    [Theory]
    [InlineData("RandomAccess.ReadAsync(_disco, memoria, posicao, ct)")]
    [InlineData("CurrentTaskFile.Ler()")]
    [InlineData("File.ReadAllText(caminho)")]
    public void A_procura_de_escrita_pelo_dotnet_nao_acusa_leitura(string linha) =>
        Assert.Empty(EscritaPeloDotNet().Matches(linha));

    [Fact]
    public void So_existem_as_funcoes_nativas_da_lista()
    {
        var declaradas = new List<string>();
        var atributos = 0;
        foreach (var (arquivo, texto) in CodigoDoSrc())
        {
            atributos += AtributoNativo().Matches(texto).Count;
            foreach (Match declaracao in DeclaracaoNativa().Matches(texto))
            {
                var ponto = PontoDeEntrada().Match(declaracao.Groups["args"].Value);
                declaradas.Add(ponto.Success ? ponto.Groups["ponto"].Value : declaracao.Groups["nome"].Value);
                if (ponto.Success)
                    declaradas.Add(declaracao.Groups["nome"].Value);   // o nome do metodo tambem nao pode enganar
            }
        }

        Assert.True(atributos > 0, "Deveria haver ao menos as funcoes nativas da leitura.");
        Assert.Contains("CreateFileW", declaradas);
        Assert.Contains("DeviceIoControl", declaradas);
        var fora = declaradas.Where(d => !FuncoesNativasPermitidas.Contains(d)).Distinct().ToList();
        Assert.Empty(fora);
        // Toda declaracao achada pelo atributo foi lida (nenhuma escapou da expressao).
        Assert.Equal(atributos, CodigoDoSrc().Sum(a => DeclaracaoNativa().Matches(a.Texto).Count));
    }
}
