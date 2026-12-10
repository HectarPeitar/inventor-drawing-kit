namespace DrawingKit.Core;

/// <summary>
/// The template values the clean-up compares against, one map per document kind. They are a snapshot,
/// not a live read: the templates are on the CAD machine, the add-in ships to every user.
/// </summary>
public sealed class BaselineSettings
{
    public Dictionary<string, string> Part { get; set; } = DefaultPart();

    public Dictionary<string, string> Assembly { get; set; } = DefaultAssembly();

    public IReadOnlyDictionary<string, string> For(DocumentKind kind) =>
        kind == DocumentKind.Part ? Part : Assembly;

    public static Dictionary<string, string> DefaultPart() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Document Type"] = "PARTS DRAWING",
        ["Designer"] = "",
        ["Status"] = "WorkInProgress",
        ["Revision Number"] = "0",
        ["Title"] = "",
        ["Description"] = "PARTS DRAWING",
    };

    public static Dictionary<string, string> DefaultAssembly() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Document Type"] = "ASSEMBLY DRAWING",
        ["Designer"] = "",
        ["Status"] = "WorkInProgress",
        ["Revision Number"] = "0",
        ["Title"] = "",
        ["Description"] = "ASSEMBLY DRAWING",
    };
}
