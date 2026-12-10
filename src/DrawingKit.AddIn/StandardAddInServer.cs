using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using DrawingKit.Core;
using Inventor;

namespace DrawingKit.AddIn;

/// <summary>
/// The thin Inventor adapter: activation, the ribbon shell and the log. Every function lands as a
/// button on the Drawings panel, but the function logic belongs in DrawingKit.Core.
/// </summary>
// The GuidAttribute form takes the raw GUID; ClientId carries the braces Inventor expects.
[Guid("0c0bf01a-0649-49bd-881d-f36d44815be1")]
[ComVisible(true)]
public class StandardAddInServer : ApplicationAddInServer
{
    /// <summary>Must match ClassId and ClientId in RCG.DrawingKit.Inventor.addin.</summary>
    public const string ClientId = "{0c0bf01a-0649-49bd-881d-f36d44815be1}";

    private const string TabName = "RCG";
    private const string TabInternalName = "DrawingKitTab";
    private const string PanelName = "Drawings";
    private const string PanelInternalName = "DrawingKitDrawingsPanel";

    // The kit works on parts and assemblies, and F3 makes drawings. ZeroDoc keeps the tab visible
    // with nothing open, which is where a clean-profile install is checked.
    private static readonly string[] RibbonContexts = { "ZeroDoc", "Part", "Assembly", "Drawing" };

    private Application? _application;
    private Settings? _settings;
    private Log? _log;
    private ButtonDefinition? _logsButton;
    private ButtonDefinition? _cleanupButton;

    static StandardAddInServer()
    {
        // The 2026 interop references stdole. It ships with Inventor, not with the add-in (Microsoft's
        // stdole package is licensed for Visual Studio extensions only), so a load context that probes
        // the add-in folder alone gets it from Inventor's own Bin.
        var context = AssemblyLoadContext.GetLoadContext(typeof(StandardAddInServer).Assembly)
            ?? AssemblyLoadContext.Default;
        context.Resolving += (_, name) =>
        {
            if (!string.Equals(name.Name, "stdole", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var bin = System.IO.Path.GetDirectoryName(System.Environment.ProcessPath);
            var candidate = bin == null ? null : System.IO.Path.Combine(bin, "stdole.dll");
            return candidate != null && System.IO.File.Exists(candidate)
                ? context.LoadFromAssemblyPath(candidate)
                : null;
        };
    }

    public void Activate(ApplicationAddInSite addInSiteObject, bool firstTime)
    {
        _application = addInSiteObject.Application;

        var settings = LoadOrCreateSettings(out var settingsProblem);
        _settings = settings;
        _log = new Log(settings.LogFolder);
        _log.Write($"Activated (first time: {firstTime}) in Inventor {_application.SoftwareVersion.DisplayName}");
        if (settingsProblem != null)
        {
            _log.Write($"settings: {settingsProblem}");
        }

        AddRibbon();
    }

    public void Deactivate()
    {
        RemoveRibbon();
        _log?.Write("Deactivated");
        _application = null;
    }

    /// <summary>Reached only by the older dispatch path; logged so a routing change cannot look like a dead button.</summary>
    public void ExecuteCommand(int commandID)
    {
        _log?.Write($"ExecuteCommand called with commandID={commandID}; OnExecute did not fire");
    }

    public object Automation => null!;

    private static Settings LoadOrCreateSettings(out string? problem)
    {
        problem = null;
        Settings settings;
        try
        {
            settings = Settings.Load(Settings.DefaultPath);
        }
        catch (Exception ex)
        {
            // The add-in must load even with an unreadable settings file; the log names the reason.
            problem = ex.Message;
            return new Settings();
        }

        try
        {
            // Write the file back so keys added by a new build (the baseline) appear for the user to edit.
            settings.Save(Settings.DefaultPath);
        }
        catch (Exception ex)
        {
            problem = "settings could not be written: " + ex.Message;
        }

        return settings;
    }

    private void AddRibbon()
    {
        // A rebuild that lands while Inventor still holds the tab, or a re-activation in the same
        // session, trips a duplicate internal name — so clear it first.
        RemoveRibbon();

        // An empty panel is not rendered, so the shell carries controls from the start: the first
        // function (F1, Clean up properties) and the support button that opens the log folder.
        try
        {
            _cleanupButton = _application!.CommandManager.ControlDefinitions.AddButtonDefinition(
                "Clean up properties",
                "DrawingKitCleanupBtn",
                CommandTypesEnum.kQueryOnlyCmdType,
                ClientId,
                "Compare the model's properties with the template baseline and fix what follows a rule",
                "Writes Part Number, Project, Document Type, Status, Revision, Title, Description and Designer where a rule decides the value, and reports the Finish and Material values it refuses to touch.",
                Type.Missing,
                Type.Missing,
                ButtonDisplayEnum.kAlwaysDisplayText);
            _cleanupButton.OnExecute += OnCleanupExecute;
        }
        catch (Exception ex)
        {
            _log?.Write("Clean up button: " + ex.Message);
        }

        try
        {
            _logsButton = _application!.CommandManager.ControlDefinitions.AddButtonDefinition(
                "Logs",
                "DrawingKitLogsBtn",
                CommandTypesEnum.kQueryOnlyCmdType,
                ClientId,
                "Open the drawing kit's log folder",
                "Open the folder that holds the kit's log files",
                Type.Missing,
                Type.Missing,
                ButtonDisplayEnum.kAlwaysDisplayText);
            _logsButton.OnExecute += OnLogsExecute;
        }
        catch (Exception ex)
        {
            _log?.Write("Logs button: " + ex.Message);
        }

        foreach (var context in RibbonContexts)
        {
            try
            {
                var ribbon = _application!.UserInterfaceManager.Ribbons[context];
                var tab = ribbon.RibbonTabs.Add(TabName, TabInternalName, ClientId, "");
                var panel = tab.RibbonPanels.Add(PanelName, PanelInternalName, ClientId, "");
                if (_cleanupButton != null)
                {
                    panel.CommandControls.AddButton(_cleanupButton, false);
                }

                if (_logsButton != null)
                {
                    panel.CommandControls.AddButton(_logsButton, false);
                }
            }
            catch (Exception ex)
            {
                _log?.Write($"ribbon {context}: {ex.Message}");
            }
        }
    }

    private void OnCleanupExecute(NameValueMap context)
    {
        try
        {
            new CleanupCommand(_application!, _settings!, _log!).Run();
        }
        catch (Exception ex)
        {
            _log?.Write("Clean up: " + ex.Message);
            Dialogs.Info("The clean-up stopped: " + ex.Message, "RCG: Clean up properties");
        }
    }

    private void OnLogsExecute(NameValueMap context)
    {
        try
        {
            var folder = _settings?.LogFolder ?? new Settings().LogFolder;
            System.IO.Directory.CreateDirectory(folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true,
            });
            _log?.Write($"Logs button: opened {folder}");
        }
        catch (Exception ex)
        {
            _log?.Write("Logs button: " + ex.Message);
        }
    }

    private void RemoveRibbon()
    {
        if (_application != null)
        {
            foreach (var context in RibbonContexts)
            {
                try
                {
                    _application.UserInterfaceManager.Ribbons[context].RibbonTabs[TabInternalName].Delete();
                }
                catch
                {
                    // No tab from a previous activation: the normal case on first run.
                }
            }
        }

        if (_cleanupButton != null)
        {
            _cleanupButton.OnExecute -= OnCleanupExecute;
            try
            {
                _cleanupButton.Delete();
            }
            catch
            {
                // The tabs already took the control with them.
            }

            _cleanupButton = null;
        }

        if (_logsButton != null)
        {
            _logsButton.OnExecute -= OnLogsExecute;
            try
            {
                _logsButton.Delete();
            }
            catch
            {
                // The tabs already took the control with them.
            }

            _logsButton = null;
        }
    }
}
