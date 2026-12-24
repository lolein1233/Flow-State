// Tinta negra reventada contra los bordes: la comparten las fichas, las tarjetas de teclas y el modo sigilo.
#ifndef FLOWSTATE_TINTA
#define FLOWSTATE_TINTA

float hash(float2 p)
{
    float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
    h += dot(h,h.yzx + 33.33);
    return frac((h.x+h.y)*h.z);
}

// Manchones de tinta apretados contra el borde, que se achican hacia adentro. Positivo dentro de la tinta.
float splats(float2 p, float2 size, float cell, float reach, float fat, float seed)
{
    float ink = -1;
    float2 id = floor(p/cell);
    for (int y=-1; y<=1; y++)
    for (int x=-1; x<=1; x++)
    {
        float2 c = id+float2(x,y);
        float2 centre = (c+float2(hash(c+seed),hash(c+seed+31)))*cell;
        float2 gap = size-abs(centre);
        float room = saturate(1-min(gap.x,gap.y)/reach);
        float2 d = p-centre;
        float turn = atan2(d.y,d.x);
        // En las esquinas revienta más grande.
        float radius = fat*cell*room*room*(.4+.6*hash(c+seed+57))*(1+.95*exp(-3.6*(max(gap.x,0)+max(gap.y,0))));
        // Gota gorda, con dos o tres lenguas largas en vez de picos parejos.
        float tongue = pow(saturate(.5+.5*sin(turn*(2+floor(3*hash(c+seed+7)))+6.3*hash(c+seed+3))),7);
        radius *= .9+.07*sin(turn*3+c.x*3)+.55*tongue*hash(c+seed+19);
        float blob = radius-length(d);
        // Las manchas vecinas se funden entre sí.
        float melt = saturate(.5+.5*(blob-ink)/.03);
        ink = lerp(ink,blob,melt)+.03*melt*(1-melt);
    }
    return ink;
}

// Gotas sueltas: una por casilla, si le toca, de tamaños muy distintos.
float dots(float2 p, float cell, float chance, float seed)
{
    float2 id = floor(p/cell);
    float h = hash(id+seed), size = cell*(.05+.36*h*h*h);
    float2 centre = (id+.4+.2*float2(hash(id+seed+3),hash(id+seed+5)))*cell;
    return hash(id+seed+11) < chance ? size-length(p-centre) : -1;
}

// p y extent en la misma unidad, con el centro en cero. spread: cuánto reventó (0..1). calm: dónde el marco va angosto.
// fall: cuánto bajó el chorreo de arriba. Devuelve 1 donde hay tinta.
float inkFrame(float2 p, float2 extent, float spread, float calm, float fallen, float seed)
{
    float2 away = extent-abs(p);
    float near = min(away.x,away.y), corner = exp(-2.7*(away.x+away.y));
    float rim = .012+.012*sin(p.x*5.3+seed)*sin(p.y*6.1+1.7*seed)+.012*hash(floor(p*60))+.05*corner;
    float frame = max(rim*lerp(1,.45,calm)-near,
        max(splats(p,extent,.19,.25,(.9-.5*calm)*lerp(.5,1.05,saturate(corner*1.7)),seed*17),
            splats(p,extent,.065,.3-.14*calm,.6*lerp(.62,1,saturate(corner*2)),seed*29+5)-.003));
    // Salpicado fino, más denso hacia las esquinas, y rayas secas que salen del borde.
    float spray = max(1.25*corner,.55*exp(-8*near))*(1-.6*calm)*smoothstep(.34,.16,near);
    float speck = max(dots(p,.05,spray*.55,seed*7+1),dots(p,.021,spray*.8,seed*7+2));
    float2 scratch = float2(floor((p.x+p.y*.35)*120),seed+3);
    float dry = step(.88,hash(scratch))*step(away.y,(.05+.5*hash(scratch+5))*saturate(corner*2.2))*step(.5,hash(floor(p*float2(120,46))+seed));
    float stem = floor(p.x*30), runs = step(.74,hash(float2(stem,seed+3)))*(.08+.26*hash(float2(stem,seed+11)))*(1-.7*calm);
    float fall = runs*fallen;
    float thin = (.3-abs(frac(p.x*30)-.5))/30;
    if (p.y > 0 && runs > 0) frame = max(frame,min(thin,fall-away.y));
    frame -= .12*(1-spread);
    return max(step(0,frame),max(step(0,speck-.02*(1-spread)),dry))*step(.01,spread);
}
#endif
