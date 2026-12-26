// Workloads of the graphics test (Direct3D 11, shader model 5).

cbuffer Params : register(b0)
{
    float Time;
    float Aspect;
    float Seed;
    float Unused;
};

// ---- Compute: 32-bit floating-point throughput -------------------------------------------------
// 64 iterations x 8 pairs of multiply-adds on float4 = 64 x 8 x 2 x 4 x 2 = 8192 operations per thread.

RWStructuredBuffer<float4> Output : register(u0);

[numthreads(64, 1, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    float4 a = float4(1, 2, 3, 4) + id.x * 0.001 + Seed;
    float4 b = a.wzyx;
    float4 k = 0.001 + Seed * 0.0001; // the pair is a slow rotation: values stay bounded
    [loop] for (int i = 0; i < 64; i++)
    {
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
        a = mad(b, k, a); b = mad(a, -k, b);
    }
    Output[id.x & 65535] = a + b;
}

// ---- Pixels: a full-screen procedural effect (noise, lighting) ----------------------------------

struct ScreenVertex { float4 Position : SV_Position; float2 Uv : TEXCOORD0; };

ScreenVertex ScreenVS(uint id : SV_VertexID)
{
    ScreenVertex o;
    o.Uv = float2((id << 1) & 2, id & 2);
    o.Position = float4(o.Uv * float2(2, -2) + float2(-1, 1), 0, 1);
    return o;
}

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

float Fbm(float2 p)
{
    float sum = 0, amplitude = 0.5;
    [loop] for (int i = 0; i < 6; i++)
    {
        sum += amplitude * Noise(p);
        p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p);
        amplitude *= 0.5;
    }
    return sum;
}

float Height(float2 p)
{
    float2 q = float2(Fbm(p + Time * 0.3), Fbm(p + 5.2));
    return Fbm(p + 3 * q);
}

float4 PixelsPS(ScreenVertex v) : SV_Target
{
    float2 p = v.Uv * float2(Aspect, 1) * 4;
    const float e = 0.01;
    float h = Height(p);
    float3 n = normalize(float3(h - Height(p + float2(e, 0)), h - Height(p + float2(0, e)), e));
    float light = saturate(dot(n, normalize(float3(0.6, 0.5, 0.6))));
    float3 color = lerp(float3(0.05, 0.1, 0.3), float3(1, 0.75, 0.3), h) * (0.25 + light) + pow(light, 24) * 0.5;
    return float4(color, 1);
}

// ---- Scene: thousands of lit, textured spheres with a depth buffer --------------------------------

static const float Pi = 3.14159265;
static const uint Slices = 32, Stacks = 16, Side = 13;

Texture2D Surface : register(t0);
SamplerState Aniso : register(s0);

struct SceneVertex
{
    float4 Position : SV_Position;
    float3 Normal : NORMAL;
    float2 Uv : TEXCOORD0;
    float3 World : TEXCOORD1;
    nointerpolation float3 Tint : COLOR0;
};

SceneVertex SceneVS(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
{
    uint slice = vertex % (Slices + 1), stack = vertex / (Slices + 1);
    float phi = slice * 2 * Pi / Slices, theta = stack * Pi / Stacks;
    float3 n = float3(sin(theta) * cos(phi), cos(theta), sin(theta) * sin(phi));

    float3 cell = float3(instance % Side, (instance / Side) % Side, instance / (Side * Side));
    float3 world = (cell - (Side - 1) * 0.5) * 2.2 + n * (0.75 + 0.2 * sin(Time * 2 + instance));
    float s, c;
    sincos(Time * 0.5 + 0.5, s, c);
    float3 view = float3(c * world.x + s * world.z, world.y, c * world.z - s * world.x);
    view.z += 30;

    SceneVertex o;
    const float zn = 0.5, zf = 100, scale = 1.5;
    o.Position = float4(view.x * scale / Aspect, view.y * scale, (view.z - zn) * zf / (zf - zn), view.z);
    o.Normal = n;
    o.World = world;
    o.Uv = float2(phi, theta) / Pi * 2;
    o.Tint = 0.5 + 0.5 * cos(instance * 0.7 + float3(0, 2, 4));
    return o;
}

float4 ScenePS(SceneVertex v) : SV_Target
{
    float3 albedo = Surface.Sample(Aniso, v.Uv).rgb * Surface.Sample(Aniso, v.Uv * 7.3).rgb * 1.6 * v.Tint;
    float3 n = normalize(v.Normal), color = albedo * 0.08;
    [loop] for (int i = 0; i < 8; i++)
    {
        float3 position = 18 * float3(cos(i * 0.8 + Time), sin(i * 1.7), sin(i * 0.8 + Time));
        float3 l = position - v.World;
        float d2 = dot(l, l);
        l *= rsqrt(d2);
        float3 r = reflect(-l, n);
        color += (albedo * saturate(dot(n, l)) + 0.4 * pow(saturate(r.y * 0.3 - r.z * 0.9), 32)) * 60 / (20 + d2);
    }
    return float4(color / (1 + color), 1);
}
