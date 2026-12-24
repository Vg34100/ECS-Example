#if OPENGL
    #define SV_POSITION POSITION
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

// GPU version of Mechanics/Rendering/PostProcess/PostProcessColor.cs (the CPU pass stays the fallback and the tested
// reference): saturation, contrast, then an ordered 4x4 Bayer dither into a reduced number of levels per channel.
// Drawn while scaling the small scene up with point sampling, so the dither cell follows scene pixels.

Texture2D SpriteTexture;
float2 SceneSize = float2(320.0, 180.0);
float Saturation = 1.0;
float Contrast = 1.0;
// Levels per channel minus one (0 = no quantizing) and the dither strength in level steps.
float LevelSteps = 0.0;
float Dither = 0.0;

sampler2D SpriteTextureSampler = sampler_state
{
    Texture = <SpriteTexture>;
    MinFilter = Point;
    MagFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

// Bayer 2x2 of one bit pair: [[0,2],[3,1]] = 2 * (x xor y) + y.
float Bayer2(float2 b)
{
    return 2.0 * abs(b.x - b.y) + b.y;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float4 source = tex2D(SpriteTextureSampler, input.TextureCoordinates);
    float3 c = source.rgb * 255.0;
    float l = dot(c, float3(0.299, 0.587, 0.114));
    c = l + (c - l) * Saturation;
    c = (c - 128.0) * Contrast + 128.0;
    if (LevelSteps > 0.5)
    {
        float2 p = floor(input.TextureCoordinates * SceneSize);
        float2 low = fmod(p, 2.0);
        float2 high = fmod(floor(p * 0.5), 2.0);
        float bayer = 4.0 * Bayer2(low) + Bayer2(high);
        float d = ((bayer + 0.5) / 16.0 - 0.5) * Dither;
        float step = 255.0 / LevelSteps;
        c = floor(saturate(c / 255.0) * 255.0 / step + d + 0.5) * step;
    }
    return float4(saturate(c / 255.0), source.a) * input.Color;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
}
