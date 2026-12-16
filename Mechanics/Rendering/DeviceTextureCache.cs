using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Generated textures that never change (masks, pips, discs), made once per GraphicsDevice and key and kept for the
    /// whole session, so world restarts reuse them instead of rebuilding (and leaking) a copy each time. Never dispose
    /// a texture taken from here. The factory must be pure: same key, same pixels.
    /// </summary>
    public static class DeviceTextureCache
    {
        private static readonly ConditionalWeakTable<GraphicsDevice, Dictionary<string, Texture2D>> Caches = new ConditionalWeakTable<GraphicsDevice, Dictionary<string, Texture2D>>();
        private static readonly object Gate = new object();

        public static Texture2D Get(GraphicsDevice device, string key, Func<GraphicsDevice, Texture2D> create)
        {
            lock (Gate)
            {
                var cache = Caches.GetOrCreateValue(device);
                if (cache.TryGetValue(key, out var texture) && !texture.IsDisposed) return texture;
                texture = create(device);
                cache[key] = texture;
                return texture;
            }
        }
    }
}
