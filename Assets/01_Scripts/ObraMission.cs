using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(160)]
public sealed partial class ObraMission : MonoBehaviour
{
    public enum Step { Tutorial, Approach, Stealth, Prime, Climb, Sign, Leave, Explore, FreePractice, Escape, Lookout, Court }

    [SerializeField] FPSController player;
    [SerializeField] Camera view;
    [SerializeField] Transform start;
    [SerializeField] Transform[] approach;
    [SerializeField] Transform[] infiltration;
    [SerializeField] StealthPatrol[] workers;
    [SerializeField] Collider[] primerWalls;
    [SerializeField] Transform[] primerMarkers;
    [System.Serializable]
    struct Passage
    {
        public Transform target;
        public bool checkpoint;
        public string instruction;
        public BoxCollider grip;
        public BoxCollider platform;
    }

    [SerializeField] Passage[] interior;
    [SerializeField] bool usarAndamiosInteriores;
    [SerializeField] ObraBarrio barrio;
    [SerializeField] Transform[] district;
    [SerializeField] Transform notice;
    [SerializeField] AudioClip sprayCut;
    [SerializeField] Transform ladder;
    [SerializeField] Transform landing;
    [SerializeField] Collider billboard;
    [SerializeField] Transform billboardMarker;
    [SerializeField] Transform[] returnRoute;
    [SerializeField] CanvasGroup hud;
    [SerializeField] TMP_Text heading;
    [SerializeField] TMP_Text objective;
    [SerializeField] CiudadNuevaWorldCue wayfinder;
    [SerializeField] Sprite maikolCan;
    [SerializeField] Texture2D notebookAtlas;

    const int PrimerCells = 5;
    const int SignCells = 7;
    const float MajorFall = 7f;

    readonly HashSet<Vector3Int> signCoverage = new HashSet<Vector3Int>();
    HashSet<Vector3Int>[] primerCoverage;
    CharacterController body;
    GraffitiQuickPainter quick;
    Transform recovery;
    int routeIndex;
    float fallPeak;
    bool heardSteps;
    ObraSequence sequence;
    Bounds paintBounds;
    bool billboardComplete;
    bool hasPaint;
    bool atGroundAfterSign;
    GraffitiRaycastUI aim;
    MissionSticker sticker;
    string enterHint, rollerHint, signHint, colorHint;
    string[][] primerLabels;
    readonly string[] signLabels = new string[SignCells + 1];
    readonly string[] wallLabels = new string[SignCells + 1];
    internal bool PracticeNearby { get; set; }

    public Step CurrentStep { get; private set; }
    internal FPSController Player => player;
    internal Camera View => view;

    void Awake()
    {
        body = player.GetComponent<CharacterController>();
        quick = player.GetComponent<GraffitiQuickPainter>();
        aim = player.GetComponent<GraffitiRaycastUI>();
        sticker = new MissionSticker(heading, objective, maikolCan, notebookAtlas, view);
        sequence = new ObraSequence(player, view, objective.font, notice, sprayCut);
        primerCoverage = new HashSet<Vector3Int>[primerWalls.Length];
        primerLabels = new string[primerWalls.Length][];
        for (int i = 0; i < primerCoverage.Length; i++)
        {
            primerCoverage[i] = new HashSet<Vector3Int>();
            primerLabels[i] = new string[PrimerCells+1];
            for (int j = 0; j <= PrimerCells; j++)
                primerLabels[i][j] = $"Muro {i+1} de {primerWalls.Length}   /   {j*100/PrimerCells}%";
        }
        for (int i = 0; i <= SignCells; i++)
        {
            signLabels[i] = $"Pinta el cartel   /   {i*100/SignCells}%";
            wallLabels[i] = $"Pinta el muro   /   {i*100/SignCells}%";
        }
        recovery = start;
        fallPeak = player.transform.position.y;
    }

    void OnEnable()
    {
        GraffitiSurfaceCanvas.StampApplied += OnStamp;
        PrepareSite();
    }

    void Start()
    {
        var open = player.Backpack.OpenKey.ToString().ToUpperInvariant();
        string key = player.graffitiModeKey.ToString().ToUpperInvariant();
        enterHint = $"[{key}]   Modo graffiti";
        colorHint = $"[{key}]   Cambia el color";
        rollerHint = $"[{open}]   Elige el rodillo";
        signHint = $"[{open}]   Lata o plumón";
    }

    void OnDisable()
    {
        sequence?.Stop();
        morning?.Dispose(); morning = null;
        CloseSite();
        chase?.Reset();
        GraffitiSurfaceCanvas.StampApplied -= OnStamp;
        if (aim && aim.ConstructionAim)
        {
            aim.ConstructionAim = false;
            aim.ShowSurfacePrompt = true;
        }
        if (hud) hud.alpha = 0;
        if (wayfinder) wayfinder.Hide(true);
    }

    void OnDestroy()
    {
        ascent?.Dispose();
        sequence?.Dispose();
        chase?.Dispose();
    }

    internal void BeginApproach(Transform exit)
    {
        if (CurrentStep != Step.Tutorial) return;
        recovery = exit;
        ChangeStep(Step.Approach);
    }

    void Update()
    {
        if (sequence.Playing || PauseMenuController.GameplayInputBlocked || GraffitiBackpack.InputBlocked || quick.BookOpen) return;
        RecoverAfterFall();
        switch (CurrentStep)
        {
            case Step.Approach:
                if (Follow(approach, 7f))
                {
                    recovery = approach[approach.Length - 1];
                    ChangeStep(Step.Stealth);
                }
                break;
            case Step.Stealth:
                if (player.IsListening && WorkerIsAudible()) heardSteps = true;
                if (heardSteps && Follow(infiltration, 3.2f) && player.IsCrouched && !WorkerIsAlerted())
                {
                    recovery = infiltration[infiltration.Length - 1];
                    ChangeStep(Step.Prime);
                }
                break;
            case Step.Prime:
                if (UnprimedWall() < 0 && !player.IsGraffitiMode()) ChangeStep(Step.Climb);
                break;
            case Step.Climb:
                if (!ScanBuilding()) ClimbRoute();
                break;
            case Step.Sign:
                if (HasFinishedPiece(billboard) && quick.CurrentPiece != lastPiece)
                {
                    var piece = lastPiece = quick.CurrentPiece;
                    var span = piece.transform.right * piece.Size.x + Vector3.up * piece.Size.y;
                    RecordPaint(piece.transform.position - span * .5f);
                    RecordPaint(piece.transform.position + span * .5f);
                    billboardComplete = true;
                }
                if (hasPaint || (quick.CurrentPiece && quick.CurrentPiece.Surface==billboard)) PaintMorning();
                // Let the writer finish the piece, including strokes after 100%.
                if (billboardComplete && !player.IsGraffitiMode() && body.isGrounded)
                {
                    // The press camera shoots now, before the normal LateUpdate HUD cleanup.
                    wayfinder.Hide(true);
                    FinishSign();
                    sequence.Begin(false, paintBounds, billboard, district[district.Length - 1].position);
                }
                break;
            case Step.Explore:
                if (!player.IsGraffitiMode() && body.isGrounded && Follow(district, 8f))
                {
                    recovery = district[district.Length - 1];
                    chase ??= new ObraDistrict(barrio);
                    sequence.Begin(true, paintBounds, billboard, recovery.position);
                }
                break;
            case Step.Leave:
                if (!player.IsGraffitiMode()) LeaveSite();
                break;
            case Step.Lookout:
            case Step.Court:
                VisitBlock();
                break;
            case Step.Escape:
                Escape();
                break;
        }
    }

    void LateUpdate()
    {
        DirectEmotion();
        sequence.Skate();
        if (sequence.Playing)
        {
            if (morning!=null && !PauseMenuController.GameplayInputBlocked) PaintMorning();
            hud.alpha = 0f;
            wayfinder.Hide(true);
            if (sequence.Advance())
            {
                chase?.Reset();
                AfterFilm();
            }
            else if (sequence.ShowSweep)
                chase.Reveal(sequence.SweepTime,player.transform.position);
            return;
        }
        bool blocked = (CurrentStep == Step.Tutorial && !PracticeNearby) || PauseMenuController.GameplayInputBlocked ||
            GraffitiBackpack.InputBlocked || quick.BookOpen;
        hud.alpha = blocked ? 0f : 1f;
        Transform marker = blocked || player.IsGraffitiMode() || player.IsListening || CurrentStep == Step.Tutorial
            ? null : CurrentMarker();
        var point = marker ? marker.position : Vector3.zero;
        float size = 1f;
        if (marker && CurrentStep == Step.Climb && usarAndamiosInteriores)
        {
            // Aim for the front edge of each deck, leaving the landing trigger inside it.
            var grip = interior[routeIndex].grip;
            if (grip && marker == interior[routeIndex].target)
            {
                var lip = grip.bounds.center - marker.forward * .66f;
                point = new Vector3(lip.x, point.y + .08f, lip.z);
                size = 1.42f;
            }
            else point.y += .35f;
        }
        if (marker) wayfinder.ShowWaypoint(view, body, marker, point, size);
        else wayfinder.Hide(true);
        if (!blocked) ShowObjective();
    }

    void OnStamp(GraffitiSurfaceCanvas canvas, Vector3? point)
    {
        Transform surface = canvas.transform.parent;
        if (AtMural && surface == TargetWall.transform && point.HasValue && !marked)
        {
            AddCell(districtInk, point.Value, .2f);
            marked = districtInk.Count >= SignCells;
        }
        if (CurrentStep == Step.Sign && surface == billboard.transform && point.HasValue)
        {
            RecordPaint(point.Value);
            AddCell(signCoverage, point.Value, 0.20f);
            billboardComplete |= signCoverage.Count >= SignCells;
        }
        if (CurrentStep != Step.Prime || point.HasValue) return;

        var stamp = canvas.GetLocalStamp(canvas.GetStampCount() - 1);
        if (stamp.spray.x != GraffitiContactPainter.PrimerStampMode) return;
        for (int i = 0; i < primerWalls.Length; i++)
        {
            if (surface != primerWalls[i].transform || primerCoverage[i].Count >= PrimerCells) continue;
            Vector3 center = canvas.transform.TransformPoint((stamp.bottomLeft + stamp.topRight) * 0.5f);
            AddCell(primerCoverage[i], center, 0.28f);
        }
    }

    static void AddCell(HashSet<Vector3Int> cells, Vector3 position, float size) =>
        cells.Add(Vector3Int.FloorToInt(position / size));

    bool HasFinishedPiece(Collider surface) =>
        quick.CurrentPiece != null && quick.CurrentPiece.Surface == surface && quick.CurrentPiece.IsComplete;

    int UnprimedWall()
    {
        for (int i = 0; i < primerCoverage.Length; i++)
            if (primerCoverage[i].Count < PrimerCells) return i;
        return -1;
    }

    bool WorkerIsAudible()
    {
        foreach (var worker in workers)
            if (worker.HasListeningEcho) return true;
        return false;
    }

    bool WorkerIsAlerted()
    {
        foreach (var worker in workers)
            if (worker.IsAlerted) return true;
        return false;
    }

    void RecordPaint(Vector3 point)
    {
        if (hasPaint) paintBounds.Encapsulate(point);
        else paintBounds = new Bounds(point, Vector3.zero);
        hasPaint = true;
    }

    void TraverseInterior()
    {
        if (!body.isGrounded || player.IsClimbing() || player.IsParkouring()) return;
        // Falling back to a lower plank should put the arrow back on the next reachable lip.
        while (routeIndex > 0 && interior[routeIndex-1].grip &&
            body.bounds.min.y < interior[routeIndex-1].target.position.y-.9f)
            routeIndex--;
        // Corners only guide. Each floor, the roof and the lower deck are mandatory.
        int gate = routeIndex;
        while (gate < interior.Length - 1 && !interior[gate].checkpoint) gate++;
        for (int i = gate; i >= routeIndex; i--)
        {
            Passage stop = interior[i];
            // Keep the pointer at the foot of the handholds until the player is in reach.
            if (stop.platform)
            {
                Vector3 foot = body.bounds.center;
                foot.y = body.bounds.min.y;
                if ((stop.platform.ClosestPoint(foot)-foot).sqrMagnitude > .26f) continue;
            }
            else
            {
                float radius = i == interior.Length - 2 ? .8f : stop.checkpoint ? 4.6f :
                    usarAndamiosInteriores && stop.target.position.y > 70 ? .65f :
                    usarAndamiosInteriores && stop.target.position.y > 54 ? 1.22f : 2.4f;
                if (!Near(stop.target, radius)) continue;
            }
            if (stop.checkpoint)
            {
                if (Mathf.Abs(body.bounds.min.y - stop.target.position.y) > .85f) continue;
                recovery = stop.target;
            }
            routeIndex = i + 1;
            if (routeIndex == interior.Length) ChangeStep(Step.Sign);
            return;
        }
    }

    const int FirstMural = 3, Kiosk = 6, Gallery = 9, SecondMural = 10;
    ObraDistrict chase;
    float escapedAt = float.NegativeInfinity;
    readonly HashSet<Vector3Int> districtInk = new();
    bool marked;
    bool AtMural => CurrentStep == Step.Escape && (routeIndex == FirstMural || routeIndex == SecondMural);
    Collider TargetWall => chase.walls[routeIndex == FirstMural ? 0 : 1];

    void NextBlock()
    {
        routeIndex++;
        marked = false;
        districtInk.Clear();
        if (routeIndex == chase.route.Length)
        {
            chase.Reset();
            ReachLookout();
            return;
        }
        aim.ConstructionAim = AtMural;
        aim.ShowSurfacePrompt = !AtMural;
    }

    void Escape()
    {
        if (routeIndex > Kiosk && routeIndex <= SecondMural && body.isGrounded &&
            !player.IsClimbing() && !player.IsParkouring() && body.bounds.min.y < 39)
        {
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            chase.Reset();
            ResetToCheckpoint();
            return;
        }
        if (AtMural)
        {
            marked |= HasFinishedPiece(TargetWall);
            if (marked && !player.IsGraffitiMode() && body.isGrounded)
            {
                Reward(routeIndex == FirstMural ? "afiche" : "galeria",3,2);
                recovery = chase.route[routeIndex == FirstMural ? 2 : Gallery];
                NextBlock();
            }
            return;
        }

        int next = chase.Detour(player.transform.position,routeIndex);
        if (next != routeIndex)
        {
            routeIndex = next;
            recovery = chase.route[next-1];
        }
        bool caught = chase.Sweep(player.transform.position,routeIndex,Time.deltaTime);
        spotted |= chase.Exposure > .35f;
        if (!body.isGrounded || player.IsParkouring() || player.IsClimbing()) return;
        if (caught)
        {
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            chase.Reset(true);
            ResetToCheckpoint();
            return;
        }
        if (player.IsGraffitiMode()) return;
        var stop = chase.route[routeIndex];
        if (routeIndex >= Kiosk && routeIndex <= Gallery)
        {
            // Allow a running landing anywhere across the width, but never underneath a deck.
            var foot = stop.InverseTransformPoint(player.transform.position);
            if (Mathf.Abs(body.bounds.min.y-stop.position.y) > .76f ||
                Mathf.Abs(foot.x) > 2.96f ||
                foot.z < -(routeIndex == Kiosk ? 3.32f : 3.24f) || foot.z > 7f) return;
        }
        else if (!Near(stop,routeIndex == Kiosk-1 ? 2.85f : 5.5f)) return;
        recovery = stop;
        NextBlock();
        if (AtMural) chase.Reset();
    }

    void ShowEscape(bool painting)
    {
        if (AtMural)
        {
            sticker.Show(routeIndex == FirstMural ? "TAPA SU AFICHE" : "02 / LA GALERÍA",
                marked ? "Muro listo" : wallLabels[districtInk.Count],
                marked ? "[ESC]   Guarda la lata" :
                player.Backpack.Equipped == BackpackItem.Rodillo ? signHint :
                aim.GetHit().collider != TargetWall ? "Apunta al muro claro" :
                !painting ? enterHint : !aim.CanPaint() ? "Acércate al muro" : "Mantén clic y pinta");
            return;
        }
        if (chase.Caught)
            sticker.Show("TE PILLARON","Espera el barrido","Cruza cuando pase");
        else if (chase.Hint != null && !chase.Seen)
            sticker.Show("A LA FUGA",chase.Hint,chase.route[routeIndex].name);
        else if (chase.Seen)
            sticker.Show("CIUDAD CLARA","¡Sal del foco!",chase.Exposure > .6f ? "¡Corre!" : "Busca sombra");
        else if (routeIndex <= 2)
            sticker.Show("A LA FUGA",chase.route[routeIndex].name,routeIndex == 1 ? "[ESPACIO]   Salta" : "Esquiva la luz");
        else if (routeIndex < Kiosk)
            sticker.Show("AL QUIOSCO",chase.route[routeIndex].name,routeIndex == 4 ? "Vuelve por el pasaje" : "Mira la escala");
        else if (routeIndex == Kiosk)
            sticker.Show("AL QUIOSCO","Trepa por la escala",player.IsClimbing() ? "Mantén [W]" : "[W] + [ESPACIO]");
        else if (routeIndex <= Gallery)
            sticker.Show("POR ARRIBA","Salta a la siguiente","[SHIFT] + [ESPACIO]");
        else
            sticker.Show("PIÉRDELOS",chase.route[routeIndex].name,"Esquiva el foco");
    }

    void LeaveSite()
    {
        if (!atGroundAfterSign && Near(landing, 3.2f) && Input.GetKeyDown(KeyCode.E))
        {
            recovery = ladder;
            ResetToCheckpoint();
        }
        if (!atGroundAfterSign && player.transform.position.y < ladder.position.y + 4f)
        {
            atGroundAfterSign = true;
            recovery = ladder;
        }
        if (atGroundAfterSign && (Follow(returnRoute, 6f) || Near(district[0], 10f) ||
            Near(district[district.Length - 1], 10f)))
        {
            recovery = returnRoute[returnRoute.Length - 1];
            ChangeStep(Step.Explore);
        }
    }

    void RecoverAfterFall()
    {
        if (player.IsClimbing() || player.IsParkouring())
        {
            fallPeak = player.transform.position.y;
            return;
        }
        float height = player.transform.position.y;
        fallPeak = Mathf.Max(fallPeak, height);
        // A running jump off the last awning adds the jump arc to the intended 6.7 m drop.
        bool galleryExit = CurrentStep == Step.Escape && routeIndex == SecondMural + 1;
        float limit = galleryExit ? MajorFall + player.jumpHeight + .5f : MajorFall;
        if (height < start.position.y - 9f || (body.isGrounded && fallPeak - height > limit))
        {
            ResetToCheckpoint();
            return;
        }
        if (body.isGrounded) fallPeak = height;
    }

    void ResetToCheckpoint()
    {
        if (player.TryTeleportToGround(recovery))
            fallPeak = player.transform.position.y;
    }

    bool Follow(Transform[] route, float radius)
    {
        // Guide points in the street aren't mandatory gates. A player cutting
        // the corner at the entrance should never be sent back up the block.
        if (CurrentStep == Step.Approach || CurrentStep == Step.Explore || CurrentStep == Step.Leave)
            for (int i = route.Length - 1; i > routeIndex; i--)
                if (Near(route[i], radius)) { routeIndex = i; break; }
        if (!Near(route[routeIndex], radius)) return false;
        if (routeIndex == route.Length - 1) return true;
        routeIndex++;
        return false;
    }

    bool Near(Transform point, float radius) =>
        Mathf.Abs(player.transform.position.y - point.position.y) < 3.5f && PlanarDistance(point) < radius;

    float PlanarDistance(Transform point) =>
        Vector3.ProjectOnPlane(player.transform.position - point.position, Vector3.up).magnitude;

    void ChangeStep(Step next)
    {
        if (CurrentStep == Step.Climb) ResetWatch();
        CurrentStep = next;
        routeIndex = 0;
        aim.ConstructionAim = next == Step.Prime || next == Step.Sign;
        aim.ShowSurfacePrompt = !aim.ConstructionAim;
    }

    Transform CurrentMarker()
    {
        switch (CurrentStep)
        {
            case Step.Approach: return approach[routeIndex];
            case Step.Stealth: return infiltration[routeIndex];
            case Step.Prime:
                int wall = UnprimedWall();
                return wall >= 0 ? primerMarkers[wall] : null;
            case Step.Climb:
                if (ascent?.Marker) return ascent.Marker;
                if (routeIndex == interior.Length - 1 && !player.IsClimbing() && !player.IsParkouring() &&
                    !Near(interior[routeIndex - 1].target, 1.6f))
                    return interior[routeIndex - 1].target;
                return interior[routeIndex].target;
            case Step.Lookout: return onRoof ? lookout : stairs;
            case Step.Court: return onRoof ? lookout : court;
            case Step.Explore: return district[routeIndex];
            case Step.Escape: return chase.route[routeIndex];
            case Step.Sign: return billboardMarker;
            case Step.Leave: return atGroundAfterSign ? returnRoute[routeIndex] : landing;
            default: return null;
        }
    }

    void ShowObjective()
    {
        const string title = "01 / PRIMERA MARCA";
        bool painting = player.IsGraffitiMode();
        switch (CurrentStep)
        {
            case Step.Tutorial:
                if (player.Backpack.Equipped == BackpackItem.Rodillo)
                    sticker.Show("TU PRIMER TAG", "Elige una herramienta", signHint);
                else if (painting)
                    sticker.Show("TU PRIMER TAG", aim.CanPaint() ? "Mantén clic para pintar" :
                        aim.CanDetectGraffitiSurface() ? "Acércate al muro" : "Apunta al muro de práctica", colorHint);
                else
                    sticker.Show("TU PRIMER TAG", "Apunta al muro de práctica", enterHint);
                break;
            case Step.Approach:
                sticker.Show(title, "Entra a la obra", "Sigue el rastro de pintura");
                break;
            case Step.Stealth:
                if (!player.IsCrouched)
                    sticker.Show(title, "Pasa sin que te vean", "[CTRL]   Agáchate");
                else if (!heardSteps)
                    sticker.Show(title, "Escucha a los obreros", "Mantén [X] cerca");
                else if (WorkerIsAlerted())
                    sticker.Show(title, "Te están buscando", "Busca cobertura");
                else
                    sticker.Show(title, "Rodea la maquinaria", "Avanza agachado");
                break;
            case Step.Prime:
                int wall = UnprimedWall();
                if (wall < 0)
                {
                    sticker.Show(title, "Muros listos", "[ESC]   Guarda el rodillo");
                    break;
                }
                int hit = System.Array.IndexOf(primerWalls, aim.GetHit().collider);
                if (hit >= 0 && primerCoverage[hit].Count < PrimerCells) wall = hit;
                bool roller = player.Backpack.Equipped == BackpackItem.Rodillo;
                string hint = !roller ? rollerHint :
                    painting && hit != wall ? "[ESC]   Busca el rastro" :
                    hit != wall ? "Apunta a la franja" :
                    !painting ? enterHint :
                    !aim.CanPaint() ? "Acércate al muro" : "Clic + arrastra arriba";
                sticker.Show("PASA EL RODILLO", primerLabels[wall][primerCoverage[wall].Count], hint);
                break;
            case Step.Climb:
                if (reprieve > 2.4f)
                {
                    sticker.Show("TE VIERON","Vuelve a intentarlo","Espera a que pase el foco");
                    break;
                }
                if (exposure > .05f)
                {
                    sticker.Show("CIUDAD CLARA",exposure > .6f ? "¡Te siguen!" : "Sal del foco","Cúbrete tras un muro");
                    break;
                }
                Passage passage = interior[routeIndex];
                if (passage.grip)
                    sticker.Show(passage.target.name,passage.instruction,
                        player.IsClimbing() ? "Mantén [W]" : "[W] + [ESPACIO]");
                else if (ascent?.Hint != null)
                    sticker.Show("AL CARTEL",ascent.Hint,body.bounds.min.y < 37 ? "[1]   Volver al interior" : "Sigue los peldaños");
                else if (!usarAndamiosInteriores && routeIndex == 0 && ascent?.Choosing != false && !player.IsClimbing())
                    sticker.Show("ELIGE SUBIDA","[1] Interior   [2] Andamios","[3] Grúa   /   Más respeto");
                else if (player.IsClimbing())
                    sticker.Show("AL CARTEL", "Trepa hasta la pasarela", "Mantén [W]");
                else if (routeIndex == interior.Length - 1)
                    sticker.Show("AL CARTEL", "Mira el borde amarillo", passage.target.name);
                else
                    sticker.Show(passage.target.position.y > 70 ? "AZOTEA" : "POR DENTRO",
                        passage.instruction, passage.target.name);
                break;
            case Step.Explore:
                sticker.Show("OTRA CUADRA", "Explora el bloque ocre", "Busca la fachada");
                break;
            case Step.Sign:
                if (billboardComplete)
                {
                    sticker.Show(dawn >= 1 ? "TE VIERON" : "PIEZA LISTA", dawn >= .7f ? "Viene la muni" : "Más tinta, más fama", painting ? "[ESC]   Termina" : "Pisa la pasarela");
                    break;
                }
                sticker.Show("EN LO ALTO", signLabels[Mathf.Min(signCoverage.Count,SignCells)],
                    player.Backpack.Equipped == BackpackItem.Rodillo ? signHint :
                    aim.GetHit().collider != billboard ? "Apunta al cartel" :
                    !painting ? enterHint : !aim.CanPaint() ? "Acércate al cartel" : "Mantén clic y pinta");
                break;
            case Step.Leave:
                sticker.Show("MARCA LISTA", atGroundAfterSign ? "Sal de la obra" : "Baja de la azotea",
                    painting ? "[ESC]   Guarda la lata" : atGroundAfterSign ? "Sigue el rastro" :
                    Near(landing, 3.2f) ? "[E]   Baja al patio" : "Vuelve al agarre");
                break;
            case Step.Lookout:
                sticker.Show("LOS PERDISTE",onRoof ? "Mira la obra" : "Sube al mirador",Near(onRoof ? lookout : stairs,4) ? "[E]   Mira desde arriba" : barrio.acceso ? "Busca la escalera" : "Sigue el rastro");
                break;
            case Step.Court:
                sticker.Show("LA CREW",onRoof ? "Baja a la cancha" : "Habla con la crew",
                    onRoof ? "[E]   Baja por la escala" : Near(court,5) ? "[E]   Conversa" : "Sigue la música");
                break;
            case Step.Escape:
                ShowEscape(painting);
                break;
            default:
                if (Time.time - escapedAt < 4f)
                    sticker.Show("PRIMERA MARCA", "Radio Sur a las 20 h", "Pasaje La Radio 94");
                else
                    sticker.Show("PRÁCTICA LIBRE", "Pinta a tu ritmo", enterHint);
                break;
        }
    }
}
