// Plantilla trazada con las proporciones de la referencia de Maikol, en unidades
// de medio ancho. Las curvas se evalúan a la resolución del objetivo en pantalla.
float boxDist(float2 p, float2 size)
{
    float2 d=abs(p)-size;
    return length(max(d,0))+min(max(d.x,d.y),0);
}
float segment(float2 p, float2 a, float2 b)
{
    float2 v=b-a;
    return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
}
float stencil(float2 p)
{
    float2 q=float2(abs(p.x),p.y);
    float2 crown=abs((q-float2(0,.235))/float2(.822,.755));
    float2 jaw=(q-float2(0,.235))/float2(.822,1.228);
    float face=q.y>.235 ? (pow(crown.x,2.62)+pow(crown.y,2.62)-1)*.31
                        : (length(jaw)-1)*.93;
    float eye=length(q-float2(.39,.128))-.256;
    float tab=boxDist(q-float2(.956,.144),float2(.044,.113));
    return min(max(face,-eye),tab);
}

// Dos pequeñas fugas de esmalte. Se alargan sólo al imprimir la máscara.
float drip(float2 p, float2 origin, float amount, float width)
{
    p=origin-p;
    float tip=length(p-float2(0,amount))-width*1.63;
    return min(tip,boxDist(p-float2(0,amount*.5),float2(width,amount*.5)));
}
half3 badge(float2 p,half3 baseColor,float aa)
{
    float2 q=p-float2(0,.721);
    float frame=boxDist(q,float2(.176,.076))-.028;
    float player=length(q-float2(.066,.074))-.021;
    player=min(player,segment(q,float2(.062,.034),float2(.075,-.021))-.028);
    player=min(player,segment(q,float2(.068,.026),float2(.154,.029))-.011);
    player=min(player,segment(q,float2(.078,-.015),float2(.011,-.091))-.014);
    player=min(player,segment(q,float2(.08,-.018),float2(.136,-.046))-.014);
    player=min(player,segment(q,float2(.131,-.04),float2(.141,-.081))-.012);
    half3 color=lerp(half3(.009,.006,.40),half3(1,.006,.008),smoothstep(.058,.085,q.x));
    color=lerp(color,1,1-smoothstep(-aa,aa,player));
    return lerp(baseColor,color,1-smoothstep(-aa,aa,frame));
}
half4 stamp(float2 pos)
{
    if (_Flight.y<0) return 0;
    float since=_Flight.z;
    float first=_Flight.y;
    float rise=smoothstep(0,.065,since);
    float settle=smoothstep(.065,.24,since);
    float punch=rise-settle;
    float fresh=1-step(.5,first-since);
    float size=1+(.23*fresh+.095)*punch-.38*fresh*(1-rise);
    float rotation=.065+.13*punch-.17*(1-rise)*fresh;
    float cs=cos(rotation), sn=sin(rotation);
    float2 p=float2(cs*pos.x-sn*pos.y,sn*pos.x+cs*pos.y)/size;
    float aa=clamp(fwidth(p.x)*.68,.006,.07);
    float grit=seed(floor(p*72));
    float tooth=(noise(p*24)-.5)*.029+(grit-.5)*.016;
    float border=stencil(p)+tooth;
    float lengthen=smoothstep(.09,.77,first);
    float2x2 turn=float2x2(cos(_Turn),-sin(_Turn),sin(_Turn),cos(_Turn));
    float2 fall=mul(turn,p);
    float leak=min(drip(fall,mul(turn,float2(.43,-.74)),lengthen*.43,.022),
                   drip(fall,mul(turn,float2(-.56,-.59)),lengthen*.32,.018));
    float face=min(border,leak);
    float printMask=1-smoothstep(-aa,aa,face);
    float key=1-smoothstep(.054,.054+aa,face);
    float shift=.075+.16*punch;
    float pink=1-smoothstep(.026,.026+aa,stencil(p+float2(shift,shift*.76))+tooth);
    float green=1-smoothstep(.026,.026+aa,stencil(p-float2(shift,shift*.56))+tooth);
    float2 sprayUV=p*9;
    float freckles=spray(sprayUV)+.6*spray(sprayUV*2.3);
    float inkMist=saturate(1.2-max(0,border)*2.4)*saturate(.08+freckles+.12*grit);

    // Latigazos afilados de aerosol alrededor del sello al llegar la estela.
    float r=length(pos);
    float sector=atan2(pos.y,pos.x+.00001)*2.387;
    float rand=seed(floor(sector).xx);
    float beam=abs(frac(sector)-.5+.34*(rand-.5));
    float reach=1.2+rand*.72;
    float rim=smoothstep(.78,1.17,r)*(1-smoothstep(reach-.12,reach,r));
    float ray=1-smoothstep(.012,.06+.13*saturate(reach-r),beam);
    float burst=rim*ray*(1-smoothstep(.09,.31,since));
    half3 c=lerp(_Mint,_Carmine,step(.5,p.x));
    c=lerp(c,_Carmine,pink);
    c=lerp(c,_Mint,green);
    c=lerp(c,lerp(_Mint,1,step(.52,rand)),burst);
    c=lerp(c,_Ink,key);
    c=lerp(c,badge(p,half3(1,1,.985)*(1-.044*grit),aa),printMask);
    float cover=max(max(max(pink,green),key),max(burst,inkMist));
    float wipe=1-smoothstep(-.18,.13,p.x-.36*p.y+tooth*6+1.33-2.75*smoothstep(0,.108,first));
    return half4(c,saturate(cover*max(wipe,burst)));
}
