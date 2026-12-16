using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// PROTOTYPE REWRITE, drawn after the world: allies as a cyan outline of their shape round a dark core (enemies are
    /// solid colour), with life pips underneath; the channel as one straight link and a segmented ring round the target
    /// that lights segment by segment (plus the rewrite slots in use); the nearest rewritable enemy in range gets a faint
    /// ring and a small key prompt (the REWRITE key or pad button, for the device in use); a ring when a rewrite lands
    /// and a shatter (the outline's edges flying apart) when an ally breaks down. Outlines and straight lines only.
    /// </summary>
    public class ArenaRewritePresentationSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own GPU objects (masks and the white pixel are shared).</summary>
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private readonly Microsoft.Xna.Framework.Content.ContentManager _content;
        private SpriteFont _font;
        private bool _fontTried;

        public ArenaRewritePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Microsoft.Xna.Framework.Content.ContentManager content = null)
        {
            _cameraSystem = cameraSystem;
            _content = content;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
        }

        public void Update(World world, float deltaTime) => Tick(world, deltaTime);

        internal static void Tick(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaRewriteBurstComponent>().ToList())
            {
                var burst = world.GetComponent<ArenaRewriteBurstComponent>(entity);
                burst.Time += deltaTime;
                if (burst.Time >= burst.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, burst);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool any = world.Query<ArenaRewrittenComponent>().Any() || world.Query<ArenaRewriteBurstComponent>().Any() || world.Query<ChannelComponent>().Any() ||
                       world.Query<ArenaHeldShapeComponent>().Any() || world.Query<RewritableComponent>().Any() || world.Query<RewrittenObjectComponent>().Any() ||
                       world.Query<RewriteCasterComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            // A rewritten Sweeper lane is redrawn in your colour over the red one (the world draws every lane red).
            foreach (var emitter in world.Query<LinkedBeamComponent, ArenaRewrittenComponent>())
            {
                if (!LinkedBeamSystem.TryGetEnds(world, emitter, out Vector2 a, out Vector2 b)) continue;
                var beam = world.GetComponent<LinkedBeamComponent>(emitter);
                float strength = beam.IsLive ? 1f : MathHelper.Lerp(.25f, .8f, beam.WarmupProgress);
                DrawLine(a, b, ArenaRewriteTuning.AllyCore, beam.HalfWidth * 2f + 5f);
                DrawLine(a, b, ArenaRewriteTuning.AllyColor * (.85f * strength), beam.IsLive ? beam.HalfWidth * 2f - 3f : 2f);
                if (beam.IsLive) DrawLine(a, b, Color.White * .8f, 1.2f);
            }

            DrawStoryObjects(world, steady);
            foreach (var ally in world.Query<ArenaRewrittenComponent, PositionComponent, ArenaVisualComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(ally, out var stats) && stats.IsDead) continue;
                var rewritten = world.GetComponent<ArenaRewrittenComponent>(ally);
                var visual = world.GetComponent<ArenaVisualComponent>(ally);
                Vector2 center = world.GetComponent<PositionComponent>(ally).Value + visual.BaseSize * .5f;
                // The first moment after the rewrite: the outline fades in from the enemy's colour.
                float settle = Math.Clamp(rewritten.Age / .35f, 0f, 1f);
                Color outline = Color.Lerp(rewritten.EnemyColor, ArenaRewriteTuning.AllyColor, settle);
                DrawOutline(center, visual.DisplaySize, visual.Rotation, visual.Glyph, outline, 2f);
                // Life pips: what is left before it wears out.
                float life = stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 0f;
                int lit = (int)MathF.Ceiling(life * ArenaRewriteTuning.LifePips - 1e-3f);
                float pipY = center.Y + visual.BaseSize.Y * .5f + 7f;
                const float pipWidth = 5f, pipGap = 2f;
                float left = center.X - (ArenaRewriteTuning.LifePips * (pipWidth + pipGap) - pipGap) * .5f;
                for (int i = 0; i < ArenaRewriteTuning.LifePips; i++)
                {
                    Vector2 a = new Vector2(left + i * (pipWidth + pipGap), pipY);
                    DrawLine(a, a + new Vector2(pipWidth, 0f), ArenaRewriteTuning.AllyColor * (i < lit ? .85f : .18f), 2f);
                }
            }

            foreach (var player in world.Query<PlayerComponent, ChannelComponent, PositionComponent>())
            {
                var channel = world.GetComponent<ChannelComponent>(player);
                Vector2 self = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value);
                if (channel.IsChanneling)
                {
                    var target = EntityLookup.Find(world, channel.TargetId);
                    if (target == null || !world.HasComponent<PositionComponent>(target)) continue;
                    Vector2 center = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                    float radius = Radius(world, target) + ArenaRewriteTuning.ChannelRingRadiusPad;
                    Vector2 toTarget = center - self;
                    if (toTarget.LengthSquared() > radius * radius)
                    {
                        Vector2 dir = Vector2.Normalize(toTarget);
                        DrawLine(self + dir * 18f, center - dir * radius, ArenaRewriteTuning.AllyColor * .55f, 1.5f);
                    }
                    int segments = ArenaRewriteTuning.ChannelSegments;
                    int done = (int)MathF.Floor(channel.Fraction * segments + 1e-4f);
                    for (int i = 0; i < segments; i++)
                    {
                        bool on = i < done;
                        // The segment filling now pulses softly (steady with Reduced Flashing).
                        float alpha = on ? .95f : i == done && !steady ? .3f + .25f * MathF.Sin(channel.Progress * 18f) : .22f;
                        DrawSegment(center, radius, i, segments, ArenaRewriteTuning.AllyColor * alpha, on ? 3f : 1.5f);
                    }
                    // Rewrite slots: filled = in use. The next one replaces the oldest when all are full.
                    int used = ArenaRewrite.RewriteCount(world, player);
                    int cap = ArenaRewrite.MaxAllies(world);
                    for (int i = 0; i < cap && !world.HasComponent<RewritableComponent>(target); i++) // objects take no slot
                    {
                        Vector2 pip = center + new Vector2((i - (cap - 1) * .5f) * 9f, -radius - 9f);
                        DrawDiamond(pip, 3f, ArenaRewriteTuning.AllyColor * (i < used ? .9f : .25f), i < used);
                    }
                }
                else if (ArenaRewrite.PromptTarget(world, player) is Entity hint)
                {
                    Vector2 center = ArenaWorld.GetCenter(world, hint, world.GetComponent<PositionComponent>(hint).Value);
                    float radius = Radius(world, hint) + ArenaRewriteTuning.ChannelRingRadiusPad;
                    for (int i = 0; i < ArenaRewriteTuning.ChannelSegments; i++)
                        DrawSegment(center, radius, i, ArenaRewriteTuning.ChannelSegments, ArenaRewriteTuning.AllyColor * .2f, 1f);
                    DrawPrompt(center, radius, ArenaWorld.NavigationBounds(world));
                }
            }

            DrawEnemyChannels(world, steady);

            foreach (var entity in world.Query<ArenaRewriteBurstComponent>())
            {
                var burst = world.GetComponent<ArenaRewriteBurstComponent>(entity);
                float t = burst.Duration > 0f ? Math.Clamp(burst.Time / burst.Duration, 0f, 1f) : 1f;
                float alpha = (1f - t) * (steady ? .5f : .9f);
                if (burst.Expired)
                {
                    DrawShatter(burst, t, steady);
                }
                else if (burst.Prism)
                {
                    // PRISM refraction: a triangle at the ally, facing the fan, that snaps open and steps out (no slow fade).
                    float r = burst.Radius + 3f + 7f * t;
                    float stepAlpha = (t < .5f ? 1f : t < .8f ? .55f : .2f) * (steady ? .5f : 1f);
                    var tri = Regular(burst.Center, r, 3, burst.Rotation);
                    for (int i = 0; i < 3; i++) DrawLine(tri[i], tri[(i + 1) % 3], burst.Tint * stepAlpha, 2f);
                    if (t < .35f && !steady)
                    {
                        var inner = Regular(burst.Center, r * .55f, 3, burst.Rotation + MathF.PI);
                        for (int i = 0; i < 3; i++) DrawLine(inner[i], inner[(i + 1) % 3], Color.White * .85f, 1.5f);
                    }
                }
                else if (burst.Cross)
                {
                    // REJECTED: a magenta cross that holds, then steps out (two steps, no fade).
                    float r = burst.Radius * .75f;
                    float crossAlpha = t < .6f ? 1f : t < .8f ? .55f : .2f;
                    Color crossColor = burst.Tint * crossAlpha;
                    DrawLine(burst.Center + new Vector2(-r, -r), burst.Center + new Vector2(r, r), crossColor, 4f);
                    DrawLine(burst.Center + new Vector2(-r, r), burst.Center + new Vector2(r, -r), crossColor, 4f);
                }
                else
                {
                    Color ring = burst.Tint == default ? ArenaRewriteTuning.AllyColor : burst.Tint;
                    DrawRing(burst.Center, burst.Radius + 6f + 26f * t, ring * alpha, 2.5f);
                    DrawRing(burst.Center, burst.Radius + 2f + 10f * t, Color.White * (alpha * .6f), 1.5f);
                }
            }
            _spriteBatch.End();
        }

        /// <summary>
        /// Story pieces: cages round held captives (a square with three bars, in the route's colour), rewritten objects in
        /// your outline, and THE WATCHER's pylon links: a thin red feed while a pylon shields it, a cyan beam once rewritten.
        /// </summary>
        private void DrawStoryObjects(World world, bool steady)
        {
            foreach (var shape in world.Query<ArenaHeldShapeComponent, PositionComponent, ArenaVisualComponent>())
            {
                var held = world.GetComponent<ArenaHeldShapeComponent>(shape);
                if (!held.Caged) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(shape);
                Vector2 center = ArenaWorld.GetCenter(world, shape, world.GetComponent<PositionComponent>(shape).Value);
                float half = ArenaRewriteTuning.CageSize(visual.BaseSize) * .5f;
                Vector2 tl = center + new Vector2(-half, -half), tr = center + new Vector2(half, -half), bl = center + new Vector2(-half, half), br = center + new Vector2(half, half);
                Color edge = held.CageColor * .9f;
                DrawLine(tl, tr, edge, 2f); DrawLine(tr, br, edge, 2f); DrawLine(br, bl, edge, 2f); DrawLine(bl, tl, edge, 2f);
                for (int i = 1; i <= 3; i++)
                {
                    float x = MathHelper.Lerp(-half, half, i / 4f);
                    DrawLine(center + new Vector2(x, -half), center + new Vector2(x, half), held.CageColor * .55f, 1.5f);
                }
            }

            var watcher = ECS_Base.Mechanics.VectorArena.Story.Missions.WatcherMission.Watcher(world);
            Vector2 watcherCenter = watcher != null ? ArenaWorld.GetCenter(world, watcher, world.GetComponent<PositionComponent>(watcher).Value) : Vector2.Zero;
            float watcherRadius = watcher != null ? Radius(world, watcher) : 0f;
            foreach (var pylon in world.Query<ECS_Base.Mechanics.VectorArena.Story.Components.ArenaStoryDestructibleNodeComponent, PositionComponent, ArenaVisualComponent>())
            {
                if (world.GetComponent<ECS_Base.Mechanics.VectorArena.Story.Components.ArenaStoryDestructibleNodeComponent>(pylon).NodeKind != 3) continue;
                if (world.TryGetComponent<StatsComponent>(pylon, out var stats) && (stats.IsDead || stats.Health <= 0f)) continue;
                if (watcher == null) break;
                Vector2 center = ArenaWorld.GetCenter(world, pylon, world.GetComponent<PositionComponent>(pylon).Value);
                Vector2 dir = watcherCenter - center;
                if (dir.LengthSquared() < 1f) continue;
                dir.Normalize();
                Vector2 from = center + dir * (Radius(world, pylon) + 4f), to = watcherCenter - dir * (watcherRadius + 2f);
                if (world.TryGetComponent<RewrittenObjectComponent>(pylon, out var rewritten))
                {
                    // Warms up over a quarter second, then holds (a steady beam: no flicker).
                    float warm = Math.Clamp(rewritten.Age / .25f, 0f, 1f);
                    DrawLine(from, to, ArenaRewriteTuning.AllyCore, 9f * warm + 1f);
                    DrawLine(from, to, ArenaRewriteTuning.AllyColor * .9f, 5f * warm + .5f);
                    DrawLine(from, to, Color.White * (.8f * warm), 1.5f);
                }
                else DrawLine(from, to, ECS_Base.Mechanics.VectorArena.Story.Missions.WatcherMission.PylonColor * .3f, 1.5f);
            }

            // M12: the keeper's threads, one straight line to each cluster it still holds (gone once it is yours).
            foreach (var keeper in world.Query<ArenaClusterKeeperComponent, ArenaHeldShapeComponent, PositionComponent>())
            {
                Vector2 from = ArenaWorld.GetCenter(world, keeper, world.GetComponent<PositionComponent>(keeper).Value);
                foreach (var cluster in world.Query<ECS_Base.Mechanics.VectorArena.Story.Components.ArenaStoryDestructibleNodeComponent, PositionComponent, StatsComponent>())
                {
                    if (world.GetComponent<ECS_Base.Mechanics.VectorArena.Story.Components.ArenaStoryDestructibleNodeComponent>(cluster).NodeKind != ECS_Base.Mechanics.VectorArena.Story.Missions.HiveMission.ClusterKind) continue;
                    var cs = world.GetComponent<StatsComponent>(cluster);
                    if (cs.IsDead || cs.Health <= 0f || world.HasComponent<RewrittenObjectComponent>(cluster)) continue;
                    Vector2 to = ArenaWorld.GetCenter(world, cluster, world.GetComponent<PositionComponent>(cluster).Value);
                    Vector2 dir = to - from;
                    if (dir.LengthSquared() < 1f) continue;
                    dir.Normalize();
                    DrawLine(from + dir * (Radius(world, keeper) + 6f), to - dir * (Radius(world, cluster) + 6f), new Color(150, 240, 150) * .22f, 1.5f);
                }
            }

            foreach (var thing in world.Query<RewrittenObjectComponent, PositionComponent, ArenaVisualComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(thing, out var stats) && stats.IsDead) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(thing);
                Vector2 center = ArenaWorld.GetCenter(world, thing, world.GetComponent<PositionComponent>(thing).Value);
                DrawOutline(center, visual.DisplaySize == Vector2.Zero ? visual.BaseSize : visual.DisplaySize, visual.Rotation, visual.Glyph, ArenaRewriteTuning.AllyColor, 2f);
            }
        }

        /// <summary>
        /// The Chorus writing back (RewriteCasterComponent): a dashed magenta tether from the caster to your ally and a
        /// segmented magenta ring round the ally that lights segment by segment, thicker than yours (it is a threat). An
        /// idle caster wears three small magenta pips above it, so you know which one to shoot.
        /// </summary>
        private void DrawEnemyChannels(World world, bool steady)
        {
            Color magenta = ArenaRewriteTuning.ChorusColor;
            foreach (var caster in world.Query<RewriteCasterComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(caster, out var casterStats) && (casterStats.IsDead || casterStats.Health <= 0f)) continue;
                var c = world.GetComponent<RewriteCasterComponent>(caster);
                Vector2 self = ArenaWorld.GetCenter(world, caster, world.GetComponent<PositionComponent>(caster).Value);
                float selfRadius = Radius(world, caster);
                // Caster mark: three pips over it (lit while it channels).
                for (int i = 0; i < 3; i++)
                {
                    Vector2 pip = self + new Vector2((i - 1) * 8f, -selfRadius - 10f);
                    DrawDiamond(pip, 2.5f, magenta * (c.IsChanneling ? .95f : .5f), c.IsChanneling);
                }
                if (!c.IsChanneling) continue;
                var target = EntityLookup.Find(world, c.TargetId);
                if (target == null || !world.HasComponent<PositionComponent>(target)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                float radius = Radius(world, target) + ArenaRewriteTuning.ChannelRingRadiusPad + 3f;
                Vector2 toTarget = center - self;
                float length = toTarget.Length();
                if (length > radius + selfRadius + 4f)
                {
                    // Dashed tether: even dashes, no wobble.
                    Vector2 dir = toTarget / length;
                    Vector2 from = self + dir * (selfRadius + 4f), to = center - dir * radius;
                    float span = Vector2.Distance(from, to);
                    const float dash = 10f, gap = 7f;
                    for (float d = 0f; d < span; d += dash + gap)
                        DrawLine(from + dir * d, from + dir * Math.Min(span, d + dash), magenta * .7f, 2f);
                }
                int segments = ArenaRewriteTuning.ChannelSegments;
                int done = (int)MathF.Floor(c.Fraction * segments + 1e-4f);
                for (int i = 0; i < segments; i++)
                {
                    bool on = i < done;
                    float alpha = on ? 1f : i == done && !steady ? .35f + .3f * MathF.Sin(c.Progress * 16f) : .25f;
                    DrawSegment(center, radius, i, segments, magenta * alpha, on ? 4f : 2f);
                }
            }
        }

        private SpriteFont Font()
        {
            if (_font != null || _fontTried || _content == null) return _font;
            _fontTried = true;
            try { _font = _content.Load<SpriteFont>("Default"); }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { _font = null; }
            return _font;
        }

        /// <summary>
        /// The REWRITE prompt: a small keycap (the bound key, or X on a pad) and the action word, just off the faint
        /// ring's upper right; flipped to the left / below when that would leave the arena <paramref name="bounds"/>.
        /// </summary>
        private void DrawPrompt(Vector2 center, float radius, Rectangle bounds)
        {
            var font = Font();
            if (font == null) return;
            string key = VectorPrompts.Label(VectorControls.Rewrite);
            const string word = "REWRITE";
            float scale = ArenaRewriteTuning.PromptTextScale;
            Vector2 keySize = UIFonts.Measure(font, key, scale);
            float height = MathF.Round(font.LineSpacing * scale + 3f);
            float width = MathF.Max(height, MathF.Round(keySize.X + 7f));
            float total = width + 4f + UIFonts.Measure(font, word, scale).X;
            float offset = radius * .72f + 3f;
            float x = center.X + offset, top = center.Y - offset - height;
            if (x + total > bounds.Right - 4) x = center.X - offset - total;
            if (top < bounds.Top + 4) top = center.Y + offset;
            x = Math.Clamp(x, bounds.Left + 4f, Math.Max(bounds.Left + 4f, bounds.Right - 4f - total));
            var box = new Rectangle((int)MathF.Round(x), (int)MathF.Round(top), (int)width, (int)height);
            _spriteBatch.Draw(_pixel, box, ArenaRewriteTuning.AllyCore * .9f);
            Vector2 tl = new Vector2(box.Left, box.Top), tr = new Vector2(box.Right, box.Top), bl = new Vector2(box.Left, box.Bottom), br = new Vector2(box.Right, box.Bottom);
            Color edge = ArenaRewriteTuning.AllyColor * .8f;
            DrawLine(tl, tr, edge, 1f); DrawLine(tr, br, edge, 1f); DrawLine(br, bl, edge, 1f); DrawLine(bl, tl, edge, 1f);
            UIFonts.DrawString(_spriteBatch, font, key, new Vector2(box.Center.X - keySize.X / 2f, box.Top + (height - font.LineSpacing * scale) / 2f), Color.White, scale);
            UIFonts.DrawString(_spriteBatch, font, word, new Vector2(box.Right + 4f, box.Top + (height - font.LineSpacing * scale) / 2f), ArenaRewriteTuning.AllyColor * .75f, scale);
        }

        /// <summary>
        /// An ally breaking down: a white frame of its outline, then each edge flies straight out from the centre,
        /// spinning and shortening, and the pieces cut out at the end (no slow fade). Cyan, like the ally.
        /// </summary>
        private void DrawShatter(ArenaRewriteBurstComponent burst, float t, bool steady)
        {
            Vector2 size = burst.Size == Vector2.Zero ? new Vector2(burst.Radius * 2f) : burst.Size;
            var points = OutlinePoints(burst.Center, size, burst.Rotation, burst.Glyph);
            if (t < .1f && !steady)
                for (int i = 0; i < points.Length; i++) DrawLine(points[i], points[(i + 1) % points.Length], Color.White * .9f, 2.5f);
            float travel = 1f - (1f - t) * (1f - t);                // ease out: a snap apart, then a drift
            float alpha = t < .7f ? 1f : t < .85f ? .6f : .25f;   // two steps out, not a fade
            int edges = points.Length <= 12 ? points.Length : 9;    // circles: 9 chords
            int stride = Math.Max(1, points.Length / edges);
            for (int e = 0; e < edges; e++)
            {
                Vector2 a = points[(e * stride) % points.Length], b = points[(e * stride + stride) % points.Length];
                Vector2 mid = (a + b) * .5f;
                Vector2 out_ = mid - burst.Center;
                out_ = out_.LengthSquared() > .01f ? Vector2.Normalize(out_) : Vector2.UnitY;
                Vector2 moved = mid + out_ * ArenaRewriteTuning.ShatterDistance * travel;
                float spin = (e % 2 == 0 ? 1f : -1f) * 1.4f * travel;
                float half = (b - a).Length() * .5f * (1f - .55f * t);
                Vector2 along = Vector2.Normalize(b - a);
                float c = MathF.Cos(spin), s = MathF.Sin(spin);
                along = new Vector2(along.X * c - along.Y * s, along.X * s + along.Y * c);
                DrawLine(moved - along * half, moved + along * half, (burst.Tint == default ? ArenaRewriteTuning.AllyColor : burst.Tint) * alpha, 2f);
            }
        }

        private static float Radius(World world, Entity entity) =>
            world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? Math.Max(visual.BaseSize.X, visual.BaseSize.Y) * .5f : 14f;

        /// <summary>The outline of an arena glyph (matching the filled masks closely enough to frame them).</summary>
        private void DrawOutline(Vector2 center, Vector2 size, float rotation, ArenaGlyphType glyph, Color color, float thickness)
        {
            var points = OutlinePoints(center, size, rotation, glyph);
            for (int i = 0; i < points.Length; i++) DrawLine(points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private static Vector2[] OutlinePoints(Vector2 center, Vector2 size, float rotation, ArenaGlyphType glyph)
        {
            float r = Math.Max(size.X, size.Y) * .5f + 2f;
            return glyph switch
            {
                ArenaGlyphType.Triangle => Regular(center, r * 1.2f, 3, rotation - MathF.PI / 2f),
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => Regular(center, r * 1.05f, 4, rotation - MathF.PI / 2f),
                ArenaGlyphType.Pentagon => Regular(center, r * 1.05f, 5, rotation - MathF.PI / 2f),
                ArenaGlyphType.Hexagon => Regular(center, r * 1.05f, 6, rotation),
                ArenaGlyphType.Octagon => Regular(center, r * 1.05f, 8, rotation + MathF.PI / 8f),
                ArenaGlyphType.Circle => Regular(center, r, 18, rotation),
                ArenaGlyphType.Plus => Plus(center, r, rotation),
                _ => Regular(center, r * 1.3f, 4, rotation + MathF.PI / 4f)
            };
        }

        private static Vector2[] Regular(Vector2 center, float radius, int sides, float start)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = start + i * MathF.Tau / sides;
                points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        private static Vector2[] Plus(Vector2 center, float r, float rotation)
        {
            float a = r * .36f;
            Vector2[] local =
            {
                new(-a, -r), new(a, -r), new(a, -a), new(r, -a), new(r, a), new(a, a),
                new(a, r), new(-a, r), new(-a, a), new(-r, a), new(-r, -a), new(-a, -a)
            };
            float c = MathF.Cos(rotation), s = MathF.Sin(rotation);
            return local.Select(p => center + new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c)).ToArray();
        }

        /// <summary>Segment <paramref name="index"/> of a ring cut into <paramref name="count"/> pieces, starting at the top.</summary>
        private void DrawSegment(Vector2 center, float radius, int index, int count, Color color, float thickness, float gapShare = .22f)
        {
            float step = MathF.Tau / count;
            float a0 = -MathF.PI / 2f + index * step + step * gapShare * .5f;
            float a1 = a0 + step * (1f - gapShare);
            const int pieces = 4;
            for (int i = 0; i < pieces; i++)
            {
                float s0 = MathHelper.Lerp(a0, a1, i / (float)pieces), s1 = MathHelper.Lerp(a0, a1, (i + 1) / (float)pieces);
                DrawLine(center + new Vector2(MathF.Cos(s0), MathF.Sin(s0)) * radius, center + new Vector2(MathF.Cos(s1), MathF.Sin(s1)) * radius, color, thickness);
            }
        }

        private void DrawRing(Vector2 center, float radius, Color color, float thickness)
        {
            const int pieces = 32;
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * MathF.Tau / pieces, a1 = (i + 1) * MathF.Tau / pieces;
                DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        private void DrawDiamond(Vector2 center, float r, Color color, bool filled)
        {
            Vector2[] p = { center + new Vector2(0, -r), center + new Vector2(r, 0), center + new Vector2(0, r), center + new Vector2(-r, 0) };
            for (int i = 0; i < 4; i++) DrawLine(p[i], p[(i + 1) % 4], color, 1.5f);
            if (filled) DrawLine(center - new Vector2(r * .5f, 0), center + new Vector2(r * .5f, 0), color, r);
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
