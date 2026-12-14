#if VS_LATEST
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Editor;

namespace ClaudiaIDE.WallpaperEngine
{
    // Only background brushes change. Text, selection adornments, input controls
    // and the shell's command bars retain their normal rendering and hit testing.
    internal sealed class ToolWindowTransparency : IDisposable
    {
        private readonly Panel root;
        private readonly FrameworkElement wallpaper;
        private readonly BackgroundOverrides backgrounds = new BackgroundOverrides();
        private readonly Dictionary<IWpfTextView, Brush> editors = new Dictionary<IWpfTextView, Brush>();

        public ToolWindowTransparency(Panel root, FrameworkElement wallpaper)
        {
            this.root = root;
            this.wallpaper = wallpaper;
        }

        public void Refresh()
        {
            List<IWpfTextView> closed = null;
            foreach (var view in editors.Keys)
                if (view.IsClosed || !view.VisualElement.IsDescendantOf(root)) (closed ??= new List<IWpfTextView>()).Add(view);
            if (closed != null)
                foreach (var view in closed) RestoreEditor(view);
            Walk(root);
            backgrounds.RestoreUnvisited();
        }

        public void ClearEditor(IWpfTextView view)
        {
            // Popup previews inherit the main Window through the logical tree,
            // but are outside this wallpaper's visual tree. Clearing them here
            // would make Refresh restore them and requeue forever at DataBind.
            if (view.IsClosed || !view.VisualElement.IsDescendantOf(root) || view.Background == Brushes.Transparent) return;
            editors[view] = view.Background;
            view.Background = Brushes.Transparent;
        }

        public void RestoreEditor(IWpfTextView view)
        {
            if (!editors.TryGetValue(view, out var brush)) return;
            if (!view.IsClosed && view.Background == Brushes.Transparent) view.Background = brush;
            editors.Remove(view);
        }

        private void Walk(DependencyObject item)
        {
            if (item == wallpaper || item is TextBlock || item is ButtonBase || item is TextBoxBase
                || item is ComboBox || item is MenuBase || item is MenuItem || item is ToolBar
                || item is StatusBar || item is TabItem || item is Thumb) return;
            if (item is TreeViewItem tree && (tree.IsSelected || tree.IsMouseOver))
            {
                // A selected expanded node also owns its child rows. Keep the
                // header's highlight, but continue clearing ordinary children.
                WalkNestedItems(tree);
                return;
            }
            if ((item is ListBoxItem row && (row.IsSelected || row.IsMouseOver))
                || (item is DataGridRow gridRow && (gridRow.IsSelected || gridRow.IsMouseOver))
                || (item is DataGridCell cell && (cell.IsSelected || cell.IsEditing || cell.IsMouseOver))) return;
            if (item != root) backgrounds.Clear(item);
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++) Walk(VisualTreeHelper.GetChild(item, i));
        }

        private void WalkNestedItems(DependencyObject item)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(item); i++)
            {
                var child = VisualTreeHelper.GetChild(item, i);
                if (child is ItemsPresenter || child is TreeViewItem) Walk(child);
                else WalkNestedItems(child);
            }
        }

        public void Dispose()
        {
            backgrounds.Dispose();
            foreach (var view in new List<IWpfTextView>(editors.Keys)) RestoreEditor(view);
        }
    }
}
#endif
