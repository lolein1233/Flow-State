using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GraffitiContactPainter : MonoBehaviour
{
    [Header("Rodillo")]
    [SerializeField, Min(0.1f)] float rollerReach = 1.65f;
    [SerializeField, Min(0.1f)] float rollerWidth = 0.46f;
    [SerializeField, Min(0.02f)] float rollerContactDepth = 0.105f;
    [Header("Plumón")]
    [SerializeField, Min(0.1f)] float markerReach = 1.30f;
    [SerializeField, Min(0.004f)] float markerWidth = 0.023f;
    [SerializeField] Vector2 markerWidthRange = new Vector2(0.010f, 0.042f);

    const float SurfaceProbe = 0.045f;
    const float InkOffset = 0.005f;
    const int MaxSamples = 32;
    internal const float PrimerStampMode = -1f;

    readonly RaycastHit[] hits = new RaycastHit[32];
    GraffitiPainter painter;
    Pintando freePainter;
    RaycastHit previous;
    Vector3 rollerAxis;
    bool armed;
    bool stroke;
    bool full;
    GameObject tool;
    BackpackItem shownItem;
    Transform applicator;
    Transform drum;
    Quaternion drumRest;
    float drumDegrees;
    bool posed;
    Canvas hud;
    TMP_Text instructions;
    string lastMessage;
    AudioSource friction;
    float lastDeposit = float.NegativeInfinity;
    bool wasPainting;

    bool Roller => painter.fps.Backpack.Equipped == BackpackItem.Rodillo;
    // En una cornisa la cámara queda echada hacia atrás: se llega hasta donde llega la lata.
    float Reach => Mathf.Max(Roller ? rollerReach : markerReach, painter.fps.PaintingOnLedge ? painter.MaximumPaintDistance : 0);

    void Awake()
    {
        painter = GetComponent<GraffitiPainter>();
        freePainter = GetComponent<Pintando>();
    }

    internal bool TryAim(Ray ray, float detectionDistance, out RaycastHit hit)
    {
        if (!TryFirstSolid(ray, detectionDistance, out hit) || !IsPaintable(hit))
        {
            hit = default;
            return false;
        }
        return true;
    }

    internal bool CanReach(RaycastHit hit) => hit.collider != null && hit.distance <= Reach;

    bool IsPaintable(RaycastHit hit)
    {
        int layer = 1 << hit.collider.gameObject.layer;
        return (painter.raycastUI.wallLayer.value & layer) != 0 &&
            (freePainter == null || (freePainter.paintLayer.value & layer) != 0) &&
            Mathf.Abs(hit.normal.y) < 0.75f;
    }

    bool TryFirstSolid(Ray ray, float range, out RaycastHit nearest)
    {
        int count = Physics.RaycastNonAlloc(ray, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        nearest = default;
        // A saturated buffer cannot guarantee that its closest entry was retained.
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var candidate = hits[i];
            if (painter.fps != null && candidate.collider.transform.IsChildOf(painter.fps.transform)) continue;
            if (nearest.collider == null || candidate.distance < nearest.distance) nearest = candidate;
        }
        return nearest.collider != null;
    }

    internal void Tick(GraffitiWallCursor cursor)
    {
        if (!painter.fps.IsGraffitiMode() || !painter.fps.GraffitiAvailable || painter.menuOpen ||
            !painter.fps.canMove || painter.cam == null || painter.raycastUI == null || Time.deltaTime <= 0f)
        {
            Suspend();
            cursor?.Hide();
            return;
        }

        EnsurePresentation();
        var hit = painter.raycastUI.GetHit();
        bool ready = CanReach(hit);
        bool held = Input.GetMouseButton(0);
        if (!held) armed = true;

        if (!Roller && Input.mouseScrollDelta.y != 0f)
        {
            markerWidth = Mathf.Clamp(markerWidth * Mathf.Pow(1.15f, Input.mouseScrollDelta.y),
                Mathf.Min(markerWidthRange.x, markerWidthRange.y), Mathf.Max(markerWidthRange.x, markerWidthRange.y));
        }

        bool painting = false;
        if (ready && held && armed) painting = ApplyStroke(hit);
        else ResetStroke();

        if (painter.raycastUI != null) painter.raycastUI.isPainting = painting;
        bool audible = painting && Time.time - lastDeposit < 0.12f;
        if (friction != null && friction.clip != null && audible != friction.isPlaying)
        {
            if (audible) friction.Play();
            else friction.Stop();
        }
        wasPainting = painting;

        bool blockedFootprint = ready && armed && held && !painting && !full;
        PoseTool(hit, ready && !full && !blockedFootprint);
        if (hit.collider == null) cursor?.Hide();
        else
        {
            Vector3 axis = Roller && rollerAxis.sqrMagnitude > 0f ? rollerAxis : SurfaceRight(hit.normal);
            cursor?.SetContactTarget(hit, axis, Roller ? rollerWidth : markerWidth,
                Roller ? rollerContactDepth : markerWidth, ready && !full && !blockedFootprint, Roller);
        }
        RefreshInstructions(hit.collider != null, ready, blockedFootprint);
    }

    internal bool ApplyStroke(RaycastHit hit)
    {
        if (!CanReach(hit) || !IsPaintable(hit) || freePainter == null || freePainter.StampMaterial == null)
        {
            ResetStroke();
            return false;
        }

        float width = Roller ? rollerWidth : markerWidth;
        Vector3 delta = stroke ? hit.point - previous.point : Vector3.zero;
        float length = delta.magnitude;
        bool continuous = stroke && hit.collider == previous.collider && length <= 1.5f &&
            Vector3.Dot(hit.normal, previous.normal) >= 0.965f && Mathf.Abs(Vector3.Dot(hit.normal, delta)) < 0.046f;
        Vector3 move = Vector3.ProjectOnPlane(delta, hit.normal);
        if (!continuous)
        {
            full = false;
            rollerAxis = SurfaceRight(hit.normal);
            stroke = Deposit(hit, Vector3.zero, width);
            previous = hit;
            return stroke;
        }

        if (length < (Roller ? 0.027f : width * 0.38f)) return true;
        int sections = Mathf.Clamp(Mathf.CeilToInt(length / (Roller ? 0.11f : Mathf.Max(0.044f, width * 3f))), 1, MaxSamples);
        Vector3 origin = previous.point;
        RaycastHit sectionStart = previous;
        bool haveStart = true;
        bool deposited = false;
        for (int i = 1; i <= sections && !full; i++)
        {
            Vector3 destination = Vector3.Lerp(origin, hit.point, i / (float)sections);
            if (!TryStrokePoint(destination, hit, out var end))
            {
                haveStart = false;
                continue;
            }

            if (haveStart && TryStrokePoint((sectionStart.point + end.point) * 0.5f, hit, out var center))
            {
                Vector3 segment = Vector3.ProjectOnPlane(end.point - sectionStart.point, center.normal);
                if (Deposit(center, segment, width))
                {
                    deposited = true;
                    if (Roller)
                    {
                        float radius = rollerWidth * (0.203f / 1.3f);
                        Vector3 spinDirection = Vector3.Cross(rollerAxis, center.normal);
                        drumDegrees = Mathf.Repeat(drumDegrees + Vector3.Dot(segment, spinDirection) / radius * Mathf.Rad2Deg, 360f);
                    }
                }
            }
            else deposited |= Deposit(end, Vector3.zero, width);
            sectionStart = end;
            haveStart = true;
        }

        previous = hit;
        stroke = haveStart && deposited;
        return deposited;
    }

    bool TryStrokePoint(Vector3 point, RaycastHit wall, out RaycastHit result)
    {
        Vector3 fromCamera = point - painter.cam.transform.position;
        Ray ray = new Ray(painter.cam.transform.position, fromCamera.normalized);
        return TryFirstSolid(ray, Mathf.Min(Reach, fromCamera.magnitude + SurfaceProbe), out result) &&
            result.collider == wall.collider && Vector3.Dot(result.normal, wall.normal) >= 0.965f;
    }

    bool Deposit(RaycastHit contact, Vector3 travel, float width)
    {
        Vector3 normal = contact.normal;
        Vector3 direction = travel.sqrMagnitude > 0.000001f ? travel.normalized : SurfaceRight(normal);
        Vector3 tangent = direction;
        float length = travel.magnitude + width;
        float height = width;
        if (Roller)
        {
            tangent = travel.sqrMagnitude > 0.000001f ? Vector3.Cross(direction, normal).normalized :
                rollerAxis.sqrMagnitude > 0f ? rollerAxis : SurfaceRight(normal);
            if (Vector3.Dot(tangent, rollerAxis) < 0f) tangent = -tangent;
            rollerAxis = tangent;
            length = rollerWidth;
            height = travel.magnitude + rollerContactDepth;
        }

        if (!FootprintFits(contact, tangent, length, height)) return false;
        var canvas = GraffitiSurfaceCanvas.GetOrCreate(contact.collider.transform, freePainter.StampMaterial);
        if (canvas == null)
        {
            full = true;
            return false;
        }

        Color ink = Roller ? Color.white : painter.currentSprayColor;
        ink.a = 1f;
        var profile = new Vector4(Roller ? 0f : width / length, 0f, 0f, 0f);
        var settings = new Vector4(Roller ? PrimerStampMode : -2f, 0f, 0f, 0f);
        // Primer is saved with the artwork but does not complete graffiti objectives.
        bool applied = canvas.AddStamp(contact.point + normal * InkOffset, normal, tangent, length, height,
            ink, profile, settings, Roller ? (Vector3?)null : contact.point);
        if (applied) lastDeposit = Time.time;
        return applied;
    }

    static bool FootprintFits(RaycastHit hit, Vector3 tangent, float width, float height)
    {
        Vector3 along = tangent * (width * 0.47f);
        Vector3 across = Vector3.Cross(hit.normal, tangent).normalized * (height * 0.47f);
        Vector3 origin = hit.point + hit.normal * SurfaceProbe;
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        {
            Ray ray = new Ray(origin + x * along + y * across, -hit.normal);
            if (!hit.collider.Raycast(ray, out var corner, SurfaceProbe * 2f) ||
                Vector3.Dot(corner.normal, hit.normal) < 0.92f || Mathf.Abs(corner.distance - SurfaceProbe) > 0.023f)
                return false;
        }
        return true;
    }

    Vector3 SurfaceRight(Vector3 normal)
    {
        Vector3 right = Vector3.ProjectOnPlane(painter.cam.transform.right, normal).normalized;
        return right.sqrMagnitude > 0.001f ? right : Vector3.Cross(Vector3.up, normal).normalized;
    }

    void EnsurePresentation()
    {
        if (tool == null || shownItem != painter.fps.Backpack.Equipped)
        {
            if (tool != null) Destroy(tool);
            shownItem = painter.fps.Backpack.Equipped;
            tool = painter.fps.Backpack.CreateContactTool(transform);
            drum = tool != null ? tool.transform.Find("Cilindro con eje propio") : null;
            drumRest = drum != null ? drum.localRotation : Quaternion.identity;
            applicator = tool != null && !Roller ? tool.transform.Find("Punta de tinta") : drum;
            drumDegrees = 0f;
            posed = false;
            ResetStroke();
            if (friction == null)
            {
                friction = gameObject.AddComponent<AudioSource>();
                friction.playOnAwake = false;
                friction.loop = true;
                friction.volume = 0.19f;
            }
            friction.clip = Resources.Load<AudioClip>(Roller ? "Graffiti/FriccionRodillo" : "Graffiti/FriccionPlumon");
        }

        if (hud == null) BuildHud();
        hud.enabled = true;
        if (tool != null && !tool.activeSelf) tool.SetActive(true);
    }

    void PoseTool(RaycastHit hit, bool touching)
    {
        if (tool == null) return;
        Transform camera = painter.cam.transform;
        bool roller = Roller;
        float modelScale = roller ? rollerWidth / 1.3f : 0.32f;
        float parentScale = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
        tool.transform.localScale = Vector3.one * (modelScale / parentScale);
        Vector3 localTip = applicator != null ? applicator.localPosition : new Vector3(0f, 0.4f, 0f);
        Quaternion rotation = camera.rotation * Quaternion.Euler(roller ? 20f : 55f, -12f, -23f);
        Vector3 point = camera.position + camera.forward * 0.77f + camera.right * 0.36f - camera.up * 0.29f;
        if (touching && roller)
        {
            Vector3 axis = rollerAxis.sqrMagnitude > 0f ? Vector3.ProjectOnPlane(rollerAxis, hit.normal).normalized : SurfaceRight(hit.normal);
            rotation = Quaternion.LookRotation(-hit.normal, Vector3.Cross(axis, hit.normal));
            point = hit.point + hit.normal * (0.167f * modelScale);
        }
        else if (touching)
        {
            Vector3 nib = (-hit.normal + Vector3.ProjectOnPlane(camera.up, hit.normal) * 0.36f).normalized;
            rotation = Quaternion.LookRotation(Vector3.Cross(SurfaceRight(hit.normal), nib), nib);
            point = hit.point + hit.normal * 0.014f;
        }

        Vector3 position = point - rotation * (localTip * modelScale);
        float blend = posed ? 1f - Mathf.Exp(-24f * Time.deltaTime) : 1f;
        tool.transform.SetPositionAndRotation(Vector3.Lerp(tool.transform.position, position, blend),
            Quaternion.Slerp(tool.transform.rotation, rotation, blend));
        if (drum != null) drum.localRotation = drumRest * Quaternion.AngleAxis(drumDegrees, Vector3.right);
        posed = true;
    }

    void BuildHud()
    {
        var root = new GameObject("Herramienta de contacto", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        hud = root.GetComponent<Canvas>();
        hud.renderMode = RenderMode.ScreenSpaceOverlay;
        hud.sortingOrder = 110;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var text = new GameObject("Control y alcance", typeof(RectTransform), typeof(TextMeshProUGUI));
        text.transform.SetParent(root.transform, false);
        instructions = text.GetComponent<TextMeshProUGUI>();
        instructions.font = painter.paintText != null ? painter.paintText.font : TMP_Settings.defaultFontAsset;
        instructions.fontSize = 24f;
        instructions.color = new Color32(253, 219, 157, 255);
        instructions.alignment = TextAlignmentOptions.Center;
        instructions.raycastTarget = false;
        var rect = instructions.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0, 82);
        rect.sizeDelta = new Vector2(850, 56);
    }

    void RefreshInstructions(bool hasWall, bool inReach, bool blockedFootprint)
    {
        string action = full ? "SUPERFICIE LLENA" : blockedFootprint ? "APUNTA AL INTERIOR DE LA SUPERFICIE" :
            inReach ? "[CLIC] " + (Roller ? "CUBRIR" : "DIBUJAR") :
            hasWall ? "ACÉRCATE A LA PARED" : "APUNTA A UNA SUPERFICIE PINTABLE";
        string message = Roller ? "RODILLO   ·   " + action : "LÁPICES   ·   " + action +
            "   ·   [Q] COLOR   ·   RUEDA: " + Mathf.RoundToInt(markerWidth * 1000f) + " mm";
        if (message != lastMessage) instructions.text = lastMessage = message;
    }

    void ResetStroke()
    {
        stroke = false;
        full = false;
        previous = default;
    }

    internal void Suspend()
    {
        ResetStroke();
        armed = false;
        posed = false;
        if (hud != null) hud.enabled = false;
        if (tool != null && tool.activeSelf) tool.SetActive(false);
        if (friction != null && friction.isPlaying) friction.Stop();
        if (wasPainting && painter != null && painter.raycastUI != null) painter.raycastUI.isPainting = false;
        wasPainting = false;
    }

    void OnDisable() => Suspend();
}
