using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Generates high-fidelity anti-aliased vector textures (smooth rounded capsules, cylinders, and circles)
    /// using Signed Distance Fields (SDF) to eliminate 8-bit pixelation!
    /// </summary>
    public static class VectorTextureGenerator
    {
        public static Texture2D CreateSmoothRoundedCapsule(GraphicsDevice graphicsDevice, int width = 128, int height = 128)
        {
            Texture2D texture = new Texture2D(graphicsDevice, width, height);
            Color[] colors = new Color[width * height];

            float radius = width * 0.45f;
            Vector2 topCenter = new Vector2(width * 0.5f, radius);
            Vector2 bottomCenter = new Vector2(width * 0.5f, height - radius);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    
                    // Capsule Signed Distance Field (SDF)
                    float d;
                    if (p.Y < topCenter.Y)
                    {
                        d = Vector2.Distance(p, topCenter);
                    }
                    else if (p.Y > bottomCenter.Y)
                    {
                        d = Vector2.Distance(p, bottomCenter);
                    }
                    else
                    {
                        d = MathF.Abs(p.X - width * 0.5f);
                    }

                    float distFromEdge = radius - d;
                    float alpha = MathHelper.Clamp(distFromEdge + 0.5f, 0f, 1f); // Smooth anti-aliased edge

                    if (alpha > 0f)
                    {
                        // Inner bevel lighting gradient for high-fidelity vector look
                        float lightX = (p.X - width * 0.5f) / radius;
                        float lighting = MathHelper.Clamp(1.0f - lightX * 0.35f, 0.65f, 1.15f);

                        colors[y * width + x] = new Color(lighting, lighting, lighting, 1.0f) * alpha;
                    }
                    else
                    {
                        colors[y * width + x] = Color.Transparent;
                    }
                }
            }

            texture.SetData(colors);
            return texture;
        }

        public static Texture2D CreateSmoothCircle(GraphicsDevice graphicsDevice, int size = 128)
        {
            Texture2D texture = new Texture2D(graphicsDevice, size, size);
            Color[] colors = new Color[size * size];

            float center = size * 0.5f;
            float radius = size * 0.45f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Vector2.Distance(p, new Vector2(center, center));
                    float alpha = MathHelper.Clamp((radius - d) + 0.5f, 0f, 1f);

                    if (alpha > 0f)
                    {
                        colors[y * size + x] = Color.White * alpha;
                    }
                    else
                    {
                        colors[y * size + x] = Color.Transparent;
                    }
                }
            }

            texture.SetData(colors);
            return texture;
        }
    }
}
