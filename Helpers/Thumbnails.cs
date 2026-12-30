using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PhrMultiCue.Helpers;

/// <summary>Kleine Vorschaubilder für die Liste, wie sie der Explorer zeigt. mpv ist daran nicht beteiligt.</summary>
internal static class Thumbnails
{
    private const int Size = 128;
    private const int BiggerSizeOk = 0x1, ThumbnailOnly = 0x8;

    /// <summary>null, wenn Windows für diese Datei kein Bild liefert, sondern nur ein Symbol.</summary>
    public static Task<ImageSource?> LoadAsync(string path)
    {
        // Eigener STA-Thread: viele Bildgeber der Shell setzen ihn voraus
        var done = new TaskCompletionSource<ImageSource?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { done.SetResult(Load(path)); }
            catch (Exception ex) { done.SetException(ex); }
        }) { IsBackground = true, Name = "Thumbnail" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    private static ImageSource? Load(string path)
    {
        var id = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref id, out var factory) < 0 || factory == null) return null;
        IntPtr bitmap = IntPtr.Zero;
        try
        {
            if (factory.GetImage(new SIZE { cx = Size, cy = Size }, BiggerSizeOk | ThumbnailOnly, out bitmap) < 0 || bitmap == IntPtr.Zero) return null;
            var image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();   // für den UI-Thread
            return image;
        }
        finally
        {
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            Marshal.ReleaseComObject(factory);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE { public int cx, cy; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
