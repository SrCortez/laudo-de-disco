using System.Text;
using LaudoDisco.App.Errors;

namespace LaudoDisco.App.Tests;

public sealed class ErrorLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "laudodisco-errlog-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static readonly ErrorInfo Info = new("O que houve", "A salvo", "Fazer", "Detalhes");

    [Fact]
    public void Writes_an_entry_with_the_four_parts_and_the_exception()
    {
        new ErrorLog(_dir).Write(Info, new InvalidOperationException("boom"));
        var bytes = File.ReadAllBytes(Path.Combine(_dir, "erros.log"));
        Assert.False(bytes is [0xEF, 0xBB, 0xBF, ..]);
        var text = Encoding.UTF8.GetString(bytes);
        Assert.All(["O que houve", "A salvo", "Fazer", "Detalhes", "System.InvalidOperationException", "boom", "----"], t => Assert.Contains(t, text));
        Assert.Matches(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}", text);
    }

    [Fact]
    public void Appends_entries()
    {
        var log = new ErrorLog(_dir);
        log.Write(Info, null);
        log.Write(Info with { What = "segundo" }, null);
        var text = File.ReadAllText(Path.Combine(_dir, "erros.log"));
        Assert.Contains("O que houve", text);
        Assert.Contains("segundo", text);
    }

    [Fact]
    public void Rotates_above_one_megabyte()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(Path.Combine(_dir, "erros.log"), new byte[1_048_577]);
        new ErrorLog(_dir).Write(Info, null);
        Assert.Equal(1_048_577, new FileInfo(Path.Combine(_dir, "erros.1.log")).Length);
        Assert.True(new FileInfo(Path.Combine(_dir, "erros.log")).Length < 10_000);
    }

    [Fact]
    public void Never_throws_when_the_folder_cannot_be_used()
    {
        Directory.CreateDirectory(_dir);
        var blocker = Path.Combine(_dir, "folder");
        File.WriteAllText(blocker, "a file with the folder's name");
        Assert.Null(Record.Exception(() => new ErrorLog(blocker).Write(Info, new Exception("x"))));
    }

    [Fact]
    public void Default_is_the_folder_the_tests_set_and_never_the_real_one() =>
        Assert.Equal(Fakes.TestErrorLog.Folder, ErrorLog.Default.Folder);

    [Fact]
    public void The_record_lives_in_the_log_folder_next_to_the_program()
    {
        Directory.CreateDirectory(_dir);
        Assert.Equal(Path.Combine(_dir, "log"), ErrorLog.FolderFor(_dir));
        Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "log")));   // the probe is gone
    }

    [Fact]
    public void A_program_folder_that_cannot_be_written_sends_the_record_to_the_user_profile()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "log"), "a file where the folder should be");
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.Equal(Path.Combine(local, "LaudoDisco", "log"), ErrorLog.FolderFor(_dir));
    }

    [Fact]
    public void The_stack_is_written_once()
    {
        Exception caught;
        try { throw new FormatException("boom"); } catch (Exception e) { caught = e; }
        new ErrorLog(_dir).Write(ErrorText.For(caught, "x"), caught);
        var text = File.ReadAllText(Path.Combine(_dir, "erros.log"));
        Assert.Equal(1, text.Split(nameof(The_stack_is_written_once)).Length - 1);
    }
}
