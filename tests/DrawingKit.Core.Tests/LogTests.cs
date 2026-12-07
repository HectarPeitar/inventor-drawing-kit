using DrawingKit.Core;

namespace DrawingKit.Core.Tests;

public sealed class LogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "drawingkit-log-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); } catch { }
    }

    [Fact]
    public void WritesOneLineToTheDayFile()
    {
        new Log(_folder).Write("first document");

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.Equal($"drawingkit-{DateTime.Now:yyyy-MM-dd}.log", Path.GetFileName(file));
        var lines = File.ReadAllLines(file);
        Assert.Single(lines);
        Assert.EndsWith("  first document", lines[0]);
    }

    [Fact]
    public void AppendsASecondLine()
    {
        var log = new Log(_folder);

        log.Write("one");
        log.Write("two");

        Assert.Equal(2, File.ReadAllLines(Assert.Single(Directory.GetFiles(_folder))).Length);
    }

    [Fact]
    public void AFailingFolderDoesNotThrow()
    {
        Directory.CreateDirectory(_folder);
        var blocker = Path.Combine(_folder, "not-a-folder");
        File.WriteAllText(blocker, "");

        new Log(blocker).Write("must not throw");
    }
}
