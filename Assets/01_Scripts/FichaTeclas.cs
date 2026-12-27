using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tarjeta de teclas al pie de la pantalla: un brochazo cruza, deja el papel y se difumina en el borde salpicado; encima se escribe el título y se timbran las teclas.
// Todo se lee antes de medio segundo. No detiene el juego. Las teclas se turnan para mostrar lo suyo y cada palabra hace lo que dice: Camina camina, Salta salta.
// La que el jugador aprieta revienta en pintura y queda marcada; con todas usadas, la tarjeta lo celebra.
internal sealed class FichaTeclas
{
    static readonly int Beat = Shader.PropertyToID("_Beat"), Size = Shader.PropertyToID("_Size"), Leave = Shader.PropertyToID("_Leave"),
        Hits = Shader.PropertyToID("_Hits"), Splat = Shader.PropertyToID("_Splat"), Route = Shader.PropertyToID("_Route");
    // Medidas del dibujo; en pantalla va a la mitad, para que no tape al jugador. Splash: aire alrededor del papel para la pintura.
    const float Margin = 62, Title = 330, Gap = 44, Height = 214, Splash = 90, Scale = .56f;
    const float LetterAt = .1f, LetterStep = .02f, KeyAt = .15f, KeyStep = .05f, StampSeconds = .14f, LeaveSeconds = .3f, RouteEvery = 2.7f;
    readonly GameObject sheet;
    readonly CanvasGroup group;
    readonly RectTransform card;
    readonly Material paper;
    readonly LetraViva title;
    readonly RectTransform[] stamps;
    readonly CanvasGroup[] faces;
    readonly Image[] blocks;
    readonly TMP_Text[] words;
    readonly string[] labels, verbs;
    readonly LetraViva[] deeds;
    readonly LetraViva.Regla[] deedRules;
    // Las letras de W A S D, que se prenden de a una.
    LetraViva cross;
    LetraViva.Regla crossRule;
    int crossAt = -1;
    // Manchas en el papel, una por tecla usada: lugar, edad y semilla.
    readonly Vector4[] hits = new Vector4[6];
    // De la tecla que marca el objetivo sale un rastro: desde dónde, hasta dónde y a qué altura.
    Vector3 route;
    // Cuánto está hundida cada tecla y cuándo se usó por primera vez.
    readonly float[] press, act, usedAt, homes;
    readonly float motion;
    float seconds;
    readonly bool stroke, stays;
    readonly TMP_Text status;
    readonly LetraViva.Regla letters;
    readonly float period;
    float time, clock, gone, allAt = -1;
    // La de arriba se guarda al rato y vuelve cuando su renglón cambia. Quien ya usó todas las teclas la necesita menos.
    internal const float Stay = 7, Learned = 2.5f;
    float saidAt, away;

    // teclas: "[SHIFT]  Corre     [ESPACIO]  Salta". Con segundos infinitos se queda arriba, y bajo el título va un renglón que cambia con Say.
    public FichaTeclas(string titulo, string teclas, Color32 tono, float segundos, TMP_FontAsset rotulo, TMP_FontAsset texto)
    {
        seconds = segundos;
        stays = float.IsPositiveInfinity(segundos);
        // Con el movimiento reducido todo se mueve menos, como en el resto de la interfaz. Sólo en cero queda quieta y sin brochazo.
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1));
        stroke = motion > 0;
        sheet = new GameObject("Teclas · "+titulo,typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
        var canvas = sheet.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = sheet.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        group = sheet.GetComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;

        // Cada tecla con su acción debajo, todas en una fila. La columna es tan ancha como lo más largo de las dos.
        var keys = Regex.Matches(teclas,@"\[(.+?)\]\s*([^\[]+)");
        var columns = new float[keys.Count];
        float row = 0;
        for (int i = 0; i < keys.Count; i++)
        {
            columns[i] = Mathf.Max(68,20*keys[i].Groups[1].Length+36,21*keys[i].Groups[2].Value.Trim().Length);
            row += columns[i]+Gap;
        }
        var size = new Vector2(Margin+Title+row+Margin-Gap*.5f,Height);
        var sheetPaper = new GameObject("Papel",typeof(RectTransform)).AddComponent<RawImage>();
        card = sheetPaper.rectTransform;
        card.SetParent(sheet.transform,false);
        card.anchorMin = card.anchorMax = new Vector2(.5f,stays ? 1 : 0);
        card.sizeDelta = size+Vector2.one*Splash*2;
        card.anchoredPosition = new Vector2(0,Height*.5f*Scale+30);
        card.localRotation = Quaternion.Euler(0,0,-1);
        sheetPaper.raycastTarget = false;
        sheetPaper.color = tono;
        paper = new Material(Resources.Load<Shader>("Graffiti/FichaPapel"));
        paper.SetVector(Size,new Vector4(size.x,size.y,Splash));
        paper.SetFloat("_Seed",titulo.Length);
        paper.SetFloat("_Reduced",stroke ? 0 : 1);
        paper.SetColor(Splat,tono.r == ObraFicha.Mint.r ? ObraFicha.Paper : ObraFicha.Mint);
        sheetPaper.material = paper;

        float x = -size.x*.5f+Margin;
        var name = ObraFicha.Words(card,titulo,rotulo,new(x+Title*.5f-Gap*.5f,stays ? 30 : 0),new(Title-Gap,stays ? 100 : 130),88,TextAlignmentOptions.Center);
        name.enableAutoSizing = true;
        name.fontSizeMin = 50;
        name.fontSizeMax = 88;
        name.rectTransform.localRotation = Quaternion.Euler(0,0,3);
        title = new LetraViva(name);
        title.Write(titulo);
        letters = Letter;
        if (stays)
        {
            status = ObraFicha.Words(card,"",texto,new(x+Title*.5f-Gap*.5f,-52),new(Title-Gap+20,70),62,TextAlignmentOptions.Center);
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.enableAutoSizing = true;
            status.fontSizeMin = 30;
            status.fontSizeMax = 62;
        }
        x += Title;
        stamps = new RectTransform[keys.Count];
        faces = new CanvasGroup[keys.Count];
        blocks = new Image[keys.Count];
        words = new TMP_Text[keys.Count];
        labels = new string[keys.Count];
        press = new float[keys.Count];
        act = new float[keys.Count];
        homes = new float[keys.Count];
        verbs = new string[keys.Count];
        deeds = new LetraViva[keys.Count];
        deedRules = new LetraViva.Regla[keys.Count];
        period = Mathf.Max(2.4f,.75f*keys.Count+.5f);
        usedAt = new float[keys.Count];
        for (int i = 0; i < keys.Count; i++)
        {
            float middle = x+columns[i]*.5f, wide = Mathf.Max(68,20*keys[i].Groups[1].Length+36);
            stamps[i] = (RectTransform)new GameObject("Tecla",typeof(RectTransform),typeof(CanvasGroup)).transform;
            stamps[i].SetParent(card,false);
            stamps[i].anchoredPosition = new(middle,26);
            homes[i] = middle;
            faces[i] = stamps[i].GetComponent<CanvasGroup>();
            labels[i] = keys[i].Groups[1].Value;
            usedAt[i] = -1;
            ObraFicha.Key(stamps[i],texto,labels[i],"",new(-wide*.5f,0),null);
            // Después de la sombra van la tecla y su letra.
            blocks[i] = stamps[i].GetChild(1).GetComponent<Image>();
            words[i] = ObraFicha.Words(card,keys[i].Groups[2].Value.Trim(),texto,new(middle,-44),new(columns[i]+Gap,52),48,TextAlignmentOptions.Center);
            words[i].textWrappingMode = TextWrappingModes.NoWrap;
            int own = i;
            verbs[i] = words[i].text;
            deeds[i] = new LetraViva(words[i]);
            deeds[i].Write(verbs[i]);
            deedRules[i] = (letter,_) => Deed(own,letter);
            if (labels[i] == "W A S D")
            {
                crossAt = i;
                cross = new LetraViva(stamps[i].GetChild(2).GetComponent<TMP_Text>());
                cross.Write(labels[i]);
                crossRule = CrossLetter;
            }
            if (verbs[i].EndsWith("objetivo")) route = new(middle+wide*.5f+10,middle+columns[i]*.5f-14,30);
            x += columns[i]+Gap;
        }
        Tick(false);
    }

    // El renglón bajo el título, que cambia mientras se pinta.
    public void Say(string line)
    {
        if (status.text == line) return;
        status.text = line;
        saidAt = time;
    }

    // Se descuelga ahora, aunque le quedara tiempo.
    public void Dismiss() => seconds = Mathf.Min(seconds,time+LeaveSeconds);

    // Falso cuando ya se fue.
    public bool Tick(bool hidden)
    {
        if (!sheet) return false;
        // Sin brochazo, el papel aparece y se va fundido.
        group.alpha = hidden ? 0 : stroke ? 1 : Mathf.Clamp01(time/.12f)*Mathf.Clamp01((seconds-time)/.15f);
        clock = motion > 0 ? time : 9;
        float leave = motion > 0 ? Mathf.Clamp01((time-seconds+LeaveSeconds)/LeaveSeconds) : 0;
        gone = 1-Mathf.Clamp01(leave*3);
        // Sube de golpe desde abajo y se pasa un poco; el brochazo la empuja; después queda meciéndose, mal pegada, y al irse se descuelga.
        float knock = Mathf.Exp(-5*clock)*motion, rise = Mathf.Clamp01(clock/.3f), climb = (1-rise)*(1-rise)*(1-2.4f*rise);
        float party = allAt >= 0 ? motion*Mathf.Exp(-4*(time-allAt))*Mathf.Sin((time-allAt)*22) : 0;
        float rest = stays && time-saidAt > (allAt >= 0 ? Learned : Stay) ? 1 : 0;
        away = motion > 0 ? Mathf.MoveTowards(away,rest,Time.unscaledDeltaTime/.35f) : rest;
        card.localScale = Vector3.one*Scale*(1+.05f*knock*Mathf.Cos(15*clock)+.07f*Mathf.Abs(party));
        card.localRotation = Quaternion.Euler(0,0,-1+motion*1.1f*Mathf.Sin(clock*1.6f)-5*knock*Mathf.Sin(13*clock)+3*party-4*leave*leave);
        card.anchoredPosition = new Vector2(motion*4*Mathf.Sin(clock*.9f),(Height*.5f*Scale+34-motion*190*climb)*(stays ? -1 : 1)+motion*4*Mathf.Sin(clock*2.3f)-30*leave*leave+260*away*away);
        paper.SetFloat(Beat,clock);
        paper.SetFloat(Leave,leave*leave*(3-2*leave));
        title.Move(letters,0);
        cross?.Move(crossRule,0);
        bool all = true;
        for (int i = 0; i < stamps.Length; i++)
        {
            // Cada tecla cae grande, se aplasta un poco y queda; su palabra se escribe justo después.
            float hit = Mathf.Clamp01((clock-KeyAt-KeyStep*i)/StampSeconds);
            bool held = !hidden && hit >= 1 && Held(labels[i]);
            if (held && usedAt[i] < 0) usedAt[i] = time;
            bool used = usedAt[i] >= 0;
            all &= used;
            // Se turnan para mostrarse, una tras otra. La mano del jugador manda.
            // La que se queda enseña un rato y después no distrae.
            float turn = clock > .9f && (!stays || clock < 9) ? LetraViva.Hop(i,clock-.9f,period,.75f,.8f) : 0;
            act[i] = Mathf.MoveTowards(act[i],held ? 1 : turn,Time.unscaledDeltaTime/.12f);
            press[i] = held || used ? Mathf.MoveTowards(press[i],held ? 1 : 0,Time.unscaledDeltaTime/.07f) : motion*Mathf.SmoothStep(0,1,turn*1.6f);
            float pop = used ? Mathf.Clamp01((time-usedAt[i])/.32f) : 1, splash = motion*Mathf.Sin(pop*Mathf.PI)*(1-pop);
            // Cada tecla actúa: el mouse mira a los lados, SHIFT vibra de apuro, ESPACIO salta, la del objetivo late.
            var play = labels[i] switch
            {
                "MOUSE" => new Vector2(13*Look*(.35f+.65f*act[i]),0),
                "SHIFT" => new Vector2(3.4f*LetraViva.Boil(i,clock,24),1.6f*LetraViva.Boil(i+9,clock,24))*act[i],
                "ESPACIO" => new Vector2(0,17*Jump(0)*act[i]),
                _ => Vector2.zero
            }*(1.35f*motion);
            float beat = route.z > 0 ? .13f*motion*Mathf.Exp(-5*Mathf.Repeat(clock-.9f,RouteEvery))*(clock > .9f ? 1 : 0) : 0;
            stamps[i].localScale = Vector3.one*(LetraViva.Stamp(hit,1.6f)+.4f*splash+.07f*motion*act[i]+beat);
            stamps[i].localRotation = Quaternion.Euler(0,0,(i%2 == 0 ? 11 : -11)*splash+motion*(1.8f*Mathf.Sin(clock*1.9f+i*1.7f)+9*(1-hit))-play.x*.35f);
            stamps[i].anchoredPosition = new Vector2(homes[i]+play.x,26+play.y-46*leave*leave*(1+i%2));
            // La tecla baja hasta su sombra.
            var top = ((RectTransform)stamps[i].GetChild(0)).anchoredPosition+new Vector2(-12,8)*(1-.8f*press[i]);
            for (int j = 1; j < 3; j++) ((RectTransform)stamps[i].GetChild(j)).anchoredPosition = top;
            blocks[i].color = Color32.Lerp(ObraFicha.Ink,ObraFicha.Pink,used ? pop*3 : 0);
            faces[i].alpha = hit > 0 ? gone : 0;
            words[i].rectTransform.anchoredPosition = new Vector2(homes[i],-44+4*press[i]+16*splash);
            deeds[i].Move(deedRules[i],0);
            if (i < hits.Length) hits[i] = used ? new Vector4(homes[i],30,motion > 0 ? time-usedAt[i] : 9,i+1) : Vector4.zero;
        }
        if (all && allAt < 0) allAt = time;
        paper.SetVectorArray(Hits,hits);
        if (route.z > 0) paper.SetVector(Route,new Vector4(route.x,route.y,route.z,motion > 0 ? clock > .9f ? Mathf.Repeat(clock-.9f,RouteEvery) : -1 : 1.2f));
        if (!hidden) time += Time.unscaledDeltaTime;
        if (time < seconds) return true;
        Dispose();
        return false;
    }

    // El título: letras timbradas que respiran, y una ola que las tiñe. Al usarlas todas saltan juntas.
    LetraViva.Gesto Letter(int i, float age)
    {
        float t = Mathf.Clamp01((clock-LetterAt-LetterStep*i)/.15f), hop = clock > 1 ? LetraViva.Hop(i,clock-1,2.2f,.055f,.36f) : 0;
        if (allAt >= 0) hop = Mathf.Max(hop,1.5f*LetraViva.Hop(i,Mathf.Min(time-allAt,8),9,.04f,.4f));
        return new() { shift = new(0,motion*(19*hop+2*LetraViva.Boil(i,clock)+2.2f*Mathf.Sin(clock*3-i*.7f))), turn = motion*(2.4f*LetraViva.Boil(i+40,clock)-9*hop)+20*(1-t),
            size = LetraViva.Stamp(t,1.9f)+motion*.16f*hop, alpha = t > 0 ? gone : 0, ink = Color32.Lerp(ObraFicha.Ink,ObraFicha.Pink,motion*1.4f*hop) };
    }

    // Hacia dónde mira el mouse: se queda un momento en cada lado.
    float Look => Mathf.Clamp(2.4f*Mathf.Sin(clock*2.6f),-1,1);
    // Dos saltos por segundo y algo, con el suelo bien marcado.
    float Jump(int letter) => LetraViva.Hop(letter,clock,.85f,.03f,.46f);

    // Cada palabra hace lo que dice; de fondo apenas, y con ganas cuando le toca o cuando se aprieta su tecla.
    LetraViva.Gesto Deed(int key, int i)
    {
        float t = Mathf.Clamp01((clock-KeyAt-KeyStep*key-.05f-.014f*i)/.12f), a = motion*(.45f+.95f*act[key]);
        var shift = new Vector2(0,-9*(1-t)+motion*.6f*LetraViva.Boil(i,clock,4));
        float turn = 16*(1-t), size = Mathf.Lerp(.6f,1,t), hot = .85f*motion*act[key];
        switch (verbs[key])
        {
            case "Camina":
                // Pasos: las letras pares y las impares se turnan.
                float step = Mathf.Sin(clock*9+i%2*Mathf.PI);
                shift.y += 9*a*Mathf.Max(0,step);
                turn += 9*a*step;
                break;
            case "Mira":
                shift.x += 13*a*Look;
                turn -= 6*a*Look;
                break;
            case "Corre": case "Apura":
                shift += a*new Vector2(6*Mathf.Sin(clock*19-i*.9f),4*Mathf.Abs(Mathf.Sin(clock*15-i*.8f)));
                turn -= 13*a;
                break;
            case "Salta":
                float air = Jump(i);
                shift.y += 24*a*air;
                size += .16f*a*air;
                break;
            case "Agáchate":
                float low = .5f+.5f*Mathf.Sin(clock*3.4f);
                shift.y -= 9*a*low;
                size -= .16f*a*low;
                break;
            case "Escucha":
                size += .3f*a*LetraViva.Hop(i,clock,1.3f,.07f,.34f);
                break;
            default:
                float wave = LetraViva.Hop(i,clock,route.z > 0 ? RouteEvery : 1.6f,.05f,.34f);
                shift.y += 13*(route.z > 0 ? motion : a)*wave;
                hot = motion*Mathf.Max(wave,.5f*act[key]);
                break;
        }
        return new() { shift = shift, turn = turn, size = size, alpha = t*gone, ink = Color32.Lerp(ObraFicha.Ink,ObraFicha.Pink,hot) };
    }

    // W, A, S y D: se hunde y se prende la que se está apretando; mientras nadie las toca, se prenden en ronda.
    LetraViva.Gesto CrossLetter(int i, float age)
    {
        bool down = (i/2) switch { 0 => Input.GetKey(KeyCode.W), 1 => Input.GetKey(KeyCode.A), 2 => Input.GetKey(KeyCode.S), _ => Input.GetKey(KeyCode.D) };
        float ring = usedAt[crossAt] < 0 && clock > .9f ? motion*LetraViva.Hop(i/2,clock-.9f,period,.17f,.26f) : 0, on = down ? 1 : ring;
        return new() { shift = new(0,down ? -3 : 7*ring), size = 1+.3f*on*Mathf.Max(motion,.3f), alpha = 1, ink = Color32.Lerp(ObraFicha.Paper,ObraFicha.Mint,on) };
    }

    static bool Held(string key) => key switch
    {
        "W A S D" => Input.GetAxisRaw("Horizontal") != 0 || Input.GetAxisRaw("Vertical") != 0,
        "MOUSE" => Mathf.Abs(Input.GetAxisRaw("Mouse X"))+Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > .3f,
        "CLIC" => Input.GetMouseButton(0),
        "RUEDA" => Input.mouseScrollDelta.y != 0,
        "TAB" => Input.GetKey(KeyCode.Tab),
        "SHIFT" => Input.GetKey(KeyCode.LeftShift),
        "CTRL" => Input.GetKey(KeyCode.LeftControl),
        "ESPACIO" => Input.GetKey(KeyCode.Space),
        _ => key.Length == 1 && Input.GetKey((KeyCode)char.ToLowerInvariant(key[0]))
    };

    public void Dispose()
    {
        if (paper) Object.Destroy(paper);
        if (sheet) Object.Destroy(sheet);
    }
}
