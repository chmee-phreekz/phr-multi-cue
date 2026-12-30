using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PhrMultiCue.Helpers;

namespace PhrMultiCue.Native;

/// <summary>
/// Natives Kindfenster als Teil des Layouts; mpv rendert per wid hinein. WPF führt Lage, Größe und Sichtbarkeit nach.
/// Das Handle entsteht, sobald das Element in einem angezeigten Fenster hängt.
/// </summary>
internal sealed class NativeHost : HwndHost
{
    protected override HandleRef BuildWindowCore(HandleRef parent)
    {
        var handle = Win32.CreateWindowEx(0, "Static", "",
            Win32.WS_CHILD | Win32.WS_CLIPCHILDREN | Win32.WS_CLIPSIBLINGS | Win32.SS_BLACKRECT,
            0, 0, 16, 16, parent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (handle == IntPtr.Zero)
            throw new InvalidOperationException(Loc.T("The native video window could not be created.", "Natives Videofenster konnte nicht erstellt werden."));
        return new HandleRef(this, handle);
    }

    protected override void DestroyWindowCore(HandleRef window) => Win32.DestroyWindow(window.Handle);

    protected override void OnWindowPositionChanged(Rect bounds)
    {
        base.OnWindowPositionChanged(bounds);

        // mpv-Fenster (Kind des Hosts) auf die neue Größe ziehen; die Werte sind physische Pixel
        var host = Handle;
        int w = (int)Math.Round(bounds.Width), h = (int)Math.Round(bounds.Height);
        if (host == IntPtr.Zero || w < 2 || h < 2) return;
        Win32.EnumChildProc proc = (child, _) =>
        {
            if (Win32.GetParent(child) == host) Win32.MoveWindow(child, 0, 0, w, h, true);
            return true;
        };
        Win32.EnumChildWindows(host, proc, IntPtr.Zero);
        GC.KeepAlive(proc);
    }

    /// <summary>Hidden statt Collapsed: das Fenster behält seine Größe.</summary>
    public void SetVisible(bool visible) => Visibility = visible ? Visibility.Visible : Visibility.Hidden;
}
