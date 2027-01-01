using FlowState.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Con la ciudad marcada todavía viva atrás: DEJA TU HUELLA cae en Neutro, letra por letra, se junta arriba y deja sitio al logo del menú, que se pinta igual que allá.
internal sealed partial class ObraSequence
{
    const float CardSeconds = 10, GatherAt = 2.3f, GatherSeconds = .6f, LogoAt = 2.55f, CardFade = 9.2f, Veil = .7f, LogoVeil = .86f;
    // Cuándo cae cada renglón y cuánto tarda en caer la letra siguiente.
    static readonly float[] Lands = { .3f, 1.05f };
    const float NextLetter = .065f, Falling = .2f;
    // Copias hacia atrás que le dan cuerpo a la letra.
    const int Depth = 9;

    sealed class Renglon
    {
        public RectTransform root;
        public readonly LetraViva[] layers = new LetraViva[Depth+1];
        public LetraViva.Regla[] rules;
        public Vector2 big, small;
        public float bigSize, smallSize;
    }

    RectTransform card;
    CanvasGroup cardFade;
    readonly Renglon[] lines = new Renglon[2];
    RawImage logoImage;
    GameObject booth;
    MenuLogoMotion living;
    RenderTexture logoPrint;
    float cardClock;

    // Cada letra que cae es un golpe: 1 al tocar y se apaga enseguida.
    float Knock(float t)
    {
        float knock = 0;
        for (int row = 0; row < lines.Length; row++)
            for (int i = 0; i < lines[row].layers[0].Text.Length; i++)
            {
                float since = t-Lands[row]-NextLetter*i-Falling*.6f;
                if (since > 0) knock = Mathf.Max(knock,Mathf.Exp(-7*since));
            }
        return knock;
    }

    // La ciudad se enciende con cada golpe y se apaga otro poco para que mande el logo.
    float CardVeil(float t) => Mathf.Lerp(Mathf.Lerp(Veil,LogoVeil,Ease((t-GatherAt)/1.6f))-(card ? .34f*motion*Knock(t) : 0),1,Ease((t-CardFade)/(CardSeconds-CardFade)));

    void CardShot(float t)
    {
        if (!card) BuildCard();
        CityShot();
        // La ciudad sigue pasando despacio detrás y acusa cada golpe.
        float knock = motion*Knock(t);
        camera.transform.position += (camera.transform.right*.8f+camera.transform.forward)*(1.5f*motion*(time-InviteFade));
        camera.fieldOfView -= 2.2f*knock;

        float dt = Mathf.Max(0,t-cardClock), u = Mathf.Clamp01((t-GatherAt)/GatherSeconds)-1;
        cardClock = t;
        // Llega pasado y vuelve.
        float gather = motion > 0 ? 1+2.3f*u*u*u+1.3f*u*u : 1;
        foreach (var line in lines)
        {
            line.root.anchoredPosition = Vector2.LerpUnclamped(line.big,line.small,gather);
            line.root.localScale = Vector3.one*Mathf.LerpUnclamped(line.bigSize,line.smallSize,gather);
            for (int i = 0; i <= Depth; i++) line.layers[i].Move(line.rules[i],dt);
        }
        living.Evaluate(t-LogoAt);
        logoImage.rectTransform.localScale = Vector3.one*(1+motion*(.012f*Mathf.Sin(t*1.7f)+.1f*Mathf.Exp(-3*Mathf.Max(0,t-LogoAt))));
        // En una ventana angosta se achica para caber entera.
        card.localScale = Vector3.one*Mathf.Min(1,screen.rect.width/1800);
        card.anchoredPosition = new Vector2(LetraViva.Boil(1,t,24),LetraViva.Boil(2,t,24))*(11*knock);
        cardFade.alpha = 1-Ease((t-CardFade)/(CardSeconds-CardFade));
    }

    // back: 0 es la cara y Depth lo más hondo. Las de atrás caen con la suya, corridas hacia abajo.
    LetraViva.Gesto Letter(int row, int i, int back)
    {
        float t = cardClock, since = t-Lands[row]-NextLetter*i, u = motion > 0 ? Mathf.Clamp01(since/Falling) : since > 0 ? 1 : 0;
        float landed = Mathf.Max(0,since-Falling*.6f), ring = motion*Mathf.Exp(-6*landed)*Mathf.Sin(landed*26)*(u < 1 ? 0 : 1);
        // Mientras se juntan arriba, las letras se quedan un poco atrás. Después una ola las recorre cada tanto.
        float lag = motion*Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-GatherAt-.022f*i)/.5f));
        float wave = t > GatherAt+1 ? LetraViva.Hop(i+7*row,t-GatherAt-1,3.2f,.055f,.42f) : 0;
        float air = 1-u, body = 1+2.2f*air*motion+.25f*Mathf.Sin(t*1.3f)*motion;
        var pose = new LetraViva.Gesto {
            shift = new Vector2(0,motion*(46*wave-70*lag+4*LetraViva.Boil(i+9*row,t,7))+5*Mathf.Sin(i*2.4f+row)),
            turn = 2.2f*Mathf.Sin(i*4.1f+row*2)+motion*(7*ring+(i%2 == 0 ? 26 : -26)*air-5*wave+1.1f*LetraViva.Boil(i+40,t,7)),
            size = LetraViva.Stamp(u,1+2.6f*motion)*(1+.07f*ring+motion*.08f*wave), alpha = u > 0 ? 1 : 0 };
        pose.shift += new Vector2(3.4f+1.6f*motion*Mathf.Sin(t*.9f),-4.6f)*(back*body);
        // Cae blanca, se enfría a crema y la ola la tiñe de menta.
        pose.ink = back == Depth ? MissionSticker.Ink : back > 0 ? Color32.Lerp(MissionSticker.Pink,new Color32(122,16,84,255),(back-1f)/(Depth-2)) :
            Color32.Lerp(Color32.Lerp(MissionSticker.Cream,Color.white,Mathf.Exp(-5*landed)),MissionSticker.Mint,.9f*wave);
        return pose;
    }

    void BuildCard()
    {
        // Queda encima del velo de la película.
        card = Panel("Deja tu huella",screen,0,0,1920,1080);
        cardFade = card.gameObject.AddComponent<CanvasGroup>();
        cardClock = 0;

        // El logo del menú está hecho en el espacio, no en la interfaz: una cámara aparte, bajo la ciudad, lo filma sobre nada.
        booth = Object.Instantiate(invite.logo,Vector3.down*4000,Quaternion.identity);
        living = booth.GetComponent<MenuLogoMotion>();
        var lens = new GameObject("Cámara del logo").AddComponent<Camera>();
        lens.transform.SetParent(booth.transform,false);
        foreach (var layer in living.layers)
        {
            layer.material.SetVector("_HeroPosition",lens.transform.position);
            // Aquí no pasa por el tono del menú: va con sus colores de imprenta.
            layer.material.SetFloat("_PrintTone",0);
        }
        var box = living.layers[0].bounds;
        lens.transform.rotation = Quaternion.LookRotation(box.center-lens.transform.position);
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = Color.clear;
        lens.allowHDR = false;
        lens.farClipPlane = 40;
        lens.fieldOfView = 2*Mathf.Atan(box.extents.y/Vector3.Distance(box.center,lens.transform.position))*Mathf.Rad2Deg;
        lens.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        lens.targetTexture = logoPrint = new RenderTexture(2048,Mathf.RoundToInt(2048*box.size.y/box.size.x),16,RenderTextureFormat.ARGB32);
        const float wide = 1560;
        logoImage = Panel("Logo",card,0,-12,wide,wide*box.size.y/box.size.x).gameObject.AddComponent<RawImage>();
        logoImage.raycastTarget = false;
        logoImage.texture = logoPrint;
        logoImage.material = new Material(Resources.Load<Shader>("UI/LogoSobreFondo"));

        string[] says = { "DEJA TU", "HUELLA" };
        const float type = 300, gap = 65, across = 1440;
        var widths = new float[2];
        for (int row = 0; row < 2; row++)
        {
            var line = lines[row] = new Renglon { root = Panel(says[row],card,0,0,0,0), rules = new LetraViva.Regla[Depth+1] };
            for (int back = Depth; back >= 0; back--)
            {
                var label = Label(line.root,0,0,4000,600,voice,type,Color.white);
                label.enableAutoSizing = false;
                label.fontSize = type;
                label.name = back == 0 ? "Cara" : "Canto";
                if (back == 0 || back == Depth)
                {
                    label.outlineColor = MissionSticker.Ink;
                    label.outlineWidth = back == 0 ? .1f : .3f;
                }
                int r = row, b = back;
                line.layers[back] = new LetraViva(label);
                line.layers[back].Write(says[row]);
                line.rules[back] = (i,_) => Letter(r,i,b);
                widths[row] = label.textBounds.size.x;
            }
        }
        // Primero dos renglones que llenan la pantalla; después, uno solo del ancho del logo y pegado a él: se leen como una sola marca, al centro.
        float small = (across-gap)/(widths[0]+widths[1]);
        for (int row = 0; row < 2; row++)
        {
            var line = lines[row];
            line.big = new Vector2(0,row == 0 ? 215 : -165);
            line.bigSize = (row == 0 ? 1320 : 1560)/widths[row];
            line.smallSize = small;
            line.small = new Vector2((row == 0 ? -1 : 1)*(across-widths[row]*small)*.5f,272);
        }
    }

    void DisposeCard()
    {
        if (!card) return;
        Object.Destroy(logoImage.material);
        Object.Destroy(card.gameObject);
        foreach (var layer in living.layers) if (layer) Object.Destroy(layer.material);
        Object.Destroy(booth);
        logoPrint.Release();
        Object.Destroy(logoPrint);
        card = null;
    }
}