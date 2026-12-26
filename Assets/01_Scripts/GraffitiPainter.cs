using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum GraffitiNozzleShape
{
    SoftRound,
    Needle,
    FatCap,
    Chisel,
    Splatter
}

[DefaultExecutionOrder(100)]
public class GraffitiPainter : MonoBehaviour
{
    public Camera cam;
    public GameObject decalPrefab;
    public GraffitiRaycastUI raycastUI;
    public FPSController fps;
    public GameObject paintUI;
    public ParticleSystem sprayParticles;
    public GraffitiAnimation sprayCan;
    public TMP_Text paintText;
    [SerializeField] GraffitiWallCursor wallCursor;

    [Header("Aerosol visual cartoon")]
    [SerializeField] GraffitiSprayVFX sprayVFX;

    [Header("Control fisico de la lata")]
    public bool usePhysicalSprayControl = true;
    [SerializeField] Vector2 handMouseSensitivity = new Vector2(0.041f, 0.041f);
    [SerializeField] Vector2 handReach = new Vector2(0.34f, 0.27f);
    [SerializeField, Range(0.05f, 0.6f)] float depthTravel = 0.3f;
    [SerializeField, Range(0.01f, 0.25f)] float depthSensitivity = 0.11f;
    [SerializeField, Range(1f, 30f)] float handResponse = 24f;
    [SerializeField] Vector3 maximumWristRotation = new Vector3(16f, 22f, 7f);

    [Header("Estabilidad en barridos rapidos")]
    [SerializeField, Range(0.01f, 0.1f)] float linearHandDeltaRadius = 0.03f;
    [SerializeField, Range(0.02f, 0.12f)] float maximumHandDeltaRadius = 0.045f;

    [Header("Encuadre continuo")]
    [SerializeField, Range(0.35f, 0.9f)] float handComfortZone = 0.75f;
    [SerializeField, Range(0.5f, 1f)] float maximumEdgeCameraShare = 0.8f;
    [SerializeField] Vector2 edgeCameraDegreesPerMouseUnit = new Vector2(0.82f, 0.68f);
    [SerializeField] Vector2 maximumCameraDegreesPerFrame = new Vector2(0.48f, 0.4f);
    [SerializeField, Min(0.01f)] float freeCameraSensitivityMultiplier = 1f;

    [Header("Distancia adaptativa por gesto")]
    public bool useAdaptiveSprayDistance = true;
    [SerializeField] Vector2 gestureIntentSensitivity = new Vector2(0.045f, 0.045f);
    [SerializeField, Range(0f, 1f)] float adaptivePrecisionCone = 0.03f;
    [SerializeField, Range(0f, 1f)] float adaptiveIdleCone = 0.28f;
    [SerializeField, Min(0f)] float precisionGestureSpeed = 0.75f;
    [SerializeField, Min(0.1f)] float coverageGestureSpeed = 5.4f;
    [SerializeField, Min(0f)] float cornerStartDegreesPerSecond = 900f;
    [SerializeField, Min(1f)] float cornerFullDegreesPerSecond = 2800f;
    [SerializeField, Range(0f, 1f)] float cornerPrecision = 0.45f;
    [SerializeField, Range(0f, 1f)] float immediateGestureWeight = 0.76f;
    [SerializeField, Range(1f, 30f)] float gestureSpeedResponse = 14f;
    [SerializeField, Range(1f, 80f)] float coneExpandResponse = 20f;
    [SerializeField, Range(1f, 30f)] float conePrecisionResponse = 12f;
    [SerializeField, Range(0f, 1f)] float immediateConeAttack = 0.26f;

    [Header("Menu dibujado")]
    public bool menuOpen;

    [Header("Pintando / Free Paint")]
    public Color currentSprayColor = Color.black;
    public float brushMinSize = 0.07f;
    public float brushMaxSize = 0.12f;
    public float freePaintRate = 0.006f;
    public float brushSpacingMultiplier = 0.22f;
    public float brushOpacity = 0.58f;
    public float brushJitter = 0.12f;
    public float brushColorJitter = 0.025f;
    public Texture2D brushTexture;
    public GraffitiNozzleShape currentNozzleShape = GraffitiNozzleShape.SoftRound;
    public string currentNozzleName = "Soft Round";

    [Header("Color dinamico")]
    [Range(0f, 1f)] public float currentColorHue;
    [Range(0f, 1f)] public float currentColorSaturation;
    [Range(0f, 1f)] public float currentColorValue = 1f;

    [Header("Recursos")]
    public SprayResourceSystem sprayResources;
    public SprayResourceHUD resourceHUD;

    [Header("Deposito de pigmento")]
    [SerializeField, Range(0.25f, 1f)] float minimumStampExposure = 0.68f;

    [Header("Outline de lata")]
    public bool showSprayCanOutline = true;
    public Color sprayCanOutlineColor = Color.white;
    public float sprayCanOutlineWidth = 0.006f;
    public float sprayCanShadowWidth = 0.0015f;
    [Range(0f, 1f)] public float sprayCanOutlinePulse = 0.12f;

    [Header("UI")]
    public float uiFadeSpeed = 3f;
    public float uiVisibleTime = 6f;
    public float popSpeed = 6f;
    public Vector3 hiddenScale = new Vector3(0.9f, 0.9f, 0.9f);
    public Vector3 visibleScale = Vector3.one;

    [Header("Pintado Decal")]
    public float paintSpeed = 1f;

    [Header("Modos")]
    public bool useDecalMode = true;
    public bool tabCyclesNozzles = true;
    public bool requireGraffitiMode = true;
    public bool hideSprayCanOutsideGraffiti = true;
    public bool hidePaintUIOutsideGraffiti = true;
    public GameObject[] extraGraffitiOnlyUI;

    GraffitiFade currentGraffiti;
    bool isPainting;
    bool emissionAllowed;
    float targetAlpha;
    float uiTimer;
    int nozzleIndex;
    GameObject[] autoGraffitiOnlyUI = new GameObject[0];
    Pintando freePainter;
    GraffitiQuickPainter quickPainter;
    Vector2 targetHandPosition;
    Vector2 smoothedHandPosition;
    float targetDepth;
    float smoothedDepth;
    float adaptiveCone;
    float smoothedGestureSpeed;
    Vector2 previousGestureDirection;
    Ray currentSprayRay;
    bool hasSprayRay;
    bool physicalControlWasActive;

    public bool IsPainting => isPainting;
    public bool IsQuickMode => quickPainter != null && quickPainter.IsQuickMode;
    public GraffitiContactPainter ContactPainter { get; private set; }
    public bool ContactToolEquipped => fps != null && fps.Backpack != null && !fps.Backpack.SprayEquipped;
    public bool CanEmitPaint => isPainting && emissionAllowed && sprayResources != null && sprayResources.HasPaint && !sprayResources.IsShaking && !sprayResources.IsChangingCan;
    public float MinimumStampExposure => Mathf.Clamp(minimumStampExposure, 0.25f, 1f);
    public float SprayCone01 => usePhysicalSprayControl && physicalControlWasActive
        ? useAdaptiveSprayDistance ? adaptiveCone : Mathf.SmoothStep(0f, 1f, (1f - smoothedDepth) * 0.5f)
        : 0.5f;
    public bool SurfaceCapacityReached => !IsQuickMode && freePainter != null && freePainter.CapacityReached;
    public float MaximumPaintDistance => freePainter != null && !useDecalMode
        ? Mathf.Min(freePainter.distance, raycastUI != null ? raycastUI.distance : freePainter.distance)
        : raycastUI != null ? raycastUI.distance : 3f;

    void Start()
    {
        SyncHSVFromCurrentColor();
        EnsureRuntimeSystems();

        if (tabCyclesNozzles)
            useDecalMode = false;

        nozzleIndex = GetNozzleIndex(currentNozzleShape);

        if (paintText != null)
        {
            Color color = paintText.color;
            color.a = 0f;
            paintText.color = color;
            paintText.transform.localScale = hiddenScale;
        }

        CacheAutoGraffitiOnlyUI();
        bool active = IsGraffitiModeActive();
        bool promptAvailable = raycastUI != null && !raycastUI.isPainting && (active ? raycastUI.CanPaint() : raycastUI.CanDetectGraffitiSurface());
        SetPaintUIVisible(active || promptAvailable, active);
        SetGraffitiToolVisible(active);
        if (resourceHUD != null)
            resourceHUD.SetVisible(active);
    }

    void Update()
    {
        if (PauseMenuController.GameplayInputBlocked) return;
        if (ContactToolEquipped) return;
        bool active = IsGraffitiModeActive();
        SetGraffitiToolVisible(active);
        UpdatePhysicalSprayControl(active);
    }

    void LateUpdate()
    {
        if (PauseMenuController.GameplayInputBlocked)
        {
            ContactPainter?.Suspend();
            return;
        }
        if (ContactToolEquipped)
        {
            if (isPainting) StopPainting();
            SetGraffitiToolVisible(false);
            SetPaintUIVisible(false, false);
            if (resourceHUD != null) resourceHUD.SetVisible(false);
            if (raycastUI != null) raycastUI.RefreshSurface();
            ContactPainter?.Tick(wallCursor);
            return;
        }
        ContactPainter?.Suspend();
        RefreshPhysicalSprayRay();
        if (raycastUI != null)
            raycastUI.RefreshSurface();
        if (quickPainter != null) quickPainter.RefreshPreview();
        UpdateWallCursor();
        UpdateSprayPresentation();
        UpdateUIFade();
        bool graffitiModeActive = IsGraffitiModeActive();
        bool promptAvailable = raycastUI != null && !raycastUI.isPainting && (graffitiModeActive ? raycastUI.CanPaint() : raycastUI.CanDetectGraffitiSurface());
        SetPaintUIVisible(graffitiModeActive || promptAvailable, graffitiModeActive);
        SetGraffitiToolVisible(graffitiModeActive);

        if (resourceHUD != null)
            resourceHUD.SetVisible(graffitiModeActive);

        if (sprayCan != null && sprayResources != null)
        {
            sprayCan.SetShake(sprayResources.GetShakeTravel(), sprayResources.IsShaking);
            sprayCan.SetCanChange(sprayResources.CanChangeNormalized, sprayResources.IsChangingCan);
        }

        if (graffitiModeActive && !menuOpen && sprayResources != null && Input.GetKeyDown(sprayResources.ChangeCanKey) && sprayResources.CanStartCanChange)
        {
            if (isPainting)
                StopPainting();

            if (sprayResources.TryStartCanChange())
            {
                if (sprayCan != null)
                    sprayCan.SetCanChange(0f, true);
                return;
            }
        }

        if (graffitiModeActive && !menuOpen && sprayResources != null && Input.GetKeyDown(sprayResources.ShakeKey))
        {
            if (isPainting)
                StopPainting();

            sprayResources.TryStartShake();
            if (sprayCan != null)
                sprayCan.SetShake(sprayResources.GetShakeTravel(), true);
            return;
        }

        if (menuOpen || (sprayResources != null && (sprayResources.IsShaking || sprayResources.IsChangingCan)))
        {
            targetAlpha = 0f;
            uiTimer = 0f;
            if (isPainting)
                StopPainting();
            return;
        }

        if (!graffitiModeActive)
        {
            targetAlpha = promptAvailable ? 1f : 0f;
            uiTimer = 0f;
            if (isPainting)
                StopPainting();
            return;
        }

        if (!IsQuickMode && Input.GetKeyDown(KeyCode.Tab))
        {
            if (tabCyclesNozzles)
                CycleNozzle();
            else
                useDecalMode = !useDecalMode;
        }

        if (raycastUI == null || !raycastUI.CanPaint())
        {
            targetAlpha = 0f;
            uiTimer = 0f;
            if (isPainting)
                StopPainting();
            return;
        }

        if (!isPainting)
        {
            uiTimer += Time.deltaTime;
            targetAlpha = uiTimer <= uiVisibleTime ? 1f : 0f;
        }

        if (Input.GetMouseButtonDown(0))
            StartPainting();

        if (Input.GetMouseButton(0) && isPainting)
            ContinuePainting();

        if (Input.GetMouseButtonUp(0))
            StopPainting();
    }

    void EnsureRuntimeSystems()
    {
        if (sprayResources == null)
            sprayResources = GetComponent<SprayResourceSystem>();
        if (sprayResources == null)
            sprayResources = gameObject.AddComponent<SprayResourceSystem>();

        if (resourceHUD == null)
            resourceHUD = GetComponent<SprayResourceHUD>();
        if (resourceHUD == null)
            resourceHUD = gameObject.AddComponent<SprayResourceHUD>();

        if (freePainter == null)
            freePainter = GetComponent<Pintando>();
        ContactPainter = GetComponent<GraffitiContactPainter>();
        if (ContactPainter == null && freePainter != null && fps != null)
            ContactPainter = gameObject.AddComponent<GraffitiContactPainter>();
        if (quickPainter == null)
            quickPainter = GetComponent<GraffitiQuickPainter>();

        if (wallCursor == null)
            wallCursor = GetComponentInChildren<GraffitiWallCursor>(true);
        if (wallCursor == null)
        {
            GameObject cursorObject = new GameObject("Graffiti Wall Cursor");
            cursorObject.transform.SetParent(transform, false);
            wallCursor = cursorObject.AddComponent<GraffitiWallCursor>();
        }

        Canvas canvas = FindNozzleHintCanvas();
        if (canvas == null && paintText != null)
            canvas = paintText.GetComponentInParent<Canvas>(true);
        if (canvas == null)
            canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);

        resourceHUD.Bind(sprayResources, canvas, paintText != null ? paintText.font : null);
        EnsureSprayVFX();
        EnsureSprayCanOutline();
    }

    void EnsureSprayVFX()
    {
        if (sprayVFX == null)
            sprayVFX = GetComponent<GraffitiSprayVFX>();
        if (sprayVFX == null)
            sprayVFX = gameObject.AddComponent<GraffitiSprayVFX>();

        sprayParticles = sprayVFX.Bind(sprayParticles);
    }

    void EnsureSprayCanOutline()
    {
        if (!showSprayCanOutline || sprayCan == null)
            return;

        CombatTargetHighlighter highlighter = sprayCan.GetComponent<CombatTargetHighlighter>();
        if (highlighter == null)
            highlighter = sprayCan.gameObject.AddComponent<CombatTargetHighlighter>();

        highlighter.ConfigurePersistent(sprayCanOutlineColor, sprayCanOutlineWidth, sprayCanShadowWidth, sprayCanOutlinePulse);
    }

    static Canvas FindNozzleHintCanvas()
    {
        TMP_Text[] texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (TMP_Text text in texts)
        {
            if (text == null || string.IsNullOrEmpty(text.text) ||
                text.GetComponentInParent<QuickGraffitiBook>(true) != null ||
                text.GetComponentInParent<PauseMenuController>(true) != null)
                continue;

            if (text.text.ToLowerInvariant().Contains("boquilla"))
                return text.GetComponentInParent<Canvas>(true);
        }

        return null;
    }

    void StartPainting()
    {
        if (SurfaceCapacityReached || raycastUI == null || !raycastUI.CanPaint() || (sprayResources != null && sprayResources.IsChangingCan))
            return;

        RaycastHit hit = raycastUI.GetHit();
        if (IsQuickMode && !quickPainter.TryBegin(hit)) return;
        SetGraffitiToolVisible(true);

        if (fps != null)
        {
            fps.EnterGraffitiMode();
            fps.canMove = false;
            fps.focusMode = true;
            fps.SetPaintingAnimatorState(true);
        }

        raycastUI.isPainting = true;
        targetAlpha = 0f;

        if (!IsQuickMode && useDecalMode && decalPrefab != null)
        {
            Vector3 position = hit.point + hit.normal * 0.01f;
            Quaternion rotation = Quaternion.LookRotation(-hit.normal);
            GameObject decal = Instantiate(decalPrefab, position, rotation);
            currentGraffiti = decal.GetComponent<GraffitiFade>();
        }

        // A stationary or deliberately slow press must begin with the fine cap,
        // not with the wider idle preview left on screen before the click.
        if (useAdaptiveSprayDistance && smoothedGestureSpeed < precisionGestureSpeed)
        {
            adaptiveCone = adaptivePrecisionCone;
            targetDepth = 1f - adaptiveCone * 2f;
            smoothedDepth = targetDepth;
        }

        isPainting = true;
        sprayResources.BeginSpray(currentNozzleShape);
        emissionAllowed = sprayResources.CanEmitAt(Time.time);
        SetParticleEmission(emissionAllowed);

        if (!IsQuickMode && !useDecalMode && emissionAllowed && freePainter != null)
            freePainter.BeginStrokeImmediately(hit);

        if (sprayCan != null)
            sprayCan.StartSpray();
    }

    void ContinuePainting()
    {
        emissionAllowed = sprayResources == null || sprayResources.TickSpray(Time.deltaTime, currentNozzleShape);
        SetParticleEmission(emissionAllowed);

        if (IsQuickMode)
        {
            if (emissionAllowed && quickPainter.Advance(Time.deltaTime)) StopPainting();
            return;
        }

        if (!useDecalMode || currentGraffiti == null || !emissionAllowed)
            return;

        currentGraffiti.AddPaint(Time.deltaTime * paintSpeed);
        if (currentGraffiti.IsComplete())
        {
            ReputationSystem.AddCityImpact(5f);
            StopPainting();
        }
    }

    void StopPainting()
    {
        if (quickPainter != null) quickPainter.StopStroke();
        isPainting = false;
        emissionAllowed = false;

        if (fps != null)
        {
            fps.canMove = true;
            fps.focusMode = false;
            fps.SetPaintingAnimatorState(false);
        }

        if (raycastUI != null)
            raycastUI.isPainting = false;

        uiTimer = uiVisibleTime;
        targetAlpha = 0f;
        SetParticleEmission(false);

        if (sprayCan != null)
            sprayCan.StopSpray();
        if (sprayResources != null)
            sprayResources.EndSpray();

        SetGraffitiToolVisible(IsGraffitiModeActive());
    }

    void SetParticleEmission(bool active)
    {
        if (sprayVFX != null)
        {
            sprayVFX.SetEmission(active);
            return;
        }

        if (sprayParticles == null || !sprayParticles.gameObject.activeInHierarchy)
            return;

        if (active)
        {
            if (!sprayParticles.isPlaying)
                sprayParticles.Play();
        }
        else if (sprayParticles.isPlaying)
        {
            sprayParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    void UpdateUIFade()
    {
        if (paintText == null)
            return;

        Color color = paintText.color;
        color.a = Mathf.Lerp(color.a, targetAlpha, Time.deltaTime * uiFadeSpeed);
        paintText.color = color;
        Vector3 scale = targetAlpha > 0.1f ? visibleScale : hiddenScale;
        paintText.transform.localScale = Vector3.Lerp(paintText.transform.localScale, scale, Time.deltaTime * popSpeed);
    }

    public void CycleNozzle()
    {
        nozzleIndex = (nozzleIndex + 1) % 5;
        ApplyBuiltInNozzle(nozzleIndex);
    }

    void ApplyBuiltInNozzle(int index)
    {
        switch (index)
        {
            case 0:
                SetNozzleProfile("Soft Round", 0.08f, 0.13f, 0.006f, 0.19f, 0.58f, 0.12f, GraffitiNozzleShape.SoftRound, brushTexture);
                break;
            case 1:
                SetNozzleProfile("Needle", 0.045f, 0.075f, 0.005f, 0.17f, 0.72f, 0.055f, GraffitiNozzleShape.Needle, brushTexture);
                break;
            case 2:
                SetNozzleProfile("Fat Cap", 0.22f, 0.35f, 0.007f, 0.16f, 0.42f, 0.2f, GraffitiNozzleShape.FatCap, brushTexture);
                break;
            case 3:
                SetNozzleProfile("Chisel", 0.13f, 0.21f, 0.006f, 0.15f, 0.56f, 0.055f, GraffitiNozzleShape.Chisel, brushTexture);
                break;
            default:
                SetNozzleProfile("Splatter", 0.12f, 0.23f, 0.009f, 0.23f, 0.66f, 0.32f, GraffitiNozzleShape.Splatter, brushTexture);
                break;
        }
    }

    public void SetFreePaintColor(Color newColor)
    {
        currentSprayColor = newColor;
        SyncHSVFromCurrentColor();
    }

    public void SetFreePaintHSV(float hue, float saturation, float value)
    {
        currentColorHue = Mathf.Repeat(hue, 1f);
        currentColorSaturation = Mathf.Clamp01(saturation);
        currentColorValue = Mathf.Clamp01(value);
        currentSprayColor = Color.HSVToRGB(currentColorHue, currentColorSaturation, currentColorValue);
        currentSprayColor.a = 1f;
    }

    public void SetFreePaintHueSaturation(float hue, float saturation)
    {
        SetFreePaintHSV(hue, saturation, currentColorValue);
    }

    public void SetFreePaintValue(float value)
    {
        SetFreePaintHSV(currentColorHue, currentColorSaturation, value);
    }

    public void SetNozzle(float minSize, float maxSize, float paintRate)
    {
        SetNozzleProfile("Personalizada", minSize, maxSize, paintRate, 0.22f, 0.58f, 0.12f, currentNozzleShape, brushTexture);
    }

    public void SetNozzleProfile(string nozzleName, float minSize, float maxSize, float paintRate, float spacingMultiplier, float opacity, float jitter, GraffitiNozzleShape shape, Texture2D texture)
    {
        currentNozzleName = string.IsNullOrEmpty(nozzleName) ? "Boquilla" : nozzleName;
        brushMinSize = Mathf.Max(0.001f, Mathf.Min(minSize, maxSize));
        brushMaxSize = Mathf.Max(brushMinSize, Mathf.Max(minSize, maxSize));
        freePaintRate = Mathf.Max(0.001f, paintRate);
        brushSpacingMultiplier = Mathf.Clamp(spacingMultiplier, 0.05f, 0.7f);
        brushOpacity = Mathf.Clamp01(opacity);
        brushJitter = Mathf.Clamp01(jitter);
        currentNozzleShape = shape;
        nozzleIndex = GetNozzleIndex(shape);

        if (texture != null)
            brushTexture = texture;
    }

    public float GetBrushSize()
    {
        // The cap defines one stable footprint. Grain and edge breakup belong in
        // the spray shader; randomizing the whole quad diameter creates the
        // caterpillar/coin pattern visible in curved strokes.
        return (brushMinSize + brushMaxSize) * 0.5f;
    }

    public float GetBrushSpacing(float size)
    {
        float density = sprayResources != null ? sprayResources.OutputDensity : 1f;
        return Mathf.Max(0.0035f, size * brushSpacingMultiplier / Mathf.Max(0.5f, density));
    }

    public Color GetPaintColorWithVariation()
    {
        return GetPaintColorWithVariation(freePaintRate, 1f);
    }

    public Color GetPaintColorWithVariation(float exposureSeconds, float opacityMultiplier)
    {
        Color.RGBToHSV(currentSprayColor, out float hue, out float saturation, out float value);
        value = Mathf.Clamp01(value + Random.Range(-brushColorJitter, brushColorJitter));

        Color color = Color.HSVToRGB(hue, saturation, value);
        float resourceOpacity = sprayResources != null ? sprayResources.OutputOpacity : 1f;
        // A real valve maintains pressure while it is open. Nozzle choice, speed and
        // distance shape the footprint, but do not fade the pigment. Only the
        // resource mixture is allowed to weaken the output.
        float referenceAlpha = Mathf.Clamp(0.95f * opacityMultiplier * resourceOpacity, 0f, 0.98f);
        float referenceFrames = Mathf.Max(1f, exposureSeconds * 60f);
        color.a = 1f - Mathf.Pow(1f - referenceAlpha, referenceFrames);
        return color;
    }

    void UpdatePhysicalSprayControl(bool active)
    {
        if (IsQuickMode && quickPainter.StrokeActive)
        {
            if (sprayCan != null) sprayCan.SetGraffitiControl(Vector3.zero, Vector3.zero, false);
            return;
        }
        if (!usePhysicalSprayControl || cam == null || sprayCan == null)
        {
            physicalControlWasActive = false;
            hasSprayRay = false;
            if (sprayCan != null)
                sprayCan.SetGraffitiControl(Vector3.zero, Vector3.zero, false);
            return;
        }

        if (active)
        {
            if (!physicalControlWasActive)
            {
                targetHandPosition = Vector2.zero;
                smoothedHandPosition = Vector2.zero;
                adaptiveCone = useAdaptiveSprayDistance ? adaptiveIdleCone : 0.5f;
                targetDepth = useAdaptiveSprayDistance ? 1f - adaptiveCone * 2f : 0f;
                smoothedDepth = targetDepth;
                smoothedGestureSpeed = 0f;
                previousGestureDirection = Vector2.zero;
            }

            if (!menuOpen)
            {
                Vector2 rawMouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                ApplyPhysicalAim(rawMouse);

                // Width reads the uncompressed gesture: a quick sweep still asks
                // for a broad cap even though the hand and camera no longer jump.
                if (useAdaptiveSprayDistance)
                    UpdateAdaptiveSprayDistance(rawMouse);
                else if (!IsQuickMode)
                    targetDepth = Mathf.Clamp(targetDepth + Input.GetAxisRaw("Mouse ScrollWheel") * depthSensitivity * 10f, -1f, 1f);
            }
        }

        float blend = 1f - Mathf.Exp(-handResponse * Time.deltaTime);
        smoothedHandPosition = Vector2.Lerp(smoothedHandPosition, active ? targetHandPosition : Vector2.zero, blend);
        smoothedDepth = Mathf.Lerp(smoothedDepth, active ? targetDepth : 0f, blend);

        Vector3 positionOffset = new Vector3(
            smoothedHandPosition.x * handReach.x,
            smoothedHandPosition.y * handReach.y,
            smoothedDepth * depthTravel);
        Vector3 rotationOffset = new Vector3(
            -smoothedHandPosition.y * maximumWristRotation.x,
            smoothedHandPosition.x * maximumWristRotation.y,
            -smoothedHandPosition.x * maximumWristRotation.z);
        sprayCan.SetGraffitiControl(positionOffset, rotationOffset, active);

        if (!active)
        {
            hasSprayRay = false;
            physicalControlWasActive = false;
            return;
        }

        physicalControlWasActive = true;
    }

    void ApplyPhysicalAim(Vector2 rawMouse)
    {
        Vector2 intentHandDelta = Vector2.Scale(rawMouse, handMouseSensitivity);
        Vector2 handDelta = GraffitiGestureDynamics.CompressControlDelta(
            intentHandDelta, linearHandDeltaRadius, maximumHandDeltaRadius);
        float controlScale = intentHandDelta.sqrMagnitude > 0.000001f
            ? handDelta.magnitude / intentHandDelta.magnitude
            : 1f;
        Vector2 controlledMouse = rawMouse * controlScale;
        Vector2 prospectiveHand = targetHandPosition + handDelta;
        float cameraShareX = GraffitiGestureDynamics.GetCameraShare(
            targetHandPosition.x, prospectiveHand.x, controlledMouse.x, handComfortZone, maximumEdgeCameraShare);
        float cameraShareY = GraffitiGestureDynamics.GetCameraShare(
            targetHandPosition.y, prospectiveHand.y, controlledMouse.y, handComfortZone, maximumEdgeCameraShare);

        targetHandPosition.x = Mathf.Clamp(targetHandPosition.x + handDelta.x * (1f - cameraShareX), -1f, 1f);
        targetHandPosition.y = Mathf.Clamp(targetHandPosition.y + handDelta.y * (1f - cameraShareY), -1f, 1f);

        if (fps != null && (cameraShareX > 0f || cameraShareY > 0f))
        {
            Vector2 requestedLookDelta = new Vector2(
                controlledMouse.x * cameraShareX * edgeCameraDegreesPerMouseUnit.x,
                -controlledMouse.y * cameraShareY * edgeCameraDegreesPerMouseUnit.y);
            float cameraMultiplier = IsQuickMode ? 1f : freeCameraSensitivityMultiplier;
            Vector2 lookDelta = GraffitiGestureDynamics.LimitCameraDelta(
                requestedLookDelta, maximumCameraDegreesPerFrame) * cameraMultiplier;
            fps.ApplyGraffitiLookDelta(lookDelta.x, lookDelta.y);
        }
    }

    void UpdateAdaptiveSprayDistance(Vector2 rawMouse)
    {
        float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);
        // Width intent is intentionally independent from physical hand travel.
        // This lets a fast flick open the cap without throwing the cursor/camera.
        Vector2 normalizedMotion = Vector2.Scale(rawMouse, gestureIntentSensitivity);
        float gestureSpeed = normalizedMotion.magnitude / deltaTime;
        float speedBlend = 1f - Mathf.Exp(-gestureSpeedResponse * deltaTime);
        smoothedGestureSpeed = Mathf.Lerp(smoothedGestureSpeed, gestureSpeed, speedBlend);

        float turnRate = 0f;
        if (normalizedMotion.sqrMagnitude > 0.000001f)
        {
            Vector2 direction = normalizedMotion.normalized;
            if (previousGestureDirection.sqrMagnitude > 0.5f)
                turnRate = Vector2.Angle(previousGestureDirection, direction) / deltaTime;
            previousGestureDirection = direction;
        }

        float responsiveGestureSpeed = GraffitiGestureDynamics.GetResponsiveGestureSpeed(
            smoothedGestureSpeed, gestureSpeed, immediateGestureWeight);
        float targetCone = GraffitiGestureDynamics.EvaluateCone(
            responsiveGestureSpeed,
            turnRate,
            isPainting,
            precisionGestureSpeed,
            coverageGestureSpeed,
            adaptivePrecisionCone,
            adaptiveIdleCone,
            cornerStartDegreesPerSecond,
            cornerFullDegreesPerSecond,
            cornerPrecision);
        adaptiveCone = GraffitiGestureDynamics.AdvanceCone(
            adaptiveCone,
            targetCone,
            deltaTime,
            coneExpandResponse,
            conePrecisionResponse,
            immediateConeAttack);

        // Move the visible can with the inferred intent so the visual feedback and
        // the deposited footprint always tell the same story.
        targetDepth = 1f - adaptiveCone * 2f;
    }

    void RefreshPhysicalSprayRay()
    {
        if (!usePhysicalSprayControl || !physicalControlWasActive || sprayCan == null || cam == null)
        {
            hasSprayRay = false;
            return;
        }

        currentSprayRay = sprayCan.GetNozzleRay();
        // Keep the nozzle on the player's side of thin walls, even at full reach.
        Vector3 reach = currentSprayRay.origin - cam.transform.position;
        if (raycastUI != null && reach.sqrMagnitude > 0.0001f &&
            Physics.Raycast(cam.transform.position, reach.normalized, out RaycastHit obstruction,
                reach.magnitude + 0.1f, raycastUI.wallLayer, QueryTriggerInteraction.Ignore))
        {
            Vector3 safeOrigin = cam.transform.position + reach.normalized * Mathf.Max(0.05f, obstruction.distance - 0.1f);
            sprayCan.transform.position += safeOrigin - currentSprayRay.origin;
            currentSprayRay = sprayCan.GetNozzleRay();
        }
        hasSprayRay = true;

        if (sprayParticles != null)
            sprayParticles.transform.SetPositionAndRotation(currentSprayRay.origin, Quaternion.LookRotation(currentSprayRay.direction, cam.transform.up));
    }

    void UpdateSprayPresentation()
    {
        if (sprayVFX == null || (hideSprayCanOutsideGraffiti && !IsGraffitiModeActive()))
            return;

        Ray sprayRay = GetSprayRay();
        float targetDistance = MaximumPaintDistance;
        if (raycastUI != null && raycastUI.CanDetectGraffitiSurface())
        {
            RaycastHit hit = raycastUI.GetHit();
            if (hit.collider != null)
                targetDistance = hit.distance;
        }

        float resourcePressure = sprayResources != null
            ? Mathf.Clamp01(sprayResources.OutputDensity * sprayResources.OutputOpacity)
            : 1f;
        Vector3 nozzleUp = sprayCan != null ? sprayCan.GetNozzleUp() : (cam != null ? cam.transform.up : Vector3.up);
        Color color = IsQuickMode && quickPainter.Selected != null ? quickPainter.Selected.sprayColor : currentSprayColor;
        sprayVFX.Footprint = 0f;
        if (IsQuickMode && isPainting && quickPainter.StrokeActive)
            (targetDistance, sprayVFX.Footprint) = quickPainter.StrokeReach(sprayRay.origin);
        sprayVFX.UpdatePresentation(sprayRay, targetDistance, IsQuickMode ? 0.22f : SprayCone01, color,
            IsQuickMode ? GraffitiNozzleShape.FatCap : currentNozzleShape, resourcePressure, nozzleUp);
    }

    public Ray GetSprayRay()
    {
        if (isPainting && IsQuickMode && quickPainter.StrokeActive) return quickPainter.StrokeRay();
        if (usePhysicalSprayControl && hasSprayRay)
            return currentSprayRay;

        Transform source = cam != null ? cam.transform : transform;
        return new Ray(source.position, source.forward);
    }

    public float GetSprayDistance01(float actualDistance)
    {
        if (usePhysicalSprayControl && physicalControlWasActive)
            return SprayCone01;

        return freePainter != null ? freePainter.GetDistance01(actualDistance) : 0.5f;
    }

    public bool TryGetSprayTelemetry(out float distanceToSurface, out float distance01, out float estimatedWidth, out bool inPaintRange)
    {
        distanceToSurface = 0f;
        distance01 = 1f;
        estimatedWidth = 0f;
        inPaintRange = false;

        if (raycastUI == null || !raycastUI.CanDetectGraffitiSurface())
            return false;

        RaycastHit hit = raycastUI.GetHit();
        if (hit.collider == null)
            return false;

        distanceToSurface = hit.distance;
        inPaintRange = raycastUI.CanPaint();
        if (freePainter != null)
        {
            distance01 = GetSprayDistance01(distanceToSurface);
            estimatedWidth = freePainter.EstimateBrushWidth(distanceToSurface);
        }
        return true;
    }

    public Vector4 GetStampProfile(float distance01, float seed)
    {
        float core;
        float halo;
        float haloOpacity;
        switch (currentNozzleShape)
        {
            case GraffitiNozzleShape.Needle:
                core = 0.67f; halo = 0.9f; haloOpacity = 0.12f; break;
            case GraffitiNozzleShape.FatCap:
                core = 0.61f; halo = 0.99f; haloOpacity = 0.34f; break;
            case GraffitiNozzleShape.Chisel:
                core = 0.7f; halo = 0.94f; haloOpacity = 0.18f; break;
            case GraffitiNozzleShape.Splatter:
                core = 0.47f; halo = 1f; haloOpacity = 0.4f; break;
            default:
                core = 0.58f; halo = 0.97f; haloOpacity = 0.24f; break;
        }

        core = Mathf.Lerp(core * 1.08f, core * 0.78f, distance01);
        haloOpacity = Mathf.Lerp(haloOpacity * 0.72f, haloOpacity * 1.25f, distance01);
        return new Vector4(core, halo, haloOpacity, seed);
    }

    public Vector2 GetNozzleAspect()
    {
        switch (currentNozzleShape)
        {
            case GraffitiNozzleShape.Needle: return new Vector2(0.72f, 1.05f);
            case GraffitiNozzleShape.FatCap: return new Vector2(1.18f, 1.18f);
            case GraffitiNozzleShape.Chisel: return new Vector2(1.58f, 0.56f);
            default: return Vector2.one;
        }
    }

    public float GetPrecisionRadiusScale()
    {
        switch (currentNozzleShape)
        {
            case GraffitiNozzleShape.Needle: return 0.78f;
            case GraffitiNozzleShape.SoftRound: return 0.9f;
            case GraffitiNozzleShape.Chisel: return 0.84f;
            case GraffitiNozzleShape.Splatter: return 0.9f;
            default: return 0.94f;
        }
    }

    public float GetCoverageRadiusScale()
    {
        switch (currentNozzleShape)
        {
            case GraffitiNozzleShape.Needle: return 1.18f;
            case GraffitiNozzleShape.SoftRound: return 1.15f;
            case GraffitiNozzleShape.Chisel: return 1.12f;
            case GraffitiNozzleShape.Splatter: return 1.08f;
            default: return 1.03f;
        }
    }

    public Vector2 GetPreviewSize(float distance01 = 0.55f)
    {
        // Preserve the real ordering of cap sizes, with a readability floor so
        // the precision cap remains legible inside a small HUD card.
        Vector2 aspect = GetNozzleAspect();
        aspect /= Mathf.Max(aspect.x, aspect.y);
        float averageSize = (brushMinSize + brushMaxSize) * 0.5f;
        float scale = Mathf.Lerp(0.5f, 0.96f, Mathf.InverseLerp(0.06f, 0.285f, averageSize));
        // The HUD mirrors the cone: at close range the sample is compact and at
        // long range it opens to the full card, matching the wall footprint ratio.
        float coneScale = Mathf.Lerp(0.38f, 1f, Mathf.Clamp01(distance01));
        return aspect * scale * coneScale;
    }

    public Color GetPreviewColor(float distance01 = 0.55f)
    {
        Color color = currentSprayColor;
        float output = sprayResources != null ? sprayResources.OutputOpacity : 1f;
        color.a = Mathf.Clamp(0.95f * output, 0f, 0.98f);
        return color;
    }

    void UpdateWallCursor()
    {
        if (wallCursor == null || raycastUI == null)
            return;

        bool visible = !IsQuickMode && IsGraffitiModeActive() && !menuOpen &&
            sprayResources != null && !sprayResources.IsShaking && !sprayResources.IsChangingCan &&
            raycastUI.CanDetectGraffitiSurface();
        RaycastHit hit = visible ? raycastUI.GetHit() : default;
        if (!visible || hit.collider == null)
        {
            wallCursor.Hide();
            return;
        }

        float footprint = freePainter != null ? freePainter.EstimateBrushWidth(hit.distance) : 0.1f;
        wallCursor.SetTarget(hit, footprint, raycastUI.CanPaint());
    }

    public Vector4 GetSpraySettings()
    {
        float grainDensity;
        float hardness;
        switch (currentNozzleShape)
        {
            case GraffitiNozzleShape.Needle: grainDensity = 48f; hardness = 0.86f; break;
            case GraffitiNozzleShape.FatCap: grainDensity = 31f; hardness = 0.58f; break;
            case GraffitiNozzleShape.Chisel: grainDensity = 43f; hardness = 0.8f; break;
            case GraffitiNozzleShape.Splatter: grainDensity = 24f; hardness = 0.48f; break;
            default: grainDensity = 38f; hardness = 0.67f; break;
        }

        float density = sprayResources != null ? sprayResources.OutputDensity : 1f;
        float instability = sprayResources != null ? sprayResources.Instability : 0f;
        return new Vector4((float)currentNozzleShape, grainDensity * density, hardness, instability);
    }

    public Color GetFullValueColor()
    {
        Color color = Color.HSVToRGB(currentColorHue, currentColorSaturation, 1f);
        color.a = 1f;
        return color;
    }

    void SyncHSVFromCurrentColor()
    {
        Color.RGBToHSV(currentSprayColor, out currentColorHue, out currentColorSaturation, out currentColorValue);
    }

    public void CancelPaintingForMenu()
    {
        ContactPainter?.Suspend();
        if (isPainting)
            StopPainting();

        currentGraffiti = null;
        targetAlpha = 0f;
        if (raycastUI != null)
            raycastUI.isPainting = false;
        if (fps != null)
            fps.SetPaintingAnimatorState(false);
        SetParticleEmission(false);
        if (sprayCan != null)
            sprayCan.StopSpray();
        if (sprayResources != null)
            sprayResources.EndSpray();
        SetGraffitiToolVisible(IsGraffitiModeActive());
    }

    bool IsGraffitiModeActive()
    {
        return !requireGraffitiMode || fps == null || fps.IsGraffitiMode();
    }

    void SetGraffitiToolVisible(bool visible)
    {
        if (!hideSprayCanOutsideGraffiti)
            return;
        if (ContactToolEquipped) visible = false;

        if (sprayVFX != null)
        {
            sprayVFX.SetVisible(visible);
        }
        else if (sprayParticles != null)
        {
            if (!visible)
                sprayParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (sprayParticles.gameObject.activeSelf != visible)
                sprayParticles.gameObject.SetActive(visible);
        }

        if (sprayCan != null && sprayCan.gameObject.activeSelf != visible)
            sprayCan.gameObject.SetActive(visible);
    }

    void SetPaintUIVisible(bool promptVisible, bool graffitiModeVisible)
    {
        if (!hidePaintUIOutsideGraffiti)
            return;

        if (paintUI != null && paintUI.activeSelf != promptVisible)
            paintUI.SetActive(promptVisible);
        SetUIGroupVisible(extraGraffitiOnlyUI, graffitiModeVisible);
        SetUIGroupVisible(autoGraffitiOnlyUI, graffitiModeVisible);
    }

    static void SetUIGroupVisible(GameObject[] objects, bool visible)
    {
        if (objects == null)
            return;

        foreach (GameObject target in objects)
        {
            if (target != null && target.activeSelf != visible)
                target.SetActive(visible);
        }
    }

    void CacheAutoGraffitiOnlyUI()
    {
        TMP_Text[] texts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<GameObject> matches = new List<GameObject>();
        HashSet<GameObject> seen = new HashSet<GameObject>();

        foreach (TMP_Text text in texts)
        {
            // Help pages mention nozzles too, but their visibility belongs to the pause menu.
            if (text == null || text == paintText || text.gameObject == paintUI ||
                text.GetComponentInParent<QuickGraffitiBook>(true) != null ||
                text.GetComponentInParent<PauseMenuController>(true) != null)
                continue;

            string value = text.text;
            if (!string.IsNullOrEmpty(value) && value.ToLowerInvariant().Contains("boquilla"))
            {
                Canvas canvas = text.GetComponentInParent<Canvas>(true);
                GameObject target = canvas != null ? canvas.gameObject : text.gameObject;
                if (target != null && seen.Add(target))
                    matches.Add(target);
            }
        }

        autoGraffitiOnlyUI = matches.ToArray();
    }

    static int GetNozzleIndex(GraffitiNozzleShape shape)
    {
        switch (shape)
        {
            case GraffitiNozzleShape.Needle: return 1;
            case GraffitiNozzleShape.FatCap: return 2;
            case GraffitiNozzleShape.Chisel: return 3;
            case GraffitiNozzleShape.Splatter: return 4;
            default: return 0;
        }
    }
}
