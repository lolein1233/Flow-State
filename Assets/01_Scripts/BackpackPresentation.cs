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
    [SerializeField] TMP_FontAsset headlineFont;
    [SerializeField] Texture2D notebookAtlas;
    [SerializeField] Texture2D graffitiAtlas;
    [SerializeField] AudioClip clasp;

    static readonly Color Paper = new Color32(255, 247, 223, 255);
    static readonly Color[] Paint =
    {
        new Color32(202, 255, 41, 255), new Color32(255, 127, 50, 255),
        new Color32(255, 83, 169, 255), new Color32(51, 253, 209, 255)
    };
    static readonly string[] Uses =
    {
        "Traza, rellena y sombrea a pulso.", "Cubre el muro con pintura blanca.",
        "Firma y perfila con tinta.", "Elige un graffiti de tu colección."
    };
    static readonly Vector2 LayoutSize = new Vector2(1920f, 1080f);
    static readonly int OutlineSeconds = Shader.PropertyToID("_BackpackOutlineSeconds");

    CanvasGroup screen;
    RawImage composition;
    RectTransform layout;
    TMP_Text toolName, toolShadow, description;
    RectTransform heading, selection;
    Material backdrop, denim, flickInk;
    RectTransform flicks;
    Vector2 lean;
    float motion, changeAge;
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

    public void Show(BackpackItem initial)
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
        SetFocus(initial);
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

    public void SetFocus(BackpackItem? focus)
    {
        if (shownFocus == focus) return;
        shownFocus = focus;
        if (flicks) flicks.gameObject.SetActive(focus.HasValue);
        if (!focus.HasValue) return;

        int index = (int)focus.Value;
        changeAge = 0f;
        toolName.text = toolShadow.text = slots[index].label;
        toolShadow.color = Paint[index];
        description.text = Uses[index];
        if (backdrop) backdrop.SetColor("_Paint", Paint[index]);
        if (flickInk) flickInk.SetColor("_Paint", Paint[index]);
        if (denim) denim.SetColor("_Paint", Paint[index]);
    }

    public void Present(float value, float deltaTime)
    {
        outlineElapsed = Mathf.Repeat(outlineElapsed + deltaTime * motion, 1.25f);
        Shader.SetGlobalFloat(OutlineSeconds, outlineElapsed);
        changeAge = Mathf.Min(1f, changeAge + deltaTime);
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
            if (selected && flicks) AnimateFlicks(slot, value);
        }
    }

    // Follow the tip on the actual pocket plane, including the bag's tilt and recoil.
    void AnimateFlicks(Slot slot, float value)
    {
        Vector2 point;
        float angle;
        switch (slot.item)
        {
            case BackpackItem.Rodillo: point = new Vector2(.90f, .67f); angle = 18f; break;
            case BackpackItem.Plumon: point = new Vector2(.81f, .91f); angle = 54f; break;
            case BackpackItem.Libreta: point = new Vector2(.14f, .90f); angle = 137f; break;
            default: point = new Vector2(.44f, .92f); angle = 129f; break;
        }
        var cutout = slot.cutout.rectTransform;
        var tip = cutout.TransformPoint(UnityEngine.Rect.NormalizedToPoint(cutout.rect, point));
        Vector2 uv = stageCamera.WorldToViewportPoint(tip);
        flicks.anchoredPosition = composition.rectTransform.anchoredPosition +
            UnityEngine.Rect.NormalizedToPoint(composition.rectTransform.rect, uv);
        float phase = Mathf.InverseLerp(0.52f, 1f, value);
        float pulse = Mathf.Sin(Mathf.Clamp01(changeAge * 3.4f) * Mathf.PI);
        float pop = pulse * motion * phase;
        flicks.localScale = Vector3.one * (phase * .80f + pop * .35f);
        flicks.localRotation = Quaternion.Euler(0f, 0f, angle - 11f * pop);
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

        float settle = motion * Mathf.Pow(1f - Mathf.InverseLerp(0.16f, 0.92f, value), 3f);
        heading.anchoredPosition = new Vector2(-580f - 160f * travel, 329f + 18f * rebound);
        selection.anchoredPosition = new Vector2(-548f - 210f * settle - 44f * kick, -44f - 10f * kick);
        selection.localRotation = Quaternion.Euler(0f, 0f, 4f - 5f * kick);
        toolShadow.rectTransform.anchoredPosition = toolName.rectTransform.anchoredPosition +
            new Vector2(6f + 22f * kick, -6f - 6f * kick);
        if (backdrop)
        {
            backdrop.SetFloat("_Open", value);
            backdrop.SetFloat("_Kick", kick);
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
        var spray = Resources.Load<Shader>("Graffiti/MochilaTinta");
        if (spray)
        {
            backdrop = new Material(spray);
            shadeImage.material = backdrop;
            shadeImage.color = Color.white;
        }

        layout = Rect("Encuadre", root.transform, Vector2.zero, LayoutSize);
        var targetRect = Rect("Vista de la mochila", layout, new Vector2(240f, 0f), LayoutSize);
        composition = targetRect.gameObject.AddComponent<RawImage>();
        composition.raycastTarget = false;
        if (spray)
        {
            flickInk = new Material(spray);
            flickInk.EnableKeyword("FLICKS");
            flicks = Rect("Trazos del plumón", layout, Vector2.zero, new Vector2(250, 250));
            RawImage brush = flicks.gameObject.AddComponent<RawImage>();
            brush.raycastTarget = false;
            brush.material = flickInk;
        }

        heading = Rect("Portada", layout, Vector2.zero, new Vector2(560f, 220f));
        heading.localRotation = Quaternion.Euler(0f, 0f, 7f);
        Text("Sombra", heading, headlineFont, "MOCHILA", new Vector2(6f, 10f),
            new Vector2(544f, 140f), 136f, new Color32(55, 68, 255, 255));
        Text("Título", heading, headlineFont, "MOCHILA", new Vector2(0f, 18f),
            new Vector2(544f, 140f), 136f, Paper);

        selection = Rect("Herramienta", layout, Vector2.zero, new Vector2(650f, 290f));
        toolShadow = ToolTitle("Registro");
        toolName = ToolTitle("Herramienta");
        description = Text("Uso", selection, headlineFont, "", new Vector2(0f, -87f),
            new Vector2(642f, 80f), 48f, Paper);
        description.enableAutoSizing = true;
        description.fontSizeMin = 32f;
        description.fontSizeMax = 48f;
    }

    TMP_Text ToolTitle(string id)
    {
        var text = Text(id, selection, headlineFont, "", new Vector2(-6f, 47f),
            new Vector2(646f, 186f), 176f, Paper);
        text.enableAutoSizing = true;
        text.fontSizeMin = 90f;
        text.fontSizeMax = 176f;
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
        if (flickInk) Destroy(flickInk);
        if (renderTarget == null) return;
        renderTarget.Release();
        Destroy(renderTarget);
    }
}
