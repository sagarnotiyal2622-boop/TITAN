// Compact version of the TITAN energy core.
cbuffer K : register(b0) { float res, time, aper, deep; float4 segA; float segB, lit, level, fade; float pulse, spin, work, pad; };
static const float TAU = 6.2831853, N = 9;
static const float3 ICE = float3(.945, .965, .975), CYAN = float3(.16, .88, .68), GRAPH = float3(.050, .060, .070);

float4 vs(uint i : SV_VertexID) : SV_Position { return float4(i == 1 ? 3 : -1, i == 2 ? -3 : 1, 0, 1); }
float2 dir(float a) { return float2(cos(a), sin(a)); }
void over(inout float4 dst, float3 c, float a) { dst = float4(c * a, a) + dst * (1 - a); }

float4 ps(float4 at : SV_Position) : SV_Target
{
    float px = 2.5 / res; float2 p = (at.xy / res - .5) * 2.5; float r = length(p), th = atan2(p.y, p.x); if (th < 0) th += TAU;
    float4 c = 0; float disc = smoothstep(px, -px, r - .845);
    float ready = saturate(segB);

    float3 energy = energyCore(p/.845, float2(0,0), spin, deep, deep*deep, pulse, level, lit, 0, px);
    over(c, energy, disc*ready);
    if (deep > .02 && pulse > .01)
    {
        float4 discharge = lightning(p*1.34, time, saturate(pulse*3), px, 0);
        c = discharge + c*(1-discharge.a);
    }
    // Index marks, engraved in the glass: five groups of nine.
    float tick = abs(frac(th / TAU * 45) - .5) * TAU / 45 * r; bool major = fmod(floor(th / TAU * 45), 9) == 0;
    over(c, ICE, ready * smoothstep(px, 0, tick - .0016) * smoothstep(px, -px, abs(r - .868) - (major ? .014 : .007)) * (major ? .75 : .34));

    // The mount: five unequal segments, each flying in on its own path and seating against the others.
    float bound[6] = { 0.12, 1.02, 2.47, 3.40, 5.06, TAU + .12 }; float on[5] = { segA.x, segA.y, segA.z, segA.w, segB };
    [loop] for (int i = 0; i < 5; i++)
    {
        float q = on[i]; if (q < .004) continue;
        float mid = (bound[i] + bound[i + 1]) * .5, half_ = (bound[i + 1] - bound[i]) * .5 - .022, away = 1 - q;
        float2 u = p - dir(mid) * away * .30; float a = atan2(u.y, u.x) - mid - away * .55 * ((i & 1) == 0 ? 1 : -1); a = a - TAU * round(a / TAU);
        float ru = length(u), w = .034, dr = abs(ru - .925) - w, da = (abs(a) - half_) * ru, d = max(dr, da);
        float h = saturate((ru - .925) / w * .5 + .5); float2 nrm = normalize(u) * (h * 2 - 1);
        float li = .5 + .5 * dot(nrm, normalize(float2(-.55, -.83)));
        float m = smoothstep(px, -px, d); over(c, lerp(GRAPH, ICE, .10 + .50 * li * li + .30 * smoothstep(.012, 0, -d) * li), m * saturate(q * 1.6));
        float slot = max(abs(ru - .925) - .0035, (abs(a) - half_ * .72) * ru);                          // light channel
        over(c, lerp(emerald, ember, deep), smoothstep(px, -px, slot) * saturate(q * 4 - 3) * (.18 + .72 * lit));
    }
    return c * fade;
}
