using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(100)]
public sealed class StealthPatrol : MonoBehaviour
{
    [SerializeField] FPSController player;
    [SerializeField] Animator animator;
    [SerializeField] SkinnedMeshRenderer body;
    [SerializeField] AudioSource footstepSource;
    [SerializeField] AudioLowPassFilter footstepFilter;
    [SerializeField] AudioClip footstep;
    [SerializeField] AudioClip voiceLine;
    [SerializeField, Min(0f)] float firstVoiceDelay = 2.8f;
    [SerializeField] Material listeningMaterial;
    [SerializeField] Transform routeEnd;
    [SerializeField] LayerMask obstructionMask = ~0;
    [SerializeField, Min(0.1f)] float walkSpeed = 1.55f;

    const float HearingRange = 16f;
    const float StepDistance = 0.76f;
    const float EchoDuration = 0.7f;
    const float PaintLifetime = 1.12f;
    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int LocomotionRate = Animator.StringToHash("LocomotionRate");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int Signal = Shader.PropertyToID("_Signal");
    static readonly int Stamp = Shader.PropertyToID("_Stamp");

    struct Footprint
    {
        public Matrix4x4 pose;
        public float time;
        public float side;
    }

    readonly RaycastHit[] obstructions = new RaycastHit[16];
    readonly Footprint[] prints = new Footprint[3];
    int nextPrint;
    Mesh splashMesh;
    Transform leftToe;
    Transform rightToe;
    bool pendingSplash;
    MaterialPropertyBlock paint;
    Rostro face;
    AudioSource voiceSource;
    AudioLowPassFilter voiceFilter;
    Vector3 routeStart;
    Vector3 noticedPosition;
    bool returning;
    bool muffled;
    bool alternateStep;
    float waitUntil;
    float noticeUntil;
    float nextSenseTime;
    float distanceSinceStep;
    float lastStepTime = float.NegativeInfinity;
    float voiceEndsAt = float.NegativeInfinity;
    float nextVoiceTime;
    float footstepLevel;

    public bool IsAlerted => isActiveAndEnabled && Time.time < noticeUntil;
    public bool HasListeningEcho { get; private set; }
    // Fuera de esta zona no ve ni oye al jugador. Sin zona, vigila en todas partes.
    internal Bounds? Watch { get; set; }

    void Awake()
    {
        routeStart = transform.position;
        face = GetComponentInChildren<Rostro>();
        if (animator != null)
        {
            animator.SetBool(Grounded, true);
            // El modelo puede ser más alto que el cuerpo que vigila: el paso va con sus piernas.
            animator.SetFloat(LocomotionRate, 0.95f * transform.lossyScale.y / animator.transform.lossyScale.y);
        }

        if (listeningMaterial != null)
        {
            splashMesh = CreateSplashMesh();
            paint = new MaterialPropertyBlock();
            if (animator)
            {
                leftToe = animator.transform.Find("mixamorig:Hips/mixamorig:LeftUpLeg/mixamorig:LeftLeg/mixamorig:LeftFoot/mixamorig:LeftToeBase");
                rightToe = animator.transform.Find("mixamorig:Hips/mixamorig:RightUpLeg/mixamorig:RightLeg/mixamorig:RightFoot/mixamorig:RightToeBase");
            }
        }

        if (footstepSource != null)
        {
            footstepLevel = footstepSource.volume;
            footstepSource.ignoreListenerVolume = true;
            footstepSource.maxDistance = HearingRange;
        }

        if (voiceLine != null)
            CreateVoiceSource();
        nextVoiceTime = Time.time + firstVoiceDelay;
    }

    void Update()
    {
        float now = Time.time;
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        if (player != null && now >= nextSenseTime)
        {
            nextSenseTime = now + 0.12f;
            CheckAwareness(now);
        }

        float distance = StepPatrol(now, deltaTime);
        if (animator != null)
            animator.SetFloat(Speed, distance / deltaTime, 0.1f, deltaTime);

        distanceSinceStep += distance;
        if (distanceSinceStep >= StepDistance)
        {
            distanceSinceStep %= StepDistance;
            EmitFootstep(now);
        }

        TrySpeak(now);
        if (!face) return;
        var mood = IsAlerted ? Rostro.Gesto.Enojo : Rostro.Gesto.Neutral;
        if (now < voiceEndsAt) face.Hablar(mood, now);
        else face.Poner(mood);
    }

    void LateUpdate()
    {
        // Sample this frame's animated feet after the Animator has applied the pose.
        if (pendingSplash)
        {
            pendingSplash = false;
            if (player) StampFootstep(lastStepTime, alternateStep ? 1f : -1f);
        }
        float level = StealthListenFocus.UnduckedVolume;
        bool focused = player != null && player.IsListening;
        if (footstepSource != null) footstepSource.volume = footstepLevel * level * (focused ? 1f : 0.68f);
        if (voiceSource != null) voiceSource.volume = level * (focused ? 0.8f : 0.48f);
        UpdateListening(focused, Time.time);
    }

    void OnDisable()
    {
        HasListeningEcho = false;
        pendingSplash = false;
        System.Array.Clear(prints, 0, prints.Length);
        if (footstepSource != null) footstepSource.Stop();
        if (voiceSource != null) voiceSource.Stop();
        lastStepTime = float.NegativeInfinity;
        voiceEndsAt = float.NegativeInfinity;
    }

    void OnDestroy()
    {
        if (splashMesh) Destroy(splashMesh);
    }

    void CheckAwareness(float now)
    {
        Vector3 eyes = transform.position + transform.up * (1.54f * transform.lossyScale.y);
        Vector3 target = player.StealthEyePosition;
        Vector3 difference = target - eyes;
        float distance = difference.magnitude;
        if (distance > HearingRange)
        {
            muffled = false;
            return;
        }

        muffled = IsObstructed(eyes, target);
        if (footstepFilter != null)
            footstepFilter.cutoffFrequency = muffled ? 1200f : 22000f;
        if (voiceFilter != null)
            voiceFilter.cutoffFrequency = muffled ? 2300f : 22000f;

        if (Watch.HasValue && !Watch.Value.Contains(target))
        {
            noticeUntil = 0f;
            return;
        }

        float sightRange = player.IsCrouched ? 4.8f : 10f;
        var planarDirection = Vector3.ProjectOnPlane(difference, Vector3.up).normalized;
        bool seen = !muffled && distance < sightRange && Vector3.Dot(transform.forward, planarDirection) > 0.53f;
        bool heard = distance < player.StealthNoiseRadius * (muffled ? 0.52f : 1f);
        if (seen || heard)
        {
            noticedPosition = player.transform.position;
            noticeUntil = now + 1.4f;
        }
    }

    bool IsObstructed(Vector3 start, Vector3 end)
    {
        Vector3 ray = end - start;
        int count = Physics.RaycastNonAlloc(start, ray.normalized, obstructions, ray.magnitude,
            obstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform hit = obstructions[i].collider.transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(player.transform))
                return true;
        }
        return count == obstructions.Length;
    }

    float StepPatrol(float now, float deltaTime)
    {
        bool investigating = now < noticeUntil;
        if (!investigating && (routeEnd == null || now < waitUntil))
            return 0f;

        Vector3 destination = investigating ? noticedPosition : returning ? routeStart : routeEnd.position;
        Vector3 travel = Vector3.ProjectOnPlane(destination - transform.position, Vector3.up);
        float remaining = travel.magnitude;
        if (remaining > 0.01f)
        {
            Quaternion heading = Quaternion.LookRotation(travel);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, 360f * deltaTime);
        }

        if (investigating)
            return 0f;

        float moved = Mathf.Min(remaining, walkSpeed * deltaTime);
        transform.position += travel.normalized * moved;
        if (moved >= remaining)
        {
            returning = !returning;
            waitUntil = now + 1.1f;
        }
        return moved;
    }

    void EmitFootstep(float now)
    {
        lastStepTime = now;
        alternateStep = !alternateStep;
        pendingSplash = splashMesh && player &&
            (player.transform.position - transform.position).sqrMagnitude <= HearingRange * HearingRange;
        if (footstepSource == null || footstep == null) return;

        footstepSource.pitch = alternateStep ? 0.94f : 1.06f;
        footstepSource.PlayOneShot(footstep);
    }

    void CreateVoiceSource()
    {
        var mouth = new GameObject("Voz de patrulla");
        mouth.transform.SetParent(transform, false);
        mouth.transform.localPosition = Vector3.up * 1.54f;
        voiceSource = mouth.AddComponent<AudioSource>();
        voiceSource.clip = voiceLine;
        voiceSource.playOnAwake = false;
        voiceSource.ignoreListenerVolume = true;
        voiceSource.spatialBlend = 1f;
        voiceSource.rolloffMode = AudioRolloffMode.Linear;
        voiceSource.minDistance = 2.4f;
        voiceSource.maxDistance = HearingRange;
        voiceSource.dopplerLevel = 0f;
        voiceFilter = mouth.AddComponent<AudioLowPassFilter>();
    }

    void TrySpeak(float now)
    {
        if (voiceSource == null || player == null || now < nextVoiceTime)
            return;
        if ((player.transform.position - transform.position).sqrMagnitude > HearingRange * HearingRange)
            return;

        voiceSource.Play();
        voiceEndsAt = now + voiceLine.length;
        nextVoiceTime = now + 13f + firstVoiceDelay;
    }

    // One floor patch and a small spray in a single draw. Local Z encodes the
    // droplet index. The shader animates these vertices inside the fixed bounds.
    static Mesh CreateSplashMesh()
    {
        const int quads = 1 + 16;
        var vertices = new Vector3[quads * 4];
        var triangles = new int[quads * 6];
        for (int i = 0; i < quads; i++)
        {
            int v = i * 4, t = i * 6;
            vertices[v] = new Vector3(-0.5f, -0.5f, i);
            vertices[v + 1] = new Vector3(-0.5f, 0.5f, i);
            vertices[v + 2] = new Vector3(0.5f, 0.5f, i);
            vertices[v + 3] = new Vector3(0.5f, -0.5f, i);
            triangles[t] = triangles[t + 3] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
        var mesh = new Mesh { name = "Patrol ink splash", vertices = vertices, triangles = triangles };
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(1.1f, 1.1f, 0.4f));
        mesh.UploadMeshData(true);
        return mesh;
    }

    void StampFootstep(float now, float side)
    {
        // Anchor to the lower shoe, retaining the alternating fallback for other rigs.
        float scale = transform.lossyScale.y;
        Vector3 contact = transform.position + transform.right * (side * 0.105f * scale);
        if (leftToe && rightToe && animator && animator.isActiveAndEnabled)
        {
            Vector3 left = Vector3.Lerp(leftToe.parent.position, leftToe.position, 0.62f);
            Vector3 right = Vector3.Lerp(rightToe.parent.position, rightToe.position, 0.62f);
            float difference = right.y - left.y;
            if (Mathf.Abs(difference) > 0.015f * scale)
                side = difference < 0f ? 1f : -1f;
            contact = side > 0f ? right : left;
        }
        Vector3 origin = contact;
        origin.y = transform.position.y + 0.48f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, obstructions, 1.12f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        RaycastHit floor = default;
        for (int i = 0; i < count; i++)
        {
            var hit = obstructions[i];
            if (hit.distance >= closest || hit.normal.y < 0.6f ||
                hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform)) continue;
            closest = hit.distance;
            floor = hit;
        }
        if (float.IsPositiveInfinity(closest)) return;

        var rotation = Quaternion.LookRotation(-floor.normal, Vector3.ProjectOnPlane(transform.forward, floor.normal));
        prints[nextPrint] = new Footprint
        {
            pose = Matrix4x4.TRS(floor.point + floor.normal * 0.006f, rotation, Vector3.one * (1.08f * scale)),
            time = now,
            side = side
        };
        nextPrint = (nextPrint + 1) % prints.Length;
    }

    void UpdateListening(bool focused, float now)
    {
        HasListeningEcho = false;
        if (!focused || Time.deltaTime <= 0f) return;
        float distance = Vector3.Distance(player.transform.position, transform.position);
        float range = muffled ? HearingRange * 0.8f : HearingRange;
        float level = 1f - Mathf.InverseLerp(range * 0.45f, range, distance);
        if (level <= 0.015f) return;

        // The mission listens for voices as well as steps. Only movement deposits paint.
        float lastSound = Mathf.Max(lastStepTime, voiceEndsAt);
        float pulse = 1f - Mathf.Clamp01((now - lastSound) / EchoDuration);
        HasListeningEcho = level * pulse > 0.015f;
        if (!splashMesh || !listeningMaterial) return;
        var draw = new RenderParams(listeningMaterial)
        {
            layer = body ? body.gameObject.layer : gameObject.layer,
            matProps = paint,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        // Improve visual contrast near the audible limit without changing hearing or mission logic.
        paint.SetFloat(Signal, Mathf.Sqrt(level));
        foreach (var print in prints)
        {
            float elapsed = now - print.time;
            if (print.side == 0f || elapsed >= PaintLifetime) continue;
            float newest = print.time == lastStepTime ? 1f : 0f;
            paint.SetVector(Stamp, new Vector4(elapsed / PaintLifetime, print.side, print.time, newest));
            Graphics.RenderMesh(draw, splashMesh, 0, print.pose);
        }
    }
}
