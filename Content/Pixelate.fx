float PixelSize = 2.0;
float2 ScreenSize = float2(1280.0, 720.0);

sampler TextureSampler : register(s0);

struct VertexShaderOutput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

VertexShaderOutput SpriteVertexShader(float4 position : POSITION0, float4 color : COLOR0, float2 texCoord : TEXCOORD0)
{
    VertexShaderOutput output;
    output.Position = position;
    output.Color = color;
    output.TextureCoordinates = texCoord;
    return output;
}

float4 PixelatePixelShader(VertexShaderOutput input) : COLOR0
{
    float2 pixel = PixelSize / ScreenSize;
    float2 snappedUv = (floor(input.TextureCoordinates / pixel) + 0.5) * pixel;
    return tex2D(TextureSampler, snappedUv) * input.Color;
}

technique Pixelate
{
    pass Pass0
    {
        VertexShader = compile vs_2_0 SpriteVertexShader();
        PixelShader = compile ps_2_0 PixelatePixelShader();
    }
}
