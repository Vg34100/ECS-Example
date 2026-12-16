using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Dev/playtest measurement: counts the live (created, not disposed) GPU objects of a GraphicsDevice by type
    /// (Texture2D, RenderTarget2D, SpriteBatch, effects, buffers). MonoGame keeps a weak list of every
    /// GraphicsResource it creates; this reads it by reflection, so it costs nothing until called.
    /// With <c>collectFirst</c> the GC runs first, so objects nobody references any more drop out and what is left
    /// is what is really kept alive (a leak if it grows with every world restart).
    /// </summary>
    public static class GraphicsResourceCensus
    {
        private static readonly FieldInfo ResourcesField =
            typeof(GraphicsDevice).GetField("_resources", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo LockField =
            typeof(GraphicsDevice).GetField("_resourcesLock", BindingFlags.Instance | BindingFlags.NonPublic);

        public static bool Available => ResourcesField != null;

        /// <summary>Live resources by type name, or an empty map if this MonoGame build has no resource list.</summary>
        public static SortedDictionary<string, int> Count(GraphicsDevice device, bool collectFirst)
        {
            var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            if (device == null || ResourcesField == null) return counts;
            if (collectFirst)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
            if (ResourcesField.GetValue(device) is not IList list) return counts;
            object gate = LockField?.GetValue(device) ?? list;
            lock (gate)
            {
                foreach (var item in list)
                {
                    if (item is not WeakReference weak || weak.Target is not GraphicsResource resource || resource.IsDisposed) continue;
                    string name = resource.GetType().Name;
                    counts[name] = counts.TryGetValue(name, out int n) ? n + 1 : 1;
                }
            }
            return counts;
        }

        /// <summary>One line: "total=N Texture2D=a RenderTarget2D=b SpriteBatch=c ...".</summary>
        public static string Format(SortedDictionary<string, int> counts)
            => $"total={counts.Values.Sum()} " + string.Join(" ", counts.Select(kv => $"{kv.Key}={kv.Value}"));
    }
}
