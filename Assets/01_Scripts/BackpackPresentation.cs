using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System;

[DisallowMultipleComponent]
public sealed class BackpackPresentation : MonoBehaviour
{
    [Serializable]
    sealed class Slot
    {
        public BackpackItem item;
        public string label;
        public GameObject model;
        public RawImage cutout;
        [NonSerialized] public BackpackOutline cutoutOutline;
        [NonSerialized] public Vector3 restScale;
        [NonSerialized] public Vector3 restPosition;
        [NonSerialized] public Quaternion restRotation;
        [NonSerialized] public Color restOutlineColor;
        [NonSerialized] public Vector2 restOutlineDistance;
        [NonSerialized] public float focusProgress;
    }

    [SerializeField] Camera stageCamera;
    [SerializeField] Transform bag;
    [SerializeField] MeshCollider bagCollider;
    [SerializeField] SkinnedMeshRenderer fabric;
    [SerializeField] Slot[] slots;
    [Tooltip("Letra del nombre del útil, la del título y la de leer.")]
    [SerializeField] TMP_FontAsset headlineFont, titleFont, textFont;
    [SerializeField] Texture2D notebookAtlas;
    [SerializeField] Texture2D graffitiAtlas;
    [SerializeField] AudioClip clasp;

    // Cada útil trae su pintura: cuerpo, brillo y borde. El rosa queda sólo para "elige esto".
    static readonly Color[] Body = { new Color32(20, 128, 107, 255), new Color32(168, 57, 28, 255), new Color32(91, 50, 184, 255), new Color32(31, 95, 168, 255) };
    static readonly Color[] Paint = { new Color32(78, 234, 196, 255), new Color32(255, 122, 69, 255), new Color32(169, 133, 255, 255), new Color32(98, 189, 255, 255) };
    static readonly Color[] Edge = { new Color32(10, 79, 69, 255), new Color32(74, 20, 12, 255), new Color32(36, 16, 79, 255), new Color32(12, 42, 85, 255) };
    static readonly Color32 Ink = new Color32(22, 12, 32, 255), Pink = new Color32(244, 46, 112, 255), Bone = new Color32(246, 236, 210, 255);
    static readonly string[] Uses =
    {
        "Traza, rellena y sombrea a pulso.", "Trazo grueso para cubrir espacios grandes.",
        "Trazo fino y control para tus tags.", "Elige un graffiti de tu colección."
    };
    static readonly Vector2 LayoutSize = new Vector2(1920f, 1080f);
    static readonly int OutlineSeconds = Shader.PropertyToID("_BackpackOutlineSeconds");

    CanvasGroup screen;
    RawImage composition;
    RectTransform layout;
    TMP_Text toolName, toolShadow, description;
    RectTransform heading, selection, usage, pick;
    CanvasGroup headingFace, usageFace, pickFace;
    Material backdrop, denim, cutline;
    // El cerco de pintura sobre el útil que toca elegir.
    RectTransform ring;
    Material ringInk;
    BackpackItem? guide;
    float ringAge;
    Vector2 lean;
    float motion, changeAge, clock, fall;
    int poured = -1;
    RenderTexture renderTarget;
    AudioSource sound;
    Vector3 bagRest;
    Quaternion bagRestRotation;
    float outlineElapsed;
    float fabricCycle;
    int foldedLip = -1;
    int foldedHandle = -1;
    BackpackItem? shownFocus;

    void Awake()
    {
        bagRest = bag.localPosition;
        bagRestRotation = bag.localRotation;
        stageCamera.aspect = LayoutSize.x / LayoutSize.y;
        if (fabric != null && fabric.sharedMesh != null)
        {
            foldedLip = fabric.sharedMesh.GetBlendShapeIndex("Boca recogida");
            foldedHandle = fabric.sharedMesh.GetBlendShapeIndex("Asa plegada");
            DressBag();
        }
        stageCamera.orthographicSize = 1.87f;
        foreach (var slot in slots)
        {
            slot.model.SetActive(false);
            if (slot.cutout == null) continue;
            slot.restPosition = slot.cutout.rectTransform.anchoredPosition3D;
            slot.restRotation = slot.cutout.rectTransform.localRotation;
            slot.restScale = slot.cutout.rectTransform.localScale;
            if (slot.item == BackpackItem.Rodillo) slot.restScale *= 0.90f;
            if (slot.item == BackpackItem.Libreta)
            {
                // Keep the cropped base behind the curved front pocket, even on the rebound.
                slot.restPosition += new Vector3(.099f, -.08f, 0f);
                slot.restRotation *= Quaternion.Euler(-9.75f, 0f, 0f);
                slot.restScale.y *= 1.185f;
            }
            slot.cutoutOutline = slot.cutout.GetComponent<BackpackOutline>();
            if (slot.cutoutOutline == null) continue;
            slot.restOutlineColor = slot.cutoutOutline.effectColor;
            slot.restOutlineDistance = slot.cutoutOutline.effectDistance;
        }

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        BuildScreen();
        Hide();
    }

    void DressBag()
    {
        var shader = Resources.Load<Shader>("Graffiti/MochilaLona");
        if (!shader || !fabric.sharedMaterial) return;
        denim = new Material(shader) { mainTexture = fabric.sharedMaterial.mainTexture };
        // Project the print once in the bag's rest pose so it moves with the cloth.
        denim.SetMatrix("_Print", stageCamera.projectionMatrix * stageCamera.worldToCameraMatrix *
            fabric.transform.localToWorldMatrix);
        if (notebookAtlas) denim.SetTexture("_Stickers", notebookAtlas);
        if (graffitiAtlas) denim.SetTexture("_Pieces", graffitiAtlas);
        fabric.sharedMaterial = denim;
    }

    public void Show(BackpackItem initial, bool[] locked, bool guided = false)
    {
        if (renderTarget == null)
        {
            renderTarget = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                name = "Mochila · vista 3D",
                antiAliasing = 2
            };
            stageCamera.targetTexture = renderTarget;
            composition.texture = renderTarget;
        }

        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        lean = Vector2.zero;
        shownFocus = null;
        guide = guided ? initial : null;
        ringAge = fall = 0f;
        poured = -1;
        if (ring) ring.gameObject.SetActive(guided);
        SetFocus(initial);
        // Al abrir, el nombre espera a que la pintura llegue; no es un cambio de útil.
        changeAge = 1f;
        outlineElapsed = 0f;
        fabricCycle = 0f;
        screen.gameObject.SetActive(true);
        bag.gameObject.SetActive(true);
        stageCamera.enabled = true;
        foreach (var slot in slots)
        {
            if (slot.cutout == null) continue;
            slot.cutout.gameObject.SetActive(!locked[(int)slot.item]);
            slot.focusProgress = 0f;
            DrawFocus(slot);
        }
        Present(0f, 0f);
        Play(0.82f, 0.35f);
    }

    public void Hide()
    {
        stageCamera.enabled = false;
        bag.gameObject.SetActive(false);
        screen.gameObject.SetActive(false);
    }

    public void SetFocus(BackpackItem? focus)
    {
        if (shownFocus == focus) return;
        shownFocus = focus;
        if (!focus.HasValue) return;

        int index = (int)focus.Value;
        changeAge = 0f;
        toolName.text = toolShadow.text = slots[index].label;
        description.text = Uses[index];
        if (denim) denim.SetColor("_Paint", Paint[index]);
        if (!backdrop) return;
        int before = poured < 0 ? index : poured;
        backdrop.SetColor("_Body2", Body[before]);
        backdrop.SetColor("_Light2", Paint[before]);
        backdrop.SetColor("_Edge2", Edge[before]);
        backdrop.SetColor("_Body", Body[index]);
        backdrop.SetColor("_Light", Paint[index]);
        backdrop.SetColor("_Edge", Edge[index]);
        poured = index;
    }

    public void Present(float value, float deltaTime)
    {
        outlineElapsed = Mathf.Repeat(outlineElapsed + deltaTime * motion, 1.25f);
        Shader.SetGlobalFloat(OutlineSeconds, outlineElapsed);
        changeAge = Mathf.Min(1f, changeAge + deltaTime);
        clock += deltaTime * motion;
        fall = motion < .8f ? 1f : Mathf.MoveTowards(fall, value > .9f ? 1f : 0f, deltaTime / (value > .9f ? 1f : .12f));
        AnimateOpening(value, deltaTime);
        AnimateFabric(value, deltaTime);
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (slot.cutout == null) continue;
            bool selected = slot.item == shownFocus;
            float next = Mathf.MoveTowards(slot.focusProgress, selected ? 1f : 0f,
                deltaTime / (selected ? 0.23f : 0.14f));
            if (next != slot.focusProgress)
            {
                slot.focusProgress = next;
                DrawFocus(slot);
            }
            Lift(slot, i, value);
            if (selected && backdrop) Spout(slot);
            if (slot.item == guide && ring) AnimateRing(slot, value, deltaTime);
        }
    }

    // El cerco se pinta mientras la mochila se abre, y sigue al útil, que se mueve con ella.
    void AnimateRing(Slot slot, float value, float deltaTime)
    {
        if (value > .3f) ringAge += deltaTime;
        slot.cutout.rectTransform.GetWorldCorners(corners);
        Vector2 low = Vector2.one * float.MaxValue, high = -low;
        foreach (var corner in corners)
        {
            Vector2 at = UnityEngine.Rect.NormalizedToPoint(composition.rectTransform.rect, stageCamera.WorldToViewportPoint(corner));
            low = Vector2.Min(low, at);
            high = Vector2.Max(high, at);
        }
        // Un círculo que pasa cerca de las puntas. El rodillo es tan alto que se rodea por la mitad.
        Vector2 hug = Vector2.Max((high - low) * (slot.item == BackpackItem.Rodillo ? .46f : .58f), Vector2.one * 105f), half = hug * 1.35f + Vector2.one * 70f;
        ring.anchoredPosition = composition.rectTransform.anchoredPosition + (low + high) * .5f;
        ring.sizeDelta = half * 2f;
        ringInk.SetVector("_Size", new Vector4(half.x, half.y, hug.x, hug.y));
        ringInk.SetFloat("_Beat", ringAge);
        ringInk.SetFloat("_Leave", 1f - Mathf.InverseLerp(.1f, .4f, value));
        ring.localScale = Vector3.one * (1f + motion * .02f * Mathf.Sin(ringAge * 4.2f));
    }

    static readonly Vector3[] corners = new Vector3[4];

    // La boca del útil, de donde brota su color.
    Vector4 spout = new Vector4(300f, 100f, 1f, 0f);
    void Spout(Slot slot)
    {
        var cutout = slot.cutout.rectTransform;
        Vector2 uv = stageCamera.WorldToViewportPoint(cutout.TransformPoint(UnityEngine.Rect.NormalizedToPoint(cutout.rect, new Vector2(.5f, .8f))));
        Vector2 at = composition.rectTransform.anchoredPosition + UnityEngine.Rect.NormalizedToPoint(composition.rectTransform.rect, uv);
        spout.x = at.x;
        spout.y = at.y;
    }

    void AnimateFabric(float value, float deltaTime)
    {
        if (fabric == null) return;

        fabricCycle = Mathf.Repeat(fabricCycle + deltaTime / 2.6f, 1f);
        float cycleAngle = fabricCycle * 2f * Mathf.PI;
        float idle = motion * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, value));
        float lipOpen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, value));
        float handleUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.98f, value));
        float lipSway = 3.5f * (1f - Mathf.Cos(cycleAngle));
        float handleSway = 7f * (1f - Mathf.Cos(cycleAngle - 0.35f));

        if (foldedLip >= 0) fabric.SetBlendShapeWeight(foldedLip, 100f * (1f - lipOpen) + idle * lipSway);
        if (foldedHandle >= 0) fabric.SetBlendShapeWeight(foldedHandle, 100f * (1f - handleUp) + idle * handleSway);
    }

    void AnimateOpening(float value, float deltaTime)
    {
        screen.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.74f, value));
        float remaining = 1f - value;
        float travel = remaining * remaining * remaining;
        float rebound = Mathf.Sin(value * Mathf.PI) * value * remaining * 4f;
        float kick = motion * Mathf.Pow(1f - Mathf.Clamp01(changeAge * 3.6f), 2f);
        Vector3 mouse = Input.mousePosition;
        var aim = new Vector2(mouse.x / Screen.width - 0.5f, mouse.y / Screen.height - 0.5f);
        lean = Vector2.Lerp(lean, Vector2.ClampMagnitude(aim, 0.55f) * motion,
            1f - Mathf.Exp(-7f * deltaTime));
        float sway = motion * Mathf.Sin(fabricCycle * 2f * Mathf.PI);
        bag.localPosition = bagRest + new Vector3(0.26f * travel - 0.04f * rebound,
            -1.52f * travel + motion * 0.125f * rebound + 0.016f * sway, 0.32f * travel);
        float tilt = motion * (travel - 0.19f * rebound);
        bag.localRotation = bagRestRotation * Quaternion.Euler(-14f * tilt + 4f * lean.y,
            13f * tilt - 8f * lean.x, 15f * tilt + 0.6f * sway + 0.95f * kick);

        // El título se timbra; la lengua de pintura corre y descubre el nombre letra por letra; al final caen el uso y la tecla.
        bool still = motion < .8f;
        float stamp = still ? 1f : Mathf.InverseLerp(.26f, .5f, value), tongue = still ? 1f : Mathf.InverseLerp(.42f, 1f, value);
        float swap = still ? 1f : Mathf.Clamp01(changeAge / .32f);
        heading.localScale = Vector3.one * (1f + .14f * (1f - stamp) * (1f - stamp) - .03f * Mathf.Sin(stamp * Mathf.PI));
        headingFace.alpha = Mathf.Clamp01(stamp * 4f);
        int letters = toolName.text.Length, shown = Mathf.RoundToInt(letters * Mathf.Min(Mathf.InverseLerp(.3f, .95f, tongue), Mathf.InverseLerp(.12f, .72f, swap)));
        toolName.maxVisibleCharacters = toolShadow.maxVisibleCharacters = shown;
        selection.anchoredPosition = new Vector2(-545f - 14f * kick, 116f);
        selection.localRotation = Quaternion.Euler(0f, 0f, 4f - 2f * kick);
        toolShadow.rectTransform.anchoredPosition = toolName.rectTransform.anchoredPosition + new Vector2(8f + 8f * kick, -8f);
        float line = Mathf.Min(Mathf.InverseLerp(.84f, 1f, value), Mathf.InverseLerp(.45f, .95f, swap)), key = Mathf.InverseLerp(.9f, 1f, value);
        usageFace.alpha = line;
        usage.anchoredPosition = new Vector2(-545f - 26f * motion * (1f - line), -72f);
        pickFace.alpha = key;
        pick.localScale = Vector3.one * (1f + .16f * motion * (1f - key));
        if (backdrop)
        {
            backdrop.SetFloat("_Pour", still ? 1f : Mathf.InverseLerp(0f, .78f, value));
            backdrop.SetFloat("_Tongue", tongue);
            backdrop.SetFloat("_Fall", fall);
            backdrop.SetFloat("_Clock", clock);
            spout.z = still ? 1f : 1f - (1f - swap) * (1f - swap);
            backdrop.SetVector("_Spout", spout);
            backdrop.SetVector("_Scale", new Vector4(Mathf.Max(1f, Screen.width * 9f / (16f * Screen.height)),
                Mathf.Max(1f, Screen.height * 16f / (9f * Screen.width)), lean.x, lean.y));
        }
    }

    void Lift(Slot slot, int index, float value)
    {
        float arrival = Mathf.InverseLerp(0.10f + 0.04f * index, 0.76f + 0.06f * index, value);
        float lag = 1f - Mathf.SmoothStep(0f, 1f, arrival);
        float bounce = Mathf.Sin(arrival * Mathf.PI);
        float t = slot.focusProgress;
        float lift = (1f - Mathf.Pow(1f - t, 3f) + 0.19f * motion * Mathf.Sin(t * Mathf.PI)) * arrival;
        float reach = slot.item == BackpackItem.Rodillo ? .045f :
            slot.item == BackpackItem.Libreta ? .087f : .15f;
        float tuck = slot.item == BackpackItem.Plumon || slot.item == BackpackItem.Libreta ? .075f : .34f;
        float side = slot.item == BackpackItem.Plumon ? 1f : -1f;
        float sign = index % 2 == 0 ? 1f : -1f;
        var rect = slot.cutout.rectTransform;
        rect.anchoredPosition3D = slot.restPosition + new Vector3(side * lift * 0.037f,
            -tuck * lag + motion * 0.05f * bounce + lift * reach, 0.04f * lag);
        rect.localRotation = slot.restRotation * Quaternion.Euler(0f, 0f,
            motion * (sign * (10f * lag - 3f * bounce) - 4f * side * lift));
        rect.localScale = slot.restScale * (1f + lift * (slot.item == BackpackItem.Rodillo ? 0.05f : 0.14f));
    }

    static void DrawFocus(Slot slot)
    {
        float progress = slot.focusProgress;
        float reveal = 1f - Mathf.Pow(1f - progress, 3f);
        if (!slot.cutoutOutline) return;
        slot.cutoutOutline.effectColor = Color.Lerp(slot.restOutlineColor, Paint[(int)slot.item], reveal);
        float accent = Mathf.Sin(progress * Mathf.PI) * progress * (1f - progress) * 2f;
        slot.cutoutOutline.effectDistance = slot.restOutlineDistance * (1f + 2.2f * reveal + accent);
        slot.cutoutOutline.SetSweep(reveal, (int)slot.item * 0.23f);
    }

    public bool TryPick(Vector2 mouse, out BackpackItem item)
    {
        item = default;
        RectTransform preview = composition.rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(preview, mouse, null, out Vector2 point) ||
            !preview.rect.Contains(point))
            return false;

        Vector2 viewport = UnityEngine.Rect.PointToNormalized(preview.rect, point);
        Ray ray = stageCamera.ViewportPointToRay(viewport);
        float nearest = stageCamera.farClipPlane - stageCamera.nearClipPlane;
        if (bagCollider != null && bagCollider.Raycast(ray, out RaycastHit obstruction, nearest))
            nearest = obstruction.distance;

        bool picked = false;
        for (int i = slots.Length - 1; i >= 0; i--)
        {
            var slot = slots[i];
            if (slot.cutout == null || !slot.cutout.isActiveAndEnabled ||
                !(slot.cutout.texture is Texture2D illustration) || !illustration.isReadable)
                continue;

            RectTransform rect = slot.cutout.rectTransform;
            if (!new Plane(rect.forward, rect.position).Raycast(ray, out float distance) || distance >= nearest)
                continue;

            Vector2 local = rect.InverseTransformPoint(ray.GetPoint(distance));
            if (!rect.rect.Contains(local)) continue;
            Vector2 uv = UnityEngine.Rect.PointToNormalized(rect.rect, local);
            uv = UnityEngine.Rect.NormalizedToPoint(slot.cutout.uvRect, uv);
            if (illustration.GetPixelBilinear(uv.x, uv.y).a < 0.3f) continue;

            item = slot.item;
            nearest = distance;
            picked = true;
        }
        return picked;
    }

    internal GameObject CreateContactTool(BackpackItem item, Transform parent)
    {
        var prop = Instantiate(slots[(int)item].model, parent, false);
        prop.name = slots[(int)item].label + " en primer plano";
        if (item == BackpackItem.Plumon)
        {
            prop.transform.Find("Tapa del plumón")?.gameObject.SetActive(false);
            prop.transform.Find("Ranuras de agarre")?.gameObject.SetActive(false);
            prop.transform.Find("Punta de tinta")?.gameObject.SetActive(true);
        }
        prop.SetActive(true);
        return prop;
    }

    public void PlayFocus() => Play(1.08f + 0.065f * (int)shownFocus.GetValueOrDefault(), 0.22f);
    public void PlayClose() => Play(0.94f, 0.28f);

    void Play(float pitch, float volume)
    {
        if (clasp == null) return;
        sound.pitch = pitch;
        sound.PlayOneShot(clasp, volume);
    }

    void BuildScreen()
    {
        var root = new GameObject("Mochila · rótulos", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(CanvasGroup), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32200;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = LayoutSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        screen = root.GetComponent<CanvasGroup>();

        var shade = new GameObject("Fondo de la inspección", typeof(RectTransform), typeof(Image));
        shade.transform.SetParent(root.transform, false);
        var shadeRect = (RectTransform)shade.transform;
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
        var shadeImage = shade.GetComponent<Image>();
        shadeImage.color = new Color32(13, 11, 26, 235);
        var pour = Resources.Load<Shader>("Graffiti/MochilaTinta");
        if (pour)
        {
            backdrop = new Material(pour);
            shadeImage.material = backdrop;
            shadeImage.color = Color.white;
        }

        layout = Rect("Encuadre", root.transform, Vector2.zero, LayoutSize);
        var targetRect = Rect("Vista de la mochila", layout, new Vector2(240f, 0f), LayoutSize);
        composition = targetRect.gameObject.AddComponent<RawImage>();
        composition.raycastTarget = false;
        var outline = Resources.Load<Shader>("Graffiti/MochilaRecorte");
        if (outline) composition.material = cutline = new Material(outline);

        heading = Scrap("Portada", new Vector2(-690f, 372f), new Vector2(470f, 104f), 4f, Bone, 3, out headingFace);
        Text("Título", heading, titleFont, "MOCHILA", Vector2.zero, new Vector2(410f, 96f), 56f, Ink).alignment = TextAlignmentOptions.Center;

        selection = Rect("Herramienta", layout, Vector2.zero, new Vector2(720f, 230f));
        var circle = Resources.Load<Shader>("Graffiti/Cerco");
        if (circle)
        {
            ringInk = new Material(circle);
            ringInk.SetFloat("_Width", 11f);
            ringInk.SetFloat("_Round", 2f);
            ringInk.SetColor("_Edge", Ink);
            ringInk.SetFloat("_Reduced", PlayerPrefs.GetFloat("FS.Menu.Motion", 1f) < .8f ? 1f : 0f);
            // Siempre encima, como el resto de la interfaz.
            ringInk.SetFloat("_ZTest", 8f);
            ring = Rect("Cerco del útil", layout, Vector2.zero, new Vector2(400, 400));
            RawImage paint = ring.gameObject.AddComponent<RawImage>();
            paint.raycastTarget = false;
            paint.material = ringInk;
            ring.gameObject.SetActive(false);
        }
        toolShadow = ToolTitle("Registro");
        toolName = ToolTitle("Herramienta");
        usage = Scrap("Uso", new Vector2(-545f, -72f), new Vector2(770f, 88f), -1.5f, Bone, 5, out usageFace);
        description = Text("Texto", usage, textFont, "", Vector2.zero, new Vector2(700f, 70f), 33f, Ink);
        description.alignment = TextAlignmentOptions.Center;
        description.enableAutoSizing = true;
        description.fontSizeMin = 26f;
        description.fontSizeMax = 33f;

        pick = Scrap("Tecla", new Vector2(-765f, -166f), new Vector2(322f, 96f), -4f, Pink, 7, out pickFace);
        ObraFicha.Key(pick, textFont, "E", "Elígelo", new Vector2(-124f, 0f), null, 104f);
        pick.GetChild(pick.childCount - 1).GetComponent<TMP_Text>().fontStyle = FontStyles.Bold;
    }

    // Un trozo de papel mordido, liso: el mismo de las tarjetas, sin brochazo ni salpicado.
    RectTransform Scrap(string name, Vector2 position, Vector2 size, float tilt, Color tone, float seed, out CanvasGroup face)
    {
        var piece = Rect(name, layout, position, size + Vector2.one * 40f);
        piece.localRotation = Quaternion.Euler(0f, 0f, tilt);
        face = piece.gameObject.AddComponent<CanvasGroup>();
        var paper = piece.gameObject.AddComponent<RawImage>();
        paper.raycastTarget = false;
        paper.color = tone;
        var shader = Resources.Load<Shader>("Graffiti/FichaPapel");
        if (!shader) return piece;
        var stock = new Material(shader);
        stock.SetVector("_Size", new Vector4(size.x, size.y, 20f));
        stock.SetFloat("_Seed", seed);
        stock.SetFloat("_Bare", 1f);
        paper.material = stock;
        scraps.Add(stock);
        return piece;
    }

    readonly System.Collections.Generic.List<Material> scraps = new();

    TMP_Text ToolTitle(string id)
    {
        var text = Text(id, selection, headlineFont, "", Vector2.zero,
            new Vector2(720f, 220f), 190f, id == "Registro" ? Ink : (Color)Bone);
        text.enableAutoSizing = true;
        text.fontSizeMin = 110f;
        text.fontSizeMax = 190f;
        return text;
    }

    static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string value, Vector2 position,
        Vector2 size, float fontSize, Color color)
    {
        var text = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    void OnDestroy()
    {
        if (denim) Destroy(denim);
        if (backdrop) Destroy(backdrop);
        if (cutline) Destroy(cutline);
        foreach (var stock in scraps) Destroy(stock);
        if (ringInk) Destroy(ringInk);
        if (renderTarget == null) return;
        renderTarget.Release();
        Destroy(renderTarget);
    }
}
