using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MultiNetScanner.Services;

/// <summary>
/// The light new-device doorbell: when a scan finds devices never seen before and the app isn't in front, flash the
/// taskbar button and play one soft chime. Nothing pops up, nothing steals focus.
/// </summary>
public static class Doorbell
{
    public static void Ring(int newDevices)
    {
        if (newDevices <= 0 || Application.Current?.MainWindow is not { } w || w.IsActive) return;
        SystemSounds.Asterisk.Play();
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == 0) return;
        var info = new FLASHWINFO { cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(), hwnd = hwnd, dwFlags = FLASHW_TRAY | FLASHW_TIMERNOFG, uCount = 3 };
        FlashWindowEx(ref info);
    }

    private const uint FLASHW_TRAY = 2, FLASHW_TIMERNOFG = 12;

    [StructLayout(LayoutKind.Sequential)]
    private struct FLASHWINFO { public uint cbSize; public nint hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

    [DllImport("user32.dll")] private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
}
