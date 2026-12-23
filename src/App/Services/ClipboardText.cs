using System.Runtime.InteropServices;
using System.Windows;
namespace MultiNetScanner.Services;

/// <summary>Puts text on the clipboard, retrying while another program (a clipboard manager, a remote desktop
/// session) has it open. WPF's own call fails at once with CLIPBRD_E_CANT_OPEN in that case.</summary>
public static class ClipboardText
{
    public static bool Set(string text)
    {
        for (int i = 0; i < 10; i++)
        {
            try { Clipboard.SetDataObject(text, true); return true; }
            catch (COMException) { Thread.Sleep(50); }
            catch (ExternalException) { Thread.Sleep(50); }
        }
        return false;
    }
}
