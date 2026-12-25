using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// La ficha de un objeto recogido: papel con el borde manchado de tinta, el nombre a lo ancho, el objeto al centro
// y un trazo de pintura que lo envuelve. Las tres son la misma ficha; cambian el color del papel y el del trazo.
// El papel y las manchas los pinta PickupMural; el trazo, FichaTrazo. El nombre va en la cámara, para que el objeto lo pise.
internal sealed class ObraFicha
{
    // Segundos hasta que se cierra sola.
    public const float Reading = 9;
    internal static readonly Color32 Ink = new(22,12,32,255), Paper = new(246,236,210,255), Pink = new(244,46,112,255), Mint = new(78,234,196,255);

    readonly GameObject cover, words;
    readonly CanvasGroup title;
    readonly TMP_FontAsset font;
    readonly FichaTrazo stroke;
    readonly Material letters;
    // Cada parte del texto con el segundo en que aparece y desde qué lado entra.
    readonly List<(CanvasGroup group, float at, float side)> parts = new();
    // El nombre y los párrafos, letra por letra.
    readonly LetraViva name;
    readonly LetraViva[] lines;
    readonly LetraViva.Regla nameRule;
    readonly LetraViva.Regla[] lineRules;
    readonly List<Transform> keys = new();
    readonly RectTransform left;
    readonly Color32 accent;
    float clock, amount;
    int hiddenFrame = -1;

    // Rosado para la mochila, blanco para los lápices, celeste para el rodillo.
    internal static Color32 Tone(BackpackItem util) => util == BackpackItem.Plumon ? Paper : util == BackpackItem.Rodillo ? Mint : Pink;

    // En pantallas más angostas que 16:9 todo encoge junto: ficha, objeto y trazo.
    internal static float Fit(Camera view) => Mathf.Min(1,view.aspect/(16f/9));

    public ObraFicha(Camera view, BackpackItem util, string nombre, string uso, string diferencia, string teclas, TMP_FontAsset rotulo, TMP_FontAsset texto)
    {
        font = texto;
        // El color de la pintura que envuelve al objeto, para lo que se mueve con ella.
        accent = util == BackpackItem.Rodillo ? Pink : util == BackpackItem.Plumon ? new(8,150,112,255) : Mint;
        // Justo delante del papel y detrás del objeto, que se sostiene más cerca.
        cover = Sheet("Portada · "+nombre,view,out title);
        var canvas = cover.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = view;
        canvas.planeDistance = 2.2f;
        var heading = Words(cover.transform,nombre,rotulo,new(0,286),new(1500,380),400,TextAlignmentOptions.Center);
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 120;
        heading.fontSizeMax = 420;
        heading.rectTransform.localRotation = Quaternion.Euler(0,0,3);
        letters = heading.fontMaterial;
        letters.renderQueue = 3055;
        name = new LetraViva(heading);
        name.Write(Accented(nombre,rotulo));
        nameRule = NameLetter;

        words = Sheet("Texto · "+nombre,view,out _);
        words.GetComponent<CanvasGroup>().alpha = 1;
        words.GetComponent<Canvas>().sortingOrder = 230;
        // Para qué sirve, a la izquierda. Qué tiene de distinto, un respiro más abajo.
        var body = Tilt("Uso",new(-802,72),-5);
        var first = Paragraph(body,uso,0,.4f,42);
        float down = first.GetPreferredValues(first.text,Column,0).y;
        var second = Paragraph(body,diferencia,down+64,.65f,36);
        lines = new[] { new LetraViva(first), new LetraViva(second) };
        lines[0].Write(first.text);
        lines[1].Write(second.text);
        lineRules = new LetraViva.Regla[] { (i,_) => LineLetter(i,.4f), (i,_) => LineLetter(i,.7f) };
        // Las teclas, a la derecha y en columna.
        var column = Tilt("Teclas",new(494,52),5);
        float y = 0, at = .7f;
        foreach (Match key in Regex.Matches(teclas,@"\[(.+?)\]\s*([^\[]+)"))
        {
            keys.Add(Part(column,at,1));
            Key(keys[^1],font,key.Groups[1].Value,key.Groups[2].Value.Trim().ToUpperInvariant(),new(0,y),null,184);
            y -= 90;
            at += .08f;
        }
        // La que cierra lleva debajo el tiempo que queda.
        var close = Part(column,1,1);
        Key(close,font,"ENTER","LISTO",new(0,y-26),Tone(util),184);
        left = Block(close,new(0,y-76),new(136,8),Ink);
        left.pivot = new(0,.5f);
        stroke = new FichaTrazo(util,view);
    }

    const float Column = 384;

    // Un grupo inclinado entero: girar cada línea por su cuenta rompería la columna.
    RectTransform Tilt(string name, Vector2 at, float angle)
    {
        var group = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        group.SetParent(words.transform,false);
        group.anchoredPosition = at;
        group.localRotation = Quaternion.Euler(0,0,angle);
        return group;
    }

    Transform Part(Transform parent, float at, float side)
    {
        var part = new GameObject("Parte",typeof(RectTransform),typeof(CanvasGroup));
        part.transform.SetParent(parent,false);
        parts.Add((part.GetComponent<CanvasGroup>(),at,side));
        return part.transform;
    }

    TMP_Text Paragraph(Transform group, string value, float down, float at, float size)
    {
        var line = Words(Part(group,at,-1),"<line-height=1.02em>"+value.ToUpperInvariant(),font,new(Column*.5f,-down),new(Column,0),size,TextAlignmentOptions.TopLeft);
        line.rectTransform.pivot = new(.5f,1);
        return line;
    }

    // Una capa a pantalla completa que conserva la composición en 16:9 y encoge en pantallas más angostas.
    static GameObject Sheet(string name, Camera view, out CanvasGroup group)
    {
        var sheet = new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
        sheet.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = sheet.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = view.aspect < 1.77f ? 0 : 1;
        group = sheet.GetComponent<CanvasGroup>();
        group.alpha = 0;
        return sheet;
    }

    // Tecla maciza con la letra de papel y su sombra dura. Con color de hueco es sólo contorno: la que cierra.
    internal static void Key(Transform part, TMP_FontAsset font, string key, string action, Vector2 at, Color32? hollow, float reach = 164)
    {
        const float height = 68;
        bool outline = hollow.HasValue;
        float width = Mathf.Max(height,23*key.Length+36);
        var centre = at+new Vector2(width*.5f,0);
        if (!outline) Block(part,centre+new Vector2(12,-8),new(width,height),Color.black);
        Block(part,centre,new(width,height),Ink);
        if (outline) Block(part,centre,new(width-8,height-8),hollow.Value);
        var cap = Words(part,key,font,centre,new(width,height),key.Length > 1 ? 40 : 46,TextAlignmentOptions.Center);
        cap.color = outline ? Ink : Paper;
        cap.textWrappingMode = TextWrappingModes.NoWrap;
        Words(part,action,font,at+new Vector2(reach+150,0),new(300,height),48,TextAlignmentOptions.MidlineLeft);
    }

    static RectTransform Block(Transform parent, Vector2 at, Vector2 size, Color32 tone)
    {
        var block = new GameObject("Tinta",typeof(RectTransform)).AddComponent<Image>();
        block.transform.SetParent(parent,false);
        block.color = tone;
        block.raycastTarget = false;
        block.rectTransform.anchoredPosition = at;
        block.rectTransform.sizeDelta = size;
        return block.rectTransform;
    }

    internal static TMP_Text Words(Transform parent, string value, TMP_FontAsset font, Vector2 at, Vector2 area, float size, TextAlignmentOptions place)
    {
        var line = new GameObject("Texto",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        line.transform.SetParent(parent,false);
        line.rectTransform.anchoredPosition = at;
        line.rectTransform.sizeDelta = area;
        line.font = font;
        line.text = value;
        line.color = Ink;
        line.fontSize = size;
        line.alignment = place;
        line.raycastTarget = false;
        return line;
    }

    // En pausa. El mismo ENTER que cierra el menú no debe cerrar la ficha.
    public void Hide()
    {
        title.alpha = 0;
        foreach (var (group, _, _) in parts) group.alpha = 0;
        stroke.Hide();
        hiddenFrame = Time.frameCount;
    }

    public bool Closing(float time) => time > 1 && time < Reading && Time.frameCount > hiddenFrame+1 &&
        (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space));

    // El objeto, su nombre, el trazo que lo envuelve y los textos de a uno.
    public void Show(float time, float motion)
    {
        float leave = Mathf.SmoothStep(0,1,(Reading-time)/.12f), enter = motion > 0 ? Mathf.Clamp01((time-.14f)/.16f) : Mathf.Clamp01(time/.15f);
        title.alpha = leave*Mathf.Clamp01(enter*2);
        clock = motion > 0 ? time : 9;
        amount = motion;
        // El nombre se timbra letra por letra y queda respirando; la pintura lo recorre cada tanto.
        var heading = (RectTransform)title.transform.GetChild(0);
        heading.localScale = Vector3.one*(1+.1f*motion*(1-enter)*(1-enter)+.008f*motion*Mathf.Sin(clock*1.7f));
        heading.localRotation = Quaternion.Euler(0,0,3+.7f*motion*Mathf.Sin(clock*1.1f));
        name.Move(nameRule,0);
        for (int i = 0; i < lines.Length; i++) lines[i].Move(lineRules[i],0);
        foreach (var (group, at, side) in parts)
        {
            float t = Mathf.Clamp01((time-at)/.3f), back = (1-t)*(1-t);
            group.alpha = leave*Mathf.SmoothStep(0,1,motion > 0 ? (time-at)/.14f : time/.15f);
            // Entra desde su lado y se pasa un poco antes de quedar.
            ((RectTransform)group.transform).anchoredPosition = new(motion*side*(90*back*(1-2.2f*t)+70*(1-leave)),0);
        }
        for (int i = 0; i < keys.Count; i++)
        {
            // Las teclas se hunden en turno hasta su sombra, y su palabra salta.
            float press = motion*LetraViva.Hop(i,clock-1.6f,3.2f,.3f,.36f)*(clock > 1.6f ? 1 : 0);
            var shade = ((RectTransform)keys[i].GetChild(0)).anchoredPosition;
            for (int j = 1; j < 3; j++) ((RectTransform)keys[i].GetChild(j)).anchoredPosition = shade+new Vector2(-12,8)*(1-.8f*press);
            keys[i].GetChild(1).GetComponent<Image>().color = Color32.Lerp(Ink,accent,press);
            var word = (RectTransform)keys[i].GetChild(3);
            word.anchoredPosition = new(word.anchoredPosition.x,shade.y+8+7*press);
        }
        left.localScale = new(1-Mathf.Clamp01(time/Reading),1,1);
        stroke.Show(time,Reading,motion);
    }

    // Hogles no trae vocales con tilde: la tilde es su propia barra, chica y encima de la letra.
    static string Accented(string word, TMP_FontAsset face)
    {
        var line = new System.Text.StringBuilder();
        foreach (char letter in word)
        {
            string split = letter.ToString().Normalize(System.Text.NormalizationForm.FormD);
            if (split.Length == 2 && split[1] == '\u0301' && !face.HasCharacter(letter)) line.Append(split[0]).Append("<space=-.42em><voffset=.62em><size=42%>/</size></voffset><space=.2em>");
            else line.Append(letter);
        }
        return line.ToString();
    }

    LetraViva.Gesto NameLetter(int i, float _)
    {
        float t = Mathf.Clamp01((clock-.14f-.04f*i)/.17f), hop = clock > 1.4f ? LetraViva.Hop(i,clock-1.4f,3.4f,.09f,.42f) : 0;
        return new() { shift = new(0,amount*(26*hop+2.6f*LetraViva.Boil(i,clock,5))), turn = amount*(.9f*LetraViva.Boil(i+20,clock,5)-5*hop+16*(1-t)),
            size = LetraViva.Stamp(t,1+.7f*amount)+amount*.07f*hop, alpha = t > 0 ? 1 : 0, ink = Color32.Lerp(Ink,accent,Mathf.Min(1,amount*1.8f)*hop) };
    }

    // De corrido, como quien lo va escribiendo.
    LetraViva.Gesto LineLetter(int i, float at)
    {
        float t = Mathf.Clamp01((clock-at-.007f*i)/.12f);
        return new() { shift = new(0,amount*(-10*(1-t)+.5f*LetraViva.Boil(i,clock,4))), turn = amount*12*(1-t), size = Mathf.Lerp(1-.3f*amount,1,t), alpha = t, ink = Ink };
    }

    public void Dispose()
    {
        stroke.Dispose();
        if (letters) Object.Destroy(letters);
        if (cover) Object.Destroy(cover);
        if (words) Object.Destroy(words);
    }
}
