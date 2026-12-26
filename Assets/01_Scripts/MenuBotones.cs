using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// La página de botones de la pausa, con la misma pintura de la mochila: una mancha viva al fondo, papeles rotos y teclas timbradas.
// Sólo van los botones que el juego usa. Todo corre con tiempo real: el juego está detenido.
internal sealed class MenuBotones
{
    static readonly (string tab, Color body, Color light, Color edge, (string title, string[] rows)[] sheets)[] Pages =
    {
        ("MOVERSE", new Color32(91,50,184,255), new Color32(169,133,255,255), new Color32(36,16,79,255), new[]
        {
            ("EN LA CALLE", new[] { "W A S D|Camina", "MOUSE|Mira", "SHIFT|Corre", "ESPACIO|Salta y trepa", "ESPACIO x2|Pirueta sobre algo", "CTRL|Agáchate", "X|Mantén y escucha" }),
            ("COLGADO", new[] { "A  D|Avanza por el borde", "W|Sube al otro borde", "S|Baja un borde", "ESPACIO|Párate arriba", "A D + ESPACIO|Salta de lado", "CTRL|Suéltate", "Q|Pinta con una mano" })
        }),
        ("PINTAR", new Color32(20,128,107,255), new Color32(78,234,196,255), new Color32(10,79,69,255), new[]
        {
            ("CON LA LATA", new[] { "Q|Saca la lata", "CLIC|Mantén y pinta", "RUEDA|Más grande o más chico", "TAB|Cambia la boquilla", "R|Agita la lata", "F|Cambia la lata vacía", "ESC|Guarda y sigue" }),
            ("MOCHILA Y LIBRETA", new[] { "I|Abre la mochila", "A  D|Pasa al otro útil", "E|Elígelo", "Q|Otra vez: colores o libreta", "←  →|Pasa las hojas" })
        }),
        ("LA CIUDAD", new Color32(168,57,28,255), new Color32(255,122,69,255), new Color32(74,20,12,255), new[]
        {
            ("POR AHÍ", new[] { "E|Toma y conversa", "V|Marca el rastro", "F|Siéntate un rato", "ENTER|Cierra las fichas", "B|Estos botones", "ESC|Pausa" }),
            ("TU MÚSICA", new[] { "M|Saca el reproductor", "P|Dale o para", "←  →|Cambia de canción", "↑  ↓|Volumen" })
        })
    };
    const float RowStep = 80, Every = .035f, Stamp = .16f;

    readonly GameObject root;
    readonly CanvasGroup face;
    readonly Material backdrop;
    readonly ManchaViva stain;
    readonly List<Material> scraps = new();
    readonly RectTransform[] pages = new RectTransform[Pages.Length];
    // Cada renglón: su tecla y su texto, con la página a la que pertenece.
    readonly List<(int page, int order, CanvasGroup face, RectTransform key)> rows = new();
    readonly RawImage[] tabs = new RawImage[Pages.Length];
    readonly LetraViva heading;
    readonly LetraViva.Regla letters;
    readonly TMP_FontAsset title, hand;
    readonly float motion;
    float age, opened, leaving = -1;
    int page = -1;

    public GameObject Root => root;
    public Button First { get; }
    public int Page => page;

    public MenuBotones(Transform parent, TMP_FontAsset titles, TMP_FontAsset written, System.Action close)
    {
        title = titles;
        hand = written;
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1));
        root = new GameObject("Menú de botones",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(CanvasGroup));
        root.transform.SetParent(parent,false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        face = root.GetComponent<CanvasGroup>();

        var wall = new GameObject("Fondo",typeof(RectTransform)).AddComponent<Image>();
        wall.transform.SetParent(root.transform,false);
        wall.rectTransform.anchorMin = Vector2.zero;
        wall.rectTransform.anchorMax = Vector2.one;
        wall.rectTransform.offsetMin = wall.rectTransform.offsetMax = Vector2.zero;
        wall.color = new Color32(13,11,26,235);
        var pour = Resources.Load<Shader>("Graffiti/MochilaTinta");
        if (pour)
        {
            backdrop = new Material(pour);
            wall.material = backdrop;
            wall.color = Color.white;
            stain = new ManchaViva(backdrop,new Vector2(0,-20),new Vector2(900,430));
        }

        // El nombre en su tira de tinta con canto rosado, como en la mochila y en el cartel de la misión.
        var edge = Scrap("Canto",root.transform,new(-508,441),new(640,128),2.4f,ObraFicha.Pink,9);
        var band = Scrap("Tira",root.transform,new(-520,455),new(640,122),3,ObraFicha.Ink,11);
        var name = Heading(band,"BOTONES",82,122,80);
        BackpackPresentation.Stretch(edge,band.sizeDelta.x-40,128);
        heading = new LetraViva(name);
        letters = Letter;

        for (int p = 0; p < Pages.Length; p++)
        {
            pages[p] = BackpackPresentation.Rect(Pages[p].tab,root.transform,Vector2.zero,new(1920,1080));
            for (int s = 0; s < 2; s++) Sheet(p,s);
            pages[p].gameObject.SetActive(false);
        }

        // Las pestañas son tiras de papel; la que está abierta queda pintada.
        for (int p = 0; p < Pages.Length; p++)
        {
            int own = p;
            tabs[p] = Tag(Pages[p].tab,new(-590+p*345,-440),new(310,84),p%2 == 0 ? -2 : 1.5f,20+p,() => Show(own));
        }
        Tag("[B]  Volver",new(660,-440),new(300,84),-3,31,close).color = ObraFicha.Mint;
        First = tabs[0].GetComponent<Button>();
        root.SetActive(false);
    }

    void Sheet(int p, int s)
    {
        var (name, lines) = Pages[p].sheets[s];
        const float height = 676;
        var paper = Scrap(name,pages[p],new(s == 0 ? -440 : 440,-14-s*14),new(820,height),s == 0 ? -1.2f : 1.3f,ObraFicha.Paper,p*7+s*3+2);
        var strip = Scrap("Título",paper,new(-150+s*40,height*.5f-10),new(400,82),s == 0 ? 3 : -2,ObraFicha.Ink,p+s*5+13);
        Heading(strip,name,42,82,64);
        // Los textos parten donde termina la tecla más larga de la hoja.
        float left = 0;
        foreach (string line in lines) left = Mathf.Max(left,Mathf.Max(68,23*line.IndexOf('|')+36));
        left += 34;
        for (int i = 0; i < lines.Length; i++)
        {
            string[] line = lines[i].Split('|');
            var row = BackpackPresentation.Rect(line[0],paper,new(0,height*.5f-112-i*RowStep),new(820,RowStep));
            var key = BackpackPresentation.Rect("Tecla",row,new(-365,0),new(300,68));
            ObraFicha.Key(key,hand,line[0],"",Vector2.zero,null);
            var says = ObraFicha.Words(row,line[1],hand,new(-365+left+(740-left)*.5f,0),new(740-left,68),44,TextAlignmentOptions.MidlineLeft);
            says.enableAutoSizing = true;
            says.fontSizeMin = 30;
            says.fontSizeMax = 44;
            says.textWrappingMode = TextWrappingModes.NoWrap;
            rows.Add((p,s*3+i,row.gameObject.AddComponent<CanvasGroup>(),key));
        }
    }

    // La tira mide lo que mide su palabra.
    TMP_Text Heading(RectTransform strip, string value, float size, float height, float air)
    {
        var text = ObraFicha.Words(strip,value,title,Vector2.zero,new(1200,height),size,TextAlignmentOptions.Center);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = ObraFicha.Paper;
        BackpackPresentation.Stretch(strip,text.GetPreferredValues(value).x+air*2,height);
        return text;
    }

    RawImage Tag(string label, Vector2 at, Vector2 size, float tilt, float seed, System.Action press)
    {
        var tag = Scrap(label,root.transform,at,size,tilt,ObraFicha.Paper,seed).GetComponent<RawImage>();
        tag.raycastTarget = true;
        ObraFicha.Words(tag.transform,label,hand,new(0,-2),size,46,TextAlignmentOptions.Center);
        var button = tag.gameObject.AddComponent<Button>();
        button.targetGraphic = tag;
        var tones = button.colors;
        tones.highlightedColor = tones.selectedColor = new Color(1,.86f,.9f);
        tones.pressedColor = new Color(.8f,.7f,.75f);
        button.colors = tones;
        button.onClick.AddListener(() => press());
        return tag;
    }

    RectTransform Scrap(string name, Transform parent, Vector2 at, Vector2 size, float tilt, Color tone, float seed)
    {
        var piece = BackpackPresentation.Paper(name,parent,at,size,tilt,tone,seed,out var stock);
        if (stock) scraps.Add(stock);
        return piece;
    }

    public void Open()
    {
        root.SetActive(true);
        heading.Write("BOTONES");
        opened = 0;
        leaving = -1;
        page = -1;
        Show(0);
        Tick(0);
    }

    public void Show(int next)
    {
        next = Mathf.Clamp(next,0,Pages.Length-1);
        if (next == page) return;
        for (int i = 0; i < Pages.Length; i++)
        {
            pages[i].gameObject.SetActive(i == next);
            tabs[i].color = i == next ? ObraFicha.Pink : ObraFicha.Paper;
        }
        var ink = Pages[next];
        if (stain != null)
        {
            if (page < 0) stain.Open(ink.body,ink.light,ink.edge); else stain.Repaint(ink.body,ink.light,ink.edge);
            if (motion <= 0) stain.Finish();
        }
        page = next;
        age = 0;
    }

    public void Close() => leaving = 0;

    public void Tick(float dt)
    {
        age += dt;
        opened += dt;
        if (leaving >= 0) leaving += dt;
        face.alpha = leaving >= 0 ? 1-Mathf.Clamp01(leaving/.16f) : Mathf.Clamp01(opened/.12f);
        if (backdrop)
        {
            backdrop.SetFloat("_Clock",opened*motion);
            if (motion > 0) stain.Tick(dt);
            backdrop.SetVector("_Scale",new Vector4(Mathf.Max(1,Screen.width*9f/(16f*Screen.height)),Mathf.Max(1,Screen.height*16f/(9f*Screen.width)),0,0));
        }
        heading.Move(letters,dt);
        // Los papeles llegan con un golpe y las teclas se timbran de a una.
        float land = motion*Mathf.Exp(-9*age);
        pages[page].localScale = Vector3.one*(1+.05f*land);
        pages[page].anchoredPosition = new(0,-26*land);
        foreach (var (own, order, group, key) in rows)
        {
            if (own != page) continue;
            float t = motion > 0 ? Mathf.Clamp01((age-.06f-Every*order)/Stamp) : 1;
            group.alpha = t > 0 ? 1 : 0;
            key.localScale = Vector3.one*LetraViva.Stamp(t,1+.7f*motion);
            key.localRotation = Quaternion.Euler(0,0,motion*(1.3f*Mathf.Sin(opened*1.8f+order*1.7f)+8*(1-t)));
        }
    }

    LetraViva.Gesto Letter(int i, float since)
    {
        var pose = LetraViva.Titular(i,opened,opened*motion,opened,motion,Vector2.zero);
        pose.shift *= 2;
        return pose;
    }

    public void Dispose()
    {
        stain?.Dispose();
        if (backdrop) Object.Destroy(backdrop);
        foreach (var stock in scraps) Object.Destroy(stock);
        if (root) Object.Destroy(root);
    }
}
