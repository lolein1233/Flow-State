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
    // Cada parte del texto con el segundo en que aparece.
    readonly List<(CanvasGroup group, float at)> parts = new();
    int hiddenFrame = -1;

    // Rosado para la mochila, blanco para los lápices, celeste para el rodillo.
    internal static Color32 Tone(BackpackItem util) => util == BackpackItem.Plumon ? Paper : util == BackpackItem.Rodillo ? Mint : Pink;

    // En pantallas más angostas que 16:9 todo encoge junto: ficha, objeto y trazo.
    internal static float Fit(Camera view) => Mathf.Min(1,view.aspect/(16f/9));

    public ObraFicha(Camera view, BackpackItem util, string nombre, string uso, string diferencia, string teclas, TMP_FontAsset rotulo, TMP_FontAsset texto)
    {
        font = texto;
        // Justo delante del papel y detrás del objeto, que se sostiene más cerca.
        cover = Sheet("Portada · "+nombre,view,out title);
        var canvas = cover.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = view;
        canvas.planeDistance = 2.2f;
        var name = Words(cover.transform,nombre,rotulo,new(0,286),new(1500,380),400,TextAlignmentOptions.Center);
        name.enableAutoSizing = true;
        name.fontSizeMin = 120;
        name.fontSizeMax = 420;
        name.rectTransform.localRotation = Quaternion.Euler(0,0,3);
        letters = name.fontMaterial;
        letters.renderQueue = 3055;

        words = Sheet("Texto · "+nombre,view,out _);
        words.GetComponent<CanvasGroup>().alpha = 1;
        words.GetComponent<Canvas>().sortingOrder = 230;
        // Para qué sirve, a la izquierda. Qué tiene de distinto, un respiro más abajo.
        var body = Tilt("Uso",new(-836,24),-5);
        var first = Paragraph(body,uso,0,.45f);
        Paragraph(body,diferencia,first.GetPreferredValues(first.text,Column,0).y+44,.6f);
        // Las teclas, a la derecha y en columna.
        var keys = Tilt("Teclas",new(486,40),5);
        float y = 0, at = .7f;
        foreach (Match key in Regex.Matches(teclas,@"\[(.+?)\]\s*([^\[]+)"))
        {
            Key(Part(keys,at),font,key.Groups[1].Value,key.Groups[2].Value.Trim(),new(0,y),null);
            y -= 90;
            at += .08f;
        }
        Key(Part(keys,1),font,"ENTER","Listo",new(0,y-26),Tone(util));
        stroke = new FichaTrazo(util,view);
    }

    const float Column = 424;

    // Un grupo inclinado entero: girar cada línea por su cuenta rompería la columna.
    RectTransform Tilt(string name, Vector2 at, float angle)
    {
        var group = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        group.SetParent(words.transform,false);
        group.anchoredPosition = at;
        group.localRotation = Quaternion.Euler(0,0,angle);
        return group;
    }

    Transform Part(Transform parent, float at)
    {
        var part = new GameObject("Parte",typeof(RectTransform),typeof(CanvasGroup));
        part.transform.SetParent(parent,false);
        parts.Add((part.GetComponent<CanvasGroup>(),at));
        return part.transform;
    }

    TMP_Text Paragraph(Transform group, string value, float down, float at)
    {
        var line = Words(Part(group,at),value.ToUpperInvariant(),font,new(Column*.5f,-down),new(Column,0),36,TextAlignmentOptions.TopLeft);
        line.rectTransform.pivot = new(.5f,1);
        line.lineSpacing = 14;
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
        float width = Mathf.Max(height,20*key.Length+36);
        var centre = at+new Vector2(width*.5f,0);
        if (!outline) Block(part,centre+new Vector2(12,-8),new(width,height),Color.black);
        Block(part,centre,new(width,height),Ink);
        if (outline) Block(part,centre,new(width-8,height-8),hollow.Value);
        Words(part,key,font,centre,new(width,height),40,TextAlignmentOptions.Center).color = outline ? Ink : Paper;
        Words(part,action,font,at+new Vector2(reach+150,0),new(300,height),40,TextAlignmentOptions.MidlineLeft);
    }

    static void Block(Transform parent, Vector2 at, Vector2 size, Color32 tone)
    {
        var block = new GameObject("Tinta",typeof(RectTransform)).AddComponent<Image>();
        block.transform.SetParent(parent,false);
        block.color = tone;
        block.raycastTarget = false;
        block.rectTransform.anchoredPosition = at;
        block.rectTransform.sizeDelta = size;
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
        foreach (var (group, _) in parts) group.alpha = 0;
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
        title.transform.GetChild(0).localScale = Vector3.one*(1+.1f*motion*(1-enter)*(1-enter));
        foreach (var (group, at) in parts) group.alpha = leave*Mathf.SmoothStep(0,1,motion > 0 ? (time-at)/.14f : time/.15f);
        stroke.Show(time,Reading,motion);
    }

    public void Dispose()
    {
        stroke.Dispose();
        if (letters) Object.Destroy(letters);
        if (cover) Object.Destroy(cover);
        if (words) Object.Destroy(words);
    }
}
