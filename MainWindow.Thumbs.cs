using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PhrMultiCue.Helpers;
using PhrMultiCue.Models;

namespace PhrMultiCue;

// Vorschaubilder der Listen: eines nach dem anderen, damit sie die Wiedergabe nicht stören
public sealed partial class MainWindow
{
    private readonly Queue<MediaItem> _thumbQueue = new();
    private readonly HashSet<MediaItem> _thumbAsked = new();
    private bool _thumbsRunning;

    private void QueueThumbs(IEnumerable<MediaItem> items)
    {
        foreach (var it in items)
            if (it.HasVideo && !it.IsMissing && !it.IsBusy && _thumbAsked.Add(it)) _thumbQueue.Enqueue(it);
        if (!_thumbsRunning && _thumbQueue.Count > 0) _ = ThumbLoop();
    }

    /// <summary>Die Datei wurde ersetzt oder ist wieder da.</summary>
    private void RefreshThumb(MediaItem it)
    {
        _thumbAsked.Remove(it);
        QueueThumbs(new[] { it });
    }

    private async Task ThumbLoop()
    {
        _thumbsRunning = true;
        try
        {
            while (!_closed && _thumbQueue.TryDequeue(out var it))
            {
                try { it.Thumb = await Thumbnails.LoadAsync(it.Path); }
                catch (Exception ex) { AppPaths.Log($"Vorschaubild {it.Name}: {ex.Message}"); }
            }
        }
        finally { _thumbsRunning = false; }
    }
}
