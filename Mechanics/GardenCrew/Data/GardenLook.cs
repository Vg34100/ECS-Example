using System;
using ECS_Base.Mechanics.Rendering.PostProcess;
using ECS_Base.Mechanics.Terrain3D.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>How strong the retro look is (Settings > RETRO LOOK, scenario key look:off|light|medium|heavy).</summary>
    public enum GardenLookLevel { Off = 0, Light = 1, Medium = 2, Heavy = 3 }

    /// <summary>
    /// One strength of GARDEN CREW's retro look, as data: the post-process (low-res frame, nearest upscale, color pass),
    /// baked shading of terrain and props, the atlas palette grade, fog and light. <see cref="Off"/> is the round-2 look.
    /// Textures keep bilinear (N64-style) filtering in every look: soft texels inside hard frame pixels.
    /// </summary>
    public sealed class GardenLookProfile
    {
        public GardenLookLevel Level;
        public PostProcessProfile Post = PostProcessProfile.Off;

        /// <summary>Bake occlusion / gradients into vertex colors (false = flat round-2 colors).</summary>
        public bool Bake;
        public TerrainShadingSettings Shading = new TerrainShadingSettings();
        /// <summary>Terrain texture: cells one tile stretches over, mirrored (0 = one tile per cell, the round-2 grid).</summary>
        public int TerrainTileSpan;
        /// <summary>Strength of the per-region tint and of the big grass color patches (0 = none).</summary>
        public float RegionTint, Patches;
        /// <summary>Props: light at their base (0..1) rising to 1 over <see cref="PropGradientHeight"/> meters.</summary>
        public float PropBase = 1f, PropGradientHeight = 1.5f;
        /// <summary>Characters and creatures: light at their feet rising to 1 at the top of the model.</summary>
        public float ModelBase = 1f;

        /// <summary>Atlas grade: saturation (1 = unchanged), warmth (+ = redder, - = bluer), brightness.</summary>
        public float AtlasSaturation = 1f, AtlasWarmth, AtlasBrightness = 1f;

        /// <summary>Fog (meters; 0 = keep the world's fog) and whether it takes the sky color.</summary>
        public float FogStart, FogEnd;
        public bool FogIsSky;
        /// <summary>Light multipliers on the day's sun and ambient.</summary>
        public float SunScale = 1f, AmbientScale = 1f;
        /// <summary>Multiplies the sun direction's height (below 1 = a lower sun: flat ground less lit, slopes contrast more).</summary>
        public float SunElevation = 1f;

        public bool UsesAtlasGrade => MathF.Abs(AtlasSaturation - 1f) > .001f || MathF.Abs(AtlasWarmth) > .001f || MathF.Abs(AtlasBrightness - 1f) > .001f;

        /// <summary>The atlas pixel after the grade.</summary>
        public Color Grade(Color c)
        {
            float r = c.R, g = c.G, b = c.B;
            float l = r * .299f + g * .587f + b * .114f;
            r = l + (r - l) * AtlasSaturation; g = l + (g - l) * AtlasSaturation; b = l + (b - l) * AtlasSaturation;
            r *= AtlasBrightness * (1f + AtlasWarmth); g *= AtlasBrightness * (1f + AtlasWarmth * .25f); b *= AtlasBrightness * (1f - AtlasWarmth);
            return new Color((byte)Math.Clamp((int)r, 0, 255), (byte)Math.Clamp((int)g, 0, 255), (byte)Math.Clamp((int)b, 0, 255), c.A);
        }
    }

    public static class GardenLook
    {
        /// <summary>The look a new settings file starts with (the user picks in Settings).</summary>
        public const GardenLookLevel Default = GardenLookLevel.Medium;

        public static readonly string[] Names = { "OFF", "LIGHT", "MEDIUM", "HEAVY" };

        public static bool TryParse(string text, out GardenLookLevel level)
        {
            for (int i = 0; i < Names.Length; i++)
                if (string.Equals(text, Names[i], StringComparison.OrdinalIgnoreCase)) { level = (GardenLookLevel)i; return true; }
            level = Default;
            return false;
        }

        public static GardenLookProfile Get(GardenLookLevel level) => level switch
        {
            GardenLookLevel.Off => Off,
            GardenLookLevel.Light => Light,
            GardenLookLevel.Heavy => Heavy,
            _ => Medium,
        };

        public static GardenLookProfile Off => new GardenLookProfile { Level = GardenLookLevel.Off };

        /// <summary>Close to round 2 but with depth: 360 lines, baked shading, fog in the sky color, a touch warmer.</summary>
        public static GardenLookProfile Light => new GardenLookProfile
        {
            Level = GardenLookLevel.Light,
            Post = new PostProcessProfile
            {
                SceneLines = 360, HazeAmount = 0f, GlowStrength = 0f,
                VignetteColor = new Color(30, 24, 20), VignetteStrength = .18f, VignetteStart = .55f,
                Contrast = 1.04f, Saturation = .96f,
            },
            Bake = true, TerrainTileSpan = 2,
            Shading = new TerrainShadingSettings { HorizonStrength = .4f, CavityStrength = .25f, RidgeLight = .08f, Min = .5f },
            RegionTint = .6f, Patches = .6f,
            PropBase = .65f, ModelBase = .8f,
            AtlasSaturation = .92f, AtlasWarmth = .04f, AtlasBrightness = .92f,
            FogStart = 40f, FogEnd = 140f, FogIsSky = true,
            SunScale = .95f, AmbientScale = .8f, SunElevation = .8f,
        };

        /// <summary>The pick: about 240 lines, deep baked shading, muted warm palette, 5-bit color with a light dither.</summary>
        public static GardenLookProfile Medium => new GardenLookProfile
        {
            Level = GardenLookLevel.Medium,
            Post = new PostProcessProfile
            {
                SceneLines = 240, HazeAmount = 0f, GlowStrength = 0f,
                VignetteColor = new Color(26, 20, 18), VignetteStrength = .26f, VignetteStart = .5f,
                Contrast = 1.12f, Saturation = 1.08f, ColorLevels = 32, Dither = .7f,
            },
            Bake = true, TerrainTileSpan = 2,
            Shading = new TerrainShadingSettings { HorizonStrength = .65f, CavityStrength = .4f, RidgeLight = .12f, Min = .4f },
            RegionTint = 1f, Patches = 1.4f,
            PropBase = .5f, ModelBase = .7f,
            AtlasSaturation = .96f, AtlasWarmth = .04f, AtlasBrightness = .92f,
            FogStart = 30f, FogEnd = 115f, FogIsSky = true,
            SunScale = .95f, AmbientScale = .7f, SunElevation = .62f,
        };

        /// <summary>The strongest: about 180 lines, 4-bit color with a full dither, heavy shading and fog.</summary>
        public static GardenLookProfile Heavy => new GardenLookProfile
        {
            Level = GardenLookLevel.Heavy,
            Post = new PostProcessProfile
            {
                SceneLines = 180, HazeAmount = 0f, GlowStrength = 0f,
                VignetteColor = new Color(22, 16, 16), VignetteStrength = .36f, VignetteStart = .42f,
                Contrast = 1.16f, Saturation = 1.06f, ColorLevels = 16, Dither = 1f,
            },
            Bake = true, TerrainTileSpan = 3,
            Shading = new TerrainShadingSettings { HorizonStrength = .8f, CavityStrength = .5f, RidgeLight = .15f, Min = .32f },
            RegionTint = 1.2f, Patches = 1.7f,
            PropBase = .4f, ModelBase = .62f,
            AtlasSaturation = .92f, AtlasWarmth = .06f, AtlasBrightness = .88f,
            FogStart = 22f, FogEnd = 92f, FogIsSky = true,
            SunScale = .92f, AmbientScale = .62f, SunElevation = .5f,
        };
    }
}
