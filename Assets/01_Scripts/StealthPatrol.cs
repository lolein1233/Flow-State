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
    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int LocomotionRate = Animator.StringToHash("LocomotionRate");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int Signal = Shader.PropertyToID("_Signal");

    readonly RaycastHit[] obstructions = new RaycastHit[16];
    MaterialPropertyBlock auraProperties;
    SkinnedMeshRenderer aura;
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
    public bool HasListeningEcho => aura != null && aura.enabled;

    void Awake()
    {
        routeStart = transform.position;
        if (animator != null)
        {
            animator.SetBool(Grounded, true);
            animator.SetFloat(LocomotionRate, 0.95f);
        }

        if (body != null && listeningMaterial != null)
            CreateAura();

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
    }

    void LateUpdate()
    {
        float level = StealthListenFocus.UnduckedVolume;
        bool focused = player != null && player.IsListening;
        if (footstepSource != null) footstepSource.volume = footstepLevel * level * (focused ? 1f : 0.68f);
        if (voiceSource != null) voiceSource.volume = level * (focused ? 0.8f : 0.48f);
        UpdateAura(Time.time);
    }

    void OnDisable()
    {
        if (aura != null) aura.enabled = false;
        if (footstepSource != null) footstepSource.Stop();
        if (voiceSource != null) voiceSource.Stop();
        lastStepTime = float.NegativeInfinity;
        voiceEndsAt = float.NegativeInfinity;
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
        if (footstepSource == null || footstep == null) return;

        alternateStep = !alternateStep;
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

    void CreateAura()
    {
        var overlay = new GameObject("Silueta de escucha") { layer = body.gameObject.layer };
        overlay.transform.SetParent(body.transform, false);
        aura = overlay.AddComponent<SkinnedMeshRenderer>();
        aura.sharedMesh = body.sharedMesh;
        aura.bones = body.bones;
        aura.rootBone = body.rootBone;
        aura.localBounds = body.localBounds;
        aura.shadowCastingMode = ShadowCastingMode.Off;
        aura.receiveShadows = false;
        var materials = new Material[body.sharedMesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++)
            materials[i] = listeningMaterial;
        aura.sharedMaterials = materials;
        aura.enabled = false;
        auraProperties = new MaterialPropertyBlock();
    }

    void UpdateAura(float now)
    {
        if (aura == null) return;

        float lastSound = Mathf.Max(lastStepTime, voiceEndsAt);
        float pulse = 1f - Mathf.Clamp01((now - lastSound) / EchoDuration);
        float strength = 0f;
        if (Time.deltaTime > 0f && player != null && player.IsListening && pulse > 0f)
        {
            float distance = Vector3.Distance(player.transform.position, transform.position);
            float range = muffled ? HearingRange * 0.8f : HearingRange;
            strength = pulse * (1f - Mathf.InverseLerp(range * 0.45f, range, distance));
        }

        aura.enabled = strength > 0.015f;
        if (aura.enabled)
        {
            auraProperties.SetFloat(Signal, strength);
            aura.SetPropertyBlock(auraProperties);
        }
    }
}
