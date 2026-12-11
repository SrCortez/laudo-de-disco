using System.Text;
using System.Text.RegularExpressions;

namespace LaudoDisco.App.Tests;

/// <summary>Trava o roteiro de empacotamento (scripts/empacotar.ps1) e o LEIA-ME que viaja com o programa.</summary>
public partial class EmpacotarTestes
{
    static string Caminho(params string[] partes) => Path.Combine([Repositorio.Raiz(), .. partes]);

    static string Roteiro() => File.ReadAllText(Caminho("scripts", "empacotar.ps1"), Encoding.UTF8);

    static string LeiaMe() => File.ReadAllText(Caminho("docs", "portatil", "LEIA-ME.txt"), Encoding.UTF8);

    [GeneratedRegex(@"(?<![A-Za-z])[A-Za-z]:[\/]")]
    private static partial Regex CaminhoComLetraDeUnidade();

    [Fact]
    public void O_roteiro_existe_e_e_so_ascii()
    {
        var bytes = File.ReadAllBytes(Caminho("scripts", "empacotar.ps1"));
        Assert.NotEmpty(bytes);
        Assert.All(bytes, b => Assert.True(b < 128, "empacotar.ps1 deve ser so ASCII (o PowerShell 5.1 le .ps1 sem BOM como ANSI)."));
    }

    [Fact]
    public void O_roteiro_nao_cita_caminho_nem_usuario_desta_maquina()
    {
        var roteiro = Roteiro();
        Assert.DoesNotMatch(CaminhoComLetraDeUnidade(), roteiro);
        Assert.DoesNotContain(@"C:\Users", roteiro, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Desktop", roteiro, StringComparison.OrdinalIgnoreCase);
        // O nome de usuario do Windows de quem roda o teste (nunca escrito aqui).
        Assert.DoesNotContain(Environment.UserName, roteiro, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("$PSScriptRoot", roteiro);
    }

    [Fact]
    public void O_roteiro_publica_o_app_e_a_sonda_autocontidos_para_win_x64()
    {
        var roteiro = Roteiro();
        Assert.Contains("LaudoDisco.App", roteiro);
        Assert.Contains("LaudoDisco.Sonda", roteiro);
        Assert.Contains("dotnet publish", roteiro);
        Assert.Contains("--self-contained", roteiro);
        Assert.Contains("win-x64", roteiro);
        Assert.Contains("Release", roteiro);
        Assert.Contains("ErrorActionPreference = 'Stop'", roteiro);
        Assert.Contains("LASTEXITCODE", roteiro);
        Assert.Contains("LEIA-ME.txt", roteiro);
    }

    [Fact]
    public void O_roteiro_nao_usa_arquivo_unico_nem_corte_de_codigo()
    {
        var roteiro = Roteiro();
        Assert.DoesNotContain("PublishSingleFile", roteiro, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PublishTrimmed", roteiro, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("IncludeNativeLibrariesForSelfExtract", roteiro, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PublishAot", roteiro, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void O_LeiaMe_diz_que_nunca_escreve_no_disco_e_que_a_leitura_automatica_leva_a_serie()
    {
        var texto = LeiaMe();
        Assert.Contains("nunca escreve", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("números de série", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Salvar leitura", texto);
        Assert.Contains(@"Documentos\LaudoDisco\capturas", texto);
        Assert.Contains(@"log\erros.log", texto);
        Assert.Contains("LaudoDisco.exe", texto);
        Assert.Contains("sonda", texto);
    }

    /// <summary>
    /// Sem .pdb no pacote e sem caminho desta maquina dentro dos binarios: a depuracao vai embutida na dll (a pilha do
    /// registro de erros continua com arquivo e linha) e o caminho do repositorio e trocado por um nome neutro (PathMap).
    /// O roteiro confere as duas coisas no fim e falha se sobrar alguma.
    /// </summary>
    [Fact]
    public void O_roteiro_embute_a_depuracao_troca_o_caminho_e_confere_o_pacote()
    {
        var roteiro = Roteiro();
        Assert.Contains("-p:DebugType=embedded", roteiro);
        Assert.Contains("-p:PathMap=", roteiro);
        // O SDK poe por conta propria um mapa de fontes (Source Link) com o caminho da maquina e o endereco do repositorio.
        Assert.Contains("-p:EnableSourceLink=false", roteiro);
        Assert.Contains("*.pdb", roteiro);
        Assert.Contains("caminho desta maquina", roteiro);
        // A depuracao embutida vem comprimida: a conferencia abre antes de procurar.
        Assert.Contains("DeflateStream", roteiro);
        Assert.Contains("--no-incremental", roteiro);
    }

    [Fact]
    public void A_conferencia_de_caminho_tambem_olha_os_textos_em_ingles()
    {
        var roteiro = Roteiro();
        var inicio = roteiro.IndexOf("$binarios = @(", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "O roteiro lista os binarios conferidos em $binarios.");
        var lista = roteiro[inicio..roteiro.IndexOf(')', inicio)];
        foreach (var binario in new[] { "LaudoDisco.exe", "LaudoDisco.Core.dll", "sonda.dll",
                     @"en\LaudoDisco.resources.dll", @"en\LaudoDisco.Core.resources.dll", @"en\sonda.resources.dll" })
            Assert.Contains($"'{binario}'", lista);
        Assert.Contains("foreach ($binario in $binarios)", roteiro);
    }

    [Fact]
    public void O_LeiaMe_segue_os_textos_aprovados()
    {
        // As frases quebram de linha no arquivo: confere com os espacos juntados.
        var texto = Regex.Replace(LeiaMe(), @"\s+", " ");
        Assert.DoesNotContain("SMART", texto);
        Assert.Contains("o programa não recomenda descartar, mas há pontos que pedem atenção e cópia dos arquivos importantes", texto);
        Assert.Contains("sinais de defeito", texto);
        Assert.Contains("desgaste além do limite", texto);
        Assert.Contains("Abrir leitura ou relatório", texto);
        Assert.Contains(@"%LOCALAPPDATA%\LaudoDisco\log", texto);
        Assert.Contains("Não rode o programa de dentro do disco que vai testar.", texto);
        Assert.Contains("conta que aprovou o pedido de administrador", texto);
    }

    static string ReadMe() => File.ReadAllText(Caminho("docs", "portatil", "README.txt"), Encoding.UTF8);

    [Fact]
    public void O_roteiro_copia_e_confere_os_dois_arquivos_de_instrucao_e_os_recursos_em_ingles()
    {
        var roteiro = Roteiro();
        Assert.Contains("LEIA-ME.txt", roteiro);
        Assert.Contains("README.txt", roteiro);
        Assert.Contains(@"en\LaudoDisco.resources.dll", roteiro);
        Assert.Contains(@"en\LaudoDisco.Core.resources.dll", roteiro);
        Assert.Contains(@"en\sonda.resources.dll", roteiro);
    }

    [Fact]
    public void O_LeiaMe_diz_que_o_programa_tambem_existe_em_ingles()
    {
        var texto = Regex.Replace(LeiaMe(), @"\s+", " ");
        Assert.Contains("Idioma / Language", texto);
        Assert.Contains("README.txt", texto);
        Assert.Contains("pasta en", texto);
    }

    [Fact]
    public void O_ReadMe_em_ingles_diz_os_mesmos_fatos_do_LeiaMe()
    {
        // As frases quebram de linha no arquivo: confere com os espacos juntados.
        var texto = Regex.Replace(ReadMe(), @"\s+", " ");
        Assert.Contains("never writes", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("serial numbers", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Save reading", texto);
        Assert.Contains(@"Documents\LaudoDisco\capturas", texto);
        Assert.Contains(@"log\erros.log", texto);
        Assert.Contains(@"%LOCALAPPDATA%\LaudoDisco\log", texto);
        Assert.Contains("is NOT a guarantee", texto);
        Assert.Contains("not a pass", texto);
        Assert.Contains("Safely Remove Hardware", texto);
        Assert.Contains("Open reading or report", texto);
        Assert.Contains("Do not run the program from the drive you are going to test.", texto);
        Assert.Contains("the whole folder", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LaudoDisco.exe", texto);
        Assert.Contains("sonda", texto);
    }

    [Fact]
    public void O_ReadMe_em_ingles_nao_tem_SMART_nem_letra_acentuada()
    {
        var texto = ReadMe();
        Assert.DoesNotContain("SMART", texto);
        Assert.All(texto, c => Assert.True(c < 128, $"README.txt tem o caractere '{c}' fora do ASCII."));
    }
}
