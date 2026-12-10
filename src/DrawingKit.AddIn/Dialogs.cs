using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DrawingKit.AddIn;

/// <summary>
/// The two dialogs the kit needs, straight from user32: a WinForms reference would ask Inventor's
/// .NET host for the Windows Desktop runtime, which a clean Inventor install does not have.
/// </summary>
internal static class Dialogs
{
    private const uint YesNo = 0x4;
    private const uint Question = 0x20;
    private const uint Warning = 0x30;
    private const int Yes = 6;

    public static bool AskYesNo(string text, string caption) =>
        MessageBox(Owner, text, caption, YesNo | Question) == Yes;

    public static void Info(string text, string caption) =>
        MessageBox(Owner, text, caption, Warning);

    private static IntPtr Owner => Process.GetCurrentProcess().MainWindowHandle;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr window, string text, string caption, uint type);
}
