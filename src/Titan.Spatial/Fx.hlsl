// Everything V2 draws. Colours are display-referred and premultiplied, because that is how the desktop compositor blends.
// Units are pixels: x right, y down, z away from the viewer. z = 0 lands exactly on the pixel grid.
cbuffer F : register(b0) { row_major float4x4 vp; float4 scr; float4 mood; };          // scr: w, h, time, scale   mood: advanced, sweep, gold energy, eye distance
cbuffer O : register(b1) { row_major float4x4 world; float4 col, a, b, c; };
cbuffer H : register(b2) { float4 hist[24]; };                                          // the last 96 real sound levels, newest first
Texture2D tex : register(t0); Texture2D tex2 : register(t1); SamplerState lin : register(s0);
static const float PI = 3.14159265, TAU = 6.2831853;
static const float3 ICE = float3(.93, .97, 1), CYAN = float3(.16, .88, .68), CRIM = float3(1, .135, .23), GOLD = float3(1, .64, .15), NAVY = float3(.025, .045, .052);

struct V { float3 p : POSITION; float3 n : NORMAL; float2 t : TEXCOORD; };
struct I { float4 h : SV_Position; float3 w : W; float3 n : N; float2 t : T; };
I vs(V v) { I o; float4 w = mul(float4(v.p, 1), world); o.h = mul(w, vp); o.w = w.xyz; o.n = mul(v.n, (float3x3)world); o.t = v.t; return o; }

float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
float ease(float t) { t = saturate(t); return t * t * (3 - 2 * t); }
float3 accent() { return lerp(CYAN, mood.z > .5 ? GOLD : CRIM, mood.x); }

// ---- Machined titanium under two studio softboxes ----------------------------------------------------------------------
float3 env(float3 r)
{
    float up = -r.y * .5 + .5; float3 e = lerp(float3(.015, .020, .026), float3(.11, .135, .155), up * up);
    float key = smoothstep(.78, .93, dot(r, normalize(float3(-.52, -.70, -.49)))); e += key * float3(.95, 1.0, 1.04) * 1.25;
    float rim = smoothstep(.10, 0, abs(r.x - .62)) * smoothstep(-.7, .1, -r.y); e += rim * accent() * .38;
    float run = smoothstep(.16, 0, abs(r.x * .8 + r.y * .6 - mood.y)); e += run * float3(1, 1, 1) * .9;                 // a highlight that travels while parts move
    return e;
}
float4 ps_metal(I i) : SV_Target
{
    float3 n = normalize(i.n), v = normalize(i.w - float3(scr.x * .5, scr.y * .5, -mood.w)); if (dot(n, v) > 0) n = -n;
    float grain = (noise(float2(i.t.x * 3, i.t.y * 240)) - .5) * .06 * a.w; float3 r = reflect(v, normalize(n + float3(grain, grain * .5, 0)));
    float f = .42 + .58 * pow(1 - saturate(-dot(n, v)), 4); float3 k = col.rgb * (.30 + .5 * saturate(dot(n, normalize(float3(-.4, -.75, -.5))))) + env(r) * f * a.y;
    if (b.x > 0)
    {   // the visor frame: near-black, worn, catching a little cold light from above, warm light from below and the glow of its own lamps
        float2 q = i.w.xy; float worn = noise(q * float2(.9, .9)) * .5 + noise(q * .055) * .8 + noise(q * float2(.012, .31)) * .5; float f2 = pow(1 - saturate(-dot(n, v)), 2); float side = sign(q.x - scr.x * .5);
        float cold = pow(saturate(dot(r, normalize(float3(-.15 * side, -.80, -.58)))), 5), warm = pow(saturate(dot(r, normalize(float3(.25 * side, .74, -.62)))), 7), blue = pow(saturate(dot(r, normalize(float3(-.80 * side, .05, -.60)))), 4);
        k = col.rgb * (.35 + .5 * worn) + (float3(.17, .22, .29) * cold + lerp(float3(.21, .150, .105), float3(.24, .09, .07), mood.x) * warm + accent() * .24 * blue) * (.35 + .75 * worn) + accent() * .05 * f2;
        float2 sx = abs(frac(q / float2(157, 211) + .13) - .5); k *= 1 - .55 * smoothstep(.0045, .002, min(sx.x, sx.y * .74));                  // seams between its plates
    }
    k += accent() * a.z; float al = a.x * col.a; return float4(k * al, al);
}

// ---- Holographic glass: a sheet of tinted light, denser where the desktop behind is bright or busy ------------------------
// a: reveal, growth direction (0 left, 1 right, 2 down, 3 up), density, chamfer     b: w, h, thinning toward the far edge, front light     c: fill, outline
float4 ps_glass(I i) : SV_Target
{
    float2 s = b.xy, p = i.t * s; float u = a.y < .5 ? i.t.x : a.y < 1.5 ? 1 - i.t.x : a.y < 2.5 ? i.t.y : 1 - i.t.y; float len = a.y < 1.5 ? s.x : s.y;
    float2 q = abs(p - s * .5) - s * .5; float d = max(q.x, q.y); float2 far_ = a.y < .5 ? float2(s.x, s.y) : a.y < 1.5 ? float2(0, s.y) : a.y < 2.5 ? float2(s.x, s.y) : float2(s.x, 0);
    float cut = (a.w - (abs(p.x - far_.x) + abs(p.y - far_.y))) * .7071; d = max(d, cut);                                  // one corner is taken off, always the one farthest from the rail
    if (s.y > 60) { float2 m = s * .5 - abs(p - s * .5); d = max(max(q.x, q.y), (a.w - (m.x + m.y)) * .7071); }           // larger sheets lose all four corners
    float w = max(fwidth(d), .7), in_ = smoothstep(w * .5, -w * .5, d); float front = (a.x * 1.02 - u) * len; in_ *= smoothstep(0, 1.2, front);
    float thin = lerp(1, lerp(b.z, 1, saturate((a.z - .70) / .2) * .8), ease((u - .35) / .65)); float dens = a.z * thin; float2 g = p / s;
    float3 tint = (s.y > 60 ? lerp(float3(.025, .034, .041), float3(.05, .026, .034), mood.x) : lerp(float3(.033, .058, .059), float3(.076, .03, .045), mood.x)) * lerp(1.30, .80, g.y);             // lit from above
    float4 o = float4(tint * dens, dens); float3 li = lerp(accent(), ICE, .45);
    o.rgb += accent() * (exp(min(d, 0) / 9) * .13 + exp(min(d, 0) / 46) * .075) * saturate(len / 120);                                                  // light gathers in the edge of the sheet
    o = lerp(o, float4(accent() * .62, .94), c.x);
    float2 cn = s * .5 - abs(p - s * .5); float hot = s.y > 60 ? smoothstep(64, 20, cn.x + cn.y) + smoothstep(3, 0, p.y) * smoothstep(6, 0, abs(p.x - s.x * .30) - s.x * .09) * .8 + smoothstep(3, 0, s.y - p.y) * smoothstep(6, 0, abs(p.x - s.x * .74) - s.x * .07) * .8 : 0;
    float edge = smoothstep(w * 1.2, 0, abs(d + .9)) * (c.y > 0 ? c.y : s.y > 60 ? .46 + .54 * saturate(hot) : .72 * lerp(1, .62, g.y)); li *= 1 + .9 * saturate(hot); o.rgb = lerp(o.rgb, li, edge); o.a = saturate(o.a + edge * .8);
    if (b.y > 100) { float2 c2 = abs(frac(p / 9) - .5); o.rgb += li * smoothstep(.40, .50, min(c2.x, c2.y)) * .030 * lerp(1, .25, g.y); o.rgb += accent() * exp(-g.y * 6) * .050; }   // a fine grid of points, strongest where the light enters
    float sheen = smoothstep(.30, 0, abs(g.x * .75 + g.y * .5 - .34 - mood.y * .05)) * .035; o.rgb += li * sheen * thin;
    o.rgb += accent() * (smoothstep(34, 0, front) * .45 + smoothstep(2.5, 0, front) * 1.6) * b.w * step(0, front);         // the advancing edge is hot, then cools
    return o * in_ * col.a;
}

// ---- Words -------------------------------------------------------------------------------------------------------------
// a: reveal, shadow, split, hot front     b: w, h in pixels
float4 ps_text(I i) : SV_Target
{
    float2 t = i.t; float f = a.x * 1.35 - t.x; float on = saturate(f / .22); float lag = (1 - on) * (1 - on);
    if (a.z > 0) { float band = floor(t.y * 14); float k = (hash(float2(band, floor(scr.z * 24))) - .5) * a.z; t.x += k * .10; }   // optical split, our own, on our own letters
    float4 x = tex.SampleBias(lin, t + float2(0, lag * .10), -.6); if (a.z > 0) { x.r = tex.Sample(lin, t + float2(.006 * a.z, 0)).r; x.b = tex.Sample(lin, t - float2(.006 * a.z, 0)).b; }
    float sh = max(tex.SampleLevel(lin, t, 3.2).a, tex.SampleLevel(lin, t, 4.2).a * .9) * a.y;
    float3 hue = lerp(col.rgb, float3(1, .86, .84), mood.x * saturate((col.b - col.g) * 12));                                 // quiet blue words turn warm with the rest of the interface
    float4 o = x * float4(hue, 1); o.rgb += x.a * accent() * smoothstep(.16, 0, abs(f - .06)) * a.w * 1.6;
    sh = saturate(sh * 1.1); o = o + float4(NAVY * sh, sh) * (1 - o.a); return o * on * col.a;
}

// ---- Pictures: slices slide together, then the picture is whole --------------------------------------------------------
// a: reveal, feather bottom, dim, slices    b: w, h, chamfer, -
float4 ps_image(I i) : SV_Target
{
    float2 t = i.t, s = b.xy; float n = a.w, k = floor(t.y * n); float on = ease((a.x * 1.6 - k / n * .6)); float side = fmod(k, 2) * 2 - 1;
    t.x += side * pow(1 - on, 3) * .35; float in_ = step(0, t.x) * step(t.x, 1) * on;
    float2 p = i.t * s; float2 q = abs(p - s * .5) - s * .5; float d = max(q.x, q.y); d = max(d, (b.z - (p.x + p.y)) * .7071); in_ *= smoothstep(.8, -.8, d);
    float3 x = tex.Sample(lin, t).rgb; float g = dot(x, float3(.30, .59, .11)); x = lerp(x, g * float3(.74, .96, 1.22), .42); x = x * a.z;
    float al = in_ * smoothstep(0, a.y, 1 - i.t.y) * col.a; float seam = smoothstep(1.2, 0, abs(frac(t.y * n) - .5 - .5) * s.y / n) * (1 - on);
    return float4(x + accent() * seam, 1) * al;
}

// ---- Precision lines and arcs. Light with substance: they cover what is behind them, so they also read on white --------
// line  a: draw 0..1, glow, dash, taper    b: w, h
float4 ps_line(I i) : SV_Target
{
    float2 s = b.xy, p = i.t * s; float y = abs(p.y - s.y * .5), th = b.z * .5; float w = max(fwidth(p.y), .6);
    float l = smoothstep(th + w * .5, th - w * .5, y) * step(i.t.x, a.x); if (a.z > 0) l *= step(frac(p.x / a.z), .5); l *= lerp(1, 1 - i.t.x, a.w);
    float g = exp(-y * y / (s.y * s.y * .045)) * a.y * step(i.t.x, a.x) * lerp(1, 1 - i.t.x, a.w); float al = l * col.a; return float4(col.rgb * (al + g * col.a), saturate(al + g * .25 * col.a));
}
// arc   a: radius, width, start, sweep (turns)    b: size, glow, tail, round    c.x: ticks
float4 ps_arc(I i) : SV_Target
{
    float2 p = (i.t - .5) * b.x; float r = length(p), th = atan2(p.x, -p.y) / TAU; float k = frac(th - a.z); if (a.w < 0) k = frac(-(th - a.z)); float sw = abs(a.w);
    float w = max(fwidth(r), .6), ring = smoothstep(a.y * .5 + w * .5, a.y * .5 - w * .5, abs(r - a.x)); float edge = w / (TAU * max(r, 1));
    float on = sw >= 1 ? 1 : smoothstep(sw + edge, sw - edge, k) * smoothstep(0, edge, k + edge * .5); if (c.x > 0) { float q = abs(frac(th * c.x) - .5) / c.x * TAU * r; on *= smoothstep(.5 + w, .5 - w * .2, (.5 / c.x * TAU * r) - q); }
    on *= lerp(1, saturate(k / max(sw, .001)), b.z); float past = sw >= 1 ? 0 : max(0, min(k - sw, 1 - k)) * TAU * r; float fall = a.y * 1.1 + 2.5; float g = exp(-(pow(r - a.x, 2) + past * past) / (fall * fall)) * b.y * (sw >= 1 ? on : lerp(1, saturate(k > sw + (1 - sw) * .5 ? 0 : k / max(sw, .001)), b.z)) * ease((abs(r - a.x) < fall * 3) ? 1 : 0); float al = ring * on * col.a; return float4(col.rgb * (al + g * col.a), saturate(al + g * .22 * col.a));
}
float4 ps_glow(I i) : SV_Target { float2 p = i.t * 2 - 1; float r = dot(p, p); float g = exp(-r * 5) * saturate(1 - r); return float4(col.rgb * g * col.a, g * col.a * a.x); }
float4 ps_disc(I i) : SV_Target { float2 p = (i.t - .5) * b.x; float r = length(p); float w = max(fwidth(r), .6); float m = smoothstep(a.x + w * .5, a.x - w * .5, r) * col.a; m *= lerp(1, smoothstep(a.x, a.x * .2, r), a.y); return float4(col.rgb * m, m); }

// Central core and its transient electrical discharge. Lighting follows the audio clock.
float4 ps_iris(I i) : SV_Target
{
    float2 p = (i.t*2-1)*1.05;
    float r = length(p), w = max(fwidth(r),.003);
    if (r > 1+w) discard;
    float3 k = energyCore(p, col.gb, b.x, a.z, c.w, b.y, a.w, a.x, mood.z, w);
    float opacity = (1-smoothstep(1-w,1+w,r))*col.a*saturate(.25+2*a.x)*b.z;
    return float4(k,1)*opacity;
}
// Folded plates, a hinged jaw and a forked vertical discharge. The silhouette has no circular frame.
float ridge(float2 p,float2 v,float2 u) {
    float2 h = u-v;
    return length(p-v-h*saturate(dot(p-v,h)/dot(h,h)));
}
float facet(float2 p,float2 v,float2 u,float2 z,float aa) {
    float2 e0=u-v,e1=z-u,e2=v-z;
    float3 m=float3(dot(p-v,float2(-e0.y,e0.x))/length(e0),
        dot(p-u,float2(-e1.y,e1.x))/length(e1),dot(p-z,float2(-e2.y,e2.x))/length(e2));
    return smoothstep(-aa,aa,max(min(m.x,min(m.y,m.z)),-max(m.x,max(m.y,m.z))));
}
float4 ps_storm(I i) : SV_Target
{
    float2 uv=i.t*2-1;
    float time=a.x, gain=a.z, reveal=smoothstep(.05,.8,a.y);
    float aa=max(.0018,.78/b.x);
    bool glacier=b.w<0;
    float3 fire=glacier?float3(.07,.84,1):lerp(float3(1,.085,.027),float3(1,.53,.053),mood.z);
    float2 p=uv/(.68+.32*reveal);
    p.x-=b.y*.08;
    p.y-=b.z*.05 + (glacier?(b.w < -1.5 ? 0 : 1):b.w)*.009*sin(time*2.1);
    float side=sign(p.x);
    p.x=abs(p.x);
    float jaw=.045*saturate(a.w)+gain*.063;
    float2 q=p;
    q.x+=.23*(1-reveal);
    q.y+=.085;
    float x=q.x, y=q.y;
    float n=noise(uv*9+float2(0,time*.48));
    float vapor=noise(uv*18+float2(n*3,time*1.1));
    float heat=saturate(1-length(uv*float2(1.1,1.04)))*(.38+.6*n+.4*vapor);
    float fog=heat*heat*(.76+gain);
    float3 rgb=fire*fog*.48;
    float opacity=saturate(fog*.74);
    float3 steel=float3(.17,.21,.255), pale=float3(.94,.89,.77), night=float3(.023,.023,.044);
    float3 base=night;
    float cover=0;
    // Each triangle has an independent polished face and directional lighting.
    #define PLATE(x0,y0,x1,y1,x2,y2,C) {float mask=facet(q,float2(x0,y0),float2(x1,y1),float2(x2,y2),aa); base=lerp(base,C,mask);cover=max(mask,cover);}
    PLATE(-.012,.15,.29,.24,.37,.89,fire*.26)
    PLATE(-.012,.12,.008,.91,.34,.83,steel*.46)
    PLATE(.12,.69,.33,.28,.88,.74,night)
    PLATE(.26,.53,.34,.3,.85,.72,steel*1.5)
    PLATE(.26,.53,.84,.72,.4,.6,pale*.72)
    PLATE(.34,.56,.71,.38,.57,.59,steel*.75)
    PLATE(.34,.56,.71,.38,.6,.54,pale*.52)
    PLATE(.045,.81,.32,.45,.66,.77,night)
    PLATE(.05,.8,.29,.53,.31,.65,fire*.65)
    PLATE(.14,.78,.3,.65,.58,.76,steel*.84)
    if(glacier){
        float surge=.6+.4*sin(time*2.8);
        PLATE(.02,-.46,.18,-.96,.28,-.35,fire*(.42+.3*surge))
        PLATE(.18,-.96,.44,-.66,.28,-.35,pale*.74)
        PLATE(.41,-.39,.74,-.84,.64,-.18,fire*.56)
        PLATE(.74,-.84,.84,-.28,.64,-.18,steel*1.7)
        PLATE(.56,.33,.96,.15,.82,.56,fire*.53)
        PLATE(.56,.33,.82,.56,.7,.58,pale*.67)
        rgb+=fire*pow(saturate(1-abs(y+.74+vapor*.15)*6),3)*heat;
    }
    // Fluted crest, split crown and blades along the temples.
    PLATE(-.01,-.59,.41,-.28,-.01,.45,night)
    PLATE(-.01,.39,.34,.25,.41,-.29,night)
    PLATE(.17,-.32,.55,-.64,.36,-.09,steel*1.38)
    PLATE(.19,-.34,.55,-.64,.32,-.45,pale*.84)
    PLATE(.29,-.25,.6,-.37,.33,.15,steel*.63)
    PLATE(.32,-.17,.6,-.37,.4,-.12,fire*.86)
    PLATE(.18,-.24,.28,-.76,.37,-.3,steel*.85)
    PLATE(.14,-.4,.28,-.76,.23,-.27,pale*.82)
    PLATE(-.01,-.46,.018,-.81,.22,-.35,pale*.68)
    PLATE(-.01,-.55,.02,-.8,.085,-.25,steel*1.18)
    PLATE(-.01,-.56,.29,-.38,-.01,-.055,steel*.83)
    PLATE(.01,-.55,.24,-.35,.05,-.13,steel*1.65)
    PLATE(.04,-.16,.35,-.35,.29,-.18,pale*.97)
    PLATE(.04,-.16,.32,-.19,.085,-.053,steel*1.15)
    PLATE(.04,-.045,.36,-.215,.3,.14,night)
    PLATE(.085,.03,.35,-.095,.22,.21,steel*1.26)
    PLATE(.19,.11,.355,-.09,.32,.16,pale*.91)
    PLATE(.195,.13,.32,.16,.24,.31,fire*.45)
    PLATE(.07,.095,.2,.12,.23,.21,steel*.74)
    PLATE(-.01,-.11,.098,.12,-.01,.083,pale*.83)
    PLATE(.002,.084,.1,.12,.06,.155,steel*.68)
    // Recessed mouth and articulated, interlocking ceramic teeth.
    float lip=.235-.095*saturate(x/.24)*saturate(x/.24);
    float span=.088+jaw*.56-.06*saturate(x/.255);
    float tooth=frac(x*23);
    float enamel=(1-smoothstep(span-aa,span+aa,abs(y-lip-jaw*.5)))*
        smoothstep(.0,.012,abs(y-lip-jaw*.5)-jaw*.52)*smoothstep(.0,.12,min(tooth,1-tooth))*(1-smoothstep(.215,.236,x));
    base=lerp(base,pale*(.87-.35*x+.11*tooth),enamel);
    q.y-=jaw;
    PLATE(-.015,.335,.2,.28,.02,.464,steel*1.8)
    PLATE(-.01,.333,.03,.46,-.01,.463,pale*.96)
    PLATE(.024,.46,.33,.13,.245,.359,pale*.83)
    PLATE(.025,.46,.245,.359,.077,.465,steel*.78)
    PLATE(.235,.32,.345,.12,.355,.22,steel*1.6)
    #undef PLATE
    float edge=ridge(p,float2(.035,-.31),float2(.28,-.65));
    edge=min(edge,ridge(p,float2(.345,.27),float2(.805,.615)));
    edge=min(edge,ridge(p,float2(.38,-.26),float2(.535,-.51)));
    float seam=min(ridge(p,float2(.064,.357),float2(.235,.235)),ridge(p,float2(.13,.605),float2(.29,.42)));
    seam=min(seam,ridge(p,float2(.028,-.255),float2(.158,-.48)));
    float eye=ridge(p,float2(.084,-.129),float2(.284,-.208));
    float flare=exp(-eye*30)*(.85+.12*sin(time*3)+a.w*.3);
    float iris=facet(p,float2(.061,-.125),float2(.304,-.221),float2(.177,-.12),aa);
    base*=.89+.18*noise(p*72)+.08*side;
    base+=fire*(.2*exp(-seam*25)+1.55*exp(-seam*175));
    base+=float3(1,.42,.12)*(flare*2+iris*1.9)+ICE*iris*1.7;
    float rim=exp(-edge*160);
    float coat=cover*smoothstep(.01,.26,reveal)*(1-smoothstep(.7,.92,p.y));
    rgb=lerp(rgb,base,coat)+rim*reveal*float3(1,.58,.21);
    opacity=max(opacity,max(coat,rim*reveal));
    // The main fork strikes down the spine. A split pair moves to the shoulders as the plates lock.
    float stepTime=floor(time*10);
    float bolt=0;
    [unroll] for(int k=0;k<3;k++){
        float v=uv.y;
        float seed=stepTime*13+k*59+19;
        float crack=.082*jagged(v*6,seed)+.034*jagged(v*19,seed+13)+.014*jagged(v*56,seed+41);
        float off=k==0 ? 0 : (k==1 ? 1 : -1)*(.46+.14*v+.1*sin(v*7));
        float dx=abs(uv.x-off-crack);
        float power=k==0 ? 1-reveal+gain*.45 : gain*.88+b.w*.14*(.62+.38*sin(time*3+k));
        bolt+=power*(beam(dx,.002,aa*1.4)+exp(-dx*63)*.75+exp(-dx*22)*.28);
        float fork=abs(uv.x-off-crack*.72-(v+.34)*.5);
        bolt+=power*beam(fork,.001,aa)*.72*smoothstep(-.34,-.29,v)*(1-smoothstep(-.21,.23,v));
    }
    bolt*=1-smoothstep(.6,.99,length(uv)*.87);
    rgb+=bolt*float3(1.7,1.18,.43)+ICE*max(0,bolt-.52);
    opacity=max(opacity,saturate(bolt*2));
    return float4(rgb,opacity)*col.a;
}
float4 ps_lightning(I i) : SV_Target
{
    float2 p=(i.t*2-1)*1.68;
    return lightning(p, a.x, a.y, max(.006,1.7/b.x),mood.z)*col.a;
}

// The dark rim the cockpit's light sits on. a.x: which edge of the screen (0 top, 1 bottom, 2 left, 3 right)
float4 ps_shade(I i) : SV_Target { float u = a.x < .5 ? i.t.y : a.x < 1.5 ? 1 - i.t.y : a.x < 2.5 ? i.t.x : 1 - i.t.x; float k = 1 - u; k = k * k * (3 - 2 * k) * col.a; return float4(col.rgb * k, k); }

// The world outside the visor: clear enough to work through in the middle, dark toward the rim, so light reads as light. a: centre, rim
float4 ps_visor(I i) : SV_Target { float2 p = (i.t * 2 - 1) * float2(1, .96); float d = length(p); float k = lerp(a.x, a.y, smoothstep(.22, 1.12, d)) * col.a; float3 t = col.rgb * (1 - .6 * smoothstep(.3, 1.1, d)); return float4(t * k, k); }

// A reading in cells of light. a: value, cells, presence     b: w, h
float4 ps_meter(I i) : SV_Target
{
    float x = i.t.x * a.y, f = abs(frac(x) - .5), w = max(fwidth(x), .001); float cell = smoothstep(.39 + w * .5, .39 - w * .5, f) * smoothstep(.5, .5 - 2 / b.y, abs(i.t.y - .5)); float lit = step(floor(x) + .5, a.x * a.y); float tip = exp(-abs(i.t.x - a.x) * 16) * lit;
    float3 k = lerp(col.rgb * .55, lerp(col.rgb, ICE, .35 + .5 * tip) * (1 + tip * .5), lit); float al = cell * lerp(.30, 1, lit) * a.z * col.a; return float4(k * al, al);
}

// Holograms: faces of thin light with bright edges, so the far side shows through.  a: 0 box / 1 floor grid, fill or columns, rows
float4 ps_holo(I i) : SV_Target
{
    float2 fw = max(fwidth(i.t), 1e-4);
    if (a.x > .5) { float2 g = i.t * a.yz, gw = max(fwidth(g), 1e-4); float2 d = abs(frac(g - .5) - .5) / gw; float l = saturate(1.2 - min(d.x, d.y)); float2 c = abs(i.t - .5) * 2; float fade = 1 - .6 * ease(max(c.x, c.y)); float al = (l * .60 + .07) * fade * col.a; return float4(lerp(col.rgb, ICE, .15) * al, al); }
    float2 d = min(i.t, 1 - i.t) / fw; float e = saturate(1.5 - min(d.x, d.y)); float3 n = normalize(i.n); float up = saturate(-n.y), lit = .55 + .45 * abs(n.z) + .5 * up; float rise = lerp(.35, 1, i.t.y); if (up > .5) rise = 1.15;
    float scan = .86 + .14 * step(.5, frac(i.h.y * .25)); float f = a.y * rise * scan; float al = saturate(f + e * .85) * col.a; float3 k = col.rgb * f * lit + lerp(col.rgb, ICE, .50) * e * .95; return float4(k * col.a, al);
}

// A streak of light across the eye. a: core thickness 0..1, skew
float4 ps_flare(I i) : SV_Target { float2 p = i.t * 2 - 1; p.y += p.x * p.x * a.y; float x = abs(p.x), th = a.x * pow(saturate(1 - x), 1.6) + .001; float g = exp(-p.y * p.y / (th * th)) * saturate(1 - x), h = exp(-p.y * p.y / (th * th * .05)) * saturate(1 - x * 1.15); float3 k = col.rgb * g * .55 + lerp(col.rgb, 1, .7) * h; return float4(k * col.a, saturate(g * .5 + h) * col.a); }

// The voice: every bar is a moment of real sound, newest at the bottom, rising up both sides as it ages.
// a: inner radius, reach, owner(1)/TITAN(0), presence    b.x: size
float4 ps_voice(I i) : SV_Target
{
    float2 p = (i.t - .5) * b.x; float r = length(p), th = atan2(p.x, p.y); float N = 96; float s = (th / TAU + .5) * N * 2 / 2; float id = floor(s), fr = abs(frac(s) - .5); float age = abs(id + .5 - N * .5);
    int n = (int)min(95, age * 1.9); float lv = hist[n >> 2][n & 3]; float len = 1.5 + lv * a.y; float w = max(fwidth(r), .6);
    float arc = TAU * r / N; float bar = smoothstep(1.25 + w * .5, 1.25 - w * .5, fr * arc) * smoothstep(a.x - w, a.x, r) * smoothstep(a.x + len + w, a.x + len, r); float fade = 1 - age / (N * .5);
    float3 k = lerp(ICE, accent(), .25 + .6 * a.z); float al = bar * (.20 + .80 * fade) * a.w; return float4(k * al * (1 + lv * .7), al);
}

// ---- Lens: bloom and the final write -----------------------------------------------------------------------------------
struct P { float4 h : SV_Position; float2 t : T; };
P vs_full(uint i : SV_VertexID) { P o; o.t = float2(i == 1 ? 2 : 0, i == 2 ? 2 : 0); o.h = float4(o.t.x * 2 - 1, 1 - o.t.y * 2, 0, 1); return o; }
float4 ps_bright(P i) : SV_Target { float4 x = tex.Sample(lin, i.t); float m = max(x.r, max(x.g, x.b)); return float4(x.rgb * saturate((m - .72) / .5), 0); }
float4 ps_down(P i) : SV_Target { float2 d = b.xy; float4 s = tex.Sample(lin, i.t) * 4; s += tex.Sample(lin, i.t + d * float2(-1, -1)) + tex.Sample(lin, i.t + d * float2(1, -1)) + tex.Sample(lin, i.t + d * float2(-1, 1)) + tex.Sample(lin, i.t + d); return s / 8; }
float4 ps_up(P i) : SV_Target { float2 d = b.xy; float4 s = 0; [unroll] for (int y = -1; y <= 1; y++) [unroll] for (int x = -1; x <= 1; x++) s += tex.Sample(lin, i.t + d * float2(x, y)) * (2 - abs(x)) * (2 - abs(y)); return s / 16 * a.x; }
float4 ps_final(P i) : SV_Target
{
    float4 x = tex.Load(int3(i.h.xy, 0)); float3 g = tex2.Sample(lin, i.t).rgb; x.rgb += g * a.x; float3 over_ = max(x.rgb - .82, 0); x.rgb = min(x.rgb, .82) + .18 * (1 - exp(-over_ / .18));
    float dither = (hash(i.h.xy + frac(scr.z)) - .5) / 255; x.rgb += dither * step(.004, x.a); x.a = saturate(x.a); return x;
}
