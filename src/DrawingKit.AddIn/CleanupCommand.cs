using System.Globalization;
using System.Text;
using DrawingKit.Core;
using Inventor;
using IOFile = System.IO.File;
using IOPath = System.IO.Path;

namespace DrawingKit.AddIn;

/// <summary>
/// F1: compare a model's iProperties with the baseline in settings.json, write what a rule decides,
/// and report what it refused. Inventor is the adapter; every rule lives in DrawingKit.Core.
/// </summary>
internal sealed class CleanupCommand
{
    private const string TransactionName = "RCG: Clean up properties";

    // PropId 17 in Document Summary Information has Name "User Status" and DisplayName "Status";
    // DisplayName is translated, Name is not, so the kit looks up the Name and uses "Status" in reports.
    private const string UserStatusProperty = "User Status";

    private readonly Application _application;
    private readonly Settings _settings;
    private readonly Log _log;

    public CleanupCommand(Application application, Settings settings, Log log)
    {
        _application = application;
        _settings = settings;
        _log = log;
    }

    public void Run()
    {
        var active = ActiveModel();
        if (active == null)
        {
            Dialogs.Info("Open a part or an assembly first.", TransactionName);
            return;
        }

        var documents = new List<Document> { active };
        if (active.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject &&
            Dialogs.AskYesNo("Also clean the referenced parts?", TransactionName))
        {
            Collect(active, documents);
        }

        var outcomes = new List<Outcome>();
        var progress = _application.CreateProgressBar(false, documents.Count, TransactionName, false, 0);
        try
        {
            foreach (var document in documents)
            {
                progress.Message = "Cleaning " + NameOf(document);
                var outcome = CleanOne(document);
                outcomes.Add(outcome);
                _log.Write(LogLine(outcome));
                progress.UpdateProgress();
            }
        }
        finally
        {
            progress.Close();
        }

        var report = WriteReport(outcomes);
        _log.Write($"Clean up: report {report}");
        Open(report);
    }

    private Document? ActiveModel()
    {
        try
        {
            var document = _application.ActiveDocument;
            return document != null &&
                   (document.DocumentType == DocumentTypeEnum.kPartDocumentObject ||
                    document.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject)
                ? document
                : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Walks the assembly tree: BOM Normal only, Content Center skipped, one entry per document.</summary>
    private void Collect(Document document, List<Document> documents)
    {
        if (document is not AssemblyDocument assembly)
        {
            return;
        }

        var occurrences = assembly.ComponentDefinition.Occurrences;
        for (var i = 1; i <= occurrences.Count; i++)
        {
            var occurrence = occurrences[i];
            try
            {
                var component = occurrence.Definition;
                if (!IsNormalStructure(occurrence, component))
                {
                    continue;
                }

                if (component is PartComponentDefinition part && part.IsContentMember)
                {
                    continue;
                }

                var child = component.Document as Document;
                if (child == null || IsAlreadyListed(documents, child))
                {
                    continue;
                }

                documents.Add(child);
                Collect(child, documents);
            }
            catch (Exception ex)
            {
                // An unresolved or unreadable occurrence is skipped; the rest of the tree still runs.
                _log.Write($"Clean up: skipped occurrence {NameOf(occurrence)}: {ex.Message}");
            }
        }
    }

    /// <summary>The occurrence's BOMStructure is an override; kDefaultBOMStructure inherits the definition's.</summary>
    private static bool IsNormalStructure(ComponentOccurrence occurrence, ComponentDefinition component)
    {
        var structure = occurrence.BOMStructure;
        if (structure == BOMStructureEnum.kDefaultBOMStructure)
        {
            structure = component.BOMStructure;
        }

        return structure is BOMStructureEnum.kNormalBOMStructure or BOMStructureEnum.kDefaultBOMStructure;
    }

    private static bool IsAlreadyListed(List<Document> documents, Document candidate)
    {
        if (string.IsNullOrEmpty(candidate.FullFileName))
        {
            return false;
        }

        return documents.Any(document =>
            string.Equals(document.FullFileName, candidate.FullFileName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The settings baseline, with Inventor's own user name as the Designer when the file has none:
    /// Application Options → General → User name is the person drawing, which is what Designer means.
    /// </summary>
    private Dictionary<string, string> BaselineFor(DocumentKind kind)
    {
        var baseline = new Dictionary<string, string>(_settings.Baseline.For(kind), StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(baseline.GetValueOrDefault("Designer")))
        {
            try
            {
                var userName = _application.UserName;
                if (!string.IsNullOrWhiteSpace(userName))
                {
                    baseline["Designer"] = userName;
                }
            }
            catch
            {
                // A missing user name leaves the baseline as it is; Core then reports the empty Designer.
            }
        }

        return baseline;
    }

    private Outcome CleanOne(Document document)
    {
        var name = NameOf(document);
        try
        {
            if (string.IsNullOrWhiteSpace(document.FullFileName))
            {
                return new Outcome(name, Array.Empty<PropertyAction>(), "the file has not been saved, so Part Number has no filename to come from");
            }

            var kind = document.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject
                ? DocumentKind.Assembly
                : DocumentKind.Part;
            var actions = PropertyBaseline.Compare(
                kind,
                document.FullFileName,
                ReadProperties(document),
                BaselineFor(kind));
            var writes = actions.Where(action => action.Write).ToList();
            if (writes.Count == 0)
            {
                return new Outcome(name, actions, null);
            }

            // One transaction per changed document; a failed document is aborted and the run continues.
            var results = Batch.Run(
                new[] { document },
                _ => name,
                target => new InventorTransaction(
                    _application.TransactionManager.StartTransaction((Inventor._Document)target, TransactionName)),
                target =>
                {
                    foreach (var action in writes)
                    {
                        SetProperty(target, action.Property, action.Value ?? "");
                    }

                    // Prove the write took: a property created under the wrong name would otherwise be
                    // "written" again on every run, with a success in the report.
                    var after = ReadProperties(target);
                    foreach (var action in writes)
                    {
                        if (!string.Equals(after[action.Property], action.Value, StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException(
                                $"wrote {action.Property} = '{action.Value}' but the document reads '{after[action.Property]}'");
                        }
                    }
                });

            var error = results[0].Error;
            if (error != null)
            {
                return new Outcome(name, actions, error);
            }

            try
            {
                // The transaction survives only in memory; without this the next document open discards it.
                document.Save();
            }
            catch (Exception ex)
            {
                return new Outcome(name, actions, $"properties changed but the file could not be saved: {ex.Message}");
            }

            return new Outcome(name, actions, null);
        }
        catch (Exception ex)
        {
            return new Outcome(name, Array.Empty<PropertyAction>(), ex.Message);
        }
    }

    // The clean-up reads only what it compares. A property whose value cannot be read fails the document:
    // treating it as empty would let an unreadable released Status look unreleased and be reset.
    private static readonly string[] WantedProperties =
    {
        "Part Number",
        "Project",
        "Document Type",
        "Title",
        "Description",
        "Designer",
        "Status",
        "Revision Number",
        "Finish",
        "Material",
    };

    private static Dictionary<string, string> ReadProperties(Document document)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in WantedProperties)
        {
            var property = FindProperty(document, name);
            if (property == null)
            {
                values[name] = "";
                continue;
            }

            try
            {
                values[name] = Convert.ToString(property.Value, CultureInfo.InvariantCulture) ?? "";
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"cannot read {name}: {ex.Message}", ex);
            }
        }

        // A part's finish is its active appearance (the top drop-down); the custom Finish iProperty
        // is not fed by that drop-down. An assembly has no active appearance, so it keeps the property.
        if (document is PartDocument part)
        {
            values["Finish"] = AppearanceName(part);
        }

        return values;
    }

    private static string AppearanceName(PartDocument part)
    {
        try
        {
            var asset = part.ActiveAppearance;
            if (asset == null)
            {
                return "";
            }

            return string.IsNullOrWhiteSpace(asset.DisplayName) ? asset.Name : asset.DisplayName;
        }
        catch
        {
            return "";
        }
    }

    private static Property? FindProperty(Document document, string logicalName)
    {
        var propertyName = RealName(logicalName);
        var sets = document.PropertySets;
        for (var s = 1; s <= sets.Count; s++)
        {
            var set = sets[s];
            for (var p = 1; p <= set.Count; p++)
            {
                var property = set[p];
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    return property;
                }
            }
        }

        return null;
    }

    private static void SetProperty(Document document, string logicalName, string value)
    {
        var property = FindProperty(document, logicalName);
        if (property != null)
        {
            property.Value = value;
            return;
        }

        // PropertySet.Add is (PropValue, Name, PropId): the value comes first. Document Type and Finish
        // are custom, so a model made before the template fix gets the property created here.
        document.PropertySets["User Defined Properties"].Add(PropValue: value, Name: RealName(logicalName));
    }

    private static string LogLine(Outcome outcome)
    {
        if (outcome.Error != null)
        {
            return $"Clean up: {outcome.Name}: FAILED — {outcome.Error}";
        }

        var writes = outcome.Actions.Count(action => action.Write);
        var notes = outcome.Actions.Count(action => !action.Write);
        return $"Clean up: {outcome.Name}: {writes} write(s), {notes} note(s)";
    }

    private static string RealName(string logicalName) =>
        string.Equals(logicalName, "Status", StringComparison.OrdinalIgnoreCase)
            ? UserStatusProperty
            : logicalName;

    private static string NameOf(Document document)
    {
        try
        {
            return document.DisplayName;
        }
        catch
        {
            return IOPath.GetFileName(document.FullFileName);
        }
    }

    private static string NameOf(ComponentOccurrence occurrence)
    {
        try
        {
            return occurrence.Name;
        }
        catch
        {
            return "?";
        }
    }

    private string WriteReport(IReadOnlyList<Outcome> outcomes)
    {
        var folder = IOPath.Combine(Settings.DefaultFolder, "reports");
        Directory.CreateDirectory(folder);
        var path = IOPath.Combine(folder, $"cleanup-{DateTime.Now:yyyyMMdd-HHmmss}.txt");

        var text = new StringBuilder();
        text.AppendLine("RCG Drawing Kit — Clean up properties");
        text.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  Inventor {_application.SoftwareVersion.DisplayName}");
        text.AppendLine();

        var changed = outcomes.Count(outcome => outcome.Error == null && outcome.Actions.Any(action => action.Write));
        var failed = outcomes.Count(outcome => outcome.Error != null);
        text.AppendLine($"{outcomes.Count} document(s): {changed} changed, {failed} failed, {outcomes.Count - changed - failed} already correct or with notes.");
        text.AppendLine();

        foreach (var outcome in outcomes)
        {
            text.AppendLine(outcome.Name);
            if (outcome.Error != null)
            {
                // Nothing was written: the transaction was aborted, so listing the planned writes would lie.
                text.AppendLine("  FAILED: " + outcome.Error);
                text.AppendLine();
                continue;
            }

            foreach (var action in outcome.Actions)
            {
                text.AppendLine(action.Write
                    ? $"  Write {action.Property} = {action.Value}  ({action.Reason})"
                    : $"  Leave {action.Property}: {action.Reason}");
            }

            if (outcome.Actions.Count == 0)
            {
                text.AppendLine("  Already correct.");
            }

            text.AppendLine();
        }

        IOFile.WriteAllText(path, text.ToString());
        return path;
    }

    private void Open(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _log.Write($"Clean up: report saved to {path} but could not be opened: {ex.Message}");
        }
    }

    private sealed record Outcome(string Name, IReadOnlyList<PropertyAction> Actions, string? Error);

    private sealed class InventorTransaction(Transaction transaction) : ITransaction
    {
        public void Commit() => transaction.End();

        public void Abort() => transaction.Abort();
    }
}
