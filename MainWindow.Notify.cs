using System;
using System.Collections.Generic;
using PhrMultiCue.Helpers;
using PhrMultiCue.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;

namespace PhrMultiCue;

// Kurze Meldungen über der Liste. Sie verdecken nie die Monitore, denn diese liegen als native Fenster darüber.
public sealed partial class MainWindow
{
    private DispatcherQueueTimer? _toastTimer;
    private readonly Stack<Action> _undo = new();   // je Entfernen ein Schritt, auch über Strg+Z
    private bool _toastOffersUndo;

    /// <param name="sticky">Bleibt bis zur nächsten Meldung, z. B. während des Einlesens.</param>
    private void Notify(string text, bool sticky = false, bool offerUndo = false)
    {
        if (_closed || string.IsNullOrEmpty(text)) return;
        CancelAskRemove();
        _toastOffersUndo = offerUndo;
        ToastText.Text = text;
        ToastBtn.Content = Loc.T("Undo", "Rückgängig");
        ToastBtn.Visibility = offerUndo ? Visibility.Visible : Visibility.Collapsed;
        Toast.Visibility = Visibility.Visible;
        FrameworkElementAutomationPeer.FromElement(ToastText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

        if (_toastTimer == null)
        {
            _toastTimer = DispatcherQueue.CreateTimer();
            _toastTimer.IsRepeating = false;
            _toastTimer.Tick += (_, _) => HideToast();
        }
        _toastTimer.Stop();
        if (sticky) return;
        // Lange Texte (Fehler mit Pfad) bleiben länger lesbar
        _toastTimer.Interval = TimeSpan.FromSeconds(Math.Clamp(text.Length / 12.0, 5, 12));
        _toastTimer.Start();
    }

    /// <summary>Beiläufiges (Watchfolder: hinzugefügt, aktualisiert): verdrängt kein angebotenes "Rückgängig".</summary>
    private void NotifyMinor(string text)
    {
        if (!_toastOffersUndo) Notify(text);
    }

    private void HideToast()
    {
        CancelAskRemove();
        _toastOffersUndo = false;
        Toast.Visibility = Visibility.Collapsed;
    }

    private void ToastBtn_Click(object sender, RoutedEventArgs e) => Undo();

    private void Undo()
    {
        if (!_undo.TryPop(out var undo)) return;
        HideToast();
        undo();
    }

    // ------------------------------------------------------------------ Entfernen mit Rückfrage auf Sendung

    private MediaItem? _askRemove;

    private void CancelAskRemove()
    {
        if (_askRemove != null) _askRemove.AskRemove = false;
        _askRemove = null;
    }
}
