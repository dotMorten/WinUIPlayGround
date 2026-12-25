// Night sky with aurora curtains. Compile with Tools\compile-shaders.ps1, which writes Sky.cso.

cbuffer Constants : register(b0)
{
    float2 size;
    float time;
    float aurora;
    float2 moon;
    float pulse;
    float dawn;
};

float hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
}

float fbm(float2 p)
{
    float v = 0;
    float a = .5;
    for (int i = 0; i < 4; i++)
    {
        v += a * noise(p);
        p = p * 2.03 + 17.1;
        a *= .5;
    }
    return v;
}

float3 curtain(float2 uv, float base, float seed, float3 low, float3 high)
{
    float x = uv.x * 1.9 + seed;
    float bend = fbm(float2(x * 1.3, time * .06 + seed)) - .5;
    float edge = base + .085 * sin(x * 1.9 + time * .13) + .045 * sin(x * 4.3 - time * .19) + .20 * bend;
    float d = edge - uv.y;

    float fold = x * 9 + bend * 14;
    float ray = noise(float2(fold * 2.6, time * .32 + seed)) * .6 + noise(float2(fold * 7.5, time * .55)) * .4;
    float strength = .35 + .65 * fbm(float2(x * .8 - time * .05, seed * 3));

    float body = smoothstep(-.012, .022, d) * exp(-max(d, 0) * (8.5 - 5.0 * ray));
    float hem = exp(-abs(d) * 75) * .35;
    float3 color = lerp(low, high, saturate(d * 3.4));
    return color * (body * (.25 + 1.15 * ray) + hem) * strength;
}

float4 main(float4 pos : SV_POSITION, float4 scene : SCENE_POSITION) : SV_TARGET
{
    float2 uv = scene.xy / size;
    float aspect = size.x / size.y;

    float3 zenith = float3(.020, .030, .105);
    float3 middle = float3(.060, .105, .290);
    float3 horizon = lerp(float3(.215, .250, .520), float3(.560, .330, .480), dawn);
    float3 color = lerp(zenith, middle, smoothstep(0, .55, uv.y));
    color = lerp(color, horizon, smoothstep(.42, .86, uv.y));

    // Moonlight scattered through thin cloud.
    float2 toMoon = (uv - moon) * float2(aspect, 1);
    float distance = length(toMoon);
    color += float3(.42, .46, .62) * exp(-distance * 7.5) * .55;
    color += float3(.30, .34, .55) * exp(-distance * 2.4) * .16;
    float cloud = fbm(uv * float2(3.2 * aspect, 9) + float2(time * .015, 0));
    color += float3(.16, .19, .34) * smoothstep(.52, .86, cloud) * (.25 + exp(-distance * 3)) * .55;

    float glow = aurora * (.85 + .30 * pulse);
    color += curtain(uv, .50, 0.0, float3(.10, .95, .58), float3(.32, .18, .85)) * glow;
    color += curtain(uv, .36, 4.7, float3(.12, .80, .82), float3(.72, .16, .62)) * glow * .62;

    color = 1 - exp(-color * 1.45);
    color += (hash(scene.xy + frac(time) * 61) - .5) / 160;
    return float4(saturate(color), 1);
}
