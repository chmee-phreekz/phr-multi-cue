using System;
using System.IO;
using PhrMultiCue.Models;

namespace PhrMultiCue.Helpers;

/// <summary>
/// Dateien, die in der EXE stecken, die mpv aber von der Festplatte liest. Liegt eine Datei gleichen Namens neben der EXE,
/// gilt diese, sonst wird die mitgelieferte in den Datenordner geschrieben.
/// </summary>
internal static class BundledFiles
{
    private static readonly Lazy<string> Removed = new(() => Find("Assets", "File-removed.png"));
    private static readonly Lazy<string> Clip = new(() => Find("TestMedia", "Sync-Test_1080p50_20s.mp4"));

    public static string RemovedImage => Removed.Value;
    public static string SyncClip => Clip.Value;

    private static string Find(string folder, string name)
    {
        var own = Path.Combine(AppContext.BaseDirectory, folder, name);
        if (File.Exists(own)) return own;

        var file = Path.Combine(AppPaths.Dir, "bundled", name);
        try
        {
            using var source = typeof(BundledFiles).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException("Resource missing: " + name);
            // Nach einem Update kann eine andere Fassung in der EXE stecken
            if (new FileInfo(file) is { Exists: true } old && old.Length == source.Length) return file;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var tmp = file + ".tmp";
            using (var target = File.Create(tmp)) source.CopyTo(target);
            File.Move(tmp, file, overwrite: true);
        }
        catch (Exception ex) { AppPaths.Log($"{name}: {ex.Message}"); }
        return file;
    }
}
