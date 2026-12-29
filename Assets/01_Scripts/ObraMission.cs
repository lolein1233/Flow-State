using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(160)]
public sealed partial class ObraMission : MonoBehaviour
{
    public enum Step { Tutorial, Approach, Stealth, Prime, Climb, Sign, Leave, Explore, FreePractice, Escape, Court, Evade, Car, Alley, Ledge, Roof }

    [SerializeField] FPSController player;
    [SerializeField] Camera view;
    [SerializeField] Transform start;
    [SerializeField] Transform[] approach;
    [SerializeField] Transform[] infiltration;
    [SerializeField] StealthPatrol[] workers;
    [Tooltip("Quién hace cada papel que no está puesto en la escena: guardias, el grafitero que detienen y la brigada que tapa el mural.")]
    [SerializeField] ObraSequence.Reparto reparto;
    [Tooltip("Los guardias sólo ven y oyen al jugador dentro de esta caja: desde el portón hacia adentro.")]
    [SerializeField] Bounds zonaVigilada;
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
    [SerializeField] Transform ladder;
    [SerializeField] Collider billboard;
    [SerializeField] Transform billboardMarker;
    [SerializeField] Transform[] returnRoute;
    [SerializeField] CanvasGroup hud;
    [SerializeField] TMP_Text heading;
    [SerializeField] TMP_Text objective;
    [Tooltip("Letra del cartel de objetivo: una para el título y otra para lo que hay que hacer.")]
    [SerializeField] TMP_FontAsset letraTitulos, letraContenido;
    [Tooltip("Letra de los textos y teclas de las fichas de la mochila, los lápices y el rodillo.")]
    [SerializeField] TMP_FontAsset letraFichas;
    [Tooltip("Letra del título de las tarjetas de teclas: movimiento y sigilo.")]
    [SerializeField] TMP_FontAsset letraRotulos;
    [SerializeField] CiudadNuevaWorldCue wayfinder;
    [SerializeField] Sprite maikolCan;
    [SerializeField] Texture2D notebookAtlas;

    const int PrimerCells = 5;
    // Cuánta pintura pide un muro para contar, en manchas de 20 cm: los de la historia y el tutorial, y los secundarios.
    internal const int SignCells = 49;
    const int FreeCells = 37;
    // Lo mismo para una pieza de la libreta, en veces lo que pide una suelta.
    const float SignPaint = 2.5f, FreePaint = 2;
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
    string enterHint, rollerHint, signHint, notebookHint;
    string[][] primerLabels;
    readonly string[] wallLabels = new string[101];
    internal bool PracticeNearby { get; set; }
    // Cuánto va del primer tag, de 0 a 1.
    internal float PracticePaint { get; set; }

    public Step CurrentStep { get; private set; }
    internal FPSController Player => player;
    internal Camera View => view;

    void Awake()
    {
        body = player.GetComponent<CharacterController>();
        quick = player.GetComponent<GraffitiQuickPainter>();
        aim = player.GetComponent<GraffitiRaycastUI>();
        TextFont = objective.font;
        quick.cardTitle = letraRotulos ? letraRotulos : TextFont;
        quick.cardText = CardFont;
        if (quick.book) (quick.book.titles, quick.book.letters) = (letraTitulos, letraContenido);
        sticker = new MissionSticker(heading, objective, maikolCan, notebookAtlas, view, letraTitulos, letraContenido);
        sequence = new ObraSequence(player, view, letraTitulos ? letraTitulos : TextFont, notice, transform.position) { Cast = reparto };
        primerCoverage = new HashSet<Vector3Int>[primerWalls.Length];
        primerLabels = new string[primerWalls.Length][];
        for (int i = 0; i < primerCoverage.Length; i++)
        {
            primerCoverage[i] = new HashSet<Vector3Int>();
            primerLabels[i] = new string[PrimerCells+1];
            for (int j = 0; j <= PrimerCells; j++)
                primerLabels[i][j] = $"Muro {i+1}/{primerWalls.Length} · {j*100/PrimerCells}%";
        }
        for (int i = 0; i < wallLabels.Length; i++) wallLabels[i] = $"Pinta · {i}%";
        quick.PaintNeeded = PaintNeeded;
        PrepareFreeWalls();
        if (zonaVigilada.size != Vector3.zero)
            foreach (var worker in workers) worker.Watch = zonaVigilada;
        recovery = start;
        fallPeak = player.transform.position.y;
        if (!CanEscape) return;
        andamio = new Bounds(fugaAndamio[0].position,Vector3.zero);
        foreach (var stop in fugaAndamio) andamio.Encapsulate(stop.position);
        // Hasta la baranda, sin meterse en los pisos del edificio.
        andamio.Expand(new Vector3(6,8,2.6f));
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
        enterHint = $"[{key}]   Pinta";
        rollerHint = $"[{open}]   Rodillo";
        signHint = $"[{open}]   Lata";
        notebookHint = $"[{open}]   Mochila";
    }

    void OnDisable()
    {
        if (player) player.Fleeing = player.OnScaffold = false;
        sequence?.Stop();
        morning?.Dispose(); morning = null;
        DismissGuards(false);
        CloseSite();
        glare?.Hide();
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
        keyCard?.Dispose();
        sequence?.Dispose();
        glare?.Dispose();
        if (maskInk) Destroy(maskInk);
    }

    internal void BeginApproach(Transform exit)
    {
        if (CurrentStep != Step.Tutorial) return;
        recovery = exit;
        ChangeStep(Step.Approach);
    }

    // La calle está a 35 m; de ahí para arriba son andamios y techos, donde los saltos se encadenan.
    const float StreetTop = 37, StreetRest = .35f;

    void Update()
    {
        player.Fleeing = CurrentStep == Step.Evade && !atGroundAfterSign;
        player.OnScaffold = andamio.Contains(player.transform.position);
        player.JumpRest = Feet < StreetTop && CurrentStep != Step.Evade ? StreetRest : 0;
        if (Finished || sequence.Playing || PauseMenuController.GameplayInputBlocked) return;
        bool guided = player.Backpack.Guiding;
        if (!guided && (GraffitiBackpack.InputBlocked || quick.BookOpen)) return;
        if (Picking || guided)
        {
            // Leer la ficha no cuesta que te vean.
            reprieve = Mathf.Max(reprieve,2.4f);
            return;
        }
        RecoverAfterFall();
        switch (CurrentStep)
        {
            case Step.Approach:
                TagFreeWalls();
                if (PresentSite()) break;
                if (Follow(approach, 7f))
                {
                    recovery = approach[approach.Length - 1];
                    ChangeStep(Step.Stealth);
                }
                break;
            case Step.Stealth:
                if (Sneak()) break;
                if (player.IsListening && WorkerIsAudible()) heardSteps = true;
                if (heardSteps && Follow(infiltration, 3.2f) && player.IsCrouched && !WorkerIsAlerted())
                {
                    recovery = infiltration[infiltration.Length - 1];
                    ChangeStep(Step.Prime);
                }
                break;
            case Step.Prime:
                if (ScanBuilding()) break;
                if (UnprimedWall() < 0 && !player.IsGraffitiMode()) ChangeStep(Step.Climb);
                break;
            case Step.Climb:
                TagFreeWalls();
                if (!ScanBuilding()) ClimbRoute();
                break;
            case Step.Sign:
                ShowNotebook();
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
                    sequence.Begin(false, paintBounds, billboard);
                }
                break;
            case Step.Explore:
                if (!player.IsGraffitiMode() && body.isGrounded && Follow(district, 8f))
                {
                    recovery = district[district.Length - 1];
                    sequence.Begin(true, paintBounds, billboard);
                }
                break;
            case Step.Leave:
                Descend();
                break;
            case Step.Evade:
                Evade();
                break;
            case Step.Court:
                VisitCrew();
                break;
            case Step.Car:
                TagFreeWalls();
                HeadToCar();
                break;
            case Step.Alley:
                if (!Hunted()) HeadDownAlley();
                break;
            case Step.Ledge:
                if (!Hunted()) ClimbLedges();
                break;
            case Step.Roof:
                PaintRoof();
                break;
            case Step.FreePractice:
                PracticeOnFacade();
                break;
            case Step.Escape:
                Escape();
                break;
        }
    }

    void LateUpdate()
    {
        if (Finished) return;
        ShowKeyCards();
        DirectEmotion();
        sequence.Skate();
        if (sequence.Playing)
        {
            // El amanecer era de la película: tras el diario vuelve la noche.
            if (sequence.PaperLeaves) { morning?.Dispose(); morning = null; }
            if (morning!=null && !PauseMenuController.GameplayInputBlocked) PaintMorning();
            hud.alpha = 0f;
            wayfinder.Hide(true);
            if (burbujaCrew) burbujaCrew.Hide(true);
            if (sequence.Advance())
            {
                glare?.Hide();
                AfterFilm();
            }
            else if (sequence.ShowSweep)
                PointStreetCamera(sequence.SweepTime);
            ShowMasks();
            return;
        }
        bool blocked = (CurrentStep == Step.Tutorial && !PracticeNearby) || PauseMenuController.GameplayInputBlocked ||
            GraffitiBackpack.InputBlocked || quick.BookOpen || Picking;
        hud.alpha = blocked ? 0f : 1f;
        Transform marker = blocked || player.IsGraffitiMode() || player.IsListening || CurrentStep == Step.Tutorial
            ? null : CurrentMarker();
        var point = marker ? marker.position : Vector3.zero;
        float size = 1f;
        var tool = marker ? marker.GetComponent<ObraHerramienta>() : null;
        if (tool)
        {
            // Con el objeto a mano manda su burbuja; de lejos, la máscara va por encima.
            point.y += 1.5f;
            if (tool.AtHand) marker = null;
        }
        if (OfferTalk(blocked)) marker = null;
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
        // La máscara va a media escala, no enterrada en su pie.
        if (marker && CurrentStep == Step.Roof && marker != Board.transform) point.y += 2.2f;
        // El rastro llega al pie del auto; la máscara flota sobre el techo.
        if (marker && CurrentStep == Step.Car && routeIndex > 0) point = techoAuto.bounds.center+Vector3.up*.7f;
        // En las dos huidas se corre por un circuito marcado, no por el camino más corto.
        if (marker && CurrentStep == Step.Evade && !atGroundAfterSign)
            wayfinder.ShowWaypoint(view, body, marker, point, size, fugaAndamio, routeIndex, LevelEnd(routeIndex));
        else if (marker && CurrentStep == Step.Escape && !OnFacade)
            wayfinder.ShowWaypoint(view, body, marker, point, size, Route, routeIndex, BlockEnd);
        // Trepando, el trazo pasa por los agarres que siguen. Cada uno que se alcanza lo vuelve a pintar.
        else if (marker && OnFacade) wayfinder.ShowWaypoint(view, body, marker, point, size, barrio.cornisas, System.Array.IndexOf(barrio.cornisas,marker), barrio.cornisas.Length-1, climb: true);
        else if (marker && CurrentStep == Step.Ledge && routeIndex > 0) wayfinder.ShowWaypoint(view, body, marker, point, size, subida, routeIndex, subida.Length-1, climb: true);
        else if (marker) wayfinder.ShowWaypoint(view, body, marker, point, size, stampOnly: player.IsOnLedge);
        else wayfinder.Hide(true);
        ShowMasks();
        if (!blocked)
        {
            ShowObjective();
            CallSticker();
        }
        // La tecla de pintar se dice una vez: si ya va en la esquina, sobra el aviso del muro.
        if (CurrentStep != Step.Tutorial) aim.ShowSurfacePrompt = !aim.ConstructionAim && !AtMural && sticker.Hint != enterHint;
    }

    // El cartel vuelve solo cuando cambia lo que dice. Además: al pedir el rastro, al llegar a una marca de la misión, y si la misión sigue igual hace rato.
    const float Reminder = 45, Breather = 10, ArriveWithin = 9;
    Transform reached;
    void CallSticker()
    {
        var mark = CurrentStep is Step.Tutorial or Step.FreePractice ? null : CurrentMarker();
        bool arrived = mark && mark != reached && Near(mark,ArriveWithin);
        if (arrived) reached = mark;
        // Las esquinas de una ruta van seguidas: no lo mantienen pegado a la pantalla.
        if (Input.GetKeyDown(KeyCode.V) || mark && sticker.Resting > (arrived ? Breather : Reminder)) sticker.Wake();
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
        }
        if (Marking && point.HasValue) InkFreeWall(surface, point.Value);
        if (CurrentStep == Step.Roof && point.HasValue) InkRoof(surface, point.Value);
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

    float sighted, sneakGrace;

    // Una mirada suelta se perdona. Quedarse a la vista devuelve al portón, con un respiro para volver a esconderse.
    bool Sneak()
    {
        sneakGrace = Mathf.Max(0,sneakGrace-Time.deltaTime);
        sighted = sneakGrace > 0 ? 0 : Mathf.Max(0,sighted + (WorkerIsAlerted() ? Time.deltaTime : -2*Time.deltaTime));
        if (sighted < 2.6f || !body.isGrounded) return false;
        sighted = 0;
        sneakGrace = 3;
        routeIndex = 0;
        ResetToCheckpoint();
        return true;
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
                float radius = i == interior.Length - 2 ? .8f : i == pisoVigilado ? 6.5f : stop.checkpoint ? 4.6f :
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

    const int FirstMural = 3, Kiosk = 6, Awning = 7, HighBalcony = 8, SecondMural = 9;
    int streetClimb;
    bool OnFacade => CurrentStep == Step.Escape && routeIndex == HighBalcony && barrio.cornisas.Length > 0;
    Transform[] Route => barrio.recorrido;
    ObraReflector glare;
    float spottedAt = float.NegativeInfinity;
    float escapedAt = float.NegativeInfinity;
    readonly HashSet<Vector3Int> districtInk = new();
    bool marked;
    bool AtMural => CurrentStep == Step.Escape && (routeIndex == FirstMural || routeIndex == SecondMural);
    Collider TargetWall => barrio.muros[routeIndex == FirstMural ? 0 : 1];

    void NextBlock()
    {
        routeIndex++;
        marked = false;
        districtInk.Clear();
        // Pintada la cornisa ya no queda carrera: por el techo a la calle, a hablar con la crew.
        if (routeIndex > SecondMural)
        {
            ReachCrew();
            return;
        }
        aim.ConstructionAim = AtMural;
    }

    // En la película, la cámara de la calle prende su foco sobre el jugador y lo lleva hasta el pasaje.
    void PointStreetCamera(float progress)
    {
        glare ??= new ObraReflector();
        var goal = Vector3.Lerp(player.transform.position,Route[0].position,Mathf.SmoothStep(0,1,(progress-.2f)/.8f));
        goal.y = Route[0].position.y+.07f;
        glare.Illuminate(camarasCalle[camarasCalle.Length-1].position,goal,1,4.5f);
    }

    void Escape()
    {
        // Desde el quiosco se sigue por arriba: caer a la calle, o de la cornisa antes de pintar, devuelve al último punto alcanzado.
        float lowest = routeIndex == SecondMural ? Route[HighBalcony].position.y-3 : 39;
        if (routeIndex > Kiosk && body.isGrounded && !player.IsClimbing() && !player.IsParkouring() && Feet < lowest)
        {
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            ResetToCheckpoint();
            return;
        }
        if (AtMural)
        {
            marked |= HasFinishedPiece(TargetWall);
            if (marked && !player.IsGraffitiMode() && body.isGrounded)
            {
                Reward(routeIndex == FirstMural ? "afiche" : "galeria",3,2);
                recovery = Route[routeIndex == FirstMural ? 2 : HighBalcony];
                NextBlock();
            }
            return;
        }

        bool caught = WatchStreet();
        spotted |= streetExposure > .35f;
        streetClimb = OnFacade ? ReachedPoint(barrio.cornisas,streetClimb) : 0;
        if (!body.isGrounded || player.IsParkouring() || player.IsClimbing()) return;
        if (caught)
        {
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            spottedAt = Time.time;
            ResetStreet();
            ResetToCheckpoint();
            return;
        }
        if (player.IsGraffitiMode()) return;
        // Arriba vale cualquier punto de la ruta que se pise, aunque se haya subido por otro lado o saltado el anterior.
        for (int i = HighBalcony; routeIndex > FirstMural && i >= Kiosk && i > routeIndex; i--)
            if (StandsOn(i)) routeIndex = i;
        var stop = Route[routeIndex];
        if (routeIndex >= Kiosk)
        {
            if (!StandsOn(routeIndex)) return;
        }
        else
        {
            // Las esquinas sólo guían: vale cualquiera hasta el mural o la escala.
            int gate = routeIndex < FirstMural ? FirstMural-1 : Kiosk-1;
            int reached = gate;
            while (reached >= routeIndex && !Near(Route[reached],reached == Kiosk-1 ? 2.85f : 5.5f)) reached--;
            // Al primer muro se puede llegar por cualquier lado: estar frente a él también vale.
            if (routeIndex < FirstMural && Near(barrio.muros[0].transform,12)) reached = gate;
            // Y al quiosco, por cualquiera de sus lados.
            if (routeIndex > FirstMural && PlanarDistance(Route[Kiosk]) < 6) reached = gate;
            if (reached < routeIndex) return;
            routeIndex = reached;
            stop = Route[reached];
        }
        recovery = stop;
        NextBlock();
    }

    // Los pies sobre esa parada: a todo su ancho para quien cae corriendo, nunca por debajo. El techo del quiosco, entero y con su borde.
    bool StandsOn(int i)
    {
        var foot = Route[i].InverseTransformPoint(player.transform.position);
        float rise = Mathf.Abs(Feet-Route[i].position.y);
        return i == Kiosk ? rise < 1.4f && Mathf.Abs(foot.x) < 3.8f && Mathf.Abs(foot.z) < 4.4f :
            rise < .76f && Mathf.Abs(foot.x) < 2.96f && foot.z > -3.24f && foot.z < 7;
    }

    void ShowEscape(bool painting)
    {
        const string title = "A LA FUGA";
        if (AtMural)
            sticker.Show(routeIndex == FirstMural ? "TAPA SU AFICHE" : "LA CORNISA", marked ? "Muro listo" : Inked(TargetWall,districtInk,SignCells),
                marked ? SaveHint : PaintHint(TargetWall,painting));
        else if (Time.time-spottedAt < 1.6f)
            sticker.Show("TE PILLARON","Deja pasar el foco","");
        else if (streetExposure > .05f)
            sticker.Show("TE ENFOCAN",streetExposure > .6f ? "¡Corre!" : "Sal de la luz","");
        else if (routeIndex < FirstMural)
            sticker.Show(title,"Llega al muro",TrailHint);
        else if (routeIndex < Kiosk)
            sticker.Show(title,"Ve al quiosco",TrailHint);
        else if (routeIndex == Kiosk)
            sticker.Show(title,"Súbete al quiosco",player.IsClimbing() ? HoldHint : GrabHint);
        else if (OnFacade)
            ShowClimb("Cruza por arriba");
        else
            sticker.Show(title,routeIndex == Awning ? "Salta al toldo" : "Sigue por arriba","[SHIFT] + [ESPACIO]");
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
        // A running jump off the last awning, the footbridge or the alley wall adds the jump arc to a 7 m drop.
        bool galleryExit = CurrentStep == Step.Court || CurrentStep == Step.Car || CurrentStep == Step.Alley || CurrentStep == Step.Ledge || CurrentStep == Step.Roof ||
            CurrentStep == Step.Escape && routeIndex >= HighBalcony;
        // Jumping off the sign's walkway, or one scaffold level down, is part of the way back.
        bool descent = CurrentStep == Step.Leave || CurrentStep == Step.Evade;
        // La huida termina en un salto grande al patio: desde el punto más alto del brinco son nueve metros.
        float limit = galleryExit || descent ? MajorFall + player.jumpHeight + (CurrentStep == Step.Evade ? 2 : .5f) : MajorFall;
        if (height < start.position.y - 9f || (body.isGrounded && fallPeak - height > limit))
        {
            ResetToCheckpoint();
            return;
        }
        if (body.isGrounded) fallPeak = height;
    }

    void ResetToCheckpoint()
    {
        if (OnFacadeStep && lastLedge) player.HangOn(lastLedge,lastLedgeAt);
        else if (!player.TryTeleportToGround(recovery)) return;
        fallPeak = player.transform.position.y;
        RegroupGuards();
    }

    bool Follow(Transform[] route, float radius)
    {
        // Guide points in the street aren't mandatory gates. A player cutting
        // the corner at the entrance should never be sent back up the block.
        if (CurrentStep == Step.Approach || CurrentStep == Step.Explore ||
            CurrentStep == Step.Leave || CurrentStep == Step.Evade)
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
        if (CurrentStep == Step.Climb || CurrentStep == Step.Prime) ResetWatch();
        CurrentStep = next;
        // El cartel de la obra se hace con la libreta: así se aprende el graffiti rápido.
        if (player.Backpack) player.Backpack.Suggested = next == Step.Sign ? BackpackItem.Libreta : null;
        routeIndex = 0;
        aim.ConstructionAim = next == Step.Prime || next == Step.Sign || next == Step.Roof;
        aim.ShowSurfacePrompt = !aim.ConstructionAim;
    }

    Transform CurrentMarker()
    {
        switch (CurrentStep)
        {
            case Step.Approach: return PencilsAhead ? lapices.transform : approach[routeIndex];
            case Step.Stealth: return infiltration[routeIndex];
            case Step.Prime:
                if (NeedsRoller) return rodillo.transform;
                int wall = UnprimedWall();
                return wall >= 0 ? primerMarkers[wall] : null;
            case Step.Climb:
                if (ascent?.Marker) return ascent.Marker;
                if (routeIndex == interior.Length - 1 && !player.IsClimbing() && !player.IsParkouring() &&
                    !Near(interior[routeIndex - 1].target, 1.6f))
                    return interior[routeIndex - 1].target;
                return interior[routeIndex].target;
            case Step.Court: return court;
            case Step.Car: return routeIndex == 0 ? pasarela : techoAuto.transform;
            case Step.Alley: return callejon[routeIndex];
            case Step.Ledge: return subida[routeIndex];
            case Step.Roof: return marked ? null : AtBoard ? Board.transform : escalasAzotea[routeIndex];
            case Step.Explore: return district[routeIndex];
            case Step.Escape: return OnFacade ? barrio.cornisas[Mathf.Min(streetClimb,barrio.cornisas.Length-1)] : Route[BlockEnd];
            case Step.Sign: return billboardMarker;
            case Step.Leave:
            case Step.Evade: return EscapeMarker;
            default: return null;
        }
    }

    // Muro de la micro, techo del quiosco, toldo y el muro sobre el último techo.
    int BlockEnd => routeIndex <= FirstMural ? FirstMural : routeIndex <= Kiosk ? Kiosk :
        routeIndex == Awning && barrio.cornisas.Length > 0 ? Awning : SecondMural;

    // El cartel se lee de reojo: meta, una acción y una tecla. Sin nombres de piezas.
    // Con la lata en la mano, antes que el camino va cómo guardarla.
    string TrailHint => player.IsGraffitiMode() ? SaveHint : "[V]   Rastro";
    const string SaveHint = "[ESC]   Guarda", HoldHint = "Mantén [W]", GrabHint = "[W] + [ESPACIO]", TakeHint = "[E]   Tómalo";

    // Con la herramienta en la mano, cómo se usa lo dice su tarjeta: aquí queda cómo guardarla.
    string PaintHint(Collider surface, bool painting) =>
        player.Backpack.Equipped == BackpackItem.Rodillo ? signHint : painting ? SaveHint :
        aim.GetHit().collider != surface ? (surface == billboard ? "Apunta al cartel" : "Apunta al muro") : enterHint;

    // Lo pintado a mano se cuenta por celdas; una pieza de la libreta, por lo que lleva.
    string Inked(Collider surface, HashSet<Vector3Int> cells, int needed)
    {
        var piece = quick.CurrentPiece;
        float done = piece && piece.Surface == surface ? piece.Progress : 0;
        return Painted(Mathf.Max(done,cells.Count/(float)needed));
    }

    string Painted(float done) => wallLabels[Mathf.FloorToInt(Mathf.Clamp01(done)*100)];

    // Los muros de la misión piden más pintura que uno cualquiera.
    float PaintNeeded(RaycastHit hit)
    {
        bool story = CurrentStep == Step.Sign && hit.collider == billboard || AtMural && hit.collider == TargetWall ||
            CurrentStep == Step.Roof && hit.collider == Board && FacesStreet(hit.point);
        return story ? SignPaint : Marking && MarkAt(hit.collider.transform,hit.point) >= 0 ? FreePaint : 1;
    }

    bool ShowWatch()
    {
        if (reprieve > 2.4f) sticker.Show("TE VIERON","Prueba de nuevo","Espera el foco");
        else if (exposure > .05f) sticker.Show("TE ENFOCAN",exposure > .6f ? "¡Corre!" : "Sal de la luz","");
        else if (eluded > 0) sticker.Show("LA BURLASTE","+ Respeto","");
        else return false;
        return true;
    }

    void ShowNotebookSign(bool painting)
    {
        const string title = "EL CARTEL";
        if (!painting || !quick.IsQuickMode) { sticker.Show(title,"Usa tu libreta",quick.HasPreparedArtwork && !painting ? enterHint : notebookHint); return; }
        var piece = quick.CurrentPiece;
        bool begun = piece && piece.Surface == billboard;
        sticker.Show(title,begun ? Painted(piece.Progress) : "Deja tu pieza",SaveHint);
    }

    void ShowObjective()
    {
        const string title = "A LA OBRA";
        bool painting = player.IsGraffitiMode();
        switch (CurrentStep)
        {
            case Step.Tutorial:
                if (player.Backpack.Equipped == BackpackItem.Rodillo)
                    sticker.Show("TU PRIMER TAG", "Cambia el rodillo", signHint);
                else if (painting)
                    sticker.Show("TU PRIMER TAG", PracticePaint > 0 ? Painted(PracticePaint) : "Deja tu tag", SaveHint);
                else
                    sticker.Show("TU PRIMER TAG", "Apunta al muro", enterHint);
                break;
            case Step.Approach:
                if (!ShowPencils() && !ShowFreeWall(painting)) sticker.Show(title, "Entra por el portón", TrailHint);
                break;
            case Step.Stealth:
                if (sneakGrace > 0)
                    sticker.Show("TE VIERON", "Prueba de nuevo", player.IsCrouched ? "Espera tu turno" : "[CTRL]   Agáchate");
                else if (WorkerIsAlerted())
                    sticker.Show(title, "Te buscan", "Escóndete");
                else if (!player.IsCrouched)
                    sticker.Show(title, "Que no te vean", "[CTRL]   Agáchate");
                else if (!heardSteps)
                    sticker.Show(title, "Escucha los pasos", "Mantén [X]");
                else
                    sticker.Show(title, "Cruza sin ruido", TrailHint);
                break;
            case Step.Prime:
                if (ShowWatch()) break;
                if (NeedsRoller)
                {
                    sticker.Show("EL RODILLO", "Toma el rodillo", rodillo.AtHand ? TakeHint : TrailHint);
                    break;
                }
                int wall = UnprimedWall();
                if (wall < 0)
                {
                    sticker.Show("PASA EL RODILLO", "Muros listos", SaveHint);
                    break;
                }
                int hit = System.Array.IndexOf(primerWalls, aim.GetHit().collider);
                if (hit >= 0 && primerCoverage[hit].Count < PrimerCells) wall = hit;
                bool roller = player.Backpack.Equipped == BackpackItem.Rodillo;
                string hint = !roller ? rollerHint :
                    painting ? SaveHint :
                    hit != wall ? "Apunta al muro" : enterHint;
                sticker.Show("PASA EL RODILLO", primerLabels[wall][primerCoverage[wall].Count], hint);
                break;
            case Step.Climb:
                if (ShowWatch() || ShowFreeWall(painting)) break;
                Passage passage = interior[routeIndex];
                if (ascent?.Hint != null)
                    sticker.Show("AL CARTEL","Sube a la azotea",player.IsClimbing() ? HoldHint : body.bounds.min.y < 37 ? "[1]   Interior" : "");
                else if (!usarAndamiosInteriores && routeIndex == 0 && ascent?.Choosing != false && !player.IsClimbing())
                    sticker.Show("ELIGE SUBIDA","[1] Obra [2] Andamio","[3] Grúa");
                else
                    sticker.Show("AL CARTEL",passage.instruction,player.IsClimbing() ? HoldHint :
                        (passage.grip || routeIndex == interior.Length-1) && Near(passage.target,6) ? GrabHint : TrailHint);
                break;
            case Step.Explore:
                sticker.Show("OTRA CUADRA", "Ve al bloque ocre", TrailHint);
                break;
            case Step.Sign:
                if (billboardComplete)
                    sticker.Show(dawn >= 1 ? "TE VIERON" : "PIEZA LISTA", dawn >= .7f ? "¡Viene la muni!" : "Suma más tinta", painting ? "[ESC]   Termina" : "Pisa la pasarela");
                else ShowNotebookSign(painting);
                break;
            case Step.Leave:
            case Step.Evade:
                ShowDescent(painting);
                break;
            case Step.Court:
                bool above = Feet > court.position.y+3, close = Near(court,5);
                sticker.Show("LA CREW",Feet > court.position.y+10 ? "Baja por el techo" : above ? "Baja a la calle" : close ? "Habla con ellos" : "Ve a hablarles",
                    above ? "[ESPACIO]   Salta" : close ? "[E]   Habla" : TrailHint);
                break;
            case Step.Car:
                if (!ShowFreeWall(painting)) ShowCar();
                break;
            case Step.Alley:
                ShowAlley();
                break;
            case Step.Ledge:
                ShowLedges();
                break;
            case Step.Roof:
                ShowRoof(painting);
                break;
            case Step.Escape:
                ShowEscape(painting);
                break;
            default:
                if (player.IsOnLedge)
                {
                    if (!ShowFreeWall(painting)) sticker.Show("POR LA CORNISA", painting ? "Pinta a tu ritmo" : "Muévete por el muro", painting ? SaveHint : player.LedgeHint);
                }
                else if (Time.time - escapedAt < 4f)
                    sticker.Show("PRIMERA MARCA", "Torre Pardel, 20 h", "");
                else
                    sticker.Show("PRÁCTICA LIBRE", "Pinta a tu ritmo", painting ? SaveHint : enterHint);
                break;
        }
    }
}
