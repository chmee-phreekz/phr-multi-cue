using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PhrMultiCue.Models;

namespace PhrMultiCue;

// Klicken und Ziehen in der Medienliste. Die gezogene Zeile wandert sofort mit; Esc bringt sie zurück.
public sealed partial class MainWindow
{
    private MediaItem? _dragItem;
    private Point _dragStart;
    private int _dragFrom;
    private bool _listDragging;   // der Watchfolder ändert die Liste solange nicht
    private DispatcherTimer? _dragScroll;

    private void MediaList_MouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragItem = null;
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(MediaList, source) is not ListBoxItem row || row.DataContext is not MediaItem it) return;

        for (DependencyObject? d = source; d != null && d != row; d = VisualTreeHelper.GetParent(d))
        {
            if (d is TextBox box)
            {
                // Der erste Klick markiert den ganzen Wert, siehe Cell_GotFocus
                if (!box.IsKeyboardFocusWithin) { box.Focus(); e.Handled = true; }
                return;
            }
            if (d is ButtonBase or Slider) return;
        }

        // Selbst auswählen: Die ListBox würde beim Ziehen sonst jede überfahrene Zeile wählen
        e.Handled = true;
        MediaList.SelectedItem = it;
        row.Focus();
        _dragItem = it;
        _dragStart = e.GetPosition(ListArea);
    }

    private void ListArea_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragItem == null || _view == null) return;
        if (e.LeftButton != MouseButtonState.Pressed) { DropDragged(); return; }
        if (!_listDragging)
        {
            if (Math.Abs(e.GetPosition(ListArea).Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance * 1.5) return;
            _dragFrom = _view.Items.IndexOf(_dragItem);
            if (_dragFrom < 0 || !ListArea.CaptureMouse()) { _dragItem = null; return; }
            _listDragging = true;
            ListArea.Cursor = Cursors.SizeNS;
            _dragScroll ??= new DispatcherTimer(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => ScrollWhileDragging(), Dispatcher);
            _dragScroll.Start();
        }
        MoveDragged();
    }

    private void ListArea_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_listDragging) e.Handled = true;
        DropDragged();
    }

    private void ListArea_LostCapture(object sender, MouseEventArgs e)
    {
        if (e.OriginalSource == ListArea) EndReorder(keep: true);
    }

    /// <summary>
    /// Losgelassen: Unter Last fasst Windows Mausbewegungen zusammen, die letzte kommt dann erst mit dem Loslassen an.
    /// Deshalb die Zeile noch an die endgültige Stelle setzen.
    /// </summary>
    private void DropDragged()
    {
        if (_listDragging)
        {
            MediaList.UpdateLayout();
            MoveDragged();
        }
        EndReorder(keep: true);
    }

    private void MoveDragged()
    {
        var items = _view!.Items;
        int from = items.IndexOf(_dragItem!);
        if (from < 0) { EndReorder(keep: true); return; }

        double y = Mouse.GetPosition(MediaList).Y;
        for (int i = 0; i < items.Count; i++)
        {
            if (MediaList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem { IsVisible: true } row) continue;
            double top = row.TranslatePoint(new Point(), MediaList).Y;
            bool last = i == items.Count - 1;
            if ((y < top && i > 0) || (y >= top + row.ActualHeight + 2 && !last)) continue;
            if (i != from) items.Move(from, i);
            return;
        }
    }

    /// <summary>Nahe am Rand läuft die Liste weiter, solange die Maustaste gedrückt ist.</summary>
    private void ScrollWhileDragging()
    {
        if (!_listDragging || MediaList.Template.FindName("Scroller", MediaList) is not ScrollViewer scroller) return;
        const double edge = 28;
        double y = Mouse.GetPosition(MediaList).Y;
        double step = y < edge ? y - edge : y > MediaList.ActualHeight - edge ? y - (MediaList.ActualHeight - edge) : 0;
        if (step == 0) return;
        scroller.ScrollToVerticalOffset(scroller.VerticalOffset + Math.Clamp(step / 2, -20, 20));
        MediaList.UpdateLayout();
        MoveDragged();
    }

    private void EndReorder(bool keep)
    {
        var it = _dragItem;
        _dragItem = null;
        if (!_listDragging) return;
        _listDragging = false;
        _dragScroll?.Stop();
        ListArea.Cursor = null;
        ListArea.ReleaseMouseCapture();
        SetHovered(null);

        var items = _view?.Items;
        if (items == null || it == null) return;
        int now = items.IndexOf(it);
        if (now < 0) return;
        if (!keep && now != _dragFrom && _dragFrom < items.Count) items.Move(now, _dragFrom);
        if (!ReferenceEquals(MediaList.SelectedItem, it)) MediaList.SelectedItem = it;
        MediaList.UpdateLayout();
        (MediaList.ItemContainerGenerator.ContainerFromItem(it) as ListBoxItem)?.Focus();
        SavePlaylist(_view);
    }
}
