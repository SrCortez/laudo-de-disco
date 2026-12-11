using LaudoDisco.App.Errors;
using LaudoDisco.Core.Leitura;

namespace LaudoDisco.App.Tests;

public sealed class ErrorTextTests
{
    private const string What = "Não consegui ler os discos.";

    private static IOException Io(uint hresult) => new("x", unchecked((int)hresult));

    [Theory]
    [InlineData(0x80070070u)]
    [InlineData(0x80070027u)]
    public void Disk_full(uint hresult)
    {
        var info = ErrorText.For(Io(hresult), What);
        Assert.Equal(What, info.What);
        Assert.Equal(Strings.Error_DoDiskFull, info.Do);
    }

    [Theory]
    [InlineData(0x80070020u)]
    [InlineData(0x80070021u)]
    public void File_in_use(uint hresult) => Assert.Equal(Strings.Error_DoInUse, ErrorText.For(Io(hresult), What).Do);

    [Theory]
    [InlineData(0x80070015u)]
    [InlineData(0x8007001Fu)]
    [InlineData(0x80070079u)]
    [InlineData(0x800701B1u)]
    public void Device_gone(uint hresult) => Assert.Equal(Strings.Error_DoDeviceGone, ErrorText.For(Io(hresult), What).Do);

    [Fact]
    public void Missing_file_and_folder() =>
        Assert.All(new IOException[] { new FileNotFoundException("x"), new DirectoryNotFoundException("x") },
            e => Assert.Equal(Strings.Error_DoFileGone, ErrorText.For(e, What).Do));

    [Fact]
    public void No_permission() =>
        Assert.Equal(Strings.Error_DoNoPermission, ErrorText.For(new UnauthorizedAccessException("x"), What).Do);

    [Fact]
    public void Path_too_long() => Assert.Equal(Strings.Error_DoPathTooLong, ErrorText.For(new PathTooLongException("x"), What).Do);

    [Fact]
    public void A_reading_failure_keeps_its_own_portuguese_message()
    {
        var e = new ErroDeLeitura("Identificar", 5, "O pedido ao disco falhou. Abra o programa como administrador.");
        Assert.Equal(e.Message, ErrorText.For(e, What).Do);
    }

    [Fact]
    public void Our_own_format_error_keeps_its_message_as_the_do_part()
    {
        var e = Assert.Throws<FormatException>(() => LaudoDisco.Core.Capturas.Captura.DeJson("{\"formato\":1,\"discos\":null}"));
        Assert.Equal(e.Message, ErrorText.For(e, What).Do);
    }

    [Fact]
    public void Framework_thrown_exceptions_with_english_messages_stay_in_the_details()
    {
        var e = Assert.Throws<FormatException>(() => Convert.FromHexString("zz"));
        var info = ErrorText.For(e, What);
        Assert.Equal(Strings.Error_DoUnknown, info.Do);
        Assert.Contains(e.Message, info.Details);
    }

    [Fact]
    public void Unknown_exception_gets_the_generic_advice_and_details()
    {
        var info = ErrorText.For(new FormatException("boom"), What);
        Assert.Equal(Strings.Error_DoUnknown, info.Do);
        Assert.Equal("Nenhum disco foi alterado: o programa só lê os discos.", info.Safe);
        Assert.Contains("System.FormatException", info.Details);
        Assert.Contains("boom", info.Details);
    }

    // ---- "O que esta a salvo": sempre preenchido, conforme o que o programa fazia ----

    [Fact]
    public void Reading_or_judging_errors_say_no_disk_was_changed()
    {
        Assert.Equal("Nenhum disco foi alterado: o programa só lê os discos.", ErrorText.For(new IOException("x"), What).Safe);
        Assert.Equal("Nenhum disco foi alterado: o programa só lê os discos.",
            ErrorText.For(new InvalidOperationException("x"), What, Ocasiao.Leitura).Safe);
    }

    [Fact]
    public void A_file_that_was_not_saved_says_the_disks_were_not_touched() =>
        Assert.Equal("Seus discos não foram tocados; só o arquivo não foi gravado.",
            ErrorText.For(new UnauthorizedAccessException("x"), What, Ocasiao.SalvarArquivo).Safe);

    [Fact]
    public void A_file_that_was_not_opened_says_the_disks_were_not_touched() =>
        Assert.Equal("Seus discos não foram tocados; só o arquivo não foi aberto.",
            ErrorText.For(new FileNotFoundException("x"), What, Ocasiao.AbrirArquivo).Safe);

    [Fact]
    public void Details_hold_the_stack_when_thrown()
    {
        Exception caught;
        try { throw new FormatException("boom"); } catch (Exception e) { caught = e; }
        Assert.Contains(nameof(Details_hold_the_stack_when_thrown), ErrorText.For(caught, What).Details);
    }
}
