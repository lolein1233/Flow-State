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
        public Vector3 gripEuler;
        public Vector3 gripOffset;
        public float gripScale = 0.5f;
        [NonSerialized] public BackpackOutline cutoutOutline;
        [NonSerialized] public TMP_Text hoverLabel;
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
    [SerializeField] TMP_FontAsset headlineFont;
    [SerializeField] TMP_FontAsset bodyFont;
    [SerializeField] Sprite tornPaper;
    [SerializeField] AudioClip clasp;

    static readonly Color Ink = new Color32(27, 20, 25, 255);
    static readonly Color Pale = new Color32(245, 221, 174, 255);
    static readonly Color Quiet = new Color32(211, 190, 164, 255);
    static readonly Color FocusOutline = new Color32(236, 160, 54, 255);
    static readonly Vector2 LayoutSize = new Vector2(1920f, 1080f);
    static readonly int OutlineSeconds = Shader.PropertyToID("_BackpackOutlineSeconds");

    CanvasGroup screen;
    RawImage composition;
    RectTransform layout;
    TMP_Text equippedLabel;
    TMP_Text controls;
    RenderTexture renderTarget;
    AudioSource sound;
    Vector3 bagRest;
    Quaternion bagRestRotation;
    float openingProgress = -1f;
    float outlineElapsed;
    float fabricCycle;
    int foldedLip = -1;
    int foldedHandle = -1;
    BackpackItem? shownFocus;
    static readonly Vector2[] LabelPositions =
    {
        new Vector2(-139f, 253f), new Vector2(370f, 223f),
        new Vector2(392f, -236f), new Vector2(-116f, -246f)
    };
    static readonly float[] LabelTilts = { 41f, -14f, -8f, 22f };

    void Awake()
    {
        bagRest = bag.localPosition;
        bagRestRotation = bag.localRotation;
        stageCamera.aspect = LayoutSize.x / LayoutSize.y;
        if (fabric != null && fabric.sharedMesh != null)
        {
            foldedLip = fabric.sharedMesh.GetBlendShapeIndex("Boca recogida");
            foldedHandle = fabric.sharedMesh.GetBlendShapeIndex("Asa plegada");
        }
        foreach (var slot in slots)
        {
            slot.model.SetActive(false);
            if (slot.cutout == null) continue;
            slot.restPosition = slot.cutout.rectTransform.anchoredPosition3D;
            slot.restRotation = slot.cutout.rectTransform.localRotation;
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
        outlineElapsed = 0f;
        fabricCycle = 0f;
        screen.gameObject.SetActive(true);
        bag.gameObject.SetActive(true);
        stageCamera.enabled = true;
        foreach (var slot in slots)
        {
            if (slot.cutout == null) continue;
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

    public void SetFocus(BackpackItem? focus) => shownFocus = focus;

    public void Present(float value, float deltaTime)
    {
        outlineElapsed = Mathf.Repeat(outlineElapsed + deltaTime, 1.25f);
        Shader.SetGlobalFloat(OutlineSeconds, outlineElapsed);
        if (value != openingProgress) AnimateOpening(value);
        AnimateFabric(value, deltaTime);
        foreach (var slot in slots)
        {
            if (slot.cutout == null) continue;
            bool selected = slot.item == shownFocus;
            float next = Mathf.MoveTowards(slot.focusProgress, selected ? 1f : 0f,
                deltaTime / (selected ? 0.17f : 0.10f));
            if (next == slot.focusProgress) continue;
            slot.focusProgress = next;
            DrawFocus(slot);
        }
    }

    void AnimateFabric(float value, float deltaTime)
    {
        if (fabric == null) return;

        fabricCycle = Mathf.Repeat(fabricCycle + deltaTime / 2.6f, 1f);
        float cycleAngle = fabricCycle * 2f * Mathf.PI;
        float idle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, value));
        float lipOpen = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, value));
        float handleUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.98f, value));
        float lipSway = 3.5f * (1f - Mathf.Cos(cycleAngle));
        float handleSway = 7f * (1f - Mathf.Cos(cycleAngle - 0.35f));

        if (foldedLip >= 0) fabric.SetBlendShapeWeight(foldedLip, 100f * (1f - lipOpen) + idle * lipSway);
        if (foldedHandle >= 0) fabric.SetBlendShapeWeight(foldedHandle, 100f * (1f - handleUp) + idle * handleSway);
    }

    void AnimateOpening(float value)
    {
        openingProgress = value;
        screen.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.76f, value));
        float remaining = 1f - value;
        float travel = remaining * remaining * remaining;
        float rebound = Mathf.Sin(value * Mathf.PI) * value * remaining * 4f;
        bag.localPosition = bagRest + new Vector3(0.27f * travel - 0.035f * rebound,
            -1.25f * travel + 0.115f * rebound, 0.32f * travel);
        float tilt = travel - 0.16f * rebound;
        bag.localRotation = bagRestRotation * Quaternion.Euler(-14f * tilt, 11f * tilt, 13f * tilt);

        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot.cutout == null) continue;
            float arrival = Mathf.InverseLerp(0.12f + 0.035f * i, 0.82f + 0.045f * i, value);
            float lag = 1f - Mathf.SmoothStep(0f, 1f, arrival);
            float bounce = Mathf.Sin(arrival * Mathf.PI) * arrival * (1f - arrival) * 4f;
            var rect = slot.cutout.rectTransform;
            rect.anchoredPosition3D = slot.restPosition + new Vector3(0f, -0.22f * lag + 0.045f * bounce, 0.04f * lag);
            float direction = i % 2 == 0 ? 1f : -1f;
            rect.localRotation = slot.restRotation * Quaternion.Euler(0f, 0f, direction * (7f * lag - 2f * bounce));
        }
    }

    static void DrawFocus(Slot slot)
    {
        float progress = slot.focusProgress;
        float reveal = 1f - Mathf.Pow(1f - progress, 3f);
        if (slot.cutoutOutline != null)
        {
            slot.cutoutOutline.effectColor = Color.Lerp(slot.restOutlineColor, FocusOutline, reveal);
            float accent = Mathf.Sin(progress * Mathf.PI) * progress * (1f - progress) * 2f;
            slot.cutoutOutline.effectDistance = slot.restOutlineDistance * (1f + 1.45f * reveal + accent);
            slot.cutoutOutline.SetSweep(reveal, (int)slot.item * 0.23f);
        }

        var label = slot.hoverLabel.rectTransform;
        label.anchoredPosition = LabelPositions[(int)slot.item] + new Vector2(0f, -14f * (1f - reveal));
        label.localScale = Vector3.one * Mathf.Lerp(0.79f, 1f, reveal);
        label.localRotation = Quaternion.Euler(0f, 0f, LabelTilts[(int)slot.item] - 7f * (1f - reveal));
        slot.hoverLabel.alpha = reveal;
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
