using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Collage built from the blackbook, the HUD's Lata_Flow sprite and mission fonts.
// The existing CanvasGroup owns visibility and none of these layers consume input.
internal sealed class MissionSticker
{
    static readonly Color32 Ink = new(25, 15, 36, 255);
    static readonly Color32 Mint = new(76, 255, 211, 255);
    static readonly Color32 Pink = new(255, 47, 116, 255);
    static readonly Rect TornPaper = new(966f/1774, 49f/887, 798f/1774, 251f/887);
    static readonly Rect FlowTag = new(9f/1774, 11f/887, 952f/1774, 336f/887);

    readonly RectTransform paper, can, tab, tag, pointer;
    readonly RectTransform shadow, tabShadow, tagShadow;
    readonly Transform view;
    readonly TMP_Text title, task, action;
    readonly float motion;
    string previousTitle, previousTask, previousAction;
    float age, tabAge;
    Vector3 previousAngles;
    Vector2 parallax;

    public MissionSticker(TMP_Text heading, TMP_Text objective, Sprite mask, Texture2D book, Camera camera)
    {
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
        title.transform.SetAsLastSibling();
        task.transform.SetAsLastSibling();
        Format(title, 69, 11, 293, 50, 39, Ink);
        title.rectTransform.localRotation = Quaternion.Euler(0,0,1.7f);
        Format(task, 69, -30, 438, 52, 30, Ink);

        tabShadow = Cutout("Sombra de pestaña", paper, book, TornPaper, 250,-142,372,78,
            new Color32(27,7,39,160),-4).rectTransform;
        tab = RaisedCutout("Pestaña de acción", paper, book, TornPaper, 382,80,Ink);
        RaisedCutout("Canto fucsia", tab, book, TornPaper, 378,76,Pink).anchoredPosition = new Vector2(194,-34);
        var strip = RaisedCutout("Papel menta", tab, book, TornPaper, 380,76,Mint);
        strip.anchoredPosition = new Vector2(199,-26);
        action = Object.Instantiate(objective, strip.transform, false);
        action.name = "Acción";
        Format(action, 25, -8, 327, 56, 27, Ink);
        action.alignment = TextAlignmentOptions.Center;
        tagShadow = Cutout("Sombra de firma", paper, book, FlowTag, 480,-11,185,79,
            new Color32(24,6,34,155),10).rectTransform;
        tag = RaisedCutout("Canto de firma", paper, book, FlowTag, 188,81,Ink);
        RaisedCutout("Reverso de firma", tag, book, FlowTag, 187,80,Pink).anchoredPosition = new Vector2(98,-36);
        RaisedCutout("Firma FLOWSTATE", tag, book, FlowTag, 186,80,Color.white).anchoredPosition = new Vector2(103,-30);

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
        var arrow = new GameObject("Dirección de la obra", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(CiudadNuevaWaypointGraphic)).GetComponent<CiudadNuevaWaypointGraphic>();
        arrow.color = Mint;
        arrow.raycastTarget = false;
        pointer = arrow.rectTransform;
        pointer.SetParent(paper.parent, false);
        HidePointer();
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

    public void HidePointer() => pointer.gameObject.SetActive(false);

    public bool PointOffscreen(Camera view, Vector3 target)
    {
        Vector3 p = view.WorldToViewportPoint(target);
        if (p.z > 0 && p.x > .03f && p.x < .97f && p.y > .04f && p.y < .96f)
        {
            HidePointer();
            return false;
        }
        // Projecting points behind the camera mirrors horizontal direction.
        float x = (p.x - .5f) * (p.z < 0 ? -1 : 1);
        if (p.z < 0 && Mathf.Abs(x) < .01f) x = 1f;
        var direction = new Vector2(x, p.z < 0 ? 0 : p.y-.5f);
        direction /= Mathf.Max(.001f, Mathf.Max(Mathf.Abs(direction.x),Mathf.Abs(direction.y)));
        Vector2 anchor = new Vector2(.5f+.462f*direction.x, .5f+.42f*direction.y);
        if (anchor.x < .36f && anchor.y > .70f) anchor.y = .70f;
        pointer.anchorMin = pointer.anchorMax = anchor;
        pointer.localRotation = Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.down,direction));
        pointer.gameObject.SetActive(true);
        return true;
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

    public void Show(string heading, string message, string hint)
    {
        if (heading != previousTitle)
        {
            age = 0;
            title.text = previousTitle = heading;
        }
        if (message != previousTask) task.text = previousTask = message;
        if (hint != previousAction)
        {
            tabAge = 0;
            action.text = previousAction = hint;
        }
        age += Time.unscaledDeltaTime;
        tabAge += Time.unscaledDeltaTime;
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
        paper.anchoredPosition = new Vector2(115-20*(1-reveal)*motion, -110+8*(1-reveal)*motion);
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
    }
}
