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
        public GameObject outline;
        public Texture2D illustration;
        public Rect illustrationViewport;
        public Vector3 gripEuler;
        public Vector3 gripOffset;
        public float gripScale = 0.5f;
        [NonSerialized] public RawImage cutout;
        [NonSerialized] public Outline cutoutOutline;
        [NonSerialized] public TMP_Text hoverLabel;
        [NonSerialized] public Vector3 anchor;
        [NonSerialized] public Vector3 anchorRight;
        [NonSerialized] public float labelProgress;
    }

    [SerializeField] Camera stageCamera;
    [SerializeField] Transform bag;
    [SerializeField] Transform flap;
    [SerializeField] Transform strap;
    [SerializeField] Slot[] slots;
    [SerializeField] TMP_FontAsset headlineFont;
    [SerializeField] TMP_FontAsset bodyFont;
    [SerializeField] Sprite tornPaper;
    [SerializeField] AudioClip clasp;

    static readonly Color Ink = new Color32(27, 20, 25, 255);
    static readonly Color Pale = new Color32(245, 221, 174, 255);
    static readonly Color Gold = new Color32(244, 174, 36, 255);
    static readonly Color Quiet = new Color32(211, 190, 164, 255);
    static readonly Vector2 LayoutSize = new Vector2(1920f, 1080f);

    CanvasGroup screen;
    RawImage composition;
    RectTransform layout;
    TMP_Text equippedLabel;
    TMP_Text controls;
    RenderTexture renderTarget;
    AudioSource sound;
    Vector3 bagRest;
    Quaternion flapRest;
    Quaternion strapRest;
    BackpackItem? shownFocus;
    static readonly Quaternion BagRestRotation = Quaternion.Euler(0f, -10f, -3f);
    static readonly Vector2[] LabelPositions =
    {
        new Vector2(-139f, 253f), new Vector2(370f, 223f),
        new Vector2(392f, -236f), new Vector2(-116f, -246f)
    };
    static readonly float[] LabelTilts = { 41f, -14f, -8f, 22f };

    void Awake()
    {
        bagRest = bag.localPosition;
        bag.localRotation = BagRestRotation;
        flapRest = flap.localRotation;
        strapRest = strap.localRotation;
        stageCamera.aspect = LayoutSize.x / LayoutSize.y;
        float anchorDepth = stageCamera.WorldToViewportPoint(bag.position).z;
        foreach (var slot in slots)
        {
            Rect crop = slot.illustrationViewport;
            slot.anchor = bag.InverseTransformPoint(stageCamera.ViewportToWorldPoint(
                new Vector3(crop.center.x, crop.center.y, anchorDepth)));
            slot.anchorRight = bag.InverseTransformPoint(stageCamera.ViewportToWorldPoint(
                new Vector3(crop.xMax, crop.center.y, anchorDepth)));
            slot.model.SetActive(false);
            slot.outline.SetActive(false);
        }

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        BuildScreen();
        Hide();
    }

    public void Show(BackpackItem equipped, KeyCode open, KeyCode cancel)
    {
        if (renderTarget == null)
        {
            renderTarget = new RenderTexture(1440, 810, 24, RenderTextureFormat.ARGB32)
            {
                name = "Mochila · vista 3D",
                antiAliasing = 2
            };
            stageCamera.targetTexture = renderTarget;
            composition.texture = renderTarget;
        }

        equippedLabel.text = "EQUIPADO  /  " + slots[(int)equipped].label;
        controls.text = "[" + Key(cancel) + " / " + Key(open) + "] CERRAR";
        shownFocus = null;
        foreach (var slot in slots) slot.labelProgress = 0f;
        screen.alpha = 0f;
        screen.gameObject.SetActive(true);
        bag.gameObject.SetActive(true);
        stageCamera.enabled = true;
        Present(0f);
        Play(0.82f, 0.35f);
    }

    public void Hide()
    {
        stageCamera.enabled = false;
        bag.gameObject.SetActive(false);
        screen.gameObject.SetActive(false);
    }

    public void SetFocus(BackpackItem? focus) => shownFocus = focus;

    public void Present(float value)
    {
        float eased = Mathf.SmoothStep(0f, 1f, value);
        screen.alpha = eased;
        float swing = Mathf.Sin(value * Mathf.PI) * (1f - eased);
        bag.localPosition = bagRest + new Vector3(0.16f * (1f - eased), -0.70f * (1f - eased) + 0.10f * swing, 0f);
        bag.localRotation = BagRestRotation * Quaternion.Euler(0f, 0f, 8f * swing);
        flap.localRotation = flapRest * Quaternion.Euler(50f * (1f - eased), 0f, 0f);
        strap.localRotation = strapRest * Quaternion.Euler(7f * Mathf.Sin(value * Mathf.PI), 0f, 0f);

        foreach (var slot in slots)
        {
            if (slot.cutout == null) continue;
            Vector2 center = ProjectCutout(slot.anchor);
            Vector2 halfWidth = ProjectCutout(slot.anchorRight) - center;
            var art = slot.cutout.rectTransform;
            art.anchoredPosition = center;
            art.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(halfWidth.y, halfWidth.x) * Mathf.Rad2Deg);

            bool selected = slot.item == shownFocus && value >= 0.72f;
            slot.cutoutOutline.enabled = selected;
            slot.labelProgress = Mathf.MoveTowards(slot.labelProgress, selected ? 1f : 0f,
                Time.unscaledDeltaTime / (selected ? 0.19f : 0.07f));
            float reveal = 1f - Mathf.Pow(1f - slot.labelProgress, 3f);
            var label = slot.hoverLabel.rectTransform;
            label.anchoredPosition = LabelPositions[(int)slot.item] + new Vector2(0f, -14f * (1f - reveal));
            label.localScale = Vector3.one * Mathf.Lerp(0.79f, 1f, reveal);
            label.localRotation = Quaternion.Euler(0f, 0f, LabelTilts[(int)slot.item] - 7f * (1f - reveal));
            slot.hoverLabel.alpha = reveal;
        }
    }

    Vector2 ProjectCutout(Vector3 localPoint)
    {
        Vector3 viewport = stageCamera.WorldToViewportPoint(bag.TransformPoint(localPoint));
        return composition.rectTransform.anchoredPosition +
            Vector2.Scale(new Vector2(viewport.x - 0.5f, viewport.y - 0.5f), composition.rectTransform.sizeDelta);
    }

    public bool TryPick(Vector2 mouse, out BackpackItem item)
    {
        item = default;
        for (int i = slots.Length - 1; i >= 0; i--)
        {
            var slot = slots[i];
            if (slot.cutout == null) continue;
            RectTransform rect = slot.cutout.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, mouse, null, out Vector2 local) ||
                !rect.rect.Contains(local))
                continue;
            Vector2 uv = UnityEngine.Rect.PointToNormalized(rect.rect, local);
            if (slot.illustration.GetPixelBilinear(uv.x, uv.y).a < 0.3f) continue;
            item = slot.item;
            return true;
        }
        return false;
    }

    public GameObject CreateHeld(BackpackItem item, Animator animator)
    {
        if (animator == null) return null;
        Transform hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand == null)
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>(true))
            {
                if (!bone.name.EndsWith("RightHand", StringComparison.Ordinal)) continue;
                hand = bone;
                break;
            }
        if (hand == null) return null;

        Slot slot = slots[(int)item];
        GameObject prop = Instantiate(slot.model, hand, false);
        prop.name = slot.label + " equipado";
        prop.transform.SetLocalPositionAndRotation(slot.gripOffset, Quaternion.Euler(slot.gripEuler));
        prop.transform.localScale = Vector3.one * slot.gripScale;
        prop.SetActive(true);
        return prop;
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

    public void PlayFocus() => Play(1.22f, 0.22f);
    public void PlayClose() => Play(0.94f, 0.28f);

    void Play(float pitch, float volume)
    {
        if (clasp == null) return;
        sound.pitch = pitch;
        sound.PlayOneShot(clasp, volume);
    }

    static string Key(KeyCode key) => key == KeyCode.Escape ? "ESC" : key.ToString().ToUpperInvariant();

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
        shade.GetComponent<Image>().color = new Color32(24, 16, 25, 213);
        layout = Rect("Encuadre", root.transform, Vector2.zero, LayoutSize);
        var targetRect = Rect("Vista de la mochila", layout, new Vector2(16f, 8f), LayoutSize * 1.02f);
        composition = targetRect.gameObject.AddComponent<RawImage>();
        composition.raycastTarget = false;

        foreach (var slot in slots)
        {
            if (slot.illustration == null) continue;
            var art = Rect("Recorte · " + slot.label, layout, Vector2.zero,
                Vector2.Scale(slot.illustrationViewport.size, targetRect.sizeDelta));
            slot.cutout = art.gameObject.AddComponent<RawImage>();
            slot.cutout.texture = slot.illustration;
            slot.cutout.raycastTarget = false;
            slot.cutoutOutline = art.gameObject.AddComponent<Outline>();
            slot.cutoutOutline.effectColor = Gold;
            slot.cutoutOutline.effectDistance = new Vector2(4f, -4f);
            slot.cutoutOutline.enabled = false;
        }

        var titlePaper = Ticket("Papel del título", layout, new Vector2(-621f, 369f), new Vector2(513f, 141f), Pale, 5f);
        Text("Título", titlePaper, headlineFont, "MOCHILA", new Vector2(17f, 0f), new Vector2(421f, 123f), 112f, Ink);
        var equipPaper = Ticket("Cinta de equipado", layout, new Vector2(-407f, 300f),
            new Vector2(345f, 45f), new Color32(31, 21, 29, 237), 4f);
        equippedLabel = Text("En mano", equipPaper, bodyFont, "", Vector2.zero, new Vector2(297f, 42f), 24f, Quiet);

        foreach (var slot in slots)
        {
            if (slot.cutout == null) continue;
            string caption = slot.item == BackpackItem.Aerosol ? "LATA" : slot.label;
            slot.hoverLabel = Text("Rótulo · " + slot.label, layout, headlineFont, caption,
                LabelPositions[(int)slot.item], new Vector2(221f, 61f), 48f, Color.white);
            slot.hoverLabel.alignment = TextAlignmentOptions.Center;
            slot.hoverLabel.alpha = 0f;
        }

        var footer = Ticket("Cinta de cierre", root.transform, Vector2.zero, new Vector2(237f, 46f), Ink, 0f);
        footer.anchorMin = footer.anchorMax = Vector2.right;
        footer.pivot = Vector2.right;
        footer.anchoredPosition = new Vector2(-25f, 26f);
        controls = Text("Cerrar", footer, bodyFont, "", Vector2.zero, new Vector2(212f, 42f), 23f, Pale);
        controls.alignment = TextAlignmentOptions.MidlineRight;
    }

    RectTransform Ticket(string name, Transform parent, Vector2 position, Vector2 size, Color color, float tilt)
    {
        RectTransform rect = Rect(name, parent, position, size);
        rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = tornPaper;
        image.color = color;
        image.raycastTarget = false;
        return rect;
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
        if (renderTarget == null) return;
        renderTarget.Release();
        Destroy(renderTarget);
    }
}
