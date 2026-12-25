using System.Collections.Generic;
using UnityEngine;

// Una mancha de graffiti que se pinta sola, una y otra vez: la lata dispara desde el centro, el manchón revienta y crece,
// salpica hacia afuera y chorrea. Cada vuelta cae en un lienzo limpio, con otra forma, mientras la anterior se borra.
internal sealed class ManchaViva
{
    // Segundos: lo que tarda en cubrir, en crecer cada disparo, en borrarse la anterior, y la vuelta entera.
    const float Fill = .85f, Grow = .42f, Fade = .4f, Turn = 3.8f;
    const int Max = 24;
    static readonly int Tramo = Shader.PropertyToID("_Tramo"), Tinta = Shader.PropertyToID("_Tinta"), Boquilla = Shader.PropertyToID("_Boquilla"),
        Tramos = Shader.PropertyToID("_Tramos"), Semilla = Shader.PropertyToID("_Semilla"),
        Lienzo = Shader.PropertyToID("_Lienzo"), Anterior = Shader.PropertyToID("_Anterior"), Queda = Shader.PropertyToID("_Queda"),
        Punta = Shader.PropertyToID("_Punta"), Niebla = Shader.PropertyToID("_Niebla");

    // dust: 0 cubre; si no, cuánto polvo suelta por encima.
    struct Disparo { public Vector2 at; public float wide, born, dust; public Color tone; }
    // Pintura que corre: salpicadura hacia afuera o chorreo hacia abajo.
    struct Gota { public Vector2 at, way; public float born, left, wide, thin, haste; }

    readonly Material ink;
    readonly Vector2 centre, half;
    readonly Vector4[] from = new Vector4[Max], tone = new Vector4[Max], nib = new Vector4[Max];
    readonly List<Disparo> shots = new();
    readonly List<Gota> runs = new();
    readonly System.Random dice = new(7);
    RenderTexture now, before;
    Color body, light, edge;
    float time, old;
    int count;

    // El material es el del fondo: su segunda pasada rocía el lienzo.
    public ManchaViva(Material fondo, Vector2 centro, Vector2 medio) { ink = fondo; centre = centro; half = medio; }

    // Desde cero, sin nada pintado.
    public void Open(Color pintura, Color claro, Color borde)
    {
        if (!now)
        {
            now = Canvas();
            before = Canvas();
        }
        Repaint(pintura,claro,borde);
        Clear(before);
        old = 0;
    }

    // Otra mancha encima, con este color; la que estaba se borra.
    public void Repaint(Color pintura, Color claro, Color borde)
    {
        body = pintura;
        light = claro;
        edge = borde;
        (now,before) = (before,now);
        Clear(now);
        old = 1;
        time = 0;
        Plan();
    }

    // Sin movimiento: la mancha entera, quieta.
    public void Finish()
    {
        for (int i = 0; i < 100; i++) Tick(Turn*.0099f);
    }

    public void Tick(float dt)
    {
        if (!now) return;
        float last = time;
        time += dt;
        Vector2 tip = default;
        float jet = 0;
        foreach (var shot in shots)
        {
            if (time < shot.born || last > shot.born+Grow) continue;
            float left = 1-Mathf.Clamp01((time-shot.born)/Grow);
            Add(shot.at,shot.at,shot.wide*(1-left*left*left),shot.dust > 0 ? 0 : 1,shot.tone,shot.dust);
            tip = shot.at;
            jet = left;
        }
        for (int i = runs.Count-1; i >= 0; i--)
        {
            var run = runs[i];
            if (time < run.born) continue;
            float go = run.left*(1-Mathf.Exp(-run.haste*dt));
            var next = run.at+run.way*go;
            // Adelgaza mientras corre y termina en una gota.
            Add(run.at,next,run.wide,0,body,0);
            run.wide = Mathf.Max(run.wide-run.thin*go,4);
            run.at = next;
            run.left -= go;
            if (run.left < 4) { Add(run.at,run.at,run.wide*1.7f,0,body,0); runs.RemoveAt(i); }
            else runs[i] = run;
        }
        Flush();
        old = Mathf.MoveTowards(old,0,dt/Fade);
        ink.SetTexture(Lienzo,now);
        ink.SetTexture(Anterior,before);
        ink.SetFloat(Queda,old);
        ink.SetVector(Punta,new Vector4(tip.x,tip.y,jet,0));
        ink.SetColor(Niebla,light);
        if (time >= Turn) Repaint(body,light,edge);
    }

    // Reparte los disparos de esta vuelta: uno grande al centro, una corona alrededor, y la luz y la sombra en polvo.
    void Plan()
    {
        shots.Clear();
        runs.Clear();
        ink.SetFloat(Semilla,Roll()*90);
        shots.Add(new Disparo { at = centre, wide = half.y*.72f, tone = body });
        const int crown = 9;
        float spin = Roll()*360, side = Roll() < .5f ? 1 : -1;
        for (int i = 0; i < crown; i++)
        {
            float angle = spin+side*(i*360f/crown+(Roll()-.5f)*20), born = .1f+Fill*i/crown;
            Vector2 way = Quaternion.Euler(0,0,angle)*Vector2.right, at = centre+Vector2.Scale(way,half)*Mathf.Lerp(.42f,.62f,Roll());
            float wide = half.y*Mathf.Lerp(.36f,.56f,Roll());
            shots.Add(new Disparo { at = at, wide = wide, born = born, tone = body });
            // El golpe salpica: un brazo que sale disparado y gotas sueltas más allá.
            float thick = Mathf.Lerp(20,38,Roll()), far = Mathf.Lerp(70,210,Roll());
            Vector2 splash = Quaternion.Euler(0,0,(Roll()-.5f)*50)*way;
            runs.Add(new Gota { at = at+splash*wide*.8f, way = splash, born = born+.1f, left = far+wide*.2f, wide = thick, thin = thick*.75f/far, haste = 11 });
            for (int n = 0; n < 3; n++)
            {
                splash = Quaternion.Euler(0,0,(Roll()-.5f)*80)*way;
                runs.Add(new Gota { at = at+splash*(wide+Mathf.Lerp(60,230,Roll())), way = splash, born = born+.14f+.05f*n, left = 26*Roll(), wide = Mathf.Lerp(5,19,Roll()*Roll()), haste = 11 });
            }
            // Lo que cayó abajo chorrea.
            if (way.y < .25f)
                for (int n = 0; n < 2; n++)
                    runs.Add(new Gota { at = at+new Vector2((Roll()-.5f)*wide*1.3f,-wide*.6f), way = Vector2.down, born = born+.35f+.5f*Roll(), left = wide*.4f+Mathf.Lerp(60,260,Roll()*Roll()), wide = Mathf.Lerp(7,13,Roll()), thin = .012f, haste = 1.9f });
        }
        for (int i = 0; i < 3; i++)
        {
            float x = i-1+(Roll()-.5f)*.5f;
            shots.Add(new Disparo { at = centre+new Vector2(x*half.x*.55f,-half.y*.55f), wide = half.y*.5f, born = Fill+.35f+.09f*i, dust = .55f, tone = edge });
            shots.Add(new Disparo { at = centre+new Vector2(x*half.x*.5f-60,half.y*.42f), wide = half.y*.46f, born = Fill+.7f+.09f*i, dust = .85f, tone = light });
        }
    }

    float Roll() => (float)dice.NextDouble();

    void Add(Vector2 a, Vector2 b, float wide, float rough, Color colour, float dust)
    {
        if (count == Max) Flush();
        from[count] = new Vector4(a.x,a.y,b.x,b.y);
        tone[count] = colour.linear;
        nib[count++] = new Vector4(wide,rough,dust,0);
    }

    void Flush()
    {
        if (count == 0) return;
        ink.SetVectorArray(Tramo,from);
        ink.SetVectorArray(Tinta,tone);
        ink.SetVectorArray(Boquilla,nib);
        ink.SetInt(Tramos,count);
        Graphics.Blit(null,now,ink,1);
        count = 0;
        // La interfaz dibuja todas las pasadas del material: sin tramos, la del spray no deja nada en pantalla.
        ink.SetInt(Tramos,0);
    }

    static RenderTexture Canvas() => new(1920,1080,0,RenderTextureFormat.ARGB32) { name = "Mancha de la mochila" };

    static void Clear(RenderTexture canvas)
    {
        var active = RenderTexture.active;
        RenderTexture.active = canvas;
        GL.Clear(false,true,Color.clear);
        RenderTexture.active = active;
    }

    public void Dispose()
    {
        foreach (var canvas in new[] { now, before })
            if (canvas) { canvas.Release(); Object.Destroy(canvas); }
    }
}
