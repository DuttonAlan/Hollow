using Hollow.Server.Infrastructure.Storage;

namespace Hollow.Server.Tests;

public sealed class FileNamesTests
{
    [Theory]
    [InlineData("report.pdf", "report.pdf")]
    [InlineData("Übersicht 👩‍💻.txt", "Übersicht 👩‍💻.txt")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\Users\me\notes.txt", "notes.txt")]
    [InlineData("a\0b\r\nc.txt", "abc.txt")]
    [InlineData("photo\u202Egpj.exe", "photogpj.exe")]
    [InlineData("  ", "file")]
    [InlineData("..", "file")]
    [InlineData(null, "file")]
    public void Cleans_names(string? input, string expected) => Assert.Equal(expected, FileNames.Clean(input));

    [Fact]
    public void Shortens_long_names_but_keeps_the_extension()
    {
        var name = FileNames.Clean(new string('x', 300) + ".pdf");

        Assert.Equal(255, name.Length);
        Assert.EndsWith("x.pdf", name, StringComparison.Ordinal);
    }
}
