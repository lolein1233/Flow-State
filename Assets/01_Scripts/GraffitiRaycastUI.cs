using UnityEngine;
using TMPro;
[DefaultExecutionOrder(200)]
public class GraffitiRaycastUI : MonoBehaviour
{
    [Header("Distancias")]
    [Min(0.1f)]
    public float distance = 3f;
    [Min(0.1f)]
    public float graffitiDetectionDistance = 9f;

    public LayerMask wallLayer;
    public bool isPainting = false;
    public bool ShowSurfacePrompt { get; set; } = true;
    internal bool ConstructionAim { get; set; }
    public GameObject promptUI;
    public Camera cam;
    public FPSController fps;
    public GraffitiPainter painter;
    public bool enterGraffitiOnInteract = true;
    public KeyCode interactKey = KeyCode.Q;

    [Header("Texto contextual")]
    [TextArea] public string enterPrompt = "PRESIONA [Q] PARA ENTRAR\nAL MODO GRAFFITI";
    [TextArea] public string graffitiPrompt = "MANTEN [CLICK] PARA PINTAR\n[Q] MENU  -  [ESC] SALIR";

    bool canPaint = false;
    bool canDetectGraffitiSurface = false;
    RaycastHit currentHit;
    TMP_Text promptText;
    int lastPromptState = -1;
    int surfaceFrame = -1;

    void Awake()
    {
        if (fps == null)
            fps = GetComponent<FPSController>();
        if (painter == null)
            painter = GetComponent<GraffitiPainter>();

        graffitiPrompt = graffitiPrompt.Replace("\n[RUEDA] DISTANCIA DE LA LATA", string.Empty);

        if (promptUI != null)
            promptText = promptUI.GetComponentInChildren<TMP_Text>(true);
    }

    public void RefreshSurface()
    {
        if (cam == null || surfaceFrame == Time.frameCount)
            return;
        surfaceFrame = Time.frameCount;

        if (fps != null && !fps.GraffitiAvailable)
        {
            canDetectGraffitiSurface = false;
            canPaint = false;
            currentHit = default;
            return;
        }

        bool graffitiModeActive = fps != null && fps.IsGraffitiMode();
        if (ConstructionAim && painter != null && painter.ContactPainter != null && fps != null)
        {
            // The orbit camera can miss a narrow column even when the player is
            // already facing it. Test the actual entry pose before switching modes.
            bool contact = painter.ContactToolEquipped;
            var aim = graffitiModeActive && !contact ? painter.GetSprayRay() :
                new Ray(cam.transform.position, cam.transform.forward);
            canDetectGraffitiSurface = painter.ContactPainter.TryAim(aim,
                Mathf.Max(distance, graffitiDetectionDistance), out currentHit);
            if (!graffitiModeActive && !canDetectGraffitiSurface)
            {
                var forward = Quaternion.Euler(cam.transform.eulerAngles.x, fps.transform.eulerAngles.y, 0f) * Vector3.forward;
                var entry = new Ray(fps.transform.TransformPoint(fps.firstPersonOffset), forward);
                canDetectGraffitiSurface = painter.ContactPainter.TryAim(entry, distance, out currentHit);
            }
            canPaint = canDetectGraffitiSurface && (contact ? painter.ContactPainter.CanReach(currentHit) :
                currentHit.distance <= painter.MaximumPaintDistance);
            return;
        }
        if (painter != null && painter.ContactToolEquipped && painter.ContactPainter != null)
        {
            var aim = new Ray(cam.transform.position, cam.transform.forward);
            canDetectGraffitiSurface = painter.ContactPainter.TryAim(aim, Mathf.Max(distance, graffitiDetectionDistance), out currentHit);
            canPaint = canDetectGraffitiSurface && painter.ContactPainter.CanReach(currentHit);
            return;
        }
        Ray ray = graffitiModeActive && painter != null ? painter.GetSprayRay() : new Ray(cam.transform.position, cam.transform.forward);
        RaycastHit hit;
        float detectionDistance = Mathf.Max(distance, graffitiDetectionDistance);

        if (Physics.Raycast(ray, out hit, detectionDistance, wallLayer, QueryTriggerInteraction.Ignore))
        {
            canDetectGraffitiSurface = true;
            canPaint = hit.distance <= (painter != null ? painter.MaximumPaintDistance : distance);
            currentHit = hit;
        }
        else
        {
            canPaint = false;
            canDetectGraffitiSurface = false;
            currentHit = default(RaycastHit);
        }
    }

    void LateUpdate()
    {
        if (PauseMenuController.GameplayInputBlocked) { SetPromptVisible(false); return; }
        RefreshSurface();
        if (canDetectGraffitiSurface && enterGraffitiOnInteract && fps != null && !fps.IsGraffitiMode() &&
            !fps.IsClimbing() && Input.GetKeyDown(interactKey))
            fps.EnterGraffitiMode();
        UpdatePromptText();
        bool graffitiActive = fps != null && fps.IsGraffitiMode();
        SetPromptVisible(ShowSurfacePrompt && canDetectGraffitiSurface && !isPainting && !graffitiActive &&
            // Trepando, la tecla la muestra el cartel de objetivo.
            (fps == null || !fps.IsClimbing() && !fps.IsParkouring()));
    }

    public bool CanPaint() => canPaint;
    public bool CanDetectGraffitiSurface() => canDetectGraffitiSurface;
    public RaycastHit GetHit() => currentHit;

    void SetPromptVisible(bool visible)
    {
        if (promptUI == null)
            return;

        if (promptText == null)
            promptText = promptUI.GetComponentInChildren<TMP_Text>(true);

        if (promptText != null && promptText.gameObject != promptUI)
        {
            if (!promptUI.activeSelf)
                promptUI.SetActive(true);
            if (promptText.gameObject.activeSelf != visible)
                promptText.gameObject.SetActive(visible);
            return;
        }

        if (promptUI.activeSelf != visible)
            promptUI.SetActive(visible);
    }

    void UpdatePromptText()
    {
        if (promptText == null && promptUI != null)
            promptText = promptUI.GetComponentInChildren<TMP_Text>(true);

        if (promptText == null)
            return;

        int promptState = fps != null && fps.IsGraffitiMode() ? 1 : 0;
        if (promptState == lastPromptState)
            return;

        promptText.text = promptState == 1 ? graffitiPrompt : enterPrompt;
        lastPromptState = promptState;
    }
}
