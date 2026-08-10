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
    float2 fringe = float2(ChromaticOffset / ScreenSize.x, 0.0);
    float4 source = tex2D(SpriteTextureSampler, input.TextureCoordinates);
    float red = tex2D(SpriteTextureSampler, input.TextureCoordinates + fringe).r;
    float blue = tex2D(SpriteTextureSampler, input.TextureCoordinates - fringe).b;
    float2 centered = input.TextureCoordinates * 2.0 - 1.0;
    float vignette = saturate(1.0 - dot(centered, centered) * VignetteStrength);
    return float4(red, source.g, blue, source.a) * input.Color * vignette;
}

technique SpriteDrawing
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
}
