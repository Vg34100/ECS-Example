using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ECS_Base.Mechanics.Dialogue.Data
{
    /// <summary>What a glyph does on screen (any mix).</summary>
    [Flags]
    public enum GlyphEffect : byte
    {
        None = 0,
        /// <summary>Jitters in place (fear, anger, cold).</summary>
        Shake = 1,
        /// <summary>Bobs on a sine wave along the line (song, wonder, something unreal).</summary>
        Wave = 2,
        /// <summary>Taken away: drawn as a faint gap (a forgotten word).</summary>
        Erased = 4,
        /// <summary>Typed at half speed.</summary>
        Slow = 8,
    }

    /// <summary>One visible character with its effects, its named color (null = the box's text color) and the pause after it.</summary>
    public struct RichGlyph
    {
        public char Char;
        public GlyphEffect Effect;
        public string Color;
        /// <summary>Extra seconds the typewriter waits after showing this glyph (from a {p} tag).</summary>
        public float Pause;

        public readonly bool IsSpace => Char == ' ' || Char == '\n';
    }

    /// <summary>
    /// Dialogue text with inline markup, parsed into glyphs. Tags in braces:
    /// {shake}..{/shake}  {wave}..{/wave}  {erase}..{/erase}  {slow}..{/slow}  {c:name}..{/c}  (any closing tag may be {/}),
    /// {p} pause 0.4 s, {p:0.8} pause that long. An unknown tag, or a lone brace, stays as text. No game types: colors are
    /// names the drawer looks up.
    /// </summary>
    public sealed class RichText
    {
        public const float DefaultPause = 0.4f;

        public readonly List<RichGlyph> Glyphs = new List<RichGlyph>();
        /// <summary>The text without tags (erased words included).</summary>
        public string Plain { get; private set; } = "";
        public int Length => Glyphs.Count;

        public static RichText Parse(string markup)
        {
            var text = new RichText();
            if (string.IsNullOrEmpty(markup)) return text;
            var effects = new Stack<(GlyphEffect effect, string color)>();
            GlyphEffect current = GlyphEffect.None;
            string color = null;
            var plain = new StringBuilder();
            int i = 0;
            while (i < markup.Length)
            {
                char ch = markup[i];
                if (ch == '{')
                {
                    int close = markup.IndexOf('}', i + 1);
                    if (close > i && TryTag(markup.Substring(i + 1, close - i - 1), text, effects, ref current, ref color))
                    {
                        i = close + 1;
                        continue;
                    }
                }
                text.Glyphs.Add(new RichGlyph { Char = ch, Effect = current, Color = color });
                plain.Append(ch);
                i++;
            }
            text.Plain = plain.ToString();
            return text;
        }

        private static bool TryTag(string tag, RichText text, Stack<(GlyphEffect, string)> stack, ref GlyphEffect current, ref string color)
        {
            tag = tag.Trim();
            string lower = tag.ToLowerInvariant();
            if (lower.StartsWith("/"))
            {
                if (stack.Count == 0) return true;
                (current, color) = stack.Pop();
                return true;
            }
            if (lower == "p" || lower.StartsWith("p:"))
            {
                float pause = DefaultPause;
                if (lower.Length > 2 && !float.TryParse(lower.Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out pause)) return false;
                if (text.Glyphs.Count > 0)
                {
                    var last = text.Glyphs[^1];
                    last.Pause += Math.Max(0f, pause);
                    text.Glyphs[^1] = last;
                }
                return true;
            }
            GlyphEffect add = lower switch
            {
                "shake" => GlyphEffect.Shake,
                "wave" => GlyphEffect.Wave,
                "erase" => GlyphEffect.Erased,
                "slow" => GlyphEffect.Slow,
                _ => GlyphEffect.None,
            };
            if (add != GlyphEffect.None)
            {
                stack.Push((current, color));
                current |= add;
                return true;
            }
            if (lower.StartsWith("c:") && lower.Length > 2)
            {
                stack.Push((current, color));
                color = lower.Substring(2);
                return true;
            }
            return false;
        }

        /// <summary>The visible words with any erased part replaced by underscores (what a reader can make out).</summary>
        public string Readable()
        {
            var sb = new StringBuilder(Glyphs.Count);
            foreach (var g in Glyphs) sb.Append((g.Effect & GlyphEffect.Erased) != 0 && !g.IsSpace ? '_' : g.Char);
            return sb.ToString();
        }
    }
}
