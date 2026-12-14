#if VS_LATEST
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualStudio.Text.Editor;

namespace ClaudiaIDE.WallpaperEngine
{
    // One non-interactive player behind the entire editor pane, including its
    // left gutter. It lives outside the text view's clipping/scrolling surface.
    internal sealed class WallpaperSurface : IDisposable
    {
        private readonly FrameworkElement browser;
        private readonly FrameworkElement text;
        private readonly IWpfTextView view;
        private Brush textBackground;
        private readonly FrameworkElement gutter;
        private readonly BackgroundOverrides backgrounds = new BackgroundOverrides();
        public Panel Root { get; }

        public WallpaperSurface(Panel root, IWpfTextView view, FrameworkElement gutter, FrameworkElement browser)
        {
            Root = root; this.view = view; this.text = view.VisualElement;
            this.gutter = gutter; this.browser = browser;
            browser.IsHitTestVisible = false; browser.Focusable = false;
            Panel.SetZIndex(browser, int.MinValue);
            if (root is Grid grid)
            {
                Grid.SetRowSpan(browser, Math.Max(1, grid.RowDefinitions.Count));
                Grid.SetColumnSpan(browser, Math.Max(1, grid.ColumnDefinitions.Count));
            }
            root.Children.Insert(0, browser);
            root.SizeChanged += OnSizeChanged;
            Resize();
        }

        public void Resize()
        {
            browser.Width = Math.Max(1, Root.ActualWidth);
            browser.Height = Math.Max(1, Root.ActualHeight);
            Canvas.SetLeft(browser, 0); Canvas.SetTop(browser, 0);
            // The editor's drawing background is a public view property, not
            // necessarily a Background DP on its FrameworkElement.
            var brush = view.Background;
            if (brush != Brushes.Transparent) textBackground = brush;
            ClearPath(text);
            if (view.Background != Brushes.Transparent) view.Background = Brushes.Transparent;
            if (gutter != null)
            {
                ClearPath(gutter);
                ClearGutterChildren(gutter);
            }
            backgrounds.RestoreUnvisited();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Resize();

        private void ClearPath(DependencyObject item)
        {
            for (; item != null && item != Root; item = VisualTreeHelper.GetParent(item))
                if (!(item is TextBlock)) backgrounds.Clear(item);
        }

        private void ClearGutterChildren(DependencyObject parent)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var item = VisualTreeHelper.GetChild(parent, i);
                if (item == text || item == browser) continue;
                if (!(item is TextBlock)) backgrounds.Clear(item);
                ClearGutterChildren(item);
            }
        }

        public void Dispose()
        {
            Root.SizeChanged -= OnSizeChanged;
            Root.Children.Remove(browser);
            backgrounds.Dispose();
            if (view.Background == Brushes.Transparent && textBackground != null) view.Background = textBackground;
        }
    }
}
#endif
