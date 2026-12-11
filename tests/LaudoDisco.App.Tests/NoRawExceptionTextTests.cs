using System.Text.RegularExpressions;
using LaudoDisco.App.Errors;
using LaudoDisco.App.Tests.Fakes;

namespace LaudoDisco.App.Tests;

/// <summary>
/// The text of an exception (English, or in the language of Windows, technical) never reaches the screen by itself: only
/// <see cref="ErrorText"/> turns it into something the user can read, and the rest stays in the details.
/// </summary>
public sealed partial class NoRawExceptionTextTests
{
    /// <summary>
    /// Every place of the program that reads a <c>.Message</c>, with why it may. Any variable name counts (not only "e" and "ex")
    /// and every folder: a new one that is not here fails the test, and has to be either sent through
    /// <see cref="ErrorText"/>/<see cref="ErrorReporter"/> or listed with its reason.
    /// </summary>
    private static readonly (string File, string LineHas, string Why)[] Allowed =
    [
        // The translator itself: a message of our own code (Portuguese, says what to do) is the text; anything else goes to the details.
        ("Errors/ErrorText.cs", "!string.IsNullOrWhiteSpace(e.Message) && ThrownByOurCode(e)", "decides whether the message is ours"),
        ("Errors/ErrorText.cs", "if (HasOwnText(e)) return e.Message;", "a message of our own code"),
    ];

    [GeneratedRegex(@"\b\w+\.Message\b")]
    private static partial Regex RawMessage();

    private static IEnumerable<(string File, int Line, string Text)> MessageReads()
    {
        var root = Repositorio.Aplicativo();
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal)) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = lines[i].TrimStart().StartsWith("///", StringComparison.Ordinal) ? "" : lines[i].Split("//")[0];
                if (RawMessage().IsMatch(code)) yield return (relative, i + 1, lines[i].Trim());
            }
        }
    }

    [Fact]
    public void No_code_of_the_program_reads_an_exception_message_outside_the_listed_places()
    {
        var offenders = MessageReads()
            .Where(hit => !Allowed.Any(a => a.File == hit.File && hit.Text.Contains(a.LineHas, StringComparison.Ordinal)))
            .Select(hit => $"{hit.File}:{hit.Line}: {hit.Text}")
            .ToList();
        Assert.True(offenders.Count == 0, "Texto cru de exceção (ou .Message sem motivo registrado):" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void The_list_of_allowed_places_has_no_entry_left_over()
    {
        var reads = MessageReads().ToList();
        var stale = Allowed.Where(a => !reads.Any(hit => a.File == hit.File && hit.Text.Contains(a.LineHas, StringComparison.Ordinal)))
            .Select(a => $"{a.File}: {a.LineHas}").ToList();
        Assert.True(stale.Count == 0, "Entradas da lista que não existem mais no código:" + Environment.NewLine + string.Join(Environment.NewLine, stale));
    }

    [Fact]
    public void The_scan_sees_any_variable_name_and_every_folder()
    {
        Assert.Matches(RawMessage(), "text = falha.Message;");
        Assert.Matches(RawMessage(), "x.Message");
        Assert.Contains(MessageReads(), hit => hit.File.StartsWith("Errors/", StringComparison.Ordinal));
    }

    private static IOException DiskFull() => new("There is not enough space on the disk.", unchecked((int)0x80070070));

    [Fact]
    public void Record_writes_the_log_and_returns_the_translated_four_parts()
    {
        var info = ErrorReporter.Record(DiskFull(), "O que houve aqui.");

        Assert.Equal("O que houve aqui.", info.What);
        Assert.Equal(Strings.Error_DoDiskFull, info.Do);
        Assert.Contains("There is not enough space", info.Details);
        Assert.Contains("O que houve aqui.", TestErrorLog.Read());
    }

    [Fact]
    public void Banner_adds_what_to_do_but_never_the_raw_text()
    {
        var text = ErrorReporter.Banner(DiskFull(), "Não consegui.");

        Assert.Equal("Não consegui. " + Strings.Error_DoDiskFull, text);
        Assert.DoesNotContain("There is not enough space", text);
    }

    [Fact]
    public void Banner_keeps_only_the_screens_text_when_nothing_specific_is_known()
    {
        Assert.Equal("Não consegui.", ErrorReporter.Banner(new InvalidOperationException("boom"), "Não consegui."));
    }

    [Fact]
    public void Show_opens_the_window_with_the_four_parts_and_writes_the_log()
    {
        var dialogs = new DialogosFalsos();
        var info = ErrorReporter.Show(dialogs, new InvalidOperationException("boom-janela"), "Não consegui ler.");

        Assert.Same(info, Assert.Single(dialogs.Erros));
        Assert.Equal(Strings.Error_DoUnknown, info.Do);
        Assert.Contains("boom-janela", TestErrorLog.Read());
    }
}
