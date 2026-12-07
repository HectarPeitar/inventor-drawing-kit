using DrawingKit.Core;

namespace DrawingKit.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "drawingkit-settings-" + Guid.NewGuid().ToString("N"));
    private string SettingsPath => Path.Combine(_folder, "settings.json");

    public SettingsTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); } catch { }
    }

    [Fact]
    public void MissingFileGivesTheDefaults()
    {
        var settings = Settings.Load(SettingsPath);

        Assert.Equal(Path.Combine(Settings.DefaultFolder, "logs"), settings.LogFolder);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void SaveThenLoadRoundTrips()
    {
        var settings = new Settings { LogFolder = @"C:\somewhere\logs" };

        settings.Save(SettingsPath);

        Assert.Equal(@"C:\somewhere\logs", Settings.Load(SettingsPath).LogFolder);
    }

    [Fact]
    public void MalformedJsonIsReportedWithTheFileName()
    {
        File.WriteAllText(SettingsPath, "{ not json");

        var ex = Assert.Throws<SettingsException>(() => Settings.Load(SettingsPath));

        Assert.Contains("settings.json", ex.Message);
    }

    [Fact]
    public void AValueOfTheWrongTypeNamesTheKey()
    {
        File.WriteAllText(SettingsPath, """{ "logFolder": 42 }""");

        var ex = Assert.Throws<SettingsException>(() => Settings.Load(SettingsPath));

        Assert.Contains("logFolder", ex.Message);
    }

    [Fact]
    public void ABlankFolderFallsBackToTheDefault()
    {
        File.WriteAllText(SettingsPath, """{ "logFolder": "  " }""");

        Assert.Equal(new Settings().LogFolder, Settings.Load(SettingsPath).LogFolder);
    }

    [Fact]
    public void UnknownKeysAreIgnored()
    {
        File.WriteAllText(SettingsPath, """{ "somethingLater": true }""");

        Assert.Equal(new Settings().LogFolder, Settings.Load(SettingsPath).LogFolder);
    }
}
