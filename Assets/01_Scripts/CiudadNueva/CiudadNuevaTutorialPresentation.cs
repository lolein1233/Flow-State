using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CiudadNuevaTutorialPresentation : MonoBehaviour
{
    [SerializeField] CanvasGroup screen;
    [SerializeField] RectTransform topMatte, bottomMatte;
    [SerializeField] CanvasGroup movement, sprintAndJump, pickup;
    [SerializeField] RectTransform canPortrait;
    [SerializeField] Image foil;
    [SerializeField] Image[] canPrints;
    [SerializeField] Shader canShader;
    [SerializeField] Shader auraShader;
    [SerializeField] Image topAura, bottomAura;
    [SerializeField] CanvasGroup pigment;
    [SerializeField] Reveal[] movementBeats, sprintBeats, pickupBeats;

    [System.Serializable]
    sealed class Reveal
    {
        public CanvasGroup group;
        public Vector2 offset;
        public float delay;
        public float duration = 0.32f;
        Vector2 rest;

        RectTransform Rect => (RectTransform)group.transform;
        public void Cache() => rest = Rect.anchoredPosition;

        public void Apply(float time, float motion)
        {
            float phase = Mathf.Clamp01((time - delay) / Mathf.Max(0.01f, duration));
            float settled = Impact(phase, motion * 0.62f);
            group.alpha = Ease(phase * 1.6f);
            Rect.anchoredPosition = rest + offset * ((1f - settled) * motion);
            Rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.91f, 1f, settled);
        }
    }

    static readonly int HoloTime = Shader.PropertyToID("_HoloTime");
    static readonly int Motion = Shader.PropertyToID("_Motion");
    static readonly int AuraTime = Shader.PropertyToID("_AuraTime");
    static readonly int AuraMotion = Shader.PropertyToID("_AuraMotion");
    Material foilMaterial, auraMaterial;
    Material[] printMaterials;
    Reveal[] activeBeats;
    Vector2 portraitRest;
    Vector2[] printRests;
    CanvasGroup activeCard;
    float elapsed, duration, motionScale;
    bool showingPickup;

    public bool IsPresenting => activeCard != null;

    void Awake()
    {
        portraitRest = canPortrait.anchoredPosition;
        foreach (var beat in movementBeats) beat.Cache();
        foreach (var beat in sprintBeats) beat.Cache();
        foreach (var beat in pickupBeats) beat.Cache();
        printRests = new Vector2[canPrints.Length];
        motionScale = PlayerPrefs.GetFloat("FS.Menu.Motion", 1f) < 0.8f ? 0.55f : 1f;
        foilMaterial = new Material(foil.material);
        foil.material = foilMaterial;
        auraMaterial = new Material(auraShader);
        auraMaterial.SetFloat(AuraMotion, motionScale);
        topAura.material = bottomAura.material = auraMaterial;
        printMaterials = new Material[canPrints.Length];
        for (int i = 0; i < canPrints.Length; i++)
        {
            printRests[i] = canPrints[i].rectTransform.anchoredPosition;
            var print = new Material(canShader);
            print.SetFloat("_Role", i);
            print.SetFloat("_Phase", i * 2.3f);
            print.SetFloat("_PrintStrength", i == 0 ? 0.24f : 0.06f);
            print.SetFloat("_HoloIntensity", i == 0 ? 1.05f : 1.28f);
            print.SetFloat("_EchoAlpha", 0.58f);
            printMaterials[i] = print;
            canPrints[i].material = print;
        }
        Close();
    }

    public void ShowMovement() => Play(movement, movementBeats, 3.5f);
    public void ShowSprintAndJump() => Play(sprintAndJump, sprintBeats, 3.4f);
    public void ShowPickup() => Play(pickup, pickupBeats, 3.8f);

    void Play(CanvasGroup card, Reveal[] beats, float seconds)
    {
        movement.gameObject.SetActive(card == movement);
        sprintAndJump.gameObject.SetActive(card == sprintAndJump);
        pickup.gameObject.SetActive(card == pickup);
        activeCard = card;
        activeBeats = beats;
        showingPickup = card == pickup;
        elapsed = 0f;
        duration = seconds;
        ApplyFrame();
        screen.gameObject.SetActive(true);
    }

    void Update()
    {
        if (!IsPresenting) return;
        bool visible = !PauseMenuController.GameplayInputBlocked;
        if (screen.gameObject.activeSelf != visible) screen.gameObject.SetActive(visible);
        if (!visible) return;

        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= duration)
        {
            Close();
            return;
        }

        ApplyFrame();
    }

    void ApplyFrame()
    {
        float enter = Impact(elapsed / 0.34f, 0.8f * motionScale);
        float exit = Ease((duration - elapsed) / 0.44f);
        float frame = enter * exit;
        screen.alpha = exit;
        topMatte.anchorMin = new Vector2(0f, 1f - frame * (showingPickup ? 0.10f : 0.112f));
        bottomMatte.anchorMax = new Vector2(1f, frame * (showingPickup ? 0.10f : 0.137f));
        auraMaterial.SetFloat(AuraTime, elapsed);
        foreach (var beat in activeBeats) beat.Apply(elapsed, motionScale);

        if (!showingPickup) return;

        activeCard.alpha = Ease(elapsed / 0.18f);
        foilMaterial.SetFloat(HoloTime, elapsed * 1.28f);
        float pop = Impact((elapsed - 0.03f) / 0.58f, 1.55f * motionScale);
        float drift = Mathf.Sin(elapsed * 2.5f) * 8f * motionScale;
        float travel = (1f - pop) * motionScale;
        canPortrait.anchoredPosition = portraitRest + new Vector2(-240f * travel, -145f * travel + drift);
        canPortrait.localScale = Vector3.one * Mathf.LerpUnclamped(0.62f, 1f, pop);
        canPortrait.localRotation = Quaternion.Euler(0f, 0f, 16f - 39f * (1f - pop) * motionScale);

        float burst = Ease(elapsed / 0.17f) * (1f - Ease((elapsed - .17f) / .58f));
        pigment.alpha = burst * .74f * motionScale;
        pigment.transform.localScale = Vector3.one * Mathf.Lerp(0.76f, 1.16f, Ease(elapsed / .74f));
        for (int i = 0; i < printMaterials.Length; i++)
        {
            float separation = (i == 1 ? 1f : -1f) * burst * motionScale;
            canPrints[i].rectTransform.anchoredPosition = printRests[i] +
                (i == 0 ? Vector2.zero : new Vector2(95f, 40f) * separation);
            printMaterials[i].SetFloat(Motion, (0.35f + burst * 1.6f) * motionScale);
        }
    }

    static float Impact(float value, float overshoot)
    {
        float t = Mathf.Clamp01(value) - 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }

    static float Ease(float value) => Mathf.SmoothStep(0f, 1f, value);

    public void Close()
    {
        activeCard = null;
        screen.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (foilMaterial != null) Destroy(foilMaterial);
        if (auraMaterial != null) Destroy(auraMaterial);
        if (printMaterials == null) return;
        foreach (Material print in printMaterials)
            Destroy(print);
    }
}
