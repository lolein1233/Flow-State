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
    [Tooltip("Aviso antiguo. Se apaga: ahora lo dice una tarjeta de papel, como el resto de las teclas.")]
    public GameObject promptUI;
    public Camera cam;
    public FPSController fps;
    public GraffitiPainter painter;
    public bool enterGraffitiOnInteract = true;
    public KeyCode interactKey = KeyCode.Q;

    bool canPaint = false;
    bool canDetectGraffitiSurface = false;
    RaycastHit currentHit;
    GraffitiQuickPainter quick;
    FichaTeclas card;
    // Hace cuánto que cambió de opinión sobre mostrarse: rozar un muro con la mirada no la prende ni la apaga.
    float cardPause;
    // Ya se leyó: por un rato, los muros que siguen no la repiten.
    const float Repeat = 45;
    float cardSeen, cardRest;
    int surfaceFrame = -1;

    void Awake()
    {
        if (fps == null)
            fps = GetComponent<FPSController>();
        if (painter == null)
            painter = GetComponent<GraffitiPainter>();

        quick = GetComponent<GraffitiQuickPainter>();
        var old = promptUI != null ? promptUI.GetComponentInChildren<TMP_Text>(true) : null;
        // Ese lienzo sigue encendido: ahí vive el HUD de la lata (SprayResourceHUD).
        if (promptUI != null)
            promptUI.SetActive(true);
        if (old != null)
        {
            old.gameObject.SetActive(false);
            // Si no, el pintor lo vuelve a encender en cada cuadro.
            if (painter != null && painter.paintUI == old.gameObject)
                painter.paintUI = null;
        }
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
        if (PauseMenuController.GameplayInputBlocked) { card?.Tick(true); return; }
        RefreshSurface();
        if (canDetectGraffitiSurface && enterGraffitiOnInteract && fps != null && !fps.IsGraffitiMode() &&
            !fps.IsClimbing() && Input.GetKeyDown(interactKey))
            fps.EnterGraffitiMode();
        bool graffitiActive = fps != null && fps.IsGraffitiMode();
        ShowCard(ShowSurfacePrompt && canDetectGraffitiSurface && !isPainting && !graffitiActive &&
            // Trepando, la tecla la muestra el cartel de objetivo.
            (fps == null || !fps.IsClimbing() && !fps.IsParkouring()));
    }

    // A dónde mirar al entrar al modo graffiti: el muro que apuntaba la cámara o, si ese no queda a mano, el más cercano.
    internal bool TryFindWall(Vector3 eye, out Vector3 point)
    {
        point = currentHit.point;
        var contact = painter != null ? painter.ContactPainter : null;
        if (contact == null) return canDetectGraffitiSurface;
        float nearest = painter.MaximumPaintDistance;
        if (canDetectGraffitiSurface)
        {
            // De frente y a la altura que se miraba; el punto exacto al final: la cámara va corrida hacia el hombro y quedaría en diagonal.
            var square = Vector3.Project(point - eye, Vector3.ProjectOnPlane(currentHit.normal, Vector3.up));
            foreach (var way in new[] { square + Vector3.up * (point.y - eye.y), square, point - eye })
                if (contact.TryAim(new Ray(eye, way), nearest, out var aimed) && aimed.collider == currentHit.collider)
                {
                    point = aimed.point;
                    return true;
                }
        }
        bool found = canDetectGraffitiSurface;
        for (int turn = 0; turn < 360; turn += 10)
        {
            if (!contact.TryAim(new Ray(eye, Quaternion.Euler(0f, turn, 0f) * Vector3.forward), nearest, out var near)) continue;
            nearest = near.distance;
            point = near.point;
            found = true;
        }
        return found;
    }

    public bool CanPaint() => canPaint;
    public bool CanDetectGraffitiSurface() => canDetectGraffitiSurface;
    public RaycastHit GetHit() => currentHit;

    void ShowCard(bool wanted)
    {
        cardPause = wanted == (card != null) ? 0f : cardPause + Time.deltaTime;
        cardRest -= Time.deltaTime;
        if (wanted && card == null && cardPause > .12f && cardRest <= 0f)
        {
            var lettering = GraffitiBackpack.Lettering;
            card = new FichaTeclas("MURO LIBRE", "[" + interactKey + "]  Pinta", float.PositiveInfinity,
                quick && quick.cardTitle ? quick.cardTitle : lettering.TitleFont, quick && quick.cardText ? quick.cardText : lettering.TextFont);
            card.Say("Dale color");
        }
        // Con la lata en la mano se va al tiro: ahí mismo aparece la tarjeta de la herramienta.
        if (card != null && fps != null && fps.IsGraffitiMode()) DropCard();
        else if (!wanted && cardPause > .25f) card?.Dismiss();
        // Se suma lo visto entre un muro y otro: mirar de lado a lado no la deja pegada arriba.
        if (card != null && (cardSeen += Time.deltaTime) > FichaTeclas.Stay)
        {
            card.Dismiss();
            cardSeen = 0f;
            cardRest = Repeat;
        }
        if (card != null && !card.Tick(GraffitiBackpack.InputBlocked)) card = null;
    }

    void DropCard()
    {
        card?.Dispose();
        card = null;
    }

    void OnDisable() => DropCard();
}
