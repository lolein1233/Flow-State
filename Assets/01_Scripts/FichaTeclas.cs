using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tarjeta de teclas: una lata acostada que llega agitándose. En lo negro de su etiqueta va el título y debajo se timbran las teclas.
// Todo se lee antes de medio segundo. No detiene el juego. Las teclas se turnan para mostrar lo suyo y cada palabra hace lo que dice: Camina camina, Salta salta.
// La que el jugador aprieta revienta en pintura y queda marcada, y la boquilla dispara; con todas usadas, la tarjeta lo celebra.
internal sealed class FichaTeclas
{
    static readonly int Beat = Shader.PropertyToID("_Beat"), Size = Shader.PropertyToID("_Size"),
        Hits = Shader.PropertyToID("_Hits"), Route = Shader.PropertyToID("_Route"),
        Puff = Shader.PropertyToID("_Puff"), Press = Shader.PropertyToID("_Press");
    // Partes de la foto, de 0 a 1 a lo largo. Entre los cortes la etiqueta es pareja: si las teclas no caben, sólo ese tramo se estira.
    // El texto va entre el logo y el hombro de la lata.
    const float CutFrom = .146f, CutTo = .68f, LabelFrom = .15f, LabelTo = .781f;
    // Medidas del dibujo; en pantalla va a la mitad, para que no tape al jugador. Splash: aire alrededor de la lata para la pintura.
    const float Tall = 340, Margin = 20, Gap = 38, Splash = 150, Scale = .47f;
    const float LetterAt = .1f, LetterStep = .02f, KeyAt = .15f, KeyStep = .05f, StampSeconds = .14f, LeaveSeconds = .3f, RouteEvery = 2.7f;
    // El rojo de la cúpula: es la pintura que trae la lata.
    static readonly Color32 Paint = new(250,62,60,255);
    readonly GameObject sheet;
    readonly CanvasGroup group;
    readonly RectTransform card;
    readonly Material can;
    // Altura de la fila de teclas y de la de palabras.
    readonly float keysAt, wordsAt;
    // Las que están en pantalla, en orden de llegada: todas salen en la misma esquina y la nueva se pone debajo.
    static readonly List<FichaTeclas> live = new();
    readonly float inset;
    float lane;
    bool covered;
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
    bool Marks => route.y > route.x;
    // Cuánto está hundida cada tecla y cuándo se usó por primera vez.
    readonly float[] press, act, usedAt, homes;
    readonly float motion;
    float seconds;
    readonly bool stroke, stays;
    readonly TMP_Text status;
    readonly LetraViva.Regla letters;
    readonly float period;
    float time, clock, allAt = -1, shotAt = .3f;
    // La que se queda se guarda al rato y vuelve cuando su renglón cambia. Quien ya usó todas las teclas la necesita menos.
    internal const float Stay = 7, Learned = 2.5f;
    const float ShotEvery = 5;
    float saidAt, away;
    readonly int keys;

    // teclas: "[SHIFT]  Corre     [ESPACIO]  Salta"; vacías, el título es una frase que ocupa toda la etiqueta.
    // Con segundos infinitos se queda, y bajo el título va un renglón que cambia con Say.
    // En la lata todo se escribe en mayúsculas.
    public FichaTeclas(string titulo, string teclas, float segundos, TMP_FontAsset rotulo, TMP_FontAsset texto)
    {
        seconds = segundos;
        stays = float.IsPositiveInfinity(segundos);
        live.RemoveAll(other => !other.sheet);
        live.Add(this);
        // Con el movimiento reducido todo se mueve menos, como en el resto de la interfaz. Sólo en cero queda quieta y sin brochazo.
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1));
        stroke = motion > 0;
        sheet = new GameObject("Teclas · "+titulo,typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
        titulo = titulo.ToUpperInvariant();
        teclas = teclas.ToUpperInvariant();
        var canvas = sheet.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = sheet.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        group = sheet.GetComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;

        // Cada tecla con su acción debajo, todas en una fila. La columna es tan ancha como lo más largo de las dos.
        var marks = Regex.Matches(teclas,@"\[(.+?)\]\s*([^\[]+)");
        keys = marks.Count;
        var columns = new float[keys];
        float row = 0;
        for (int i = 0; i < keys; i++)
        {
            columns[i] = Mathf.Max(68,20*marks[i].Groups[1].Length+36,26*marks[i].Groups[2].Value.Trim().Length);
            row += columns[i]+Gap;
        }
        var photo = Resources.Load<Texture2D>("Graffiti/FichaLata");
        float whole = Tall*photo.width/photo.height, room = Mathf.Max(whole*(LabelTo-LabelFrom),row-Gap+2*Margin);
        var size = new Vector2(whole*(1-LabelTo+LabelFrom)+room,Tall);
        float centre = -size.x*.5f+whole*LabelFrom+room*.5f;
        (keysAt,wordsAt) = stays ? (-36,-106) : (-28,-100);
        var body = new GameObject("Lata",typeof(RectTransform)).AddComponent<RawImage>();
        body.texture = photo;
        card = body.rectTransform;
        card.SetParent(sheet.transform,false);
        card.anchorMin = card.anchorMax = Vector2.one;
        inset = size.x*.5f*Scale+56;
        card.sizeDelta = size+Vector2.one*Splash*2;
        body.raycastTarget = false;
        can = new Material(Resources.Load<Shader>("Graffiti/FichaLata"));
        can.SetVector(Size,new Vector4(size.x,size.y,Splash));
        can.SetVector("_Cut",new Vector4(whole*CutFrom,whole*(1-CutTo),CutFrom,CutTo));
        can.SetFloat("_Seed",titulo.Length);
        can.SetFloat("_Reduced",stroke ? 0 : 1);
        can.SetColor("_Main",Paint);
        can.SetColor("_Splat",ObraFicha.Mint);
        body.material = can;

        var name = ObraFicha.Words(card,titulo,rotulo,new(centre,keys == 0 ? 0 : stays ? 96 : 76),new(room-2*Margin,keys == 0 ? 170 : stays ? 92 : 120),104,TextAlignmentOptions.Center);
        name.color = ObraFicha.Paper;
        name.enableAutoSizing = true;
        name.fontSizeMin = 40;
        name.textWrappingMode = keys > 0 ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        name.fontSizeMax = stays ? 88 : 104;
        name.rectTransform.localRotation = Quaternion.Euler(0,0,1);
        title = new LetraViva(name);
        title.Write(titulo);
        letters = Letter;
        if (stays)
        {
            status = ObraFicha.Words(card,"",texto,new(centre,33),new(room-2*Margin,84),50,TextAlignmentOptions.Center);
            status.color = ObraFicha.Mint;
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.enableAutoSizing = true;
            status.fontSizeMin = 30;
            status.fontSizeMax = 50;
        }
        float x = centre-(row-Gap)*.5f;
        stamps = new RectTransform[keys];
        faces = new CanvasGroup[keys];
        blocks = new Image[keys];
        words = new TMP_Text[keys];
        labels = new string[keys];
        press = new float[keys];
        act = new float[keys];
        homes = new float[keys];
        verbs = new string[keys];
        deeds = new LetraViva[keys];
        deedRules = new LetraViva.Regla[keys];
        period = Mathf.Max(2.4f,.75f*keys+.5f);
        usedAt = new float[keys];
        for (int i = 0; i < keys; i++)
        {
            float middle = x+columns[i]*.5f, wide = Mathf.Max(68,20*marks[i].Groups[1].Length+36);
            stamps[i] = (RectTransform)new GameObject("Tecla",typeof(RectTransform),typeof(CanvasGroup)).transform;
            stamps[i].SetParent(card,false);
            stamps[i].anchoredPosition = new(middle,keysAt);
            homes[i] = middle;
            faces[i] = stamps[i].GetComponent<CanvasGroup>();
            labels[i] = marks[i].Groups[1].Value;
            usedAt[i] = -1;
            ObraFicha.Key(stamps[i],texto,labels[i],"",new(-wide*.5f,0),null);
            // Sobre la etiqueta negra la tecla va en papel, con la sombra del color de la cúpula. Después de la sombra van la tecla y su letra.
            stamps[i].GetChild(0).GetComponent<Image>().color = Paint;
            blocks[i] = stamps[i].GetChild(1).GetComponent<Image>();
            stamps[i].GetChild(2).GetComponent<TMP_Text>().color = ObraFicha.Ink;
            words[i] = ObraFicha.Words(card,marks[i].Groups[2].Value.Trim(),texto,new(middle,wordsAt),new(columns[i]+Gap,58),46,TextAlignmentOptions.Center);
            words[i].color = ObraFicha.Paper;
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
            if (verbs[i].EndsWith("OBJETIVO")) route = new(middle+wide*.5f+10,middle+columns[i]*.5f-14,keysAt+4);
            x += columns[i]+Gap;
        }
        Tick(false);
    }

    // El renglón bajo el título, que cambia mientras se pinta.
    public void Say(string line)
    {
        line = line.ToUpperInvariant();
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
        // Quieta, la lata aparece y se va fundida.
        covered = hidden;
        group.alpha = hidden ? 0 : stroke ? 1 : Mathf.Clamp01(time/.12f)*Mathf.Clamp01((seconds-time)/.15f);
        clock = motion > 0 ? time : 9;
        float leave = motion > 0 ? Mathf.Clamp01((time-seconds+LeaveSeconds)/LeaveSeconds) : 0;
        // Entra de golpe desde la esquina y se pasa un poco; se agita como cuando suena la bolita, dispara, y después se mece. Al irse sale entera por el borde.
        float knock = Mathf.Exp(-5*clock)*motion, rise = Mathf.Clamp01(clock/.3f), climb = (1-rise)*(1-rise)*(1-2.4f*rise);
        float party = allAt >= 0 && keys > 0 ? motion*Mathf.Exp(-4*(time-allAt))*Mathf.Sin((time-allAt)*22) : 0;
        if (time-shotAt > ShotEvery) shotAt = time;
        float shot = motion > 0 ? time-shotAt : 9, rattle = motion*(Mathf.Clamp01(clock/.2f)*Mathf.Exp(-3.4f*clock)+(shot > 0 ? .3f*Mathf.Exp(-7*shot) : 0))*Mathf.Sin(clock*44);
        float rest = stays && time-saidAt > (allAt >= 0 ? Learned : Stay) ? 1 : 0;
        away = motion > 0 ? Mathf.MoveTowards(away,rest,Time.unscaledDeltaTime/.35f) : rest;
        float under = 0;
        foreach (var other in live)
        {
            if (other == this) break;
            if (other.sheet && !other.covered && other.away < .5f && other.time < other.seconds-LeaveSeconds) under += Tall*Scale+14;
        }
        lane = time > 0 && motion > 0 ? Mathf.MoveTowards(lane,under,Time.unscaledDeltaTime*620) : under;
        card.localScale = Vector3.one*Scale*(1+.05f*knock*Mathf.Cos(15*clock)+.07f*Mathf.Abs(party));
        card.localRotation = Quaternion.Euler(0,0,-1+motion*1.1f*Mathf.Sin(clock*1.6f)-5*knock*Mathf.Sin(13*clock)+2.2f*rattle+3*party-7*leave*leave);
        card.anchoredPosition = new Vector2(motion*(4*Mathf.Sin(clock*.9f)+260*climb)+7*rattle-inset,-(Tall*.5f*Scale+34+lane)+motion*(4*Mathf.Sin(clock*2.3f)+220*climb)+9*rattle+(290+lane)*(leave*leave+away*away));
        can.SetFloat(Beat,clock);
        can.SetFloat(Puff,shot >= 0 ? shot : 9);
        can.SetFloat(Press,Mathf.Clamp01(shot/.05f)*Mathf.Clamp01((.4f-shot)/.12f));
        title.Move(letters,0);
        cross?.Move(crossRule,0);
        bool all = keys > 0;
        for (int i = 0; i < stamps.Length; i++)
        {
            // Cada tecla cae grande, se aplasta un poco y queda; su palabra se escribe justo después.
            float hit = Mathf.Clamp01((clock-KeyAt-KeyStep*i)/StampSeconds);
            bool held = !hidden && hit >= 1 && Held(labels[i]);
            if (held && usedAt[i] < 0) usedAt[i] = shotAt = time;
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
            float beat = Marks ? .13f*motion*Mathf.Exp(-5*Mathf.Repeat(clock-.9f,RouteEvery))*(clock > .9f ? 1 : 0) : 0;
            stamps[i].localScale = Vector3.one*(LetraViva.Stamp(hit,1.6f)+.4f*splash+.07f*motion*act[i]+beat);
            stamps[i].localRotation = Quaternion.Euler(0,0,(i%2 == 0 ? 11 : -11)*splash+motion*(1.8f*Mathf.Sin(clock*1.9f+i*1.7f)+9*(1-hit))-play.x*.35f);
            stamps[i].anchoredPosition = new Vector2(homes[i]+play.x,keysAt+play.y-46*leave*leave*(1+i%2));
            // La tecla baja hasta su sombra.
            var top = ((RectTransform)stamps[i].GetChild(0)).anchoredPosition+new Vector2(-12,8)*(1-.8f*press[i]);
            for (int j = 1; j < 3; j++) ((RectTransform)stamps[i].GetChild(j)).anchoredPosition = top;
            blocks[i].color = Color32.Lerp(ObraFicha.Paper,Paint,used ? pop*3 : 0);
            faces[i].alpha = hit > 0 ? 1 : 0;
            words[i].rectTransform.anchoredPosition = new Vector2(homes[i],wordsAt+4*press[i]+16*splash);
            deeds[i].Move(deedRules[i],0);
            if (i < hits.Length) hits[i] = used ? new Vector4(homes[i],keysAt+4,motion > 0 ? time-usedAt[i] : 9,i+1) : Vector4.zero;
        }
        if (all && allAt < 0) allAt = time;
        can.SetVectorArray(Hits,hits);
        if (Marks) can.SetVector(Route,new Vector4(route.x,route.y,route.z,motion > 0 ? clock > .9f ? Mathf.Repeat(clock-.9f,RouteEvery) : -1 : 1.2f));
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
            size = LetraViva.Stamp(t,1.9f)+motion*.16f*hop, alpha = t > 0 ? 1 : 0, ink = Color32.Lerp(ObraFicha.Paper,Paint,motion*1.4f*hop) };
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
            case "CAMINA":
                // Pasos: las letras pares y las impares se turnan.
                float step = Mathf.Sin(clock*9+i%2*Mathf.PI);
                shift.y += 9*a*Mathf.Max(0,step);
                turn += 9*a*step;
                break;
            case "MIRA":
                shift.x += 13*a*Look;
                turn -= 6*a*Look;
                break;
            case "CORRE": case "APURA":
                shift += a*new Vector2(6*Mathf.Sin(clock*19-i*.9f),4*Mathf.Abs(Mathf.Sin(clock*15-i*.8f)));
                turn -= 13*a;
                break;
            case "SALTA":
                float air = Jump(i);
                shift.y += 24*a*air;
                size += .16f*a*air;
                break;
            case "AGÁCHATE":
                float low = .5f+.5f*Mathf.Sin(clock*3.4f);
                shift.y -= 9*a*low;
                size -= .16f*a*low;
                break;
            case "ESCUCHA":
                size += .3f*a*LetraViva.Hop(i,clock,1.3f,.07f,.34f);
                break;
            default:
                float wave = LetraViva.Hop(i,clock,Marks ? RouteEvery : 1.6f,.05f,.34f);
                shift.y += 13*(Marks ? motion : a)*wave;
                hot = motion*Mathf.Max(wave,.5f*act[key]);
                break;
        }
        return new() { shift = shift, turn = turn, size = size, alpha = t, ink = Color32.Lerp(ObraFicha.Paper,Paint,hot) };
    }

    // W, A, S y D: se hunde y se prende la que se está apretando; mientras nadie las toca, se prenden en ronda.
    LetraViva.Gesto CrossLetter(int i, float age)
    {
        bool down = (i/2) switch { 0 => Input.GetKey(KeyCode.W), 1 => Input.GetKey(KeyCode.A), 2 => Input.GetKey(KeyCode.S), _ => Input.GetKey(KeyCode.D) };
        float ring = usedAt[crossAt] < 0 && clock > .9f ? motion*LetraViva.Hop(i/2,clock-.9f,period,.17f,.26f) : 0, on = down ? 1 : ring;
        return new() { shift = new(0,down ? -3 : 7*ring), size = 1+.3f*on*Mathf.Max(motion,.3f), alpha = 1, ink = Color32.Lerp(ObraFicha.Ink,Paint,on) };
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
        live.Remove(this);
        if (can) Object.Destroy(can);
        if (sheet) Object.Destroy(sheet);
    }
}
