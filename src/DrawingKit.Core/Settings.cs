using System.Text.Json;

namespace DrawingKit.Core;

/// <summary>A settings file that could not be read, with a message naming the file and the offending key.</summary>
public sealed class SettingsException : Exception
{
    public SettingsException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}

/// <summary>
/// The kit's settings, loaded from %LOCALAPPDATA%\RCG\DrawingKit\settings.json.
/// A missing file is the defaults; a malformed one is a <see cref="SettingsException"/>.
/// </summary>
public sealed class Settings
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    /// <summary>%LOCALAPPDATA%\RCG\DrawingKit — the folder the installer never writes to.</summary>
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RCG",
        "DrawingKit");

    public static string DefaultPath => Path.Combine(DefaultFolder, "settings.json");

    /// <summary>Where the per-document log files go.</summary>
    public string LogFolder { get; set; } = Path.Combine(DefaultFolder, "logs");

    /// <summary>The template defaults the clean-up compares against and fills from.</summary>
    public BaselineSettings Baseline { get; set; } = new();

    public static Settings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new Settings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Json)
                ?? throw new SettingsException($"{Path.GetFileName(path)} is empty; expected a JSON object");
            if (string.IsNullOrWhiteSpace(settings.LogFolder))
            {
                settings.LogFolder = Path.Combine(DefaultFolder, "logs");
            }

            settings.Baseline ??= new BaselineSettings();
            settings.Baseline.Part = WithDefaults(BaselineSettings.DefaultPart(), settings.Baseline.Part);
            settings.Baseline.Assembly = WithDefaults(BaselineSettings.DefaultAssembly(), settings.Baseline.Assembly);

            return settings;
        }
        catch (JsonException ex)
        {
            // JsonException names the key ($.logFolder) and the line, which is the part a user can act on.
            throw new SettingsException($"{Path.GetFileName(path)} is not valid: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException($"Cannot read {path}: {ex.Message}", ex);
        }
    }

    /// <summary>A hand-edited baseline may name one key; the rest keep the shipped value.</summary>
    private static Dictionary<string, string> WithDefaults(
        Dictionary<string, string> defaults,
        Dictionary<string, string>? values)
    {
        var merged = new Dictionary<string, string>(defaults, StringComparer.OrdinalIgnoreCase);
        if (values != null)
        {
            foreach (var pair in values)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        return merged;
    }

    public void Save(string path)
    {
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }
}
