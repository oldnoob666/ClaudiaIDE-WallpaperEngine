#if VS_LATEST
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ClaudiaIDE.WallpaperEngine
{
    // A refresh visits only the controls that should stay transparent. Restore
    // everything else once, including detached controls and newly selected rows.
    internal sealed class BackgroundOverrides : IDisposable
    {
        private sealed class Background
        {
            public DependencyProperty Property;
            public object Local;
            public BindingBase Binding;
            public bool Visited;
        }

        private static readonly ConcurrentDictionary<Type, DependencyProperty> Properties = new ConcurrentDictionary<Type, DependencyProperty>();
        private readonly Dictionary<DependencyObject, Background> originals = new Dictionary<DependencyObject, Background>();
        private readonly List<DependencyObject> removed = new List<DependencyObject>();

        private static DependencyProperty FindProperty(Type type)
        {
            var field = type.GetField("BackgroundProperty", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            var property = field?.GetValue(null) as DependencyProperty;
            return property?.PropertyType == typeof(Brush) ? property : null;
        }

        public void Clear(DependencyObject element)
        {
            originals.TryGetValue(element, out var saved);
            var property = saved?.Property ?? Properties.GetOrAdd(element.GetType(), FindProperty);
            if (property == null) return;
            // A null background is already clear and lets mouse hits through.
            // Painting it Transparent would turn an adornment into a hit target.
            if (!(element.GetValue(property) is Brush brush)) return;
            if (saved != null) saved.Visited = true;
            if (brush == Brushes.Transparent) return;

            // The theme or binding may have changed since the previous pass.
            originals[element] = new Background
            {
                Property = property,
                Local = element.ReadLocalValue(property),
                Binding = BindingOperations.GetBindingBase(element, property),
                Visited = true
            };
            element.SetCurrentValue(property, Brushes.Transparent);
        }

        public void RestoreUnvisited()
        {
            foreach (var pair in originals)
            {
                if (!pair.Value.Visited) removed.Add(pair.Key);
                else pair.Value.Visited = false;
            }
            foreach (var element in removed)
            {
                Restore(element, originals[element]);
                originals.Remove(element);
            }
            removed.Clear();
        }

        private static void Restore(DependencyObject element, Background saved)
        {
            // The owner can replace our override with its own transparent binding.
            if (element.GetValue(saved.Property) != Brushes.Transparent
                || !DependencyPropertyHelper.GetValueSource(element, saved.Property).IsCurrent) return;
            if (saved.Binding != null) BindingOperations.SetBinding(element, saved.Property, saved.Binding);
            else if (saved.Local == DependencyProperty.UnsetValue) element.ClearValue(saved.Property);
            // Reapply the resource expression so it resolves against today's theme.
            else element.SetValue(saved.Property, saved.Local);
        }

        public void Dispose()
        {
            foreach (var pair in originals) Restore(pair.Key, pair.Value);
            originals.Clear();
            removed.Clear();
        }
    }
}
#endif
