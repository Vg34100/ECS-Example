using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dialogue.Data
{
    /// <summary>Where a glyph sits after wrapping: its index in the text, its x from the line start and its line.</summary>
    public struct PlacedGlyph
    {
        public int Index;
        public float X;
        public int Line;
    }

    /// <summary>Word wrap for <see cref="RichText"/> with any measure function (so it can be tested without a GPU).</summary>
    public static class RichTextLayout
    {
        /// <summary>Places every non-newline glyph; words never split unless one word alone is wider than the line.</summary>
        public static List<PlacedGlyph> Wrap(RichText text, Func<string, float> measure, float maxWidth, out int lines)
        {
            var placed = new List<PlacedGlyph>(text.Length);
            lines = text.Length == 0 ? 0 : 1;
            float x = 0f;
            int line = 0;
            float space = measure(" ");
            int i = 0;
            while (i < text.Length)
            {
                char c = text.Glyphs[i].Char;
                if (c == '\n') { line++; lines = line + 1; x = 0f; i++; continue; }
                if (c == ' ')
                {
                    if (x > 0f) { placed.Add(new PlacedGlyph { Index = i, X = x, Line = line }); x += space; }
                    i++;
                    continue;
                }
                int end = i;
                while (end < text.Length && text.Glyphs[end].Char != ' ' && text.Glyphs[end].Char != '\n') end++;
                string word = text.Plain.Substring(i, end - i);
                float w = measure(word);
                if (x > 0f && x + w > maxWidth) { line++; lines = line + 1; x = 0f; }
                for (int k = i; k < end; k++)
                    placed.Add(new PlacedGlyph { Index = k, X = x + measure(word.Substring(0, k - i)), Line = line });
                x += w;
                i = end;
            }
            return placed;
        }
    }
}
