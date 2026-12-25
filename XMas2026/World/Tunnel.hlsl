// A candy-striped tunnel. Compile with Tools\compile-shaders.ps1, which writes Tunnel.cso.

cbuffer Constants : register(b0)
{
    float2 size;
    float travel;
    float time;
    float twist;
    float glow;
    float fade;
    float beat;
};

float4 main(float4 pos : SV_POSITION, float4 scene : SCENE_POSITION) : SV_TARGET
{
    float2 p = (scene.xy - size * .5) / size.y;
    p += float2(sin(time * .9), cos(time * .7)) * .035;
    float r = max(length(p), .0005);
    float a = atan2(p.y, p.x);
    float depth = .42 / r;

    // The tube bends slightly, so the far end drifts like a real flight path.
    a += .22 * sin(depth * .35 - travel * .22);
    float z = depth + travel;

    float turns = a / 6.2831853;
    float stripe = frac(turns * 6 + z * twist);
    float soft = clamp(.012 * depth + .004 / r / size.y * 6, .004, .5);
    float red = smoothstep(.25 - soft, .25 + soft, abs(stripe - .5));
    float groove = 1 - smoothstep(.0, .03 + soft, abs(abs(stripe - .5) - .25));

    float3 candy = lerp(float3(1, .965, .915), float3(.80, .075, .165), red);
    candy = lerp(candy, float3(.96, .70, .22), groove * .85);

    // Rounded shading along each band, a travelling sheen, and darkness with distance.
    float round = .72 + .28 * cos((stripe * 2 - 1) * 6.2831853);
    float sheen = pow(saturate(.5 + .5 * sin(a * 2 + 1.1)), 6) * .30;
    float ring = pow(saturate(.5 + .5 * cos(z * 2.4)), 24) * (.25 + .5 * beat);
    float dark = exp(-depth * .135);
    float3 color = candy * round * dark + sheen * dark + float3(1, .72, .30) * ring * dark;

    // The light at the end.
    color += float3(1, .86, .55) * exp(-r * 15) * glow;
    color += float3(.95, .55, .30) * exp(-r * 4.5) * glow * .35;
    color *= 1 - .55 * smoothstep(.45, 1.15, r);
    return float4(saturate(color) * fade, 1);
}
