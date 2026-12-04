using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CiudadNuevaRielEncounter : MonoBehaviour
{
    [Header("Pasarela y reparto")]
    public FPSController player;
    public CombatLockOnController lockOn;
    public CiudadNuevaRielRival[] rivals = Array.Empty<CiudadNuevaRielRival>();
    [Tooltip("Puntos de suelo contiguos, ordenados desde la entrada de RIEL hasta el descenso.")]
    public Transform[] navigationPoints = Array.Empty<Transform>();
    [Tooltip("Lugar del cartel al que RIEL acude tras confirmarse la obra.")]
    public Transform billboardMeetingPoint;
    [Tooltip("Ojos de vecinos que pueden presenciar una intervención.")]
    public Transform[] witnesses = Array.Empty<Transform>();
    public LayerMask obstacles = ~0;

    [Header("Lectura y control")]
    [Min(1f)] public float sightDistance = 17f;
    [Range(5f, 170f)] public float sightHalfAngle = 68f;
    [Min(.5f)] public float contactRange = 2.55f;
    [Min(1f)] public float searchDuration = 7f;
    [Min(.5f)] public float escapeTravel = 4.5f;
    public KeyCode guardKey = KeyCode.G;
    public KeyCode dodgeKey = KeyCode.LeftAlt;

    [Header("Atención del barrio")]
    [Min(1f)] public float attentionMaximum = 100f;
    public Vector3 attentionThresholds = new Vector3(25f, 55f, 80f);
    [Min(0f)] public float witnessedRisePerSecond = 1.4f;
    [Min(0f)] public float calmPerSecond = .6f;
    [Min(1f)] public float witnessRadius = 18f;

    public bool IsRunning { get; private set; }
    public float Attention { get; private set; }
    public int AttentionTier => Attention >= attentionThresholds.z ? 3 : Attention >= attentionThresholds.y ? 2 :
        Attention >= attentionThresholds.x ? 1 : 0;
    public float Stamina { get; private set; }
    public int PlayerResolve { get; private set; }
    public string ControlsHint { get; private set; }
    public event Action<bool> Resolved;
    public event Action Defeated;
    public event Action<string> Feedback;
    public event Action<float> AttentionChanged;

    readonly RaycastHit[] hits = new RaycastHit[32];
    CharacterController body;
    DiegeticMusicPlayer music;
    Vector3 confirmedAt, dodgeStart, dodgeDirection;
    float maxTravel, strikeCooldown, contactGrace, dodgeRemaining, exertionDelay, departure, warningDelay;
    bool guarding, retiring;
    public Vector3 PlayerChest => body.bounds.center + Vector3.up * (body.bounds.extents.y * .26f);
    public Vector3 PlayerFeet => body.bounds.center - Vector3.up * body.bounds.extents.y;

    void Awake()
    {
        SetControlLabels();
        StopEncounter();
    }

    void SetControlLabels()
    {
        string guard = guardKey.ToString().ToUpperInvariant();
        string dodge = dodgeKey == KeyCode.LeftAlt ? "ALT" : dodgeKey.ToString().ToUpperInvariant();
        ControlsHint = "Clic der. fijar · clic izq. empujar · " + guard + " cubrirse · " +
            dodge + " + dirección esquivar · también puedes bajar y perderlos de vista.";
    }

    public void Begin(int decision)
    {
        if (IsRunning || decision < 1 || decision > 3 || player == null || rivals == null || rivals.Length == 0) return;
        body = player.GetComponent<CharacterController>();
        if (body == null) return;
        if (lockOn == null) lockOn = player.GetComponent<CombatLockOnController>();
        music = player.GetComponent<DiegeticMusicPlayer>();
        SetControlLabels();
        confirmedAt = PlayerFeet;
        Vector3 destination = billboardMeetingPoint != null ? billboardMeetingPoint.position : confirmedAt;
        int count = 0;
        for (int i = 0; i < rivals.Length; i++)
        {
            if (rivals[i] == null) continue;
            rivals[i].Enter(this, decision, i, destination);
            count++;
        }
        if (count == 0) return;
        PlayerResolve = 4;
        Stamina = 100f;
        maxTravel = strikeCooldown = contactGrace = dodgeRemaining = exertionDelay = departure = warningDelay = 0f;
        guarding = retiring = false;
        IsRunning = true;
        Feedback?.Invoke(decision == 1 ? "RIEL: «¡Esa era nuestra pieza!»" : decision == 2 ?
            "RIEL: «Dejaste nuestra firma. ¿Quién te mandó?»" : "RIEL: «Esa marca blanca… ¿tú también la viste?»");
    }

    public void StopEncounter()
    {
        if (IsRunning || retiring) ReleaseLock();
        IsRunning = retiring = guarding = false;
        if (rivals == null) return;
        foreach (var rival in rivals)
            if (rival != null) rival.Hide();
    }

    void OnDisable()
    {
        if (IsRunning || retiring) StopEncounter();
    }

    void Update()
    {
        if (PauseMenuController.GameplayInputBlocked || Time.deltaTime <= 0f) return;
        if (IsRunning)
        {
            bool acceptsInput = CanAct();
            SetGuard(Input.GetKey(guardKey));
            if (acceptsInput && Input.GetKeyDown(dodgeKey))
                TryDodge(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")));
            if (acceptsInput && Input.GetMouseButtonDown(0)) TryStrike();
        }
        Advance(Time.deltaTime);
    }

    bool CanAct() => IsRunning && player.isActiveAndEnabled && player.canMove && body.enabled &&
        !player.IsGraffitiMode() && !player.IsClimbing() && !player.IsParkouring() && (music == null || !music.IsOpen());

    public void SetGuard(bool pressed)
    {
        guarding = pressed && CanAct() && dodgeRemaining <= 0f;
    }

    public void Advance(float dt)
    {
        if (dt <= 0f) return;
        if (!IsRunning)
        {
            ChangeAttention(-calmPerSecond * dt);
            if (!retiring) return;
            departure -= dt;
            if (departure <= 0f) StopEncounter();
            else foreach (var rival in rivals)
                if (rival != null && rival.Withdrew) rival.Tick(dt);
            return;
        }
        if (!body.enabled) return; // El vault puede ceder temporalmente el controlador a su animación.
        strikeCooldown -= dt;
        warningDelay -= dt;
        contactGrace -= dt;
        exertionDelay -= dt;
        if (!guarding && exertionDelay <= 0f) Stamina = Mathf.Min(100f, Stamina + 22f * dt);
        if (dodgeRemaining > 0f)
        {
            float step = Mathf.Min(dt, dodgeRemaining);
            if (CanAct()) body.Move(dodgeDirection * (5.6f * step));
            dodgeRemaining -= step;
        }
        maxTravel = Mathf.Max(maxTravel, Vector3.Distance(PlayerFeet, confirmedAt));

        bool allWithdrew = true, allGone = true, witnessed = false;
        CombatTarget locked = lockOn != null ? lockOn.GetCurrentTarget() : null;
        foreach (var rival in rivals)
        {
            if (rival == null) continue;
            rival.Tick(dt);
            allWithdrew &= rival.Withdrew;
            allGone &= rival.Withdrew || rival.State == CiudadNuevaRielRival.Behaviour.LostTarget;
            witnessed |= rival.SeesPlayer;
            if (locked != null && rival.Target == locked && (rival.Withdrew || !rival.HasClearViewOfPlayer()))
                ReleaseLock();
        }
        ChangeAttention((witnessed ? witnessedRisePerSecond : -calmPerSecond) * dt);
        if (PlayerResolve <= 0)
        {
            StopEncounter();
            Feedback?.Invoke("RIEL te cerró el paso. Vuelves al descanso con tu pieza intacta.");
            Defeated?.Invoke();
            return;
        }
        if (!allWithdrew && !(allGone && maxTravel >= escapeTravel)) return;
        ReleaseLock();
        IsRunning = guarding = false;
        if (allWithdrew)
        {
            retiring = true;
            departure = 4f;
            Feedback?.Invoke("RIEL baja las manos y se retira por la pasarela.");
        }
        else
        {
            StopEncounter();
            ChangeAttention(-20f);
            Feedback?.Invoke("Sus pasos se alejan. RIEL te perdió de vista.");
        }
        Resolved?.Invoke(allWithdrew);
    }

    public bool TryStrike()
    {
        if (!CanAct() || guarding || dodgeRemaining > 0f || strikeCooldown > 0f || Stamina < 14f) return false;
        strikeCooldown = .48f;
        Spend(14f);
        CombatTarget locked = lockOn != null ? lockOn.GetCurrentTarget() : null;
        CiudadNuevaRielRival selected = null;
        float best = -1f;
        foreach (var rival in rivals)
        {
            if (rival == null || !rival.CanReachPlayer() || (locked != null && rival.Target != locked)) continue;
            var direction = Vector3.ProjectOnPlane(rival.transform.position - player.transform.position, Vector3.up);
            float alignment = Vector3.Dot(player.transform.forward, direction.normalized);
            if (alignment < .38f || alignment <= best) continue;
            best = alignment;
            selected = rival;
        }
        if (selected == null)
        {
            Feedback?.Invoke("El empujón queda corto. Acércate y encara a RIEL.");
            return false;
        }
        selected.Recoil();
        AddWitnessedAttention(3f);
        if (selected.Withdrew && locked == selected.Target) ReleaseLock();
        Feedback?.Invoke(selected.Withdrew ? "El rival baja las manos y se aparta." : "RIEL retrocede. Tienes espacio.");
        return true;
    }

    public bool TryDodge(Vector2 input)
    {
        if (!CanAct() || !body.isGrounded || dodgeRemaining > 0f || strikeCooldown > 0f || Stamina < 22f) return false;
        Transform basis = lockOn != null && lockOn.playerCamera != null ? lockOn.playerCamera.transform : player.transform;
        Vector3 forward = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = player.transform.forward;
        if (input.sqrMagnitude < .04f) input = Vector2.right;
        dodgeDirection = (Vector3.Cross(Vector3.up, forward) * input.x + forward * input.y).normalized;
        dodgeStart = player.transform.position;
        dodgeRemaining = .27f;
        strikeCooldown = .52f;
        guarding = false;
        Spend(22f);
        return true;
    }

    void Spend(float amount)
    {
        Stamina = Mathf.Max(0f, Stamina - amount);
        exertionDelay = .45f;
    }

    internal void WarnContact(CiudadNuevaRielRival source)
    {
        if (warningDelay > 0f) return;
        warningDelay = .65f;
        Feedback?.Invoke(source.Target.displayName + " se prepara. Cúbrete, esquiva o gana distancia.");
    }

    internal void ReceiveContact(CiudadNuevaRielRival source)
    {
        if (contactGrace > 0f || !source.CanReachPlayer()) return;
        if (dodgeRemaining > 0f && (player.transform.position - dodgeStart).sqrMagnitude > .12f) return;
        Vector3 toSource = (source.transform.position - player.transform.position);
        toSource.y = 0f;
        if (guarding && Stamina >= 17f && Vector3.Dot(player.transform.forward, toSource.normalized) > .1f)
        {
            Spend(17f);
            contactGrace = .3f;
            Feedback?.Invoke("Aguantaste el empujón. Suelta la guardia para recuperar el aire.");
            return;
        }
        PlayerResolve--;
        contactGrace = .85f;
        AddWitnessedAttention(4f);
        Feedback?.Invoke("Pierdes pie. Aguante " + PlayerResolve + "/4.");
    }

    internal void OnSighted(CiudadNuevaRielRival source, bool foundAgain)
    {
        AddWitnessedAttention(2f);
        if (foundAgain) Feedback?.Invoke(source.Target.displayName + " vuelve a verte.");
    }

    void ReleaseLock()
    {
        if (lockOn != null && lockOn.GetCurrentTarget() != null) lockOn.ReleaseTarget();
    }

    public void RestoreAttention(float value)
    {
        if (!float.IsNaN(value) && !float.IsInfinity(value)) ChangeAttention(value - Attention);
    }

    public void AddWitnessedAttention(float amount)
    {
        if (amount > 0f && !float.IsInfinity(amount)) ChangeAttention(amount);
    }

    public bool ObserveMark(Vector3 worldPoint, float amount)
    {
        if (witnesses == null || amount <= 0f) return false;
        foreach (var witness in witnesses)
        {
            if (witness == null || !witness.gameObject.activeInHierarchy) continue;
            Vector3 delta = worldPoint - witness.position;
            if (delta.sqrMagnitude > witnessRadius * witnessRadius || Vector3.Angle(witness.forward, delta) > sightHalfAngle) continue;
            // La pared pintada en el propio punto final cuenta como superficie, no como obstáculo visual.
            CharacterController actor = witness.GetComponentInParent<CharacterController>();
            Transform witnessBody = actor != null ? actor.transform : witness;
            if (!ClearView(witness.position, worldPoint - delta.normalized * .08f, witnessBody,
                player != null ? player.transform : null)) continue;
            AddWitnessedAttention(amount);
            return true;
        }
        return false;
    }

    void ChangeAttention(float delta)
    {
        int previous = Mathf.FloorToInt(Attention), previousTier = AttentionTier;
        Attention = Mathf.Clamp(Attention + delta, 0f, attentionMaximum);
        if (Mathf.FloorToInt(Attention) != previous || AttentionTier != previousTier)
            AttentionChanged?.Invoke(Attention);
    }

    internal bool ClearView(Vector3 from, Vector3 to, Transform ignoreA, Transform ignoreB)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < .001f) return true;
        int count = Physics.RaycastNonAlloc(from, delta / distance, hits, distance, obstacles, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Transform hit = hits[i].collider.transform;
            if ((ignoreA != null && hit.IsChildOf(ignoreA)) || (ignoreB != null && hit.IsChildOf(ignoreB))) continue;
            return false;
        }
        return true;
    }

    internal bool WalkableFloor(Vector3 at, float previousY, Transform self, out float floorY)
    {
        floorY = float.NegativeInfinity;
        int count = Physics.RaycastNonAlloc(new Vector3(at.x, previousY + .53f, at.z), Vector3.down,
            hits, 1.22f, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.normal.y < .59f || hit.transform.IsChildOf(self) ||
                hit.transform.IsChildOf(player.transform) || hit.collider is CharacterController) continue;
            floorY = Mathf.Max(floorY, hit.point.y);
        }
        return !float.IsNegativeInfinity(floorY);
    }
}
