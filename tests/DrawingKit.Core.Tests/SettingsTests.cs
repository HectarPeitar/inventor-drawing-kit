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

    [Fact]
    public void TheBaselineShipsFilledFromTheTemplates()
    {
        var settings = new Settings();

        Assert.Equal("PARTS DRAWING", settings.Baseline.Part["Document Type"]);
        Assert.Equal("ASSEMBLY DRAWING", settings.Baseline.Assembly["Document Type"]);
        Assert.Equal("WorkInProgress", settings.Baseline.Part["Status"]);
        Assert.Equal("0", settings.Baseline.Part["Revision Number"]);
        Assert.Equal("", settings.Baseline.Part["Designer"]); // no initials are invented; set them once in settings
        Assert.Equal("PARTS DRAWING", settings.Baseline.Part["Description"]);
        Assert.Equal("ASSEMBLY DRAWING", settings.Baseline.Assembly["Description"]);
    }

    [Fact]
    public void ACustomizedBaselineRoundTrips()
    {
        var settings = new Settings();
        settings.Baseline.Part["Designer"] = "AB";
        settings.Baseline.Part["Title"] = "Overbelt magnet frame";

        settings.Save(SettingsPath);
        var loaded = Settings.Load(SettingsPath);

        Assert.Equal("AB", loaded.Baseline.Part["Designer"]);
        Assert.Equal("Overbelt magnet frame", loaded.Baseline.Part["Title"]);
    }

    [Fact]
    public void AMissingBaselineIsTheShippedDefaults()
    {
        File.WriteAllText(SettingsPath, """{ "logFolder": "C:\\logs" }""");

        var loaded = Settings.Load(SettingsPath);

        Assert.Equal("PARTS DRAWING", loaded.Baseline.Part["Document Type"]);
        Assert.Equal("ASSEMBLY DRAWING", loaded.Baseline.Assembly["Document Type"]);
    }

    [Fact]
    public void APartialBaselineKeepsTheOtherShippedValues()
    {
        File.WriteAllText(SettingsPath, """{ "baseline": { "part": { "Designer": "AB" } } }""");

        var loaded = Settings.Load(SettingsPath);

        Assert.Equal("AB", loaded.Baseline.Part["Designer"]);
        Assert.Equal("PARTS DRAWING", loaded.Baseline.Part["Document Type"]);
        Assert.Equal("PARTS DRAWING", loaded.Baseline.Part["Description"]);
    }

    [Fact]
    public void AnEmptyBaselineSectionIsTheShippedDefaults()
    {
        File.WriteAllText(SettingsPath, """{ "baseline": { "part": {} } }""");

        var loaded = Settings.Load(SettingsPath);

        Assert.Equal("PARTS DRAWING", loaded.Baseline.Part["Document Type"]);
    }
}
