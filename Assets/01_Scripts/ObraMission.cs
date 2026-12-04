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
    string lastTitle;
    string lastObjective;

    public Step CurrentStep { get; private set; }
    internal FPSController Player => player;
    internal Camera View => view;

    void Awake()
    {
        body = player.GetComponent<CharacterController>();
        quick = player.GetComponent<GraffitiQuickPainter>();
        primerCoverage = new HashSet<Vector3Int>[primerWalls.Length];
        for (int i = 0; i < primerCoverage.Length; i++)
            primerCoverage[i] = new HashSet<Vector3Int>();
        recovery = start;
        fallPeak = player.transform.position.y;
    }

    void OnEnable() => GraffitiSurfaceCanvas.StampApplied += OnStamp;

    void OnDisable() => GraffitiSurfaceCanvas.StampApplied -= OnStamp;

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
                if (Follow(approach, 5f))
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
        bool blocked = CurrentStep == Step.Tutorial || PauseMenuController.GameplayInputBlocked ||
            GraffitiBackpack.InputBlocked || quick.BookOpen;
        hud.alpha = blocked ? 0f : 1f;
        if (blocked || player.IsGraffitiMode() || player.IsListening)
            wayfinder.Hide(true);
        else if (CurrentMarker() is Transform marker)
            wayfinder.ShowWaypoint(view, marker);
        else
            wayfinder.Hide();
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
    }

    Transform CurrentMarker()
    {
        switch (CurrentStep)
        {
            case Step.Approach: return approach[routeIndex];
            case Step.Stealth: return infiltration[routeIndex];
            case Step.Prime:
                int wall = UnprimedWall();
                return wall >= 0 ? primerMarkers[wall] : ladder;
            case Step.Climb: return usingLadder ? landing : ladder;
            case Step.Sign: return billboardMarker;
            case Step.Leave: return atGroundAfterSign ? returnRoute[routeIndex] : landing;
            default: return null;
        }
    }

    void ShowObjective()
    {
        string title = "01  /  PRIMERA MARCA";
        string paintMode = player.graffitiModeKey.ToString().ToUpperInvariant();
        string message;
        switch (CurrentStep)
        {
            case Step.Approach: message = "Sigue a pie hasta la entrada de la obra"; break;
            case Step.Stealth:
                message = !heardSteps ? "Acércate por la cobertura · [CTRL] Agáchate\nMantén [X] hasta oír las pisadas"
                    : WorkerIsAlerted() ? "Te han notado. Quédate tras la cobertura."
                    : "Cruza agachado hasta el otro lado de la maquinaria";
                break;
            case Step.Prime:
                int wall = UnprimedWall();
                message = wall < 0 ? "[ESC] Sal del modo graffiti para seguir"
                    : $"Cubre una franja del muro {wall + 1}/{primerWalls.Length}\n" +
                      $"[I] Rodillo · [{paintMode}] Graffiti · Arrastra con clic";
                break;
            case Step.Climb: message = "Sube por el andamio · [ESPACIO] Agárrate · [W] Trepa"; break;
            case Step.Sign: message = $"Firma el cartel · [I] Elige lata o plumón · [{paintMode}] Graffiti"; break;
            case Step.Leave:
                title = "PRIMERA MARCA  /  COMPLETADA";
                if (player.IsGraffitiMode()) message = "[ESC] Guarda la herramienta";
                else if (atGroundAfterSign) message = "Sal por la entrada y sigue a la zona de práctica";
                else message = "[E] Baja por el andamio desde el descansillo";
                break;
            default:
                title = "ZONA DE PRÁCTICA";
                message = "Prueba el movimiento y pinta a tu ritmo";
                break;
        }
        if (lastTitle != title) heading.text = lastTitle = title;
        if (lastObjective != message) objective.text = lastObjective = message;
    }

}
