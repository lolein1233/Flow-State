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
    [Tooltip("Mochila del pasaje. La lata y los otros útiles son hijos de este objeto.")]
    [SerializeField] BoxCollider backpack;
    [SerializeField] AudioClip pickupSpray;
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
    [Header("Ficha de la mochila")]
    [SerializeField] TMPro.TMP_FontAsset rotulo;
    [SerializeField, TextArea] string uso, diferencia;
    [SerializeField] string teclas;

    readonly HashSet<string> localObjectives = new HashSet<string>();
    readonly HashSet<Vector3Int> firstTag = new HashSet<Vector3Int>();
    CharacterController body;
    GraffitiRaycastUI surfacePrompt;
    Vector3 canPosition, canScale;
    Quaternion canRotation;
    bool revealing;
    BackpackInkImpact inkImpact;
    ObraFicha card;
    FichaTeclas keys;
    // La pintura de la ficha rodea a la mochila cuando el jugador se acerca.
    FichaTrazo halo;
    Bounds bagBox;
    int routeIndex;
    float startupTime;
    Vector3 firstCardAt;
    bool movementShown, sprintShown;

    bool CanInteract => Player.canMove && !Player.IsGraffitiMode() && !Player.IsClimbing() &&
        !Player.IsParkouring() && !PauseMenuController.GameplayInputBlocked && !GraffitiBackpack.InputBlocked;

    bool AtPickup => obra != null ? interactionCue.InPickupZone(body.bounds.center) : IsNear(sprayCan, 2.7f);
    bool AtExit => IsNear(exitSign.transform, 3.2f);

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

    void Start()
    {
        Refresh();
        if (obra == null || backpack == null) return;
        bagBox = FichaTrazo.Box(backpack.transform);
        halo = new FichaTrazo(BackpackItem.Aerosol);
    }

    void OnDestroy()
    {
        inkImpact?.Release();
        card?.Dispose();
        keys?.Dispose();
        halo?.Dispose();
        GraffitiSurfaceCanvas.StampApplied -= ObservePractice;
        if (Mission != null)
        {
            Mission.Changed -= Refresh;
            Mission.ChapterReset -= ResetTutorial;
        }
        if ((world != null || obra != null) && Player != null) Player.GraffitiAvailable = true;
        if (backpack != null && obra != null && Player != null && Player.Backpack != null)
            Player.Backpack.enabled = true;
        if (surfacePrompt != null) surfacePrompt.ShowSurfacePrompt = true;
    }

    public Transform Entrance => entrance;

    void Update()
    {
        if (!IsActive || PauseMenuController.GameplayInputBlocked) return;
        if (presentation != null && presentation.IsPresenting && Player.IsGraffitiMode())
            presentation.Close();
        UpdateMovementTutorial();
        // En la obra no hay que confirmar: al guardar la lata tras el primer tag empieza el camino.
        if (obra != null && TryContinue()) return;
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
            // El segundo aviso cuenta desde aquí, empiece donde empiece el jugador.
            firstCardAt = Player.transform.position;
            if (obra != null)
            {
                // En la obra, moverse, mirar, correr y saltar van juntos en una sola tarjeta.
                sprintShown = true;
                keys = obra.KeyCard("MUÉVETE","[W A S D]  Camina     [MOUSE]  Mira     [SHIFT]  Corre     [ESPACIO]  Salta",7.5f);
            }
            else presentation.ShowMovement();
        }
        else if (movementShown && !sprintShown && !presentation.IsPresenting &&
                 Vector3.ProjectOnPlane(Player.transform.position - firstCardAt, Vector3.up).sqrMagnitude >= 49f)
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

        if (!HasObjective(CanCollected) && AtPickup)
        {
            marker = pickupSign.transform.position;
            action = obra != null ? "Tomar mochila" : "Recoger aerosol";
            return true;
        }

        if (obra == null && HasObjective(WallPainted) && AtExit)
        {
            marker = exitSign.transform.position;
            action = "Ir al taller";
            return true;
        }

        return false;
    }

    void LateUpdate()
    {
        if (obra != null) obra.PracticeNearby = false;
        if (HasObjective(CanCollected)) halo?.Hide();
        else halo?.Around(View, bagBox, body.bounds.center, IsActive);
        if (HasObjective(CanCollected)) { keys?.Dispose(); keys = null; }
        if (keys != null && !keys.Tick(PauseMenuController.GameplayInputBlocked)) keys = obra.TrailCard();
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
        bool cinematic = (backpack != null && revealing) || (presentation != null && presentation.IsPresenting);
        if (interactionCue != null)
        {
            if (!cinematic && TryGetInteraction(out Vector3 marker, out string action))
                interactionCue.Show(view, marker, action);
            else
                interactionCue.Hide(cinematic);
        }
        bool needsPractice = hasCan && (obra == null || !HasObjective(WallPainted));
        if (obra != null)
            obra.PracticeNearby = needsPractice && !cinematic && (position - practiceSign.transform.position).sqrMagnitude <= 144f;
        else if (needsPractice && !Player.IsGraffitiMode() && !cinematic)
            paintCue.ShowNearby(view, position, 12f);
        else
            paintCue.Hide(cinematic);

        if (obra != null && needsPractice && !Player.IsGraffitiMode() && !revealing)
        {
            routeCue.ShowWaypoint(view, body, practiceSign.transform);
            return;
        }

        if (hasCan || aerosolRoute.Length == 0 || (obra != null ? AtPickup : IsNear(sprayCan, 5f)))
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

        routeCue.ShowWaypoint(view, body, aerosolRoute[routeIndex]);
    }

    public bool TryCollect()
    {
        if (!IsActive || !CanInteract || HasObjective(CanCollected) || !AtPickup)
            return false;

        revealing = true;
        if (!SignalObjective(CanCollected))
        {
            revealing = false;
            return false;
        }

        Player.GetComponent<GraffitiPainter>().SetFreePaintColor(new Color32(66, 225, 178, 255));
        if (backpack != null)
        {
            if (presentation != null) presentation.Close();
            StartCoroutine(CollectBackpack());
        }
        else
        {
            if (presentation != null) presentation.ShowPickup();
            StartCoroutine(RevealCan());
        }
        return true;
    }

    public bool TryContinue()
    {
        if (!IsActive || !CanInteract || !HasObjective(WallPainted) || obra == null && !AtExit ||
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
        if (surface == null || System.Array.IndexOf(practiceWalls, surface) < 0) return;
        // Un tag, no una gota: lo mismo que piden los muros de la historia.
        firstTag.Add(Vector3Int.FloorToInt(point.Value / 0.2f));
        if (obra != null) obra.PracticePaint = firstTag.Count / (float)ObraMission.SignCells;
        if (firstTag.Count >= ObraMission.SignCells) SignalObjective(WallPainted);
    }

    void Refresh()
    {
        bool active = IsActive;
        if (!active && presentation != null) presentation.Close();
        bool hasCan = HasObjective(CanCollected);
        bool equipped = hasCan && (backpack == null || !revealing);
        Player.GraffitiAvailable = !active || equipped;
        surfacePrompt.ShowSurfacePrompt = !active;
        signage.SetActive(active);
        pickupSign.SetActive(active && !hasCan);
        practiceSign.SetActive(active && equipped && (obra == null || !HasObjective(WallPainted)));
        exitSign.SetActive(active && HasObjective(WallPainted));
        GameObject prop = backpack != null ? backpack.gameObject : sprayCan.gameObject;
        prop.SetActive(active && (!hasCan || revealing));
        if (backpack != null)
        {
            backpack.enabled = !hasCan;
            if (Player.Backpack != null) Player.Backpack.enabled = !active || equipped;
        }
    }

    // Animate the assembled tools at their pivots, keeping their individual
    // mesh parts together. All offsets use the placed bag's size and facing.
    readonly struct ToolKick
    {
        readonly Transform tool;
        readonly Vector3 rest, offset, axis;
        readonly Quaternion rotation;
        readonly float angle, delay;

        public ToolKick(Transform bag, string name, Vector3 travel, Vector3 spin, float angle, float delay)
        {
            tool = bag.Find(name);
            rest = tool ? tool.localPosition : Vector3.zero;
            rotation = tool ? tool.localRotation : Quaternion.identity;
            offset = bag.InverseTransformVector(travel);
            axis = bag.InverseTransformDirection(spin);
            this.angle = angle;
            this.delay = delay;
        }

        public void Pose(float beat, float strength)
        {
            if (!tool) return;
            float t = beat - delay;
            if (t >= 1.25f)
            {
                tool.SetLocalPositionAndRotation(rest, rotation);
                return;
            }
            float fan = Mathf.SmoothStep(0, 1, (t - .11f) / .22f) - Mathf.SmoothStep(0, 1, (t - .58f) / .45f);
            float bounce = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - 1.03f) / .22f));
            float kick = strength * (fan - .09f * bounce);
            tool.SetLocalPositionAndRotation(rest + offset * kick, Quaternion.AngleAxis(angle * kick, axis) * rotation);
        }
    }

    IEnumerator CollectBackpack()
    {
        const float contact = 0.78f;
        const float stowing = .6f;
        const float duration = contact + ObraFicha.Reading + stowing;
        Transform bag = backpack.transform;
        Vector3 origin = bag.position;
        Vector3 scale = bag.localScale;
        Quaternion rest = bag.rotation;
        Vector3 localCan = sprayCan.localPosition;
        Quaternion localRotation = sprayCan.localRotation;
        bool reduced = PlayerPrefs.GetFloat("FS.Menu.Motion", 1f) < 0.8f;
        float motion = reduced ? .52f : 1f, liquid = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        float spread = reduced ? .78f : 1f;
        float height = backpack.size.z * bag.lossyScale.z;
        Vector3 towardPlayer = Vector3.ProjectOnPlane(body.bounds.center - origin, Vector3.up).normalized;
        if (towardPlayer.sqrMagnitude < .01f) towardPlayer = -bag.up;
        Vector3 tiltAxis = Vector3.Cross(Vector3.up, towardPlayer);
        Vector3 right = -tiltAxis;
        // Hold it up to the lens, in front of the mural that opens on contact.
        float half = ObraHerramienta.Depth * Mathf.Tan(View.fieldOfView * .5f * Mathf.Deg2Rad) * ObraFicha.Fit(View);
        float fit = half * .6f / height;
        Player.SetTeleportTransition(true);
        card = new ObraFicha(View, BackpackItem.Aerosol, "MOCHILA", uso, diferencia, teclas, rotulo, obra.CardFont);
        var roller = new ToolKick(bag, "Modelo Rodillo", (Vector3.up * .26f - right * .28f + towardPlayer * .26f) * height, towardPlayer, 29f, 0f);
        var marker = new ToolKick(bag, "Modelo Plumón", (Vector3.up * .39f + right * .32f) * height, towardPlayer, -42f, .05f);
        var book = new ToolKick(bag, "Modelo Libreta", (Vector3.up * .12f - right * .41f + towardPlayer * .24f) * height, towardPlayer, 19f, .10f);
        // The can pivots at the nozzle. Lift it clear of the floor before tipping it into the pocket.
        Vector3 outward = Vector3.ProjectOnPlane(canPosition - origin, Vector3.up).normalized;
        Vector3 pocket = bag.InverseTransformPoint(canPosition + (Vector3.up * .57f - outward * .11f) * height);
        Vector3 arc = bag.InverseTransformVector((Vector3.up * .87f + outward * .56f) * (height * motion));
        Vector3 spinAxis = bag.InverseTransformDirection(View.transform.forward);
        Vector3 kick = bag.InverseTransformVector((right * .29f + towardPlayer * .21f + Vector3.up * .05f) * height);
        for (float time = 0f; time < duration;)
        {
            bool paused = PauseMenuController.GameplayInputBlocked;
            if (paused)
            {
                inkImpact?.Present(time - contact, true);
                card.Hide();
                yield return null;
                continue;
            }
            if (card.Closing(time - contact)) time = contact + ObraFicha.Reading;
            float windup = Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / .16f));
            float toss = Mathf.Clamp01((time - .12f) / (contact - .12f));
            float swing = Mathf.Sin(toss * Mathf.PI);
            float beat = time - contact;
            float fan = Mathf.SmoothStep(0, 1, (beat - .12f) / .22f) - Mathf.SmoothStep(0, 1, (beat - .82f) / .39f);
            sprayCan.localPosition = Vector3.Lerp(localCan, pocket, toss) + arc * swing + kick * (fan * spread);
            float spin = 14f * windup - 58f * swing + 24f * Mathf.Sin(toss * Mathf.PI * 2) + fan * 32f;
            sprayCan.localRotation = Quaternion.AngleAxis(spin * motion, spinAxis) * localRotation;
            roller.Pose(beat, spread);
            marker.Pose(beat, spread);
            book.Pose(beat, spread);

            // Hang on contact, then open the silhouette and catch the tools.
            float lift = Mathf.SmoothStep(0, 1, (beat + .28f) / .28f);
            float pop = Mathf.SmoothStep(0, 1, (beat - .12f) / .25f);
            float settle = Mathf.SmoothStep(0, 1, (beat - .43f) / .72f);
            float recoil = pop - settle;
            float stow = Mathf.Clamp01((beat - ObraFicha.Reading) / stowing);
            stow *= stow;
            Vector3 raised = View.transform.position + View.transform.rotation * new Vector3((BackpackInkImpact.Focus.x + .06f) * half,
                (BackpackInkImpact.Focus.y - .42f + .08f * recoil * motion) * half, ObraHerramienta.Depth);
            Vector3 shoulder = body.bounds.center + View.transform.right * 0.48f - Vector3.up * 0.38f;
            Vector3 position = Vector3.Lerp(Vector3.Lerp(origin, raised, lift), shoulder, stow);
            float tilt = (-5f * windup + 13f * recoil + 5f * lift - 34f * stow) * motion;
            // Sostenida, la mochila se mece con la pintura que le da vueltas.
            float hover = liquid * settle * (1f - stow);
            float twist = (-10f * lift + 22f * pop - 15f * settle) * motion + 9f * hover * Mathf.Sin(beat * .9f);
            tilt += 2.5f * hover * Mathf.Sin(beat * 1.3f);
            bag.SetPositionAndRotation(position, Quaternion.AngleAxis(twist, Vector3.up) * Quaternion.AngleAxis(tilt, tiltAxis) * rest);
            bag.localScale = scale * ((1f + .15f * lift + .12f * recoil * motion) * Mathf.Lerp(1f, fit, lift) * Mathf.Lerp(1f, .28f, stow));
            if (beat >= 0f && inkImpact == null)
            {
                inkImpact = new BackpackInkImpact(bag, height * fit * 1.15f, towardPlayer, pickupSpray, reduced,
                    BackpackItem.Aerosol, ObraFicha.Reading + .3f);
            }
            inkImpact?.Present(beat, false);
            card.Show(beat, liquid);
            yield return null;
            if (!PauseMenuController.GameplayInputBlocked) time += Time.deltaTime;
        }

        inkImpact?.Release();
        inkImpact = null;
        card.Dispose();
        card = null;
        revealing = false;
        Player.SetTeleportTransition(false);
        Refresh();
        bag.SetPositionAndRotation(origin, rest);
        bag.localScale = scale;
        sprayCan.SetLocalPositionAndRotation(localCan, localRotation);
        if (obra != null)
            for (int tries = 0; tries < 60 && !Player.Backpack.Guide(BackpackItem.Aerosol); tries++) yield return null;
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
        inkImpact?.Release();
        inkImpact = null;
        if (revealing && backpack != null) Player.SetTeleportTransition(false);
        card?.Dispose();
        card = null;
        revealing = false;
        sprayCan.SetPositionAndRotation(canPosition, canRotation);
        sprayCan.localScale = canScale;
        Refresh();
    }
}
