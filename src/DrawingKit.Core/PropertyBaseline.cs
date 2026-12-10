namespace DrawingKit.Core;

public enum DocumentKind
{
    Part,
    Assembly,
}

/// <summary>One property the clean-up either writes or deliberately leaves, with the reason.</summary>
public sealed record PropertyAction(string Property, string? Value, string Reason, bool Write);

public static class PropertyBaseline
{
    /// <summary>The controlled Finish vocabulary, drawing-standard.md §5.</summary>
    public static readonly IReadOnlyList<string> FinishValues = new[]
    {
        "AS SUPPLIED",
        "BARE",
        "BLAST + PRIME",
        "HOT-DIP GALV.",
        "PAINTED",
        "POWDER COATED",
        "MACHINED",
        "PICKLE + PASS",
    };

    public static IReadOnlyList<PropertyAction> Compare(
        DocumentKind kind,
        string fileName,
        IReadOnlyDictionary<string, string> actual,
        IReadOnlyDictionary<string, string> baseline)
    {
        var actions = new List<PropertyAction>();
        ComparePartNumber(fileName, actual, actions);
        CompareProject(fileName, actual, actions);
        CompareDocumentType(actual, baseline, actions);
        CompareTitleAndDescription(actual, baseline, actions);
        CompareDesigner(actual, baseline, actions);
        CompareStatusAndRevision(actual, baseline, actions);
        CompareFinishAndMaterial(kind, actual, actions);
        return actions;
    }

    private static void CompareTitleAndDescription(
        IReadOnlyDictionary<string, string> actual,
        IReadOnlyDictionary<string, string> baseline,
        List<PropertyAction> actions)
    {
        var title = Get(actual, "Title");
        var description = Get(actual, "Description");
        var titleEmpty = string.IsNullOrWhiteSpace(title);
        var descriptionEmpty = string.IsNullOrWhiteSpace(description);

        if (titleEmpty && descriptionEmpty)
        {
            var fallback = Get(baseline, "Title");
            if (string.IsNullOrWhiteSpace(fallback))
            {
                actions.Add(new PropertyAction(
                    "Title",
                    null,
                    "Title and Description are both empty; not changed",
                    false));
                return;
            }

            // A baseline title is a job default: fill both fields from it, so the block and the parts list agree.
            actions.Add(new PropertyAction("Title", fallback, "from the baseline", true));
            actions.Add(new PropertyAction("Description", fallback, "from the baseline", true));
            return;
        }

        if (titleEmpty)
        {
            actions.Add(new PropertyAction("Title", description, "from the Description", true));
            return;
        }

        if (descriptionEmpty)
        {
            actions.Add(new PropertyAction("Description", title, "from the Title", true));
            return;
        }

        if (!string.Equals(title, description, StringComparison.Ordinal))
        {
            actions.Add(new PropertyAction(
                "Description",
                null,
                $"Description '{description}' differs from Title '{title}'; not changed",
                false));
        }
    }

    private static void CompareFinishAndMaterial(
        DocumentKind kind,
        IReadOnlyDictionary<string, string> actual,
        List<PropertyAction> actions)
    {
        var finish = Get(actual, "Finish");
        if (string.IsNullOrWhiteSpace(finish))
        {
            actions.Add(new PropertyAction("Finish", null, "Finish is empty", false));
        }
        else if (!FinishValues.Contains(finish, StringComparer.Ordinal))
        {
            actions.Add(new PropertyAction(
                "Finish",
                null,
                $"Finish '{finish}' is not one of the eight allowed values",
                false));
        }

        // An assembly has no material of its own; the parts carry it. Flagging it there is noise.
        if (kind == DocumentKind.Part && string.IsNullOrWhiteSpace(Get(actual, "Material")))
        {
            actions.Add(new PropertyAction("Material", null, "Material is empty", false));
        }
    }

    private static void CompareStatusAndRevision(
        IReadOnlyDictionary<string, string> actual,
        IReadOnlyDictionary<string, string> baseline,
        List<PropertyAction> actions)
    {
        var status = Get(actual, "Status");
        var revision = Get(actual, "Revision Number");

        // Released values belong to F5 and F7: a clean-up never resets Pending, Released or a lettered revision.
        var unreleased = (string.IsNullOrWhiteSpace(status) || EqualsStatus(status, "WorkInProgress"))
            && (string.IsNullOrWhiteSpace(revision) || revision.Trim() == "0");
        if (!unreleased)
        {
            actions.Add(new PropertyAction(
                "Status",
                null,
                $"Status is '{status}' and revision '{revision}'; a clean-up never resets a released model",
                false));
            if (!string.IsNullOrWhiteSpace(revision) && revision.Trim() != "0")
            {
                actions.Add(new PropertyAction(
                    "Revision Number",
                    null,
                    $"revision '{revision}' is not 0; a clean-up never resets it",
                    false));
            }

            return;
        }

        var expectedStatus = Get(baseline, "Status");
        if (string.IsNullOrWhiteSpace(expectedStatus))
        {
            actions.Add(new PropertyAction("Status", null, "the baseline has no Status", false));
        }
        else if (status != expectedStatus)
        {
            actions.Add(new PropertyAction("Status", expectedStatus, "from the baseline", true));
        }

        var expectedRevision = Get(baseline, "Revision Number");
        if (string.IsNullOrWhiteSpace(expectedRevision))
        {
            actions.Add(new PropertyAction("Revision Number", null, "the baseline has no Revision Number", false));
        }
        else if (revision != expectedRevision)
        {
            actions.Add(new PropertyAction("Revision Number", expectedRevision, "from the baseline", true));
        }
    }

    private static bool EqualsStatus(string value, string expected) =>
        string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);

    private static void CompareProject(
        string fileName,
        IReadOnlyDictionary<string, string> actual,
        List<PropertyAction> actions)
    {
        var partNumber = PartNumberOf(fileName);
        var hyphen = partNumber.IndexOf('-');
        if (hyphen <= 0)
        {
            actions.Add(new PropertyAction(
                "Project",
                null,
                $"cannot be derived: the part number '{partNumber}' has no prefix",
                false));
            return;
        }

        var project = partNumber[..hyphen];
        if (Get(actual, "Project") != project)
        {
            actions.Add(new PropertyAction("Project", project, "from the part number's prefix", true));
        }
    }

    private static void CompareDocumentType(
        IReadOnlyDictionary<string, string> actual,
        IReadOnlyDictionary<string, string> baseline,
        List<PropertyAction> actions)
    {
        var expected = Get(baseline, "Document Type");
        if (string.IsNullOrWhiteSpace(expected))
        {
            actions.Add(new PropertyAction(
                "Document Type",
                null,
                "the baseline has no Document Type",
                false));
            return;
        }

        if (Get(actual, "Document Type") != expected)
        {
            actions.Add(new PropertyAction("Document Type", expected, "from the baseline", true));
        }
    }

    private static void CompareDesigner(
        IReadOnlyDictionary<string, string> actual,
        IReadOnlyDictionary<string, string> baseline,
        List<PropertyAction> actions)
    {
        if (!string.IsNullOrWhiteSpace(Get(actual, "Designer")))
        {
            return;
        }

        var expected = Get(baseline, "Designer");
        if (string.IsNullOrWhiteSpace(expected))
        {
            actions.Add(new PropertyAction(
                "Designer",
                null,
                "Designer is empty and the baseline has no default",
                false));
            return;
        }

        actions.Add(new PropertyAction("Designer", expected, "from the baseline", true));
    }

    private static void ComparePartNumber(
        string fileName,
        IReadOnlyDictionary<string, string> actual,
        List<PropertyAction> actions)
    {
        var partNumber = PartNumberOf(fileName);
        if (!string.Equals(partNumber, Get(actual, "Part Number"), StringComparison.Ordinal))
        {
            actions.Add(new PropertyAction("Part Number", partNumber, "from the filename", true));
        }
    }

    /// <summary>The filename stem, split on both separators so a Windows path works on Linux too.</summary>
    private static string PartNumberOf(string fileName)
    {
        var name = fileName.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    private static string Get(IReadOnlyDictionary<string, string> values, string name)
    {
        if (values.TryGetValue(name, out var value))
        {
            return value;
        }

        foreach (var pair in values)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return "";
    }
}
