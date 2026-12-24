// TITAN optical assembly. Both renderers compile this source into their own pixel shader.
// Coordinates are in radii. The live gaze moves the emblem behind a fixed convex lens.
static const float3 frost = float3(.88,.98,1), emerald = float3(.13,.89,.68);
static const float3 amberLight = float3(1,.68,.215), ember = float3(1,.115,.215);
static const float revolution = 6.28318531;

float beam(float d, float thickness, float aa)
{
    return 1 - smoothstep(thickness, thickness + aa, abs(d));
}
float sparkNoise(float x) { return frac(sin(x * 72.19 + 3.4) * 2349.537); }
float jagged(float u, float seed)
{
    float x = floor(u);
    return lerp(sparkNoise(x+seed), sparkNoise(x+seed+1), frac(u)) - .5;
}

// A split, tapered T with two stepped vanes on either side. No font or texture is needed.
float sigil(float2 uv, float w)
{
    float2 p = float2(abs(uv.x), uv.y);
    float stem = max(max(p.x-.082, p.y + 1.45*p.x-.47), -.23-p.y);
    float crown = max(max(p.y+.13, -.264-p.y), p.x + .52*p.y-.35);
    float vane1 = max(max(abs(p.y+.37*p.x-.06)-.055, .132-p.x), p.x+.65*p.y-.383);
    float vane2 = max(max(abs(p.y+.50*p.x-.25)-.050, .132-p.x), p.x+.48*p.y-.367);
    return 1-smoothstep(-w*.55, w*.55, min(min(stem,crown),min(vane1,vane2)));
}

// Radial crystal plates divide along two different planes and grow from the outside in.
float3 hardening(float2 p, float r, float angle, float timeFlow, float solid, float w, float3 heat)
{
    float section = angle * 16/revolution + 8;
    float index = floor(section);
    float x = frac(section)-.5;
    float size = sparkNoise(index);
    float tip = .87 - (.28 + .23*size)*solid;
    float ridge = r-tip - abs(x-.085)*.53;
    float seam = min(.488-abs(x),ridge);
    float edge = beam(seam, .005, w);
    float3 face = lerp(float3(.055,.08,.095), frost, .17 + .29*size);
    float shine = pow(saturate(cos(angle*2 + timeFlow*1.2 + 1.3*size)), 9);
    face = lerp(face, heat, .28);
    face *= (.29 + .65*step(x,.085))*(.52 + .70*shine);
    face += frost*(edge*.57 + beam(x-.085, .005,w)*.38)*(.42+shine);
    return face*smoothstep(-w,w,seam)*(1-smoothstep(.81,.87,r))*solid;
}

float3 energyCore(float2 p, float2 gaze, float flow, float charge, float solid, float surge, float voice, float light, float gold, float w)
{
    float rr = length(p);
    float3 normal = float3(p,sqrt(saturate(1-dot(p,p))));
    float2 q = p - gaze*(.54*normal.z);
    float r = length(q), phi = atan2(q.y, q.x + .00001);
    float3 heat = lerp(ember,amberLight,gold);
    float3 aura = lerp(emerald,heat,charge);
    float glow = .52+.21*sin(flow*2.8)+.36*voice;
    float3 body = float3(.021,.047,.053)*(.8 + normal.z);
    body += aura*(.15*exp(-abs(r-.655)*12) + .095*exp(-r*3));
    float rotor = .5+.5*cos(2*phi - flow*1.45);
    float gate = smoothstep(.1,.22,abs(sin(2*phi-flow*.35+.35)));
    float3 calm = emerald*(beam(r-.663,.022,w)*gate*(.56+.54*rotor)+beam(r-.736,.007,w)*.55);
    calm += frost*(beam(r-.625-.015*voice,.005,w)*(.42+.28*rotor) + beam(r-.66,.018,w)*pow(rotor,14));
    calm += sigil(q,w)*lerp(frost,emerald,.37*smoothstep(-.15,.45,q.y))*(1+.20*glow);
    calm += emerald*.20*glow*exp(-r*r*5);
    body += calm*(1-smoothstep(.05,.64,charge));

    if (charge > .001)
    {
        float openEye = smoothstep(.08,.88,charge);
        float2 t = float2(abs(q.x), q.y + .065*q.x*q.x);
        float lid = .385*openEye*(1 - pow(saturate(t.x/.85),1.48));
        float eyeDist = max(abs(t.y)-lid, t.x-.85);
        float inner = 1-smoothstep(-w,w,eyeDist);
        float fibre = .5+.5*sin(47*phi+sin(15*phi)*2.7 + r*13 + flow);
        float3 sclera = heat*(.12+.27*exp(-abs(eyeDist)*16));
        float radius = .30 + .014*voice;
        float3 iris = lerp(amberLight,heat,smoothstep(.13,.33,r))*(.65+.37*fibre);
        iris += frost*(beam(r-radius,.009,w)*.9+beam(r-.245,.005,w)*.45);
        float pupil = abs(q.x) + abs(q.y)*.29 - .082;
        iris = lerp(float3(.016,.009,.025),iris,smoothstep(-w,w,pupil));
        iris += amberLight*beam(pupil,.009,w) + frost*exp(-75*length(q));
        float3 eye = lerp(sclera,iris,1-smoothstep(radius+w,radius+2*w,r));
        float3 crystal = hardening(q,r,phi,flow,solid,w,heat);
        float band = abs(eyeDist);
        body += charge*(crystal*(1-inner)+eye*inner+heat*(.39*exp(-band*17)+.68*beam(eyeDist,.027,w))
                     +amberLight*beam(eyeDist,.012,w)*.76+frost*beam(eyeDist,.004,w)*.56);
        body += heat*surge*exp(-abs(r-.9+.65*solid)*15);
    }
    // A fixed rim and specular reflection give parallax as the core follows the cursor.
    float spec = saturate(dot(normal,normalize(float3(-.40,-.61,.69))));
    body = lerp(body, float3(.07,.09,.105),smoothstep(.856,.952,rr));
    body += aura*(.65*beam(rr-.9,.011,w)+.42*beam(rr-.987,.011,w));
    body += frost*(.31*pow(spec,34)+.48*pow(spec,210)+.23*pow(1-normal.z,3));
    return body*(.38+.62*light)*(1+.23*surge);
}

// A short-lived branching discharge. The filament path changes only at the start of a pulse.
float4 lightning(float2 p, float phase, float surge, float w, float gold)
{
    float r=length(p);
    float theta=atan2(p.y,p.x+.00001);
    float h=theta*8/revolution + 8;
    float seed=floor(h)*91 + floor(phase*13)*17;
    float u=(r-.47)/1.18;
    float x=frac(h)-.5;
    float bolt=jagged(u*7,seed)*.42 + jagged(u*19,seed+43)*.18 + jagged(u*51,seed+5)*.062;
    float mainPath=abs(x-bolt);
    float branch=abs(x-bolt*.78-(u-.40)*.76);
    float amp=saturate((sparkNoise(seed+7)+.32)*surge)*smoothstep(0,.12,u)*(1-smoothstep(.64,1,u));
    float core=beam(mainPath,.004,w)+beam(branch,.002,w)*.68*smoothstep(.39,.45,u);
    float3 colour=lerp(lerp(ember,amberLight,gold),amberLight,.63);
    return float4((frost*core*1.4 + colour*exp(-mainPath*22)*.8)*amp,saturate((core+.34*exp(-mainPath*13))*amp));
}
