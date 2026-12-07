using System.Globalization;

namespace DrawingKit.Core;

/// <summary>
/// One line per event, one file per day. A failing log is swallowed: it must never be the
/// reason a drawing run stops.
/// </summary>
public sealed class Log
{
    private readonly string _folder;

    public Log(string folder) => _folder = folder;

    public void Write(string message)
    {
        try
        {
            var now = DateTime.Now;
            Directory.CreateDirectory(_folder);
            File.AppendAllText(
                Path.Combine(_folder, $"drawingkit-{now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.log"),
                $"{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}  {message}{Environment.NewLine}");
        }
        catch
        {
            // Measured precedent: a broken log must not be the reason an add-in fails.
        }
    }
}
