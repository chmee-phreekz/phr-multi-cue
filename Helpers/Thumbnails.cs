using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace PhrMultiCue.Helpers;

/// <summary>Kleine Vorschaubilder für die Liste, wie sie der Explorer zeigt. mpv ist daran nicht beteiligt.</summary>
internal static class Thumbnails
{
    /// <summary>null, wenn Windows für diese Datei kein Bild liefert, sondern nur ein Symbol. Muss auf dem UI-Thread laufen.</summary>
    public static async Task<ImageSource?> LoadAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        using var thumb = await file.GetThumbnailAsync(ThumbnailMode.VideosView, 128);
        if (thumb == null || thumb.Size == 0 || thumb.Type != ThumbnailType.Image) return null;
        var image = new BitmapImage();
        await image.SetSourceAsync(thumb);
        return image;
    }
}
