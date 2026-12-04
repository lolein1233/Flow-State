using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CiudadNuevaIntro : MonoBehaviour
{
    public const string CanCollected = "tutorial.SprayCollected";
    public const string WallPainted = "tutorial.WallPainted";
    public const string Completed = "tutorial.Completed";

    [SerializeField] CiudadNuevaWorld world;
    [SerializeField] ObraMission obra;
    [SerializeField] CiudadNuevaWorldCue interactionCue;
    [SerializeField] Transform entrance;
    [SerializeField] Transform sprayCan;
    [SerializeField] ParticleSystem pickupBurst;
    [SerializeField] GameObject signage;
    [SerializeField] GameObject pickupSign;
    [SerializeField] GameObject practiceSign;
    [SerializeField] GameObject exitSign;
    [SerializeField] CiudadNuevaTutorialPresentation presentation;
    [SerializeField] CiudadNuevaWorldCue paintCue;
    [SerializeField] CiudadNuevaWorldCue routeCue;
    [SerializeField] Transform[] aerosolRoute;
    [SerializeField] CiudadNuevaPaintSurface[] practiceWalls;

    readonly HashSet<string> localObjectives = new HashSet<string>();
    CharacterController body;
    GraffitiRaycastUI surfacePrompt;
    Vector3 canPosition, canScale;
    Quaternion canRotation;
    bool revealing;
    int routeIndex;
    float startupTime;
    bool movementShown, sprintShown;

    bool CanInteract => Player.canMove && !Player.IsGraffitiMode() && !Player.IsClimbing() &&
        !Player.IsParkouring() && !PauseMenuController.GameplayInputBlocked;

    CiudadNuevaMission Mission => world != null ? world.mission : null;
    FPSController Player => obra != null ? obra.Player : world.player;
    Camera View => obra != null ? obra.View : world.view;
    public bool IsActive => obra != null ? !HasObjective(Completed) :
        Mission.Act == CnAct.Offer && !HasObjective(Completed);

    void Awake()
    {
        body = Player.GetComponent<CharacterController>();
        surfacePrompt = Player.GetComponent<GraffitiRaycastUI>();
        canPosition = sprayCan.position;
        canRotation = sprayCan.rotation;
        canScale = sprayCan.localScale;
        if (Mission != null)
        {
            Mission.Changed += Refresh;
            Mission.ChapterReset += ResetTutorial;
        }
        GraffitiSurfaceCanvas.StampApplied += ObservePractice;
        Refresh();
    }

    void Start() => Refresh();

    void OnDestroy()
    {
        GraffitiSurfaceCanvas.StampApplied -= ObservePractice;
        if (Mission != null)
        {
            Mission.Changed -= Refresh;
            Mission.ChapterReset -= ResetTutorial;
        }
        if ((world != null || obra != null) && Player != null) Player.GraffitiAvailable = true;
        if (surfacePrompt != null) surfacePrompt.ShowSurfacePrompt = true;
    }

    public Transform Entrance => entrance;

    void Update()
    {
        if (!IsActive || PauseMenuController.GameplayInputBlocked) return;
        if (presentation != null && presentation.IsPresenting && Player.IsGraffitiMode())
            presentation.Close();
        UpdateMovementTutorial();
        if (!CanInteract || !Input.GetKeyDown(KeyCode.E)) return;

        if (TryCollect()) return;
        TryContinue();
    }

    void UpdateMovementTutorial()
    {
        if (presentation == null || HasObjective(CanCollected)) return;

        startupTime += Time.deltaTime;
        if (!movementShown && startupTime >= 0.7f)
        {
            movementShown = true;
            presentation.ShowMovement();
        }
        else if (movementShown && !sprintShown && !presentation.IsPresenting &&
                 Vector3.ProjectOnPlane(Player.transform.position - entrance.position, Vector3.up).sqrMagnitude >= 49f)
        {
            sprintShown = true;
            presentation.ShowSprintAndJump();
        }
    }

    public bool TryGetInteraction(out Vector3 marker, out string action)
    {
        marker = default;
        action = null;
        if (!IsActive || !CanInteract) return false;

        if (!HasObjective(CanCollected) && IsNear(sprayCan, 2.7f))
        {
            marker = pickupSign.transform.position;
            action = "Recoger aerosol";
            return true;
        }

        if (HasObjective(WallPainted) && IsNear(exitSign.transform, 3.2f))
        {
            marker = exitSign.transform.position;
            action = obra != null ? "Ir a la obra" : "Ir al taller";
            return true;
        }

        return false;
    }

    void LateUpdate()
    {
        if (!IsActive || PauseMenuController.GameplayInputBlocked)
        {
            paintCue.Hide(true);
            routeCue.Hide(true);
            if (interactionCue != null) interactionCue.Hide(true);
            return;
        }

        Camera view = View;
        Vector3 position = Player.transform.position;
        bool hasCan = HasObjective(CanCollected);
        bool cinematic = presentation != null && presentation.IsPresenting;
        if (interactionCue != null)
        {
            if (!cinematic && TryGetInteraction(out Vector3 marker, out string action))
                interactionCue.Show(view, marker, action);
            else
                interactionCue.Hide(cinematic);
        }
        if (hasCan && !Player.IsGraffitiMode() && !cinematic)
            paintCue.ShowNearby(view, position, 12f);
        else
            paintCue.Hide(cinematic);

        if (obra != null && HasObjective(WallPainted) && !Player.IsGraffitiMode() && !cinematic)
        {
            if (IsNear(exitSign.transform, 3.2f))
                routeCue.Hide();
            else
                routeCue.ShowWaypoint(view, exitSign.transform);
            return;
        }

        if (hasCan || aerosolRoute.Length == 0 || IsNear(sprayCan, 5f))
        {
            routeCue.Hide();
            return;
        }

        if (IsNear(entrance, 4f)) routeIndex = 0;
        while (routeIndex < aerosolRoute.Length - 1)
        {
            Vector3 step = aerosolRoute[routeIndex].position;
            bool shortLeg = (aerosolRoute[routeIndex + 1].position - step).sqrMagnitude < 64f;
            float reach = shortLeg ? 2.2f : 4f;
            if (Vector3.ProjectOnPlane(position - step, Vector3.up).sqrMagnitude > reach * reach)
                break;
            routeIndex++;
        }

        routeCue.ShowWaypoint(view, aerosolRoute[routeIndex]);
    }

    public bool TryCollect()
    {
        if (!IsActive || HasObjective(CanCollected) || !IsNear(sprayCan, 2.7f))
            return false;

        revealing = true;
        if (!SignalObjective(CanCollected))
        {
            revealing = false;
            return false;
        }

        Player.GetComponent<GraffitiPainter>().SetFreePaintColor(new Color32(66, 225, 178, 255));
        if (presentation != null) presentation.ShowPickup();
        StartCoroutine(RevealCan());
        return true;
    }

    public bool TryContinue()
    {
        if (!IsActive || !HasObjective(WallPainted) || !IsNear(exitSign.transform, 3.2f) ||
            !SignalObjective(Completed))
            return false;

        if (obra != null)
            obra.BeginApproach(exitSign.transform);
        else
            world.ContinueFromIntro();
        return true;
    }

    bool HasObjective(string id) => obra != null ? localObjectives.Contains(id) : Mission.State.Has(id);

    bool SignalObjective(string id)
    {
        if (obra == null) return Mission.SignalObjective(id);
        if (!localObjectives.Add(id)) return false;
        Refresh();
        return true;
    }

    bool IsNear(Transform landmark, float range) =>
        (landmark.position - body.bounds.center).sqrMagnitude <= range * range;

    void ObservePractice(GraffitiSurfaceCanvas canvas, Vector3? point)
    {
        if (!point.HasValue || !IsActive || !HasObjective(CanCollected) || HasObjective(WallPainted))
            return;

        var surface = canvas.GetComponentInParent<CiudadNuevaPaintSurface>();
        if (surface != null && System.Array.IndexOf(practiceWalls, surface) >= 0)
            SignalObjective(WallPainted);
    }

    void Refresh()
    {
        bool active = IsActive;
        if (!active && presentation != null) presentation.Close();
        bool hasCan = HasObjective(CanCollected);
        Player.GraffitiAvailable = !active || hasCan;
        surfacePrompt.ShowSurfacePrompt = !active;
        signage.SetActive(active);
        pickupSign.SetActive(active && !hasCan);
        practiceSign.SetActive(active && hasCan);
        exitSign.SetActive(active && HasObjective(WallPainted));
        sprayCan.gameObject.SetActive(active && (!hasCan || revealing));
    }

    IEnumerator RevealCan()
    {
        const float liftTime = 0.42f;
        const float stowTime = 0.46f;
        Vector3 lifted = canPosition + Vector3.up * 1.15f;
        pickupBurst.Play();

        for (float elapsed = 0f; elapsed < liftTime + stowTime; elapsed += Time.deltaTime)
        {
            float lift = Mathf.SmoothStep(0f, 1f, elapsed / liftTime);
            float stow = Mathf.SmoothStep(0f, 1f, (elapsed - liftTime) / stowTime);
            Transform view = View.transform;
            Vector3 pocket = view.position + view.forward * 1.1f + view.right * 0.55f - view.up * 0.60f;
            sprayCan.position = Vector3.Lerp(Vector3.Lerp(canPosition, lifted, lift), pocket, stow);
            sprayCan.rotation = Quaternion.AngleAxis(lift * 330f, Vector3.up) * canRotation;
            sprayCan.localScale = canScale * Mathf.Lerp(1f + 0.1f * Mathf.Sin(lift * Mathf.PI), 0.05f, stow);
            yield return null;
        }

        ResetPresentation();
    }

    void ResetTutorial()
    {
        routeIndex = 0;
        startupTime = 0f;
        movementShown = sprintShown = false;
        if (presentation != null) presentation.Close();
        ResetPresentation();
    }

    void ResetPresentation()
    {
        StopAllCoroutines();
        revealing = false;
        sprayCan.SetPositionAndRotation(canPosition, canRotation);
        sprayCan.localScale = canScale;
        Refresh();
    }
}
