#if OPENGL
    #define SV_POSITION POSITION
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

Texture2D SpriteTexture;
float VignetteStrength = 0.18;
float ChromaticOffset = 0.75;
float Curvature = 0.012;
float2 ScreenSize = float2(1280.0, 720.0);

sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
    MinFilter = Linear;
    MagFilter = Linear;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float2 centered = input.TextureCoordinates * 2.0 - 1.0;
    float radiusSquared = dot(centered, centered);
    float2 uv = centered * (1.0 + radiusSquared * Curvature) * 0.5 + 0.5;
    // Never normalize a zero vector (NaN at the exact centre pixel): divide by a clamped length instead.
    float2 fringeDirection = centered / max(length(centered), 0.0001);
    float2 fringe = fringeDirection * ChromaticOffset / ScreenSize;
    float4 source = tex2D(SpriteTextureSampler, uv);
    float red = tex2D(SpriteTextureSampler, uv + fringe).r;
    float blue = tex2D(SpriteTextureSampler, uv - fringe).b;
    float vignette = saturate(1.0 - dot(centered, centered) * VignetteStrength);
    // Curvature pulls the corners in from outside the frame: show black there, not smeared edge pixels.
    float2 inside = step(0.0, uv) * step(uv, 1.0);
    return float4(red, source.g, blue, source.a) * input.Color * (vignette * inside.x * inside.y);
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
}
