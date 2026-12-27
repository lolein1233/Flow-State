using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Collage built from the blackbook, the HUD's Lata_Flow sprite and mission fonts.
// The existing CanvasGroup owns visibility and none of these layers consume input.
internal sealed class MissionSticker
{
    internal static readonly Color32 Ink = new(25, 15, 36, 255);
    internal static readonly Color32 Mint = new(76, 255, 211, 255);
    internal static readonly Color32 Pink = new(255, 47, 116, 255);
    internal static readonly Color32 Cream = new(250, 241, 220, 255);
    static readonly Rect TornPaper = new(966f/1774, 49f/887, 798f/1774, 251f/887);
    static readonly Rect FlowTag = new(9f/1774, 11f/887, 952f/1774, 336f/887);

    readonly RectTransform paper, can, tab, tag, band, bandEdge;
    readonly RectTransform shadow, tabShadow, tagShadow;
    readonly Transform view;
    readonly TMP_Text title, task, action;
    readonly LetraViva titleLetters, taskLetters, actionLetters;
    readonly LetraViva.Regla titleRule, taskRule, actionRule;
    readonly float motion;
    string previousTitle, previousTask, previousAction;
    // El destello recorre el título cada vez que cambia el paso.
    float age, tabAge, flash = 9, bandWidth;
    Vector3 previousAngles;
    Vector2 parallax;
    // Se asoma con cada novedad y al rato se retira por arriba. Wake lo trae de vuelta con lo mismo que decía.
    internal const float Stay = 7;
    float quiet, away;
    public float Resting { get; private set; }
    public void Wake() => quiet = 0;

    public MissionSticker(TMP_Text heading, TMP_Text objective, Sprite mask, Texture2D book, Camera camera, TMP_FontAsset titles = null, TMP_FontAsset content = null)
    {
        if (titles) heading.font = titles;
        if (content) objective.font = content;
        view = camera.transform;
        previousAngles = view.eulerAngles;
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        title = heading;
        task = objective;
        paper = (RectTransform)heading.transform.parent;
        foreach (var image in paper.GetComponentsInChildren<Image>(true)) image.enabled = false;
        paper.sizeDelta = new Vector2(540, 145);

        // Paper backing printed slightly out of register. The torn edge comes
        // from the taped scrap at the bottom right of the notebook atlas.
        Cutout("Sombra", paper, book, TornPaper, 259,-65,552,180,Ink);
        Cutout("Tinta carmín", paper, book, TornPaper, 254,-59,552,178,Pink,-1);
        Cutout("Hoja de libreta", paper, book, TornPaper, 249,-51,549,176,Color.white);
        // Neutro grita el título en crema sobre su propia tira de tinta; Sedgwick, la mano de Maikol, escribe todo lo demás.
        // Cada letra tiene su soporte y su tono: así las dos se leen como capas de un mismo collage.
        bandEdge = Cutout("Canto del título", paper, book, TornPaper, 0,0,100,68,Pink).rectTransform;
        band = Cutout("Tira del título", paper, book, TornPaper, 0,0,100,66,Ink).rectTransform;
        band.pivot = bandEdge.pivot = new Vector2(0,.5f);
        title.transform.SetAsLastSibling();
        task.transform.SetAsLastSibling();
        Format(title, 76, 20, 424, 52, 36, Cream);
        title.fontSizeMin = 20;
        title.rectTransform.localRotation = Quaternion.Euler(0,0,1.7f);
        Format(task, 78, -29, 440, 66, 44, Ink);
        // Por el renglón y no por el dibujo: las colas de la p no suben la línea.
        task.alignment = TextAlignmentOptions.Left;
        task.fontSizeMin = 30;
        task.rectTransform.localRotation = Quaternion.Euler(0,0,.8f);

        tabShadow = Cutout("Sombra de pestaña", paper, book, TornPaper, 250,-142,372,78,
            new Color32(27,7,39,160),-4).rectTransform;
        tab = RaisedCutout("Pestaña de acción", paper, book, TornPaper, 382,80,Ink);
        RaisedCutout("Canto fucsia", tab, book, TornPaper, 378,76,Pink).anchoredPosition = new Vector2(194,-34);
        var strip = RaisedCutout("Papel menta", tab, book, TornPaper, 380,76,Mint);
        strip.anchoredPosition = new Vector2(199,-26);
        action = Object.Instantiate(objective, strip.transform, false);
        action.name = "Acción";
        Format(action, 26, -8, 326, 66, 40, Ink);
        action.fontSizeMin = 26;
        action.alignment = TextAlignmentOptions.Center;
        tagShadow = Cutout("Sombra de firma", paper, book, FlowTag, 480,-11,185,79,
            new Color32(24,6,34,155),10).rectTransform;
        tag = RaisedCutout("Canto de firma", paper, book, FlowTag, 188,81,Ink);
        RaisedCutout("Reverso de firma", tag, book, FlowTag, 187,80,Pink).anchoredPosition = new Vector2(98,-36);
        RaisedCutout("Firma FLOWSTATE", tag, book, FlowTag, 186,80,Color.white).anchoredPosition = new Vector2(103,-30);
        tag.gameObject.SetActive(false);
        tagShadow.gameObject.SetActive(false);

        // Keep the original ink, flag and transparent eyes. The coloured paper
        // under the line work and its floating shadow move on different planes.
        shadow = Backing("Sombra de tinta", new Color32(25,8,48,150));
        can = Backing("Recorte de lata", Color.white);
        var front = new GameObject("Lata de Maikol", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        front.gameObject.layer = paper.gameObject.layer;
        front.rectTransform.SetParent(can, false);
        front.rectTransform.sizeDelta = can.sizeDelta;
        front.sprite = mask;
        front.preserveAspect = true;
        front.raycastTarget = false;
        front.gameObject.AddComponent<MissionStickerDepth>().can = true;

        titleLetters = new LetraViva(title);
        taskLetters = new LetraViva(task);
        actionLetters = new LetraViva(action);
        titleRule = TitleLetter;
        taskRule = TaskLetter;
        actionRule = ActionLetter;
    }

    static RectTransform RaisedCutout(string name, Transform parent, Texture2D atlas, Rect crop,
        float width, float height, Color tint)
    {
        var image = Cutout(name, parent, atlas, crop, 0,0,width,height,tint);
        image.gameObject.AddComponent<MissionStickerDepth>();
        return image.rectTransform;
    }

    RectTransform Backing(string name, Color tint)
    {
        var cut = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(MissionCanBacking))
            .GetComponent<MissionCanBacking>();
        cut.gameObject.layer = paper.gameObject.layer;
        cut.color = tint;
        cut.raycastTarget = false;
        var t = cut.rectTransform;
        t.SetParent(paper, false);
        t.anchorMin = t.anchorMax = new Vector2(0,1);
        t.sizeDelta = new Vector2(102,204);
        return t;
    }


    static RawImage Cutout(string name, Transform parent, Texture2D atlas, Rect crop,
        float x, float y, float w, float h, Color tint, float tilt = 0)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage))
            .GetComponent<RawImage>();
        image.gameObject.layer = parent.gameObject.layer;
        image.raycastTarget = false;
        image.texture = atlas;
        image.uvRect = crop;
        image.color = tint;
        image.enabled = atlas != null;
        var t = image.rectTransform;
        t.SetParent(parent, false);
        t.anchorMin = t.anchorMax = new Vector2(0,1);
        t.anchoredPosition = new Vector2(x,y);
        t.sizeDelta = new Vector2(w,h);
        t.localRotation = Quaternion.Euler(0,0,tilt);
        return image;
    }

    static void Format(TMP_Text label, float x, float y, float width, float height, float size, Color32 tint)
    {
        label.rectTransform.anchoredPosition = new Vector2(x,y);
        label.rectTransform.sizeDelta = new Vector2(width,height);
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = tint;
        label.enableAutoSizing = true;
        label.fontSizeMin = size - 10;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
    }

    // La tecla que está mostrando.
    public string Hint => previousAction;

    public void Show(string heading, string message, string hint)
    {
        if (heading != previousTitle || message != previousTask || hint != previousAction) Wake();
        quiet += Time.unscaledDeltaTime;
        float leave = quiet > Stay ? 1 : 0;
        away = motion > 0 ? Mathf.MoveTowards(away,leave,Time.unscaledDeltaTime/.35f) : leave;
        Resting = away >= 1 ? Resting+Time.unscaledDeltaTime : 0;
        if (heading != previousTitle)
        {
            age = 0;
            titleLetters.Write(previousTitle = heading);
            bandWidth = title.textBounds.size.x+58;
        }
        if (message != previousTask)
        {
            // Un porcentaje que avanza no es un paso nuevo.
            if (previousTask == null || message.Length == 0 || previousTask.Length == 0 || message[0] != previousTask[0]) flash = 0;
            taskLetters.Write(previousTask = message);
        }
        if (hint != previousAction)
        {
            tabAge = 0;
            actionLetters.Write(previousAction = hint);
            // Sin pista no queda la pestaña vacía.
            tab.gameObject.SetActive(hint.Length > 0);
            tabShadow.gameObject.SetActive(hint.Length > 0);
        }
        age += Time.unscaledDeltaTime;
        tabAge += Time.unscaledDeltaTime;
        flash += Time.unscaledDeltaTime;
        // Camera motion separates the foreground pieces from their printed
        // shadows. Clamp snaps (teleport / camera mode changes) and ease home.
        Vector3 angles = view.eulerAngles;
        Vector2 delta = new Vector2(-Mathf.DeltaAngle(previousAngles.y,angles.y),
            Mathf.DeltaAngle(previousAngles.x,angles.x));
        previousAngles = angles;
        parallax = Vector2.ClampMagnitude(parallax * Mathf.Exp(-8f*Time.unscaledDeltaTime) +
            delta * (.62f*motion), 10f*motion);
        float reveal = Mathf.SmoothStep(0,1,age/.24f);
        float toss = Mathf.SmoothStep(0,1,(age-.07f)/.46f);
        float kick = Mathf.Sin(toss*Mathf.PI)*motion;
        float pop = Mathf.SmoothStep(0,1,tabAge/.32f);
        float fold = Mathf.SmoothStep(0,1,(age-.16f)/.33f);
        float bob = motion*Mathf.Sin(age*3.4f);
        float swing = motion*Mathf.Sin(age*2.6f);
        paper.anchoredPosition = new Vector2(115-20*(1-reveal)*motion, -110+8*(1-reveal)*motion+420*away*away);
        paper.localRotation = Quaternion.Euler(0,0,1.25f);
        paper.localScale = Vector3.one * (1-.14f*(1-reveal)*motion);
        can.anchoredPosition = new Vector2(-10+27*(1-toss)*motion, -63+13*kick+8*bob) + parallax;
        can.localRotation = Quaternion.Euler(0,0,19+kick*4+5*swing-13*(1-toss)*motion);
        can.localScale = Vector3.one * (1-.58f*(1-toss)*motion+.16f*kick+.028f*bob);
        shadow.anchoredPosition = new Vector2(22,-80+2*bob)-parallax*.2f;
        shadow.localRotation = Quaternion.Euler(0,0,14+2*swing);
        shadow.localScale = Vector3.one * (.84f-.25f*(1-toss)*motion);
        tab.anchoredPosition = new Vector2(246-20*(1-pop)*motion,-141+17*(1-pop)*motion-3*bob) + parallax*.45f;
        tab.localRotation = Quaternion.Euler(0,0,-4+5*(1-pop)*motion);
        tab.localScale = Vector3.one * (1-.15f*(1-pop)*motion);
        tabShadow.anchoredPosition = new Vector2(241,-148)-parallax*.12f;
        tag.anchoredPosition = new Vector2(491+6*swing-18*(1-fold)*motion,9+5*bob) + parallax*.68f;
        tag.localRotation = Quaternion.Euler(0,0,12-3*swing-13*(1-fold)*motion);
        tag.localScale = Vector3.one * (1-.34f*(1-fold)*motion+.10f*Mathf.Sin(fold*Mathf.PI)*motion);
        tagShadow.anchoredPosition = new Vector2(481,-10)-parallax*.15f;
        tagShadow.localScale = tag.localScale;
        // La tira cruza de un brochazo y el título se timbra encima; da un tirón con cada paso nuevo.
        float swipe = motion > 0 ? Mathf.SmoothStep(0,1,age/.2f) : 1, jolt = motion*Mathf.Exp(-6*flash)*Mathf.Sin(flash*24);
        band.anchoredPosition = new Vector2(48,-5+1.5f*bob)+parallax*.3f;
        band.sizeDelta = new Vector2(bandWidth*swipe,66);
        band.localRotation = Quaternion.Euler(0,0,1.7f+2.2f*jolt);
        bandEdge.anchoredPosition = new Vector2(53,-11)+parallax*.1f;
        bandEdge.sizeDelta = new Vector2(bandWidth*swipe,68);
        bandEdge.localRotation = Quaternion.Euler(0,0,1.1f+jolt);
        title.rectTransform.anchoredPosition = new Vector2(76,20+1.5f*bob)+parallax*.3f;
        title.rectTransform.localRotation = band.localRotation;
        titleLetters.Move(titleRule,Time.unscaledDeltaTime);
        taskLetters.Move(taskRule,Time.unscaledDeltaTime);
        actionLetters.Move(actionRule,Time.unscaledDeltaTime);
    }

    LetraViva.Gesto TitleLetter(int i, float since) => LetraViva.Titular(i,since,age,flash,motion,parallax);
    LetraViva.Gesto TaskLetter(int i, float since) => LetraViva.Manuscrita(i,since,age,motion);
    LetraViva.Gesto ActionLetter(int i, float since) => LetraViva.Tecla(i,since,tabAge,motion,previousAction);
}
