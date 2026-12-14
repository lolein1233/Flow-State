using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(160)]
public sealed class ObraMission : MonoBehaviour
{
    public enum Step { Tutorial, Approach, Stealth, Prime, Climb, Sign, Leave, FreePractice }

    [SerializeField] FPSController player;
    [SerializeField] Camera view;
    [SerializeField] Transform start;
    [SerializeField] Transform[] approach;
    [SerializeField] Transform[] infiltration;
    [SerializeField] StealthPatrol[] workers;
    [SerializeField] Collider[] primerWalls;
    [SerializeField] Transform[] primerMarkers;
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
    bool usingLadder;
    bool atGroundAfterSign;
    GraffitiRaycastUI aim;
    MissionSticker sticker;
    string enterHint, rollerHint, signHint, colorHint;
    string[][] primerLabels;
    readonly string[] signLabels = new string[SignCells + 1];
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
            signLabels[i] = $"Firma el cartel   /   {i*100/SignCells}%";
        recovery = start;
        fallPeak = player.transform.position.y;
    }

    void OnEnable() => GraffitiSurfaceCanvas.StampApplied += OnStamp;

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
        GraffitiSurfaceCanvas.StampApplied -= OnStamp;
        if (aim && aim.ConstructionAim)
        {
            aim.ConstructionAim = false;
            aim.ShowSurfacePrompt = true;
        }
        if (hud) hud.alpha = 0;
        if (wayfinder) wayfinder.Hide(true);
    }

    internal void BeginApproach(Transform exit)
    {
        if (CurrentStep != Step.Tutorial) return;
        recovery = exit;
        ChangeStep(Step.Approach);
    }

    void Update()
    {
        if (PauseMenuController.GameplayInputBlocked || GraffitiBackpack.InputBlocked || quick.BookOpen) return;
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
                if (player.IsClimbing() && PlanarDistance(ladder) < 4.5f) usingLadder = true;
                if (usingLadder && body.isGrounded && Near(landing, 4f))
                {
                    recovery = landing;
                    ChangeStep(Step.Sign);
                }
                break;
            case Step.Sign:
                if (signCoverage.Count >= SignCells || HasFinishedPiece(billboard)) ChangeStep(Step.Leave);
                break;
            case Step.Leave:
                if (!player.IsGraffitiMode()) LeaveSite();
                break;
        }
    }

    void LateUpdate()
    {
        bool blocked = (CurrentStep == Step.Tutorial && !PracticeNearby) || PauseMenuController.GameplayInputBlocked ||
            GraffitiBackpack.InputBlocked || quick.BookOpen;
        hud.alpha = blocked ? 0f : 1f;
        Transform marker = blocked || player.IsGraffitiMode() || player.IsListening || CurrentStep == Step.Tutorial
            ? null : CurrentMarker();
        if (marker == null || sticker.PointOffscreen(view, marker.position))
            wayfinder.Hide(true);
        else
            wayfinder.ShowWaypoint(view, marker);
        if (marker == null) sticker.HidePointer();
        if (!blocked) ShowObjective();
    }

    void OnStamp(GraffitiSurfaceCanvas canvas, Vector3? point)
    {
        Transform surface = canvas.transform.parent;
        if (CurrentStep == Step.Sign && signCoverage.Count < SignCells &&
            surface == billboard.transform && point.HasValue)
            AddCell(signCoverage, point.Value, 0.20f);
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
        if (atGroundAfterSign && Follow(returnRoute, 6f))
        {
            recovery = returnRoute[returnRoute.Length - 1];
            ChangeStep(Step.FreePractice);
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
        if (height < start.position.y - 9f || (body.isGrounded && fallPeak - height > MajorFall))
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
        if (CurrentStep == Step.Approach)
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
            case Step.Climb: return usingLadder ? landing : ladder;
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
                sticker.Show(title, "Entra a la obra", "Sigue las flechas");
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
                    painting && hit != wall ? "[ESC]   Busca la flecha" :
                    hit != wall ? "Apunta a la franja" :
                    !painting ? enterHint :
                    !aim.CanPaint() ? "Acércate al muro" : "Clic + arrastra arriba";
                sticker.Show("PASA EL RODILLO", primerLabels[wall][primerCoverage[wall].Count], hint);
                break;
            case Step.Climb:
                sticker.Show(title, "Sube por el andamio", usingLadder ? "[W]   Trepa" : "[ESPACIO]   Agárrate");
                break;
            case Step.Sign:
                sticker.Show("EN LO ALTO", signLabels[signCoverage.Count],
                    player.Backpack.Equipped == BackpackItem.Rodillo ? signHint :
                    aim.GetHit().collider != billboard ? "Apunta al cartel" :
                    !painting ? enterHint : !aim.CanPaint() ? "Acércate al cartel" : "Mantén clic y pinta");
                break;
            case Step.Leave:
                sticker.Show("MARCA LISTA", atGroundAfterSign ? "Vuelve al pasaje" : "Baja por el andamio",
                    painting ? "[ESC]   Guarda la lata" : atGroundAfterSign ? "Sigue las flechas" : "[E]   En el descansillo");
                break;
            default:
                sticker.Show("PRÁCTICA LIBRE", "Pinta a tu ritmo", enterHint);
                break;
        }
    }
}
