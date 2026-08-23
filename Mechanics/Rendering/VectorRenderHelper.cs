using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Vector Helper for rendering rounded shapes, drop shadows, gradient fills, and decorative flora.
    /// </summary>
    public static class VectorRenderHelper
    {
        public static void DrawDropShadow(SpriteBatch spriteBatch, Texture2D pixel, Rectangle bounds, Vector2 shadowOffset, Color shadowColor)
        {
            Rectangle shadowRect = new Rectangle(
                bounds.X + (int)shadowOffset.X,
                bounds.Y + (int)shadowOffset.Y,
                bounds.Width,
                bounds.Height
            );
            spriteBatch.Draw(pixel, shadowRect, shadowColor);
        }

        public static void DrawRoundedRectangle(SpriteBatch spriteBatch, Texture2D pixel, Rectangle bounds, Color color, int cornerRadius = 6)
        {
            // Center main rectangle
            Rectangle innerRect = new Rectangle(bounds.X + cornerRadius, bounds.Y, bounds.Width - cornerRadius * 2, bounds.Height);
            spriteBatch.Draw(pixel, innerRect, color);

            // Left & Right side bars
            Rectangle leftBar = new Rectangle(bounds.X, bounds.Y + cornerRadius, cornerRadius, bounds.Height - cornerRadius * 2);
            Rectangle rightBar = new Rectangle(bounds.Right - cornerRadius, bounds.Y + cornerRadius, cornerRadius, bounds.Height - cornerRadius * 2);
            spriteBatch.Draw(pixel, leftBar, color);
            spriteBatch.Draw(pixel, rightBar, color);

            // 4 Corner fills
            spriteBatch.Draw(pixel, new Rectangle(bounds.X + 2, bounds.Y + 2, cornerRadius, cornerRadius), color);
            spriteBatch.Draw(pixel, new Rectangle(bounds.Right - cornerRadius - 2, bounds.Y + 2, cornerRadius, cornerRadius), color);
            spriteBatch.Draw(pixel, new Rectangle(bounds.X + 2, bounds.Bottom - cornerRadius - 2, cornerRadius, cornerRadius), color);
            spriteBatch.Draw(pixel, new Rectangle(bounds.Right - cornerRadius - 2, bounds.Bottom - cornerRadius - 2, cornerRadius, cornerRadius), color);
        }

        public static void DrawVectorPineTree(SpriteBatch spriteBatch, Texture2D pixel, Vector2 basePos, Color treeColor)
        {
            int trunkW = 6;
            int trunkH = 16;
            // Trunk
            spriteBatch.Draw(pixel, new Rectangle((int)basePos.X - trunkW / 2, (int)basePos.Y - trunkH, trunkW, trunkH), new Color(90, 60, 45));

            // 3 Tiered Triangular Canopy Layers
            DrawVectorTriangle(spriteBatch, pixel, new Vector2(basePos.X, basePos.Y - trunkH - 32), 36, 28, treeColor);
            DrawVectorTriangle(spriteBatch, pixel, new Vector2(basePos.X, basePos.Y - trunkH - 18), 44, 24, treeColor * 0.9f);
            DrawVectorTriangle(spriteBatch, pixel, new Vector2(basePos.X, basePos.Y - trunkH - 6), 52, 22, treeColor * 0.8f);
        }

        public static void DrawVectorCrystal(SpriteBatch spriteBatch, Texture2D pixel, Vector2 centerPos, Color crystalColor, float scale = 1f)
        {
            int w = (int)(16 * scale);
            int h = (int)(32 * scale);
            // Diamond Crystal Shape
            DrawVectorTriangle(spriteBatch, pixel, new Vector2(centerPos.X, centerPos.Y - h / 2), w, h / 2, crystalColor);
            DrawVectorTriangleInverted(spriteBatch, pixel, new Vector2(centerPos.X, centerPos.Y + h / 2), w, h / 2, crystalColor * 0.85f);
        }

        private static void DrawVectorTriangle(SpriteBatch spriteBatch, Texture2D pixel, Vector2 topApex, int baseWidth, int height, Color color)
        {
            int steps = height;
            for (int y = 0; y < steps; y++)
            {
                float t = (float)y / steps;
                int currentWidth = (int)(baseWidth * t);
                int x = (int)(topApex.X - currentWidth / 2f);
                spriteBatch.Draw(pixel, new Rectangle(x, (int)topApex.Y + y, currentWidth, 1), color);
            }
        }

        private static void DrawVectorTriangleInverted(SpriteBatch spriteBatch, Texture2D pixel, Vector2 bottomApex, int baseWidth, int height, Color color)
        {
            int steps = height;
            for (int y = 0; y < steps; y++)
            {
                float t = 1f - ((float)y / steps);
                int currentWidth = (int)(baseWidth * t);
                int x = (int)(bottomApex.X - currentWidth / 2f);
                spriteBatch.Draw(pixel, new Rectangle(x, (int)bottomApex.Y - y, currentWidth, 1), color);
            }
        }
    }
}
