using System.Collections;
using System.Collections.Generic;
using FlowState.BodyFlow;
using Flowstate.Skating;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public partial class FPSController : MonoBehaviour
{
    [Header("Legacy")]
    public float speed = 5f;
    public float gravity = -18f;
    public float mouseSensitivity = 200f;
    public Transform cameraHolder;
    public float minY = -80f;
    public float maxY = 80f;
    public float focusMinY = -40f;
    public float focusMaxY = 40f;
    public bool canMove = true;
    public bool focusMode = false;

    [Header("Modo graffiti")]
    public bool startInGraffitiMode = false;
    public bool GraffitiAvailable { get; set; } = true;
    public KeyCode graffitiModeKey = KeyCode.Q;
    public KeyCode exitGraffitiKey = KeyCode.Escape;
    public GameObject graffitiCursorCanvas;
    public GraffitiRaycastUI graffitiRaycast;
    public bool requirePaintableToEnterGraffiti = true;
    public bool allowMovementInGraffitiMode = true;
    public float graffitiMoveSpeed = 2.25f;
    public bool lockCameraAimInGraffitiMode = true;

    [Header("Vista vertical de graffiti")]
    [Range(-89f, 0f)] public float graffitiMinPitch = -85f;
    [Range(0f, 89f)] public float graffitiMaxPitch = 85f;

    [Header("Movimiento tercera persona")]
    public float walkSpeed = 1.8f;
    public float sprintSpeed = 5.5f;
    public float acceleration = 14f;
    public float deceleration = 20f;
    public float airControl = 0.45f;
    public float airDeceleration = 1.4f;
    public float directionChangeBoost = 1.5f;
    public float rotationSmoothTime = 0.07f;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public KeyCode jumpKey = KeyCode.Space;
    public float jumpHeight = 1.35f;
    public float coyoteTime = 0.12f;
    public float jumpBufferTime = 0.12f;

    [Header("Sigilo")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public KeyCode listenKey = KeyCode.X;
    [SerializeField, Min(0.1f)] float crouchSpeed = 0.605f;
    [Tooltip("Cuánto más rápido va agachado con SHIFT. Se oye un poco más.")]
    [SerializeField, Range(1f, 2f)] float crouchHurry = 1.45f;
    [SerializeField, Range(0.45f, 0.95f)] float crouchHeightRatio = 0.62f;
    [SerializeField, Min(0f)] float crouchCameraDrop = 0.64f;

    public bool IsCrouched { get; private set; }
    public GraffitiBackpack Backpack { get; private set; }
    public bool CanUseBackpack => isActiveAndEnabled && canMove && controller != null &&
        (CanPaintFromLedge || (stableGrounded || controller.isGrounded) && !isParkouring && !isClimbing) && !isAirRolling &&
        !skating && !hasCombatLockPoint && !teleportTransitionActive && !pauseInputSuspended;
    public bool IsListening => IsCrouched && stableGrounded && canMove && listeningHeld &&
        isActiveAndEnabled && !pauseInputSuspended && !teleportTransitionActive && !PauseMenuController.GameplayInputBlocked;
    public float StealthNoiseRadius => !stableGrounded || currentPlanarSpeed < 0.12f ? 0f :
        IsCrouched ? Mathf.Lerp(1.25f, 2.6f, Mathf.InverseLerp(CrouchWorldSpeed, CrouchWorldSpeed * crouchHurry, currentPlanarSpeed)) : Mathf.Lerp(3f, 8f, Mathf.InverseLerp(walkSpeed, sprintSpeed, currentPlanarSpeed));
    public Vector3 StealthEyePosition => controller != null
        ? transform.TransformPoint(controller.center + Vector3.up * (controller.height * 0.37f))
        : transform.position;
    float CrouchWorldSpeed => crouchSpeed * Mathf.Abs(transform.lossyScale.z);

    [Header("Skate")]
    [Tooltip("Apagado: la tecla no saca la tabla en esta escena.")]
    [SerializeField] bool permitirSkate = true;
    [SerializeField] KeyCode skateKey = KeyCode.K;
    [SerializeField, Min(0.1f)] float skateSpeed = 6.5f;
    [SerializeField, Min(0.1f)] float skateAcceleration = 6f;
    [SerializeField, Min(0.1f)] float skateCoastDrag = 1.25f;
    [SerializeField, Min(0.1f)] float skateBrake = 10f;
    [SerializeField, Min(0.1f)] float skateOllieHeight = 0.65f;
    [SerializeField] SkateLocomotion advancedSkating;
    [SerializeField] SkatePresentation skatePresentation;

    [Header("Camara")]
    public Camera cameraOverride;
    public Vector3 cameraTargetOffset = new Vector3(0f, 1.45f, 0f);
    public Vector3 thirdPersonOffset = new Vector3(0f, 0.35f, -4.25f);
    public Vector3 firstPersonOffset = new Vector3(0f, 1.55f, 0.1f);
    public float thirdPersonMinY = -35f;
    public float thirdPersonMaxY = 65f;
    public float cameraModeBlendSpeed = 12f;
    public float cameraCollisionRadius = 0.22f;
    [Tooltip("Metros que la cámara se aleja mientras se trepa o se cuelga.")]
    [SerializeField, Min(0f)] float climbCameraBack = 1.1f;
    float climbView;
    // Pegado a un muro se mira hasta un poco más atrás del hombro: más allá la cámara queda metida en la pared.
    const float ClimbLook = 105f, ClimbClear = 3.2f;
    Vector2 climbSwing, climbSwingVelocity;
    float climbLookVelocity;
    // Donde quedó parado al subirse, si sigue teniendo el muro encima.
    Vector3? perch;
    Vector3 climbOut, climbOutVelocity;
    public float cameraCollisionPadding = 0.15f;
    public LayerMask cameraCollisionMask = ~0;

    [Header("Camara tercera persona avanzada")]
    public Vector3 thirdPersonShoulderOffset = new Vector3(0.48f, 0.08f, 0f);
    public float thirdPersonTargetSmoothTime = 0.075f;
    public float thirdPersonPositionSmoothTime = 0.055f;
    public float thirdPersonYawSmoothTime = 0.055f;
    public float thirdPersonPitchSmoothTime = 0.045f;
    public float thirdPersonRotationSharpness = 18f;
    public float thirdPersonLookAheadDistance = 0.65f;
    public float thirdPersonLookAheadSmoothTime = 0.16f;
    [Range(0f, 1f)] public float thirdPersonLateralLookAheadMultiplier = 0f;
    [Range(0f, 1f)] public float thirdPersonBackwardLookAheadMultiplier = 0.3f;
    public float thirdPersonLookAheadDeadZone = 0.2f;
    public float thirdPersonMinCameraDistance = 0.28f;
    public float cameraCollisionSnapSmoothTime = 0.025f;
    public float cameraCollisionReturnSmoothTime = 0.18f;
    public float thirdPersonFov = 62f;
    public float sprintFov = 68f;
    public float graffitiFov = 60f;
    public float cameraFovSmoothTime = 0.14f;

    [Header("Combate / Lock-on")]
    public float combatLockLookSharpness = 11f;
    public float combatLockPlayerTurnSharpness = 13f;
    public float combatLockCameraFraming = 0.36f;
    public float combatLockPitchBias = 8f;

    [Header("Parkour")]
    public LayerMask parkourMask = ~0;
    [Tooltip("Capas fisicas que pueden servir como suelo o bloquear el cuerpo durante vaults y subidas. Debe incluir Default ademas de Wall/Parkour.")]
    public LayerMask movementCollisionMask = ~0;
    public float wallCheckDistance = 1.45f;
    public float wallCheckHeight = 0.52f;
    public float vaultMaxHeight = 1.15f;
    [Tooltip("Un obstaculo mas profundo se sube en vez de cruzarse de un salto.")]
    public float vaultMaxDepth = 1000f;
    public float climbMaxHeight = 2.6f;
    public float vaultForwardDistance = 1.35f;
    public float climbForwardOffset = 0.65f;
    public float vaultDuration = 0.42f;
    public float climbDuration = 0.72f;
    public float vaultArcHeight = 0.55f;
    public float climbArcHeight = 0.25f;
    public float landingProbeHeight = 2.4f;
    public float wallProbeRadius = 0.22f;
    public float groundProbeRadius = 0.18f;
    public float landingClearance = 0.06f;
    public float minimumGroundNormal = 0.55f;

    [Header("Variantes de vault")]
    public float lowVaultMaxHeight = 0.65f;
    public float mediumVaultMaxHeight = 0.95f;
    public float lowVaultDuration = 0.5f;
    public float highVaultDuration = 0.84f;
    public float lowVaultArcHeight = 0.32f;
    public float highVaultArcHeight = 0.78f;

    [Header("Subida al borde")]
    public float wallTopOutDuration = 1.05f;
    public float wallTopOutArcHeight = 0.04f;
    public float wallTopOutForwardOffset = 0.85f;
    [Range(0f, 1f)] public float wallTopOutVerticalStart = 0.36f;
    [Range(0f, 1f)] public float wallTopOutVerticalEnd = 0.82f;
    [Range(0f, 1f)] public float wallTopOutForwardStart = 0.68f;
    [Range(0f, 1f)] public float wallTopOutForwardEnd = 0.95f;

    [Header("Escalada continua")]
    public bool enableClimbing = true;
    public bool requireClimbableMarker = false;
    public KeyCode dropClimbKey = KeyCode.LeftControl;
    public float climbDetectDistance = 1.15f;
    public float climbMoveSpeed = 2.15f;
    public float climbSideSpeed = 1.1f;
    [Tooltip("Por una escala se sube de a un peldaño por mano: más lento que por un muro.")]
    [Min(.1f)] public float ladderClimbSpeed = 1.6f;
    public float climbSurfaceOffset = 0.45f;
    public float climbSnapSpeed = 12f;
    public float climbTopProbeHeight = 1.8f;
    public float climbTopForwardOffset = 0.75f;
    public float climbAutoTopOutInput = 0.65f;
    public float climbMaxSurfaceAngle = 0.35f;
    public float climbInputDeadZone = 0.08f;
    public float climbAnimationResponse = 10f;
    public float climbContactGraceTime = 0.12f;
    public float climbProbeVerticalSpread = 0.5f;
    public float climbProbeSideSpread = 0.24f;
    public float climbNormalContinuityWeight = 0.45f;

    [Header("Salto entre paredes")]
    public bool enableWallJump = true;
    public float wallJumpDistance = 4.25f;
    public float wallJumpDuration = 0.58f;
    public float wallJumpArcHeight = 0.72f;
    public float wallJumpVerticalRise = 0.2f;
    [Range(0f, 1f)] public float wallJumpSideSteer = 0.55f;
    public float wallJumpProbeRadius = 0.2f;

    [Header("Caida y aterrizaje")]
    public float fallingAnimationVelocity = -0.85f;
    public float minimumFallingAirTime = 0.12f;
    public float minimumFallingDistance = 0.35f;
    public float landingAnimationLeadTime = 0.34f;
    public float landingAnimationProbeDistance = 4f;

    [Header("Rodada aerea")]
    public bool enableAirRoll = true;
    public float airRollDoubleTapWindow = 0.38f;
    public float airRollDuration = 0.8f;

    [Header("Visual y animacion")]
    public Transform visualRoot;
    public Animator animator;
    public bool hideVisualInGraffitiMode = true;
    public bool useGroundContactShadow = true;

    [Header("Ritmo de locomocion")]
    [Min(0.1f)] public float walkAnimationReferenceSpeed = 1.1f;
    [Min(0.1f)] public float runAnimationReferenceSpeed = 3.5f;
    [Tooltip("Metros por segundo que avanzan de verdad los clips de caminar y correr con la escala de este jugador. Con esto los pies no patinan. En cero se usa el ritmo anterior.")]
    [SerializeField] Vector2 velocidadDeLosClips;

    [Header("Apoyo al suelo")]
    public bool alignFeetToGroundOnStart = true;
    public float controllerSkinWidthOnGround = 0.03f;
    [Tooltip("Compensacion visual de la suela. Un valor levemente negativo evita que el contorno cartoon deje una linea de aire visible.")]
    public float footGroundPadding = -0.005f;
    public float footGroundProbeHeight = 5f;
    public float footGroundProbeDistance = 20f;
    public float maxFootGroundSnap = 0.35f;

    [Header("Contacto dinamico y escaleras")]
    [Tooltip("Altura mundial de escalon usada solo cuando existe suelo estable. Debe superar el peldaño mas alto con un margen pequeno.")]
    public float groundedStepOffset = 0.52f;
    public float airborneStepOffset = 0f;
    [Tooltip("Distancia mundial maxima que se sigue hacia abajo sin entrar en caida. Cubre peldaños y bordes pequenos.")]
    public float groundSnapDistance = 0.52f;
    public float groundSnapSpeed = 13f;
    public float groundStickVelocity = 3.5f;
    public float groundProbeStartOffset = 0.06f;
    [Range(0.25f, 0.95f)] public float groundProbeRadiusScale = 0.74f;
    public float jumpGroundProbeLockout = 0.16f;
    public float stepSurfaceProbeInset = 0.16f;
    public float stepHeightTolerance = 0.06f;

    CharacterController controller;
    GraffitiMenuDrawer graffitiMenu;
    GraffitiQuickPainter quickGraffiti;
    CapsuleCollider legacyCapsuleCollider;
    PlayerGroundContactShadow groundContactShadow;
    BodyFlowController bodyFlow;
    SkateBoardVisual skateBoard;
    Camera playerCamera;
    Transform cameraTransform;
    readonly HashSet<int> animatorParameters = new HashSet<int>();
    const int PhysicsQueryCapacity = 64;
    readonly RaycastHit[] physicsHitBuffer = new RaycastHit[PhysicsQueryCapacity];
    readonly Collider[] physicsOverlapBuffer = new Collider[PhysicsQueryCapacity];

    float pitch;
    float orbitYaw;
    float cameraYaw;
    float lastSkateCameraInput;
    float cameraPitch;
    float cameraYawVelocity;
    float cameraPitchVelocity;
    float cameraDistance = -1f;
    float cameraDistanceVelocity;
    float cameraFovVelocity;
    float externalThirdPersonFovOffset;
    float musicPlayerFovOffset;
    // Con el reproductor en la mano las flechas son de su cruceta; se camina con WASD.
    internal bool arrowsBusy;
    float combatLockFovOffset;
    float turnVelocity;
    float verticalVelocity;
    float currentPlanarSpeed;
    Vector3 currentPlanarVelocity;
    Vector3 actualBodyFlowVelocity;
    int bodyFlowMovementFrame = -1;
    BodyFlowTraversal bodyFlowTraversal;
    float lastGroundedTime = -999f;
    float jumpPressedTime = -999f;
    // Pausa entre un salto libre y el siguiente, contada desde que pisa. La pone la misión: en la calle sí, en la fuga y en los techos no.
    internal float JumpRest { get; set; }
    // En la huida se pasan de una las vallas y cajas que de otro modo habría que subir; corriendo, además, desde más lejos.
    internal bool Fleeing { get; set; }
    // En el andamio todo se pasa con el salto de valla, los pies por delante. La pirueta queda para el resto del mapa.
    internal bool OnScaffold { get; set; }
    bool PassesOver => Fleeing || OnScaffold;
    bool Rushing => PassesOver && currentPlanarSpeed >= 3f;
    const float RushHeight = 3f, RushDepth = 2.4f, RushReach = 2.8f, RushWait = 0.45f;
    float rushAskedUntil = -999f;
    bool freeJump, jumpWaited;
    float restUntil;
    int groundAlignmentFramesRemaining;
    float groundAlignmentSettles;
    Vector3 previousCameraPlayerPosition;
    Vector3 smoothedCameraTarget;
    Vector3 cameraTargetVelocity;
    Vector3 cameraPositionVelocity;
    Vector3 cameraLookAhead;
    Vector3 cameraLookAheadVelocity;
    bool cameraStateInitialized;
    bool cameraModeTransitioning;
    Vector3 lastCameraWorldPosition;
    Quaternion lastCameraWorldRotation;
    bool teleportTransitionActive;
    bool pauseInputSuspended;
    bool resumeJumpInputGuard;
    int resumeInputBlockFrames;
    bool graffitiMode;
    bool listeningHeld;
    float standingHeight;
    Vector3 standingCenter;
    float standingLegacyHeight;
    Vector3 standingLegacyCenter;
    bool skating;
    bool skatePushing;
    bool skateOllie;
    int lastGraffitiModeEnterFrame = -1;
    bool isParkouring;
    bool isClimbing;
    bool climbAllowSideways = true;
    float climbSpeedMultiplier = 1f;
    float climbInput;
    float climbAnimationInput;
    float climbContactLostTimer;
    float lastAirborneVerticalSpeed;
    float airborneAnimationTime;
    float lastJumpStartedTime = -999f;
    float takeoffHeight;
    float airRollEndTime = -999f;
    // La velocidad que toma la pirueta para llegar al otro lado. Cero: no pasa por encima de nada.
    float airRollSpeed;
    // La pirueta que pasa rasante por encima de algo. Mientras dura no choca con lo que está saltando.
    struct Flip { public Vector3 way; public float time, enter, exit, near, far; }
    Flip flip;
    bool flipping;
    // Subida a un bloque que partió con ESPACIO: si se aprieta otra vez enseguida, era una pirueta.
    Coroutine climbingUp;
    float climbingUpSince = -999f;
    Vector3 climbNormal;
    Collider climbCollider;
    bool wasGrounded;
    bool stableGrounded;
    bool hasStableGroundHit;
    RaycastHit stableGroundHit;
    float stableGroundDistance;
    CollisionFlags lastMovementCollisionFlags;
    float airbornePeakBottomY;
    float airborneDropDistance;
    bool landingAnimationQueued;
    bool isAirRolling;
    bool hasCombatLockPoint;
    Vector3 combatLockPoint;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int LocomotionRateHash = Animator.StringToHash("LocomotionRate");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
    static readonly int GraffitiModeHash = Animator.StringToHash("GraffitiMode");
    static readonly int ParkourHash = Animator.StringToHash("Parkour");
    static readonly int ClimbingHash = Animator.StringToHash("Climbing");
    static readonly int ClimbInputHash = Animator.StringToHash("ClimbInput");
    static readonly int JumpHash = Animator.StringToHash("Jump");
    static readonly int VaultLowHash = Animator.StringToHash("VaultLow");
    static readonly int VaultMediumHash = Animator.StringToHash("VaultMedium");
    static readonly int VaultHighHash = Animator.StringToHash("VaultHigh");
    static readonly int TopOutHash = Animator.StringToHash("TopOut");
    static readonly int HangHash = Animator.StringToHash("Hang");
    static readonly int FallingHash = Animator.StringToHash("Falling");
    static readonly int LandHash = Animator.StringToHash("Land");
    static readonly int RollHash = Animator.StringToHash("Roll");
    static readonly int AirRollState = Animator.StringToHash("AirRoll");
    static readonly int PaintHash = Animator.StringToHash("Paint");
    static readonly int SkatePushingHash = Animator.StringToHash("SkatePushing");
    static readonly int CrouchedHash = Animator.StringToHash("Crouched");
    static readonly int CrouchMoveHash = Animator.StringToHash("CrouchMove");
    static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
    static readonly int WalkState = Animator.StringToHash("Base Layer.Walk");
    static readonly int SkateRideState = Animator.StringToHash("Base Layer.SkateRide");
    static readonly int SkateOllieState = Animator.StringToHash("Base Layer.SkateOllie");

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        bodyFlow = GetComponent<BodyFlowController>();
        graffitiMenu = GetComponentInChildren<GraffitiMenuDrawer>(true);
        quickGraffiti = GetComponent<GraffitiQuickPainter>();
        legacyCapsuleCollider = GetComponent<CapsuleCollider>();
        standingHeight = controller.height;
        standingCenter = controller.center;
        if (legacyCapsuleCollider != null)
        {
            standingLegacyHeight = legacyCapsuleCollider.height;
            standingLegacyCenter = legacyCapsuleCollider.center;
        }
        ResolveReferences();
        CacheAnimatorParameters();
        ConfigureGroundContactShadow();
        if (Application.isPlaying && !TryGetComponent<StealthListenFocus>(out _))
            gameObject.AddComponent<StealthListenFocus>();
        Backpack = GetComponent<GraffitiBackpack>();
        if (Application.isPlaying && Backpack == null && (quickGraffiti != null || GetComponent<GraffitiPainter>() != null))
            Backpack = gameObject.AddComponent<GraffitiBackpack>();
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        orbitYaw = transform.eulerAngles.y;
        cameraYaw = orbitYaw;
        cameraPitch = pitch;
        previousCameraPlayerPosition = transform.position;
        graffitiMode = startInGraffitiMode && GraffitiAvailable;
        jumpPressedTime = -999f;
        lastGroundedTime = -999f;
        stableGrounded = controller.isGrounded;
        wasGrounded = stableGrounded;
        airbornePeakBottomY = GetControllerBottomY();
        airborneDropDistance = 0f;
        landingAnimationQueued = false;
        lastAirborneVerticalSpeed = 0f;
        airborneAnimationTime = 0f;
        lastJumpStartedTime = -999f;
        airRollEndTime = -999f;
        isAirRolling = false;
        ConfigureGroundContact();
        ApplyModeInstant();
        CacheAnimatorParameters();
        ResetMovementAnimator();
        CreateFigure();
        groundAlignmentFramesRemaining = alignFeetToGroundOnStart ? 12 : 0;
        UpdateCursorState();
    }

    void Update()
    {
        if (teleportTransitionActive || pauseInputSuspended || GraffitiBackpack.InputBlocked) return;

        if (resumeInputBlockFrames > 0)
        {
            resumeInputBlockFrames--;
            jumpPressedTime = -999f;
            return;
        }

        if (resumeJumpInputGuard)
        {
            jumpPressedTime = -999f;

            if (Input.GetKey(jumpKey))
                return;

            resumeJumpInputGuard = false;
        }

        ResolveReferences();
        if (!ledge && Input.GetKeyDown(crouchKey))
            TrySetCrouched(!IsCrouched);
        listeningHeld = Input.GetKey(listenKey);
        HandleSkateToggle();
        HandleModeInput();
        UpdateCursorState();
        HandleLook();
        if (!graffitiMode)
            UpdateCameraOrbit(Time.deltaTime);

        if (isClimbing || isParkouring) freeJump = false;
        if (isParkouring && Input.GetKeyDown(jumpKey)) FlipInsteadOfClimbing(GetThirdPersonMoveDirection(MoveInput()));
        if (isClimbing)
            HandleClimbing();
        else if (!isParkouring)
            HandleMovement();

        UpdateAnimator();
        UpdateVisualState();
    }

    void LateUpdate()
    {
        if (teleportTransitionActive) return;
        // Con la mochila abierta o en pausa el cuerpo sostiene su pose: colgado, las manos no sueltan el borde.
        if (pauseInputSuspended || GraffitiBackpack.InputBlocked) { PoseBody(Time.deltaTime); return; }
        if (advancedSkating && advancedSkating.IsActive && skatePresentation)
        {
            bool deploying = skatePresentation.DeployingDeck;
            skatePresentation.Step(advancedSkating.Frame, Time.deltaTime, advancedSkating.ViewOffset);
            if (deploying && !skatePresentation.DeployingDeck && animator && animator.isInitialized)
                animator.CrossFadeInFixedTime(SkateRideState, 0.15f, 0, 0f);
        }
        else if (advancedSkating && skatePresentation)
            skatePresentation.PresentCarriedDeck(permitirSkate && canMove && !graffitiMode && !isClimbing && !isParkouring &&
                !hasCombatLockPoint && !isAirRolling, animator);
        UpdateCamera();
        UpdateInitialGroundAlignment();
        PoseBody(Time.deltaTime);

        if (skating && animator && skateBoard != null && (!advancedSkating || !advancedSkating.IsActive))
        {
            Vector3 normal = hasStableGroundHit ? stableGroundHit.normal : Vector3.up;
            bool olliePose = skateOllie || animator.GetCurrentAnimatorStateInfo(0).fullPathHash == SkateOllieState;
            skateBoard.Follow(transform, stableGrounded, olliePose, GetControllerBottomY(), normal);
        }
    }

    void OnDisable()
    {
        listeningHeld = false;
        SetSkating(false);
        if (skatePresentation) skatePresentation.CancelDeckPickup();
    }

    void ResolveReferences()
    {
        if (graffitiMenu == null)
            graffitiMenu = GetComponentInChildren<GraffitiMenuDrawer>(true);

        if (cameraHolder == null && Camera.main != null)
            cameraHolder = Camera.main.transform;

        if (cameraOverride != null)
            playerCamera = cameraOverride;
        else if (cameraHolder != null)
            playerCamera = cameraHolder.GetComponent<Camera>();
        else
            playerCamera = Camera.main;

        if (playerCamera != null)
            cameraTransform = playerCamera.transform;
        else
            cameraTransform = cameraHolder;

        if (graffitiRaycast == null)
            graffitiRaycast = GetComponent<GraffitiRaycastUI>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    void CacheAnimatorParameters()
    {
        animatorParameters.Clear();

        if (animator == null)
            return;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
            animatorParameters.Add(parameter.nameHash);
    }

    void ResetMovementAnimator()
    {
        if (animator == null)
            return;

        ResetAnimatorTrigger(JumpHash);
        ResetAnimatorTrigger(VaultLowHash);
        ResetAnimatorTrigger(VaultMediumHash);
        ResetAnimatorTrigger(VaultHighHash);
        ResetAnimatorTrigger(TopOutHash);
        ResetAnimatorTrigger(HangHash);
        ResetAnimatorTrigger(LandHash);
        ResetAnimatorTrigger(RollHash);
        SetAnimatorBool(ParkourHash, false);
        SetAnimatorBool(ClimbingHash, false);
        SetAnimatorBool(FallingHash, false);
        SetAnimatorBool(CrouchedHash, IsCrouched && stableGrounded);
        SetAnimatorFloat(CrouchMoveHash, 0f);
        figure?.Forget();
        leaping = false;
        climbAnimationInput = 0f;
        SetAnimatorFloat(ClimbInputHash, 0f);
        SetAnimatorFloat(SpeedHash, 0f);
        SetAnimatorFloat(LocomotionRateHash, 1f);
        SetAnimatorFloat(VerticalSpeedHash, 0f);

        if (animator.isActiveAndEnabled)
        {
            animator.Play("Idle", 0, 0f);
            animator.Update(0f);
        }
    }

    void ConfigureGroundContact()
    {
        if (controller == null)
            return;

        if (controllerSkinWidthOnGround > 0f)
            controller.skinWidth = Mathf.Min(controller.skinWidth, controllerSkinWidthOnGround);

        controller.minMoveDistance = 0f;
        SetControllerStepOffset(controller.isGrounded);
    }

    void ConfigureGroundContactShadow()
    {
        groundContactShadow = GetComponent<PlayerGroundContactShadow>();

        if (!useGroundContactShadow)
        {
            if (groundContactShadow != null)
                groundContactShadow.enabled = false;

            return;
        }

        if (groundContactShadow == null)
            groundContactShadow = gameObject.AddComponent<PlayerGroundContactShadow>();

        groundContactShadow.enabled = true;
        groundContactShadow.Configure(controller, animator, visualRoot, movementCollisionMask);
    }

    void UpdateInitialGroundAlignment()
    {
        if (groundAlignmentFramesRemaining <= 0)
            return;

        // Los intentos cuentan solo cuando ya existe contacto estable. Antes se
        // consumian durante la caida inicial y el visual podia quedar con el
        // offset de importacion, separado del suelo al aterrizar.
        // Tampoco cuentan subiendose a algo: ahi los pies van por el aire y el cuerpo quedaba hundido.
        // Ni agachado: la altura que calza con las rodillas dobladas deja flotando al pararse.
        if (isParkouring || IsCrouched || controller != null && !controller.isGrounded && !stableGrounded)
        {
            groundAlignmentSettles = Time.time + 1.2f;
            return;
        }

        bool aligned = AlignVisualFeetToGround();
        // Recien caido trae las piernas recogidas: se sigue calzando hasta que queda de pie. Si no, queda hundido.
        if (Time.time < groundAlignmentSettles)
            return;

        groundAlignmentFramesRemaining--;

        if (aligned)
            groundAlignmentFramesRemaining = 0;
    }

    bool AlignVisualFeetToGround()
    {
        if (visualRoot == null)
            return false;

        float groundY;
        float footY;

        if (!TryFindGroundBelowPlayer(out groundY) || !TryFindLowestFootY(out footY))
            return false;

        // Recien teletransportado, el controlador todavia dice que pisa: en el aire no hay suelo con que calzar.
        if (controller != null && Mathf.Abs(GetControllerBottomY() - groundY) > 0.2f)
            return false;

        float targetFootY = groundY + footGroundPadding;
        float deltaY = Mathf.Clamp(targetFootY - footY, -maxFootGroundSnap, maxFootGroundSnap);

        if (Mathf.Abs(deltaY) < 0.001f)
            return true;

        visualRoot.position += Vector3.up * deltaY;
        return true;
    }

    bool TryFindGroundBelowPlayer(out float groundY)
    {
        groundY = 0f;

        Vector3 origin = transform.position + Vector3.up * footGroundProbeHeight;
        float distance = footGroundProbeHeight + footGroundProbeDistance;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore);

        if (hits.Length == 0)
            return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Collider[] ownColliders = GetComponentsInChildren<Collider>(true);

        foreach (RaycastHit hit in hits)
        {
            if (hit.normal.y < 0.35f || IsOwnCollider(hit.collider, ownColliders))
                continue;

            groundY = hit.point.y;
            return true;
        }

        return false;
    }

    bool TryFindLowestFootY(out float footY)
    {
        footY = float.PositiveInfinity;
        Transform root = animator != null ? animator.transform : visualRoot;
        bool foundFootBone = false;

        foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
        {
            string boneName = bone.name.ToLowerInvariant();

            if (!boneName.Contains("foot") && !boneName.Contains("toe"))
                continue;

            footY = Mathf.Min(footY, bone.position.y);
            foundFootBone = true;
        }

        if (foundFootBone)
            return true;

        Renderer[] renderers = visualRoot.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer visualRenderer in renderers)
            footY = Mathf.Min(footY, visualRenderer.bounds.min.y);

        return renderers.Length > 0;
    }

    bool IsOwnCollider(Collider candidate, Collider[] ownColliders)
    {
        foreach (Collider ownCollider in ownColliders)
        {
            if (candidate == ownCollider)
                return true;
        }

        return false;
    }

    void HandleModeInput()
    {
        if (Input.GetKeyDown(exitGraffitiKey) && graffitiMode &&
            (quickGraffiti == null || (!quickGraffiti.BookOpen && !quickGraffiti.MenuClosedThisFrame)) &&
            (graffitiMenu == null || (!graffitiMenu.IsMenuOpen && !graffitiMenu.ClosedThisFrame)))
        {
            ExitGraffitiMode();
            return;
        }

        if (!graffitiMode && Input.GetKeyDown(graffitiModeKey) && CanPaintFromLedge)
        {
            EnterGraffitiMode();
            return;
        }

        // En un borde, bajar o soltarse lo decide StepLedge.
        if (isClimbing && !ledge && !graffitiMode && (Input.GetKeyDown(dropClimbKey) || Input.GetKeyDown(exitGraffitiKey)))
        {
            ExitClimb(true);
            return;
        }

        if (!isClimbing && Input.GetKeyDown(graffitiModeKey) && !graffitiMode && CanEnterGraffitiMode())
            EnterGraffitiMode();
    }

    bool CanEnterGraffitiMode()
    {
        if (!GraffitiAvailable)
            return false;

        if (skating && !stableGrounded)
            return false;

        if (!requirePaintableToEnterGraffiti)
            return true;

        return graffitiRaycast == null || graffitiRaycast.TryFindWall(PaintEye, out _);
    }

    void HandleLook()
    {
        // Mouse axes are deltas. Keep the previous 60 Hz sensitivity without scaling twice by time.
        float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity / 60f;
        float mouseY = Input.GetAxisRaw("Mouse Y") * mouseSensitivity / 60f;
        if (Mathf.Abs(mouseX) + Mathf.Abs(mouseY) > 0.02f)
            lastLookTime = Time.time;

        if (graffitiMode)
        {
            bool contactTool = Backpack != null && !Backpack.SprayEquipped;
            if ((!contactTool && lockCameraAimInGraffitiMode) ||
                (contactTool && ((graffitiMenu != null && graffitiMenu.IsMenuOpen) ||
                    (quickGraffiti != null && quickGraffiti.BookOpen))))
                return;

            pitch -= mouseY;
            float minimumPitch = Mathf.Min(graffitiMinPitch, graffitiMaxPitch);
            float maximumPitch = Mathf.Max(graffitiMinPitch, graffitiMaxPitch);
            pitch = Mathf.Clamp(pitch, minimumPitch, maximumPitch);
            if (ledge) { AimFromLedge(mouseX, 0f); return; }

        orbitYaw += mouseX;
        transform.rotation = Quaternion.Euler(0f, orbitYaw, 0f);
        return;
    }

        if (hasCombatLockPoint)
        {
            UpdateCombatLockLook();
            return;
        }

        if (skating && advancedSkating && advancedSkating.IsActive && advancedSkating.Profile.useBoardTuning &&
            skatePresentation && !skatePresentation.UseFirstPerson)
        {
            if (Mathf.Abs(mouseX) + Mathf.Abs(mouseY) > 0.015f)
                lastSkateCameraInput = Time.unscaledTime;
            else if (Time.unscaledTime - lastSkateCameraInput > 0.65f)
            {
                Vector3 travel = Vector3.ProjectOnPlane(advancedSkating.Frame.Velocity, Vector3.up);
                if (travel.sqrMagnitude > 2.25f)
                {
                    float heading = Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg;
                    orbitYaw = Mathf.LerpAngle(orbitYaw, heading, 1f - Mathf.Exp(-2.1f * Time.deltaTime));
                }
            }
        }
        orbitYaw += mouseX;
        pitch -= mouseY;
        pitch = Mathf.Clamp(pitch, thirdPersonMinY, thirdPersonMaxY);
    }

    void UpdateCombatLockLook()
    {
        Vector3 origin = transform.position + cameraTargetOffset * 0.75f;
        Vector3 toTarget = combatLockPoint - origin;
        Vector3 planarToTarget = toTarget;
        planarToTarget.y = 0f;

        if (planarToTarget.sqrMagnitude <= 0.0001f)
            return;

        float desiredYaw = Mathf.Atan2(planarToTarget.x, planarToTarget.z) * Mathf.Rad2Deg;
        float planarDistance = Mathf.Max(0.1f, planarToTarget.magnitude);
        float desiredPitch = Mathf.Atan2(toTarget.y, planarDistance) * Mathf.Rad2Deg + combatLockPitchBias;
        desiredPitch = Mathf.Clamp(desiredPitch, thirdPersonMinY, thirdPersonMaxY);

        float blend = 1f - Mathf.Exp(-combatLockLookSharpness * Time.deltaTime);
        orbitYaw = Mathf.LerpAngle(orbitYaw, desiredYaw, blend);
        pitch = Mathf.Lerp(pitch, desiredPitch, blend);
    }

    Vector2 MoveInput()
    {
        var input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (!arrowsBusy) return input;
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow))
            input.x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow))
            input.y = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
        return input;
    }

    void HandleMovement()
    {
        Vector2 input = MoveInput();
        if (skating && advancedSkating && advancedSkating.IsActive)
        {
            StepAdvancedSkating(input);
            return;
        }
        StepMovement(input, Input.GetKey(sprintKey), Input.GetKeyDown(jumpKey), Time.deltaTime);
    }

    void StepAdvancedSkating(Vector2 input)
    {
        bool jump = Input.GetKeyDown(jumpKey);
        bool slide = Input.GetKey(sprintKey);
        if (jump && slide && input.y > 0.25f && TryTransferSkateToParkour()) return;
        long previousTick = advancedSkating.Frame.Ticks;
        advancedSkating.Drive(Time.deltaTime, input, orbitYaw, jump,
            Input.GetKey(jumpKey), slide, skatePresentation && skatePresentation.DeployingDeck,
            skatePresentation && skatePresentation.CanBufferDeckJump);
        SkateTelemetryFrame frame = advancedSkating.Frame;
        if (previousTick == frame.Ticks) return;

        lastMovementCollisionFlags = advancedSkating.MoveFlags;
        verticalVelocity = frame.VerticalSpeed;
        currentPlanarVelocity = Vector3.ProjectOnPlane(frame.Velocity, Vector3.up);
        currentPlanarSpeed = currentPlanarVelocity.magnitude;
        actualBodyFlowVelocity = currentPlanarVelocity;
        bodyFlowMovementFrame = Time.frameCount;
        stableGrounded = frame.Supported;
        hasStableGroundHit = false;
        if (stableGrounded) lastGroundedTime = Time.time;
        SetControllerStepOffset(stableGrounded && frame.State != SkateState.Grinding);
        // The advanced rig owns the full push and jump poses on the authored ride stance.
        skatePushing = !skatePresentation && frame.Propelling && frame.State == SkateState.Grounded;
        skateOllie = frame.State == SkateState.Airborne;
    }

    void HandleSkateToggle()
    {
        if (skating && (!canMove || hasCombatLockPoint || (advancedSkating && !advancedSkating.IsActive)))
            SetSkating(false);
        else if (permitirSkate && Input.GetKeyDown(skateKey) && (!skating || stableGrounded))
        {
            if (skating && advancedSkating && skatePresentation) skatePresentation.BeginDeckPickup();
            SetSkating(!skating);
        }
    }

    bool TryTransferSkateToParkour()
    {
        if (!skating || !advancedSkating || !stableGrounded ||
            (skatePresentation && skatePresentation.DeployingDeck) || !TryStartParkour(transform.forward)) return false;
        SetSkating(false);
        if (skatePresentation) skatePresentation.CancelDeckPickup();
        return true;
    }

    bool SetSkating(bool enabled)
    {
        if (skating == enabled) return true;

        if (!enabled)
        {
            if (advancedSkating) advancedSkating.End();
            if (skatePresentation) skatePresentation.SetActive(false);
            skating = skatePushing = skateOllie = false;
            skateBoard?.Hide();
            SetAnimatorBool(SkatePushingHash, false);
            if (!isParkouring && !isClimbing && animator && animator.isActiveAndEnabled && animator.isInitialized)
                FadeToLocomotion();
            return true;
        }

        if (!canMove || !stableGrounded || graffitiMode || IsCrouched || isClimbing || isParkouring ||
            hasCombatLockPoint || !animator || !animator.isActiveAndEnabled || !animator.isInitialized ||
            !animatorParameters.Contains(SkatePushingHash) || !animator.HasState(0, SkateRideState) ||
            !animator.HasState(0, SkateOllieState))
            return false;

        if (advancedSkating)
        {
            if (!advancedSkating.Begin(currentPlanarVelocity)) return false;
            lastSkateCameraInput = Time.unscaledTime;
            if (skatePresentation)
            {
                skatePresentation.Configure(animator);
                skatePresentation.SetActive(true);
            }
            groundAlignmentFramesRemaining = 0;
        }
        else
        {
            if (skateBoard == null)
                skateBoard = SkateBoardVisual.TryCreate(animator, transform);
            if (skateBoard == null)
                return false;
        }

        skating = true;
        jumpPressedTime = -999f;
        ResetAnimatorTrigger(JumpHash);
        ResetAnimatorTrigger(LandHash);
        ResetAnimatorTrigger(RollHash);
        SetAnimatorBool(FallingHash, false);
        if (!skatePresentation || !skatePresentation.DeployingDeck)
            animator.CrossFadeInFixedTime(SkateRideState, 0.12f, 0, 0f);
        return true;
    }

    internal bool TrySetCrouched(bool crouched)
    {
        if (IsCrouched == crouched)
            return true;
        if (!controller.enabled || isClimbing || isParkouring || skating ||
            (crouched && (!stableGrounded || !canMove || graffitiMode || hasCombatLockPoint || PauseMenuController.GameplayInputBlocked)))
            return false;
        if (!crouched && !HasStandingClearance())
            return false;

        float height = crouched ? Mathf.Max(controller.radius * 2f, standingHeight * crouchHeightRatio) : standingHeight;
        float lostHeight = standingHeight - height;
        controller.height = height;
        controller.center = standingCenter - Vector3.up * (lostHeight * 0.5f);
        if (legacyCapsuleCollider != null && legacyCapsuleCollider.direction == 1)
        {
            float legacyHeight = Mathf.Max(legacyCapsuleCollider.radius * 2f, standingLegacyHeight - lostHeight);
            legacyCapsuleCollider.height = legacyHeight;
            legacyCapsuleCollider.center = standingLegacyCenter - Vector3.up * ((standingLegacyHeight - legacyHeight) * 0.5f);
        }

        IsCrouched = crouched;
        jumpPressedTime = -999f;
        SetControllerStepOffset(stableGrounded);
        return true;
    }

    bool HasStandingClearance()
    {
        float scaleY = Mathf.Abs(transform.lossyScale.y);
        float worldRadius = GetControllerWorldRadius();
        float tolerance = Mathf.Min(0.025f * scaleY, worldRadius * 0.1f);
        Vector3 crouchTop = transform.TransformPoint(controller.center) +
            Vector3.up * Mathf.Max(0f, controller.height * scaleY * 0.5f - worldRadius);
        Vector3 standTop = transform.TransformPoint(standingCenter) +
            Vector3.up * Mathf.Max(0f, standingHeight * scaleY * 0.5f - worldRadius);
        int count = Physics.OverlapCapsuleNonAlloc(crouchTop, standTop, worldRadius - tolerance,
            physicsOverlapBuffer, movementCollisionMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
            if (!IsSelf(physicsOverlapBuffer[i]))
                return false;

        return count < physicsOverlapBuffer.Length;
    }

    void StepMovement(Vector2 input, bool sprintHeld, bool jumpPressed, float deltaTime)
    {
        if (deltaTime <= 0f)
            return;

        if (flipping)
        {
            StepFlip(deltaTime);
            return;
        }

        bool grounded = RefreshStableGroundContact();

        if (grounded)
        {
            lastGroundedTime = Time.time;
            if (freeJump && verticalVelocity <= 0f)
            {
                freeJump = false;
                restUntil = Time.time + JumpRest;
            }

            if (verticalVelocity < 0f)
            {
                float snapVelocity = hasStableGroundHit && stableGroundDistance > controller.skinWidth
                    ? Mathf.Min(Mathf.Max(groundStickVelocity, groundSnapSpeed), stableGroundDistance / deltaTime)
                    : Mathf.Max(0.1f, groundStickVelocity);
                verticalVelocity = -snapVelocity;
            }
        }

        Vector2 rawInput = Vector2.ClampMagnitude(input, 1f);

        if (!grounded && TryGrabLedge(GetThirdPersonMoveDirection(rawInput)))
            return;

        if (jumpPressed && IsCrouched)
            jumpPressed = TrySetCrouched(false);

        // Lo que se aprieta durante la pausa no se pierde: sale al terminar, y una caja cercana le gana al salto.
        if (Time.time < restUntil)
        {
            if (Time.time - jumpPressedTime <= jumpBufferTime) { jumpPressedTime = Time.time; jumpWaited = true; }
        }
        else if (jumpWaited)
        {
            jumpWaited = false;
            jumpPressed |= Time.time - jumpPressedTime <= jumpBufferTime;
        }

        // ESPACIO apretado un poco antes: se guarda hasta tener el obstáculo a mano, en vez de gastarse en un salto contra él.
        if (Time.time < rushAskedUntil && grounded && TryStartParkour(GetThirdPersonMoveDirection(rawInput)))
        {
            rushAskedUntil = -999f;
            return;
        }

        if (jumpPressed && canMove)
        {
            bool startedAirRoll = !skating && TryStartAirRoll(grounded, rawInput.sqrMagnitude > 0.01f ? GetThirdPersonMoveDirection(rawInput) : transform.forward);

            // Desde aquí la lleva StepFlip.
            if (flipping) return;

            if (!startedAirRoll)
            {
                Vector3 forward = GetPlanarCameraForward();

                // Un borde marcado al alcance manda sobre el salto y el parkour.
                if (grounded && TryLeapToLedge(GetThirdPersonMoveDirection(rawInput)))
                    return;

                if (!skating && !graffitiMode &&
                    TryStartParkour(rawInput.sqrMagnitude > 0.01f ? GetThirdPersonMoveDirection(rawInput) : forward))
                    return;

                if (grounded && Rushing && !skating && RushAhead(GetThirdPersonMoveDirection(rawInput)))
                    rushAskedUntil = Time.time + RushWait;
                else
                    jumpPressedTime = Time.time;
            }
        }

        Vector3 moveDirection = graffitiMode ? GetFirstPersonMoveDirection(rawInput) : GetThirdPersonMoveDirection(rawInput);
        bool canApplyInput = canMove && (!graffitiMode || allowMovementInGraffitiMode);
        float targetSpeed = 0f;

        bool hasMovementInput = canApplyInput && rawInput.sqrMagnitude > 0.01f;
        driving = hasMovementInput;

        if (hasMovementInput)
        {
            float moveSpeed = graffitiMode ? graffitiMoveSpeed : IsCrouched ? CrouchWorldSpeed * (sprintHeld ? crouchHurry : 1f) : sprintHeld ? sprintSpeed : walkSpeed;
            targetSpeed = moveSpeed * rawInput.magnitude;
            if (isAirRolling) targetSpeed = Mathf.Max(targetSpeed, airRollSpeed);
        }

        if (!graffitiMode && hasCombatLockPoint)
            RotateTowardCombatLockPoint();

        if (skating)
            AdvanceSkateMovement(moveDirection, hasMovementInput, sprintHeld, grounded, deltaTime);
        else
            AdvancePlanarMovement(moveDirection, targetSpeed, hasMovementInput, grounded, deltaTime);

        if (Time.time - jumpPressedTime <= jumpBufferTime && Time.time - lastGroundedTime <= coyoteTime && Time.time >= restUntil && canApplyInput && !graffitiMode && !IsCrouched)
        {
            verticalVelocity = Mathf.Sqrt((skating ? skateOllieHeight : jumpHeight) * -2f * gravity);
            jumpPressedTime = -999f;
            lastJumpStartedTime = Time.time;
            takeoffHeight = GetControllerBottomY();
            isAirRolling = false;
            stableGrounded = false;
            hasStableGroundHit = false;
            SetControllerStepOffset(false);
            if (skating)
            {
                skateOllie = true;
                animator.CrossFadeInFixedTime(SkateOllieState, 0.045f, 0, 0.30f);
            }
            else
            {
                TriggerAnimator(JumpHash);
                BeginLeap();
                freeJump = true;
            }
        }

        verticalVelocity += gravity * deltaTime;
        Vector3 positionBeforeMove = transform.position;
        sideContact = steepContact = Vector3.zero;
        lastMovementCollisionFlags = controller.Move((currentPlanarVelocity + Vector3.up * verticalVelocity) * deltaTime);
        // A ceiling ends the jump. Otherwise the body hangs under low planks until gravity wins.
        if ((lastMovementCollisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;
        // Contra una pared se pierde sólo lo que empuja hacia ella: ni se queda pegado ni sale disparado al soltarla.
        if (!skating && sideContact != Vector3.zero)
        {
            Vector3 side = sideContact.normalized;
            currentPlanarVelocity -= side * Mathf.Min(0f, Vector3.Dot(currentPlanarVelocity, side));
        }
        Vector3 actualDisplacement = transform.position - positionBeforeMove;
        actualDisplacement.y = 0f;
        currentPlanarSpeed = actualDisplacement.magnitude / deltaTime;
        actualBodyFlowVelocity = actualDisplacement / deltaTime;
        bodyFlowMovementFrame = Time.frameCount;
        UpdateGroundContactAfterMove();
        if (skating)
        {
            if (stableGrounded) skateOllie = false;
            if ((lastMovementCollisionFlags & CollisionFlags.Sides) != 0)
                currentPlanarVelocity = actualBodyFlowVelocity;
        }
    }

    void AdvanceSkateMovement(Vector3 direction, bool hasInput, bool brake, bool grounded, float deltaTime)
    {
        skatePushing = grounded && hasInput && !brake;

        // The deck keeps its direction in the air. Steering and pushing resume on contact.
        if (!grounded) return;

        if (skatePushing)
            RotateToward(direction, deltaTime);

        float speed = currentPlanarVelocity.magnitude;
        float facing = skatePushing ? Mathf.Clamp01(Vector3.Dot(transform.forward, direction.normalized)) : 0f;
        float goal = skateSpeed * facing;
        float response = brake ? skateBrake : skatePushing ? skateAcceleration : skateCoastDrag;
        Vector3 heading = skatePushing || speed < 0.001f ? transform.forward : currentPlanarVelocity / speed;
        currentPlanarVelocity = heading * Mathf.MoveTowards(speed, goal, response * deltaTime);
    }

    void AdvancePlanarMovement(Vector3 moveDirection, float targetSpeed, bool hasMovementInput, bool grounded, float deltaTime)
    {
        // Ground locomotion follows the body's heading. Independently damping a velocity
        // vector made the feet face one way while the character drifted another way.
        if (!graffitiMode && !hasCombatLockPoint)
        {
            if (hasMovementInput)
                RotateToward(moveDirection, deltaTime);

            if (grounded)
            {
                float facing = hasMovementInput ? Vector3.Dot(transform.forward, moveDirection) : 1f;
                float turnSpeed = targetSpeed * Mathf.InverseLerp(0f, 0.7f, facing);
                float oldSpeed = currentPlanarVelocity.magnitude;
                float response = turnSpeed > oldSpeed ? acceleration : deceleration;
                float nextSpeed = Mathf.MoveTowards(oldSpeed, turnSpeed, Mathf.Max(0f, response) * deltaTime);
                Vector3 heading = hasMovementInput || oldSpeed < 0.001f ? transform.forward : currentPlanarVelocity / oldSpeed;
                currentPlanarVelocity = heading * nextSpeed;
                return;
            }
        }

        Vector3 desiredPlanarVelocity = hasMovementInput ? moveDirection * targetSpeed : Vector3.zero;
        float planarResponse;

        if (grounded)
        {
            bool accelerating = desiredPlanarVelocity.sqrMagnitude > currentPlanarVelocity.sqrMagnitude;
            planarResponse = accelerating ? acceleration : deceleration;
        }
        else
        {
            // En el aire se conserva el impulso. airControl limita cuanto puede corregirse,
            // mientras airDeceleration evita que soltar una tecla congele al personaje.
            planarResponse = hasMovementInput
                ? acceleration * Mathf.Clamp01(airControl)
                : Mathf.Max(0f, airDeceleration);
        }

        if (hasMovementInput && currentPlanarVelocity.sqrMagnitude > 0.01f &&
            Vector3.Dot(currentPlanarVelocity.normalized, desiredPlanarVelocity.normalized) < 0.25f)
        {
            planarResponse *= Mathf.Max(1f, directionChangeBoost);
        }

        currentPlanarVelocity = Vector3.MoveTowards(
            currentPlanarVelocity,
            desiredPlanarVelocity,
            Mathf.Max(0f, planarResponse) * deltaTime);
        currentPlanarVelocity.y = 0f;
    }

    Vector3 sideContact, steepContact;

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Bajo la altura de un peldaño no es pared: el controlador lo sube solo.
        if (Mathf.Abs(hit.normal.y) < 0.35f)
        {
            if (hit.point.y > GetControllerBottomY() + groundedStepOffset + 0.1f)
                sideContact += Vector3.ProjectOnPlane(hit.normal, Vector3.up);
        }
        else if (hit.normal.y > 0f && !IsWalkableGroundNormal(hit.normal))
            steepContact = hit.normal;
    }

    // Apoyado sólo en un canto o una pendiente que no se camina.
    bool OnSteepEdge() => steepContact != Vector3.zero && !skating && !TryProbeWalkableGround(0.3f, out _, out _);

    bool RefreshStableGroundContact()
    {
        bool directlyGrounded = (controller.isGrounded || (lastMovementCollisionFlags & CollisionFlags.Below) != 0) && !OnSteepEdge();
        bool canProbe = verticalVelocity <= 0f && Time.time - lastJumpStartedTime >= Mathf.Max(0f, jumpGroundProbeLockout);
        hasStableGroundHit = canProbe && TryProbeWalkableGround(Mathf.Max(0f, groundSnapDistance), out stableGroundHit, out stableGroundDistance);

        if (!hasStableGroundHit)
            stableGroundDistance = float.MaxValue;

        stableGrounded = directlyGrounded || hasStableGroundHit;
        SetControllerStepOffset(stableGrounded);
        return stableGrounded;
    }

    void UpdateGroundContactAfterMove()
    {
        bool hitGround = controller.isGrounded || (lastMovementCollisionFlags & CollisionFlags.Below) != 0;

        if (hitGround && verticalVelocity <= 0f && OnSteepEdge())
        {
            // Resbala en vez de quedar parado en el aire.
            hitGround = false;
            stableGrounded = false;
            verticalVelocity = Mathf.Max(verticalVelocity, -7f);
            currentPlanarVelocity += Vector3.ProjectOnPlane(steepContact, Vector3.up).normalized * (-gravity * 0.6f * Time.deltaTime);
        }

        if (verticalVelocity > 0f)
        {
            stableGrounded = false;
            hasStableGroundHit = false;
        }
        else if (hitGround)
        {
            stableGrounded = true;
            hasStableGroundHit = false;
            lastGroundedTime = Time.time;
            verticalVelocity = -Mathf.Max(0.1f, groundStickVelocity);
        }

        SetControllerStepOffset(stableGrounded);
    }

    bool TryProbeWalkableGround(float maximumDistance, out RaycastHit bestHit, out float groundDistance)
    {
        bestHit = default;
        groundDistance = float.MaxValue;

        float worldRadius = GetControllerWorldRadius();
        float worldHeight = Mathf.Max(controller.height * Mathf.Abs(transform.lossyScale.y), worldRadius * 2f);
        float probeRadius = Mathf.Clamp(worldRadius * groundProbeRadiusScale, 0.05f, Mathf.Max(0.05f, worldRadius - controller.skinWidth));
        Vector3 capsuleCenter = transform.position + transform.TransformVector(controller.center);
        Vector3 bottomSphereCenter = capsuleCenter - Vector3.up * Mathf.Max(0f, worldHeight * 0.5f - worldRadius);
        float startOffset = Mathf.Max(0.01f, groundProbeStartOffset);
        float radiusDifference = Mathf.Max(0f, worldRadius - probeRadius);
        Vector3 origin = bottomSphereCenter + Vector3.up * startOffset;
        float castDistance = Mathf.Max(0.01f, maximumDistance + startOffset + radiusDifference);
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            Vector3.down,
            physicsHitBuffer,
            castDistance,
            movementCollisionMask,
            QueryTriggerInteraction.Ignore);
        float bottomY = GetControllerBottomY();

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (IsSelf(hit.collider) || !IsWalkableGroundNormal(hit.normal))
                continue;

            float candidateDistance = Mathf.Max(0f, bottomY - hit.point.y);
            if (candidateDistance > maximumDistance + controller.skinWidth || candidateDistance >= groundDistance)
                continue;

            groundDistance = candidateDistance;
            bestHit = hit;
        }

        // En una escalera la esfera topa antes con el canto del peldaño siguiente: manda el que está justo bajo el cuerpo.
        if (groundDistance == float.MaxValue &&
            Physics.Raycast(capsuleCenter, Vector3.down, out RaycastHit under, capsuleCenter.y - bottomY + maximumDistance, movementCollisionMask, QueryTriggerInteraction.Ignore) &&
            !IsSelf(under.collider) && IsWalkableGroundNormal(under.normal))
        {
            groundDistance = Mathf.Max(0f, bottomY - under.point.y);
            bestHit = under;
        }

        return groundDistance < float.MaxValue;
    }

    void SetControllerStepOffset(bool grounded)
    {
        if (controller == null || !controller.enabled)
            return;

        float requestedOffset = grounded ? groundedStepOffset : airborneStepOffset;
        controller.stepOffset = Mathf.Clamp(requestedOffset, 0f, Mathf.Max(0f, controller.height - controller.skinWidth));
    }

    bool IsWalkableGroundNormal(Vector3 normal)
    {
        float slopeNormal = Mathf.Cos(Mathf.Clamp(controller.slopeLimit, 0f, 89.9f) * Mathf.Deg2Rad);
        return normal.y >= Mathf.Max(minimumGroundNormal, slopeNormal);
    }

    // Algo delante que se pueda pasar por encima: un salto brusco de altura en el camino, más alto que un peldaño y más bajo que el salto.
    // Una muralla, una rampa o el vacío entre dos techos no cuentan.
    // near y far: entre qué distancias está; crest: su altura. far en cero: es tan largo, o hay algo tan alto detrás, que no se pasa al otro lado.
    bool ObstacleToClear(Vector3 way, out float near, out float far, out float crest)
    {
        const float reach = 4f, step = 0.2f, radius = 0.25f, lowest = 0.4f, longest = 5f;
        float highest = jumpHeight + 0.4f, before = takeoffHeight;
        bool found = false;
        near = far = crest = 0f;
        for (float ahead = 0f; ahead <= (found ? near + longest : reach); ahead += step)
        {
            Vector3 origin = transform.position + way * ahead;
            origin.y = takeoffHeight + highest + radius;
            // Más alto que el salto: un barrido que parte adentro no lo vería.
            if (BlockedAt(origin, origin, radius)) return found;
            int hitCount = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, physicsHitBuffer, highest + 1f,
                movementCollisionMask, QueryTriggerInteraction.Ignore);
            float top = takeoffHeight - 1f;
            for (int index = 0; index < hitCount; index++)
                if (physicsHitBuffer[index].distance > 0f && !IsSelf(physicsHitBuffer[index].collider))
                    top = Mathf.Max(top, physicsHitBuffer[index].point.y);
            if (found)
            {
                if (top - takeoffHeight < lowest)
                {
                    far = ahead;
                    return true;
                }
                crest = Mathf.Max(crest, top);
            }
            else if (top - Mathf.Max(before, takeoffHeight) >= lowest)
            {
                found = true;
                near = ahead;
                crest = top;
            }
            before = top;
        }
        return found;
    }

    bool BlockedAt(Vector3 bottom, Vector3 top, float radius)
    {
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, physicsOverlapBuffer, movementCollisionMask, QueryTriggerInteraction.Ignore);
        for (int index = 0; index < count; index++)
            if (!IsSelf(physicsOverlapBuffer[index])) return true;
        return false;
    }

    // Cuánto más arriba que la cápsula van los pies en el clip de la pirueta, según los segundos que lleva.
    static readonly AnimationCurve FlipFeet = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, -0.2f), new Keyframe(0.2f, 0.55f),
        new Keyframe(0.37f, 0.52f), new Keyframe(0.45f, 0.15f), new Keyframe(0.53f, -0.2f), new Keyframe(0.62f, 0f));

    // El arco más bajo con el que los pies pasan sobre el bloque. Falso si ni con el más alto alcanza, o si al otro lado no hay sitio.
    bool PlanFlip(Vector3 way, float near, float far, float crest)
    {
        const float margin = 0.12f, slack = 0.03f, tick = 0.02f, fastest = 10.5f;
        float bottom = GetControllerBottomY(), depth = far - near + 2f * margin;
        near = Mathf.Max(0f, near - margin);
        for (float apex = Mathf.Max(bottom + 0.05f, crest - 0.3f); apex <= crest + 1f; apex += 0.05f)
        {
            float rise = Mathf.Sqrt(-2f * gravity * (apex - bottom)), peak = -rise / gravity;
            bool Clears(float at) => bottom + rise * at + 0.5f * gravity * at * at + FlipFeet.Evaluate(at) >= crest + slack;
            float enter = peak, exit = peak;
            if (!Clears(peak)) continue;
            while (enter > 0f && Clears(enter - tick)) enter -= tick;
            while (exit < 2f && Clears(exit + tick)) exit += tick;
            enter = Mathf.Max(enter, near / fastest);
            if (exit - enter < depth / fastest) continue;
            // Con aire de sobra no corre más que de costumbre.
            exit = Mathf.Min(exit, enter + depth / sprintSpeed);
            // Encima y donde cae tiene que haber sitio para el cuerpo.
            float radius = GetControllerWorldRadius() * 0.8f;
            for (float ahead = near; ahead <= near + depth + 0.8f; ahead += 0.5f)
            {
                Vector3 body = transform.position + way * ahead;
                body.y = Mathf.Max(crest, bottom) + radius + 0.25f;
                if (BlockedAt(body, body + Vector3.up * 1.5f, radius)) return false;
            }
            flip = new Flip { way = way, enter = enter, exit = exit, near = near, far = near + depth };
            verticalVelocity = rise;
            return true;
        }
        return false;
    }

    // Avanza justo hasta el bloque mientras sube, lo cruza con los pies recogidos y al otro lado sigue cayendo como cualquier salto.
    void StepFlip(float deltaTime)
    {
        float Along(float at) => at < flip.enter ? flip.near * at / Mathf.Max(0.01f, flip.enter)
            : flip.near + (flip.far - flip.near) * (at - flip.enter) / (flip.exit - flip.enter);
        float before = flip.time;
        flip.time += deltaTime;
        float ahead = Along(flip.time) - Along(before);
        transform.position += flip.way * ahead + Vector3.up * (verticalVelocity * deltaTime + 0.5f * gravity * deltaTime * deltaTime);
        verticalVelocity += gravity * deltaTime;
        currentPlanarSpeed = ahead / deltaTime;
        currentPlanarVelocity = flip.way * Mathf.Min(currentPlanarSpeed, sprintSpeed);
        actualBodyFlowVelocity = flip.way * currentPlanarSpeed;
        bodyFlowMovementFrame = Time.frameCount;
        RotateToward(flip.way, deltaTime);
        stableGrounded = hasStableGroundHit = false;
        lastMovementCollisionFlags = CollisionFlags.None;
        if (flip.time >= flip.exit) EndFlip();
    }

    void EndFlip()
    {
        if (!flipping) return;
        flipping = false;
        controller.enabled = true;
        Physics.SyncTransforms();
    }

    bool TryStartAirRoll(bool grounded, Vector3 way)
    {
        float timeSinceJump = Time.time - lastJumpStartedTime;
        bool insideDoubleTapWindow =
            timeSinceJump >= 0.04f &&
            timeSinceJump <= Mathf.Max(0.08f, airRollDoubleTapWindow);

        if (!enableAirRoll || OnScaffold || grounded || !insideDoubleTapWindow || graffitiMode || isParkouring || isClimbing || isAirRolling || landingAnimationQueued ||
            !ObstacleToClear(way, out float near, out float far, out float crest))
            return false;

        airRollSpeed = 0f;
        if (far > 0f && driving && PlanFlip(way, near, far, crest)) StartFlip();
        Roll();
        return true;
    }

    void StartFlip()
    {
        flipping = true;
        airRollSpeed = sprintSpeed;
        controller.enabled = false;
    }

    void Roll()
    {
        isAirRolling = true;
        airRollEndTime = Time.time + Mathf.Max(0.1f, airRollDuration);
        lastJumpStartedTime = -999f;
        jumpPressedTime = -999f;
        SetAnimatorBool(FallingHash, false);
        TriggerAnimator(RollHash);
    }

    // Muy cerca, el primer ESPACIO empieza a subirse al bloque. El segundo lo cambia por la pirueta.
    void FlipInsteadOfClimbing(Vector3 way)
    {
        if (OnScaffold || climbingUp == null || Time.time - climbingUpSince > airRollDoubleTapWindow || way == Vector3.zero || !enableAirRoll ||
            !ObstacleToClear(way, out float near, out float far, out float crest) || far <= 0f || !PlanFlip(way, near, far, crest)) return;
        StopCoroutine(climbingUp);
        climbingUp = null;
        isParkouring = false;
        bodyFlowTraversal = default;
        ResetAnimatorTrigger(TopOutHash);
        SetAnimatorBool(ParkourHash, false);
        if (legacyCapsuleCollider != null) legacyCapsuleCollider.enabled = true;
        stableGrounded = false;
        StartFlip();
        Roll();
    }

    Vector3 GetThirdPersonMoveDirection(Vector2 rawInput)
    {
        if (rawInput.sqrMagnitude <= 0.01f)
            return Vector3.zero;

        Vector3 forward = GetPlanarCameraForward();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = forward * rawInput.y + right * rawInput.x;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.zero;
    }

    Vector3 GetFirstPersonMoveDirection(Vector2 rawInput)
    {
        if (rawInput.sqrMagnitude <= 0.01f)
            return Vector3.zero;

        Vector3 direction = transform.forward * rawInput.y + transform.right * rawInput.x;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.zero;
    }

    Vector3 GetPlanarCameraForward()
    {
        Quaternion yawRotation = Quaternion.Euler(0f, cameraStateInitialized && !graffitiMode ? cameraYaw + climbSwing.y : orbitYaw, 0f);
        Vector3 forward = yawRotation * Vector3.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.001f ? forward.normalized : transform.forward;
    }

    void RotateToward(Vector3 direction, float deltaTime)
    {
        if (direction.sqrMagnitude <= 0.001f)
            return;

        float targetAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        float smoothAngle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnVelocity,
            rotationSmoothTime, Mathf.Infinity, deltaTime);
        transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);
    }

    void RotateTowardCombatLockPoint()
    {
        Vector3 direction = combatLockPoint - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.001f)
            return;

        Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        float blend = 1f - Mathf.Exp(-combatLockPlayerTurnSharpness * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, blend);
    }

    bool TryStartParkour(Vector3 desiredForward)
    {
        if (!canMove || isParkouring || isClimbing)
            return false;

        desiredForward.y = 0f;

        if (desiredForward.sqrMagnitude <= 0.001f)
            desiredForward = transform.forward;

        desiredForward.Normalize();

        Vector3 origin = transform.position;
        origin.y = GetControllerBottomY() + wallCheckHeight;

        if (!TryFindParkourWall(origin, desiredForward, out RaycastHit wallHit))
        {
            // Third-person camera steering can leave the requested input a few
            // degrees away from a low module even while the body is visibly
            // facing it. Give the stable body heading one chance to acquire it.
            Vector3 bodyForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (bodyForward.sqrMagnitude <= 0.001f)
                return false;
            bodyForward.Normalize();
            if (Vector3.Dot(bodyForward, desiredForward) < 0.25f ||
                !TryFindParkourWall(origin, bodyForward, out wallHit))
                return false;
            desiredForward = bodyForward;
        }

        // Cross the obstacle along its normal instead of preserving a slight
        // diagonal approach. This prevents shallow low vaults from landing on
        // their own edge and cancelling the move.
        Vector3 surfaceForward = Vector3.ProjectOnPlane(-wallHit.normal, Vector3.up);
        if (surfaceForward.sqrMagnitude > 0.001f)
        {
            surfaceForward.Normalize();
            if (Vector3.Dot(surfaceForward, desiredForward) > 0.2f)
                desiredForward = surfaceForward;
        }

        // Bordillos y peldaños se resuelven con el CharacterController. No deben
        // convertirse en un vault o en una pared de escalada por compartir la capa Parkour.
        if (IsWalkableStepAhead(wallHit, desiredForward))
            return false;

        Bounds bounds = GetParkourSurfaceBounds(wallHit.collider);
        float obstacleHeight = bounds.max.y - GetControllerBottomY();

        Vector3 extents = bounds.extents;
        float projectedCenter = Vector3.Dot(bounds.center - wallHit.point, desiredForward);
        float projectedExtent =
            Mathf.Abs(desiredForward.x) * extents.x +
            Mathf.Abs(desiredForward.y) * extents.y +
            Mathf.Abs(desiredForward.z) * extents.z;
        float obstacleDepth = Mathf.Max(0f, projectedCenter + projectedExtent);

        if (PassesOver && obstacleHeight > vaultMaxHeight && TryRushOver(wallHit, desiredForward, bounds, obstacleHeight, obstacleDepth))
            return true;
        if (wallHit.distance > wallCheckDistance)
            return false;

        if (obstacleHeight <= vaultMaxHeight && obstacleDepth <= vaultMaxDepth)
        {
            float landingDistance = Mathf.Max(
                vaultForwardDistance,
                obstacleDepth + GetControllerWorldRadius() + landingClearance);
            Vector3 landing = wallHit.point + desiredForward * landingDistance;

            if (!TryFindGround(landing, out Vector3 groundPoint))
                return false;

            SelectVaultProfile(obstacleHeight, out float duration, out float arcHeight, out int triggerHash);
            Vector3 crest = wallHit.point + desiredForward * (obstacleDepth * 0.5f);
            crest.y = bounds.max.y;
            landing = RunOut(groundPoint, crest, desiredForward, obstacleDepth);
            StartCoroutine(ParkourMove(landing, duration, arcHeight, triggerHash, desiredForward, wallHit, crest, obstacleDepth));
            return true;
        }

        if (obstacleHeight <= climbMaxHeight)
        {
            Vector3 topProbe = wallHit.point + desiredForward * wallTopOutForwardOffset;
            topProbe.y = bounds.max.y + 0.1f;

            if (!TryFindGround(topProbe, out Vector3 climbPoint))
                return TryEnterClimb(wallHit);

            topProbe = climbPoint;

            takeoffHeight = GetControllerBottomY();
            climbingUpSince = Time.time;
            climbingUp = StartCoroutine(TopOutMove(topProbe, desiredForward, wallHit.collider, wallHit.normal));
            return true;
        }

        if (TryEnterClimb(wallHit))
            return true;

        // Una pared de graffiti más alta que el salto no se trepa: sin amago de colgarse.
        if (!wallHit.collider.CompareTag("Wall")) TriggerAnimator(HangHash);
        return false;
    }

    // Pasa por encima sin subirse. Falso si no cabe o no hay dónde caer: entonces se sube como siempre.
    bool TryRushOver(RaycastHit wall, Vector3 forward, Bounds bounds, float height, float depth)
    {
        if (height > RushHeight || depth > RushDepth)
            return false;

        Vector3 crest = wall.point + forward * (depth * 0.5f);
        crest.y = bounds.max.y;
        Vector3 beyond = wall.point + forward * Mathf.Max(vaultForwardDistance, depth + GetControllerWorldRadius() + 0.35f);
        if (!HasParkourClearance(BuildGroundedRootPosition(crest), wall.collider) ||
            !TryFindGround(beyond, out Vector3 landing) || Mathf.Abs(landing.y - transform.position.y) > 1.2f)
            return false;

        landing = RunOut(landing, crest, forward, depth);
        StartCoroutine(ParkourMove(landing, highVaultDuration, highVaultArcHeight + (height - vaultMaxHeight) * 1.15f + 0.12f, VaultHighHash, forward, wall, crest, depth));
        return true;
    }

    // Con carrera se cae más lejos, si ahí hay piso parejo y despejado: el salto alcanza a verse entero sin frenar.
    Vector3 RunOut(Vector3 landing, Vector3 crest, Vector3 forward, float depth)
    {
        Vector3 far = crest + forward * (VaultSpan(depth) + VaultReach);
        far.y = GetControllerBottomY() + wallCheckHeight;
        return currentPlanarSpeed > walkSpeed && Vector3.Dot(far - landing, forward) > 0.1f && TryFindGround(far, out far) &&
            Mathf.Abs(far.y - landing.y) < 0.1f && HasParkourClearance((landing + far) * 0.5f, null) ? far : landing;
    }

    bool RushAhead(Vector3 forward)
    {
        Vector3 origin = transform.position;
        origin.y = GetControllerBottomY() + wallCheckHeight;
        return TryFindParkourWall(origin, forward, out RaycastHit wall, RushReach + currentPlanarSpeed * RushWait * 0.9f) &&
            GetParkourSurfaceBounds(wall.collider).max.y - GetControllerBottomY() <= RushHeight + 0.5f;
    }

    void SelectVaultProfile(float obstacleHeight, out float duration, out float arcHeight, out int triggerHash)
    {
        float lowThreshold = Mathf.Min(lowVaultMaxHeight, vaultMaxHeight);
        float mediumThreshold = Mathf.Clamp(mediumVaultMaxHeight, lowThreshold, vaultMaxHeight);

        if (obstacleHeight <= lowThreshold)
        {
            duration = Mathf.Max(0.1f, lowVaultDuration);
            arcHeight = Mathf.Max(0f, lowVaultArcHeight);
            triggerHash = VaultLowHash;
            return;
        }

        if (obstacleHeight <= mediumThreshold)
        {
            duration = Mathf.Max(0.1f, vaultDuration);
            arcHeight = Mathf.Max(0f, vaultArcHeight);
            triggerHash = VaultMediumHash;
            return;
        }

        duration = Mathf.Max(0.1f, highVaultDuration);
        arcHeight = Mathf.Max(0f, highVaultArcHeight);
        triggerHash = VaultHighHash;
    }

    bool TryEnterClimb(RaycastHit wallHit)
    {
        if (!enableClimbing || graffitiMode || isClimbing || wallHit.collider == null)
            return false;

        if (Mathf.Abs(Vector3.Dot(wallHit.normal, Vector3.up)) > climbMaxSurfaceAngle)
            return false;

        ClimbableSurface climbable = wallHit.collider.GetComponentInParent<ClimbableSurface>();
        if (requireClimbableMarker && (climbable == null || !climbable.canClimb))
            return false;

        if (climbable != null && !climbable.canClimb)
            return false;

        EnterClimb(wallHit, climbable, true);
        return true;
    }

    void EnterClimb(RaycastHit wallHit, ClimbableSurface climbable, bool snapToSurface)
    {
        isClimbing = true;
        isParkouring = false;
        climbNormal = wallHit.normal;
        climbCollider = wallHit.collider;
        climbAllowSideways = climbable == null || climbable.allowSideways;
        climbSpeedMultiplier = climbable != null ? Mathf.Max(0.1f, climbable.speedMultiplier) : 1f;
        verticalVelocity = 0f;
        currentPlanarSpeed = 0f;
        currentPlanarVelocity = Vector3.zero;
        climbInput = 0f;
        climbAnimationInput = 0f;
        climbContactLostTimer = 0f;

        isAirRolling = false;
        landingAnimationQueued = false;
        jumpPressedTime = -999f;
        ResetAnimatorTrigger(JumpHash);
        ResetAnimatorTrigger(RollHash);
        ResetAnimatorTrigger(LandHash);
        SetAnimatorBool(FallingHash, false);
        SetAnimatorBool(ParkourHash, false);

        transform.rotation = Quaternion.LookRotation(-climbNormal, Vector3.up);
        if (snapToSurface)
            SnapToClimbSurface(wallHit.point);

        SetAnimatorBool(ClimbingHash, true);
        SetAnimatorFloat(ClimbInputHash, 0f);
        TriggerAnimator(HangHash);
    }

    bool TryFindParkourWall(Vector3 origin, Vector3 desiredForward, out RaycastHit bestHit, float reach = 0f)
    {
        float probeRadius = Mathf.Max(0.01f, wallProbeRadius);
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            desiredForward,
            physicsHitBuffer,
            reach > 0f ? reach : Rushing ? RushReach : wallCheckDistance,
            parkourMask,
            QueryTriggerInteraction.Collide);
        float bestScore = float.MaxValue;
        bestHit = default;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (hit.collider == null || IsSelf(hit.collider))
                continue;

            // Los triggers solo son validos como sensores explicitos de escalada.
            if (hit.collider.isTrigger && hit.collider.GetComponentInParent<ClimbableSurface>() == null)
                continue;

            if (Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > 0.35f)
                continue;

            float score = hit.distance;
            if (hit.collider.isTrigger)
                score -= 0.08f;

            if (score < bestScore)
            {
                bestScore = score;
                bestHit = hit;
            }
        }

        // Tablón arriba, el rayo pasa por debajo de lo que está más allá: se mira también a la altura del pecho. Dos veces: entre tabla y tabla, una sola puede dar justo en un canto. Y a la de la cabeza, por los tablones cruzados.
        if (bestScore == float.MaxValue && PassesOver && origin.y < GetControllerBottomY() + 1f)
            return TryFindParkourWall(origin + Vector3.up * 0.85f, desiredForward, out bestHit, reach) ||
                TryFindParkourWall(origin + Vector3.up * 1.1f, desiredForward, out bestHit, reach) ||
                TryFindParkourWall(origin + Vector3.up * 1.6f, desiredForward, out bestHit, reach);

        return bestScore < float.MaxValue;
    }

    bool IsWalkableStepAhead(RaycastHit wallHit, Vector3 desiredForward)
    {
        if (wallHit.collider == null || wallHit.collider.isTrigger)
            return false;

        desiredForward.y = 0f;
        if (desiredForward.sqrMagnitude <= 0.001f)
            return false;

        desiredForward.Normalize();
        float maximumStepHeight = Mathf.Max(0f, groundedStepOffset) + Mathf.Max(0f, stepHeightTolerance);
        float bottomY = GetControllerBottomY();
        Vector3 origin = wallHit.point + desiredForward * Mathf.Max(0.02f, stepSurfaceProbeInset);
        origin.y = bottomY + maximumStepHeight + Mathf.Max(0.05f, groundProbeStartOffset);
        float probeDistance = maximumStepHeight + Mathf.Max(0.05f, groundProbeStartOffset) + controller.skinWidth;
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            physicsHitBuffer,
            probeDistance,
            movementCollisionMask,
            QueryTriggerInteraction.Ignore);

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (IsSelf(hit.collider) || !IsWalkableGroundNormal(hit.normal))
                continue;

            // The downward ray can start inside a taller parkour box. Unity then
            // ignores that box and returns the floor underneath it; a small skin
            // offset made that floor look like a valid 4-5 cm stair. A real step
            // must resolve its front and top on the same physical surface.
            if (!IsSameWalkableStepSurface(wallHit.collider, hit.collider))
                continue;

            float rise = hit.point.y - bottomY;
            // Si el probe nace dentro de un obstaculo mas alto que un peldaño,
            // Physics.Raycast ignora ese collider y puede devolver el suelo que
            // hay debajo (rise ~= 0). Eso convertia vaults y mantles completos en
            // "escalones" y cancelaba sus animaciones antes de iniciarlas.
            float minimumStepRise = Mathf.Max(0.01f, controller.skinWidth * 0.5f);
            if (rise >= minimumStepRise && rise <= maximumStepHeight)
                return true;
        }

        return false;
    }

    static bool IsSameWalkableStepSurface(Collider wallCollider, Collider topCollider)
    {
        if (wallCollider == null || topCollider == null)
            return false;

        if (wallCollider == topCollider)
            return true;

        ClimbableSurface wallSurface = wallCollider.GetComponentInParent<ClimbableSurface>();
        if (wallSurface != null && topCollider.GetComponentInParent<ClimbableSurface>() == wallSurface)
            return true;

        Rigidbody wallBody = wallCollider.attachedRigidbody;
        return wallBody != null && topCollider.attachedRigidbody == wallBody;
    }

    bool TryFindGround(Vector3 nearPoint, out Vector3 groundPoint)
    {
        Vector3 origin = nearPoint + Vector3.up * landingProbeHeight;
        float probeDistance = landingProbeHeight + climbMaxHeight + 0.5f;
        float radius = Mathf.Clamp(groundProbeRadius, 0.02f, Mathf.Max(0.02f, GetControllerWorldRadius() * 0.9f));
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            radius,
            Vector3.down,
            physicsHitBuffer,
            probeDistance,
            movementCollisionMask,
            QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        groundPoint = nearPoint;
        bool found = false;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            // A sweep that starts inside a collider reports distance 0 and point (0,0,0), not a floor.
            if (hit.distance <= 0f || IsSelf(hit.collider) || !IsWalkableGroundNormal(hit.normal))
                continue;

            Vector3 candidate = BuildGroundedRootPosition(hit.point);
            if (hit.distance < bestDistance && HasParkourClearance(candidate, hit.collider))
            {
                bestDistance = hit.distance;
                groundPoint = candidate;
                found = true;
            }
        }

        return found;
    }

    Bounds GetParkourSurfaceBounds(Collider hitCollider)
    {
        if (hitCollider == null)
            return default;

        ClimbableSurface owner = hitCollider.GetComponentInParent<ClimbableSurface>();
        if (owner == null)
            return hitCollider.bounds;

        Collider[] colliders = owner.GetComponentsInChildren<Collider>(true);
        Bounds combined = hitCollider.bounds;
        bool foundSolid = false;

        foreach (Collider candidate in colliders)
        {
            if (candidate == null || !candidate.enabled || candidate.isTrigger)
                continue;

            if (candidate.GetComponentInParent<ClimbableSurface>() != owner)
                continue;

            if (!foundSolid)
            {
                combined = candidate.bounds;
                foundSolid = true;
            }
            else
            {
                combined.Encapsulate(candidate.bounds);
            }
        }

        // Un sensor de escalada aislado puede ser trigger y no tener geometria solida hija.
        if (!foundSolid)
        {
            bool foundAny = false;
            foreach (Collider candidate in colliders)
            {
                if (candidate == null || !candidate.enabled)
                    continue;

                if (candidate.GetComponentInParent<ClimbableSurface>() != owner)
                    continue;

                if (!foundAny)
                {
                    combined = candidate.bounds;
                    foundAny = true;
                }
                else
                {
                    combined.Encapsulate(candidate.bounds);
                }
            }
        }

        return combined;
    }

    float GetControllerBottomY()
    {
        float worldRadius = GetControllerWorldRadius();
        float halfHeight = Mathf.Max(controller.height * Mathf.Abs(transform.lossyScale.y) * 0.5f, worldRadius);
        float centerOffset = Vector3.Dot(transform.TransformVector(controller.center), Vector3.up);
        return transform.position.y + centerOffset - halfHeight;
    }

    float GetControllerWorldRadius()
    {
        Vector3 scale = transform.lossyScale;
        return controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
    }

    Vector3 BuildGroundedRootPosition(Vector3 groundPoint)
    {
        float worldRadius = GetControllerWorldRadius();
        float halfHeight = Mathf.Max(controller.height * Mathf.Abs(transform.lossyScale.y) * 0.5f, worldRadius);
        float centerOffset = Vector3.Dot(transform.TransformVector(controller.center), Vector3.up);

        Vector3 groundedPosition = groundPoint;
        groundedPosition.y = groundPoint.y + halfHeight - centerOffset + Mathf.Max(0.01f, landingClearance);
        return groundedPosition;
    }

    bool HasParkourClearance(Vector3 rootPosition, Collider supportCollider)
    {
        float radius = Mathf.Max(0.05f, GetControllerWorldRadius() - controller.skinWidth);
        float height = Mathf.Max(controller.height * Mathf.Abs(transform.lossyScale.y), radius * 2f);
        Vector3 center = rootPosition + transform.TransformVector(controller.center);
        float segmentHalfHeight = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 top = center + Vector3.up * segmentHalfHeight;
        Vector3 bottom = center - Vector3.up * segmentHalfHeight;
        int overlapCount = Physics.OverlapCapsuleNonAlloc(
            top,
            bottom,
            radius,
            physicsOverlapBuffer,
            movementCollisionMask,
            QueryTriggerInteraction.Ignore);
        ClimbableSurface supportOwner = supportCollider != null
            ? supportCollider.GetComponentInParent<ClimbableSurface>()
            : null;

        for (int index = 0; index < overlapCount; index++)
        {
            Collider overlap = physicsOverlapBuffer[index];
            if (overlap == null || overlap == supportCollider || IsSelf(overlap))
                continue;

            if (supportOwner != null && overlap.GetComponentInParent<ClimbableSurface>() == supportOwner)
                continue;

            return false;
        }

        return true;
    }

    void HandleClimbing()
    {
        Vector2 input = MoveInput();
        if (ledge)
        {
            StepLedge(input, Input.GetKeyDown(jumpKey), Input.GetKeyDown(crouchKey), Input.GetKey(sprintKey), Time.deltaTime);
            return;
        }
        StepClimbing(input, Input.GetKeyDown(jumpKey), Time.deltaTime);
    }

    void StepClimbing(Vector2 input, bool jumpPressed, float deltaTime)
    {
        if (graffitiMode || !enableClimbing)
        {
            ExitClimb(false);
            return;
        }

        float h = ApplyClimbDeadZone(input.x);
        float v = ApplyClimbDeadZone(input.y);
        climbInput = Mathf.Clamp(v, -1f, 1f);
        float requestedSideInput = climbAllowSideways ? Mathf.Clamp(h, -1f, 1f) : 0f;
        float requestedAnimationInput = Mathf.Abs(climbInput) > 0f ? climbInput : Mathf.Abs(requestedSideInput);
        climbAnimationInput = Mathf.MoveTowards(climbAnimationInput, requestedAnimationInput, climbAnimationResponse * deltaTime);

        if (jumpPressed)
        {
            if (TryFindClimbTop(out Vector3 topOutPoint))
            {
                Vector3 topOutForward = -climbNormal;
                Collider surface = climbCollider;
                ExitClimb(false);
                StartCoroutine(TopOutMove(topOutPoint, topOutForward, surface, -topOutForward));
                return;
            }

            if (TryStartWallJump(requestedSideInput))
                return;

            ExitClimb(true);
            TriggerAnimator(JumpHash);
            return;
        }

        if (climbInput > climbAutoTopOutInput && TryFindClimbTop(out Vector3 autoTopOutPoint))
        {
            Vector3 topOutForward = -climbNormal;
            Collider surface = climbCollider;
            ExitClimb(false);
            StartCoroutine(TopOutMove(autoTopOutPoint, topOutForward, surface, -topOutForward));
            return;
        }

        Vector3 climbSide = Vector3.Cross(climbNormal, Vector3.up);
        if (climbSide.sqrMagnitude > 0.001f)
            climbSide.Normalize();

        float sideInput = requestedSideInput;
        Vector3 sideDisplacement = climbSide * (sideInput * climbSideSpeed * climbSpeedMultiplier * deltaTime);

        if (sideDisplacement.sqrMagnitude > 0.000001f)
        {
            Vector3 nextProbeOrigin = transform.position + sideDisplacement + Vector3.up * wallCheckHeight;
            if (!TryFindClimbSurface(nextProbeOrigin, transform.forward, out _, out _))
                sideInput = 0f;
        }

        float riseSpeed = climbAllowSideways ? climbMoveSpeed : ladderClimbSpeed;
        if (climbInput < 0f && climbAllowSideways)
            riseSpeed = DescentSpeed(riseSpeed);
        Vector3 climbVelocity =
            Vector3.up * (climbInput * riseSpeed * climbSpeedMultiplier) +
            climbSide * (sideInput * climbSideSpeed * climbSpeedMultiplier);

        controller.Move(climbVelocity * deltaTime);

        if (!TryFindClimbSurface(transform.position + Vector3.up * wallCheckHeight, transform.forward, out RaycastHit surfaceHit, out ClimbableSurface climbable))
        {
            climbContactLostTimer += deltaTime;
            if (climbContactLostTimer >= climbContactGraceTime)
                ExitClimb(false);
            return;
        }

        climbContactLostTimer = 0f;
        climbNormal = Vector3.Slerp(climbNormal, surfaceHit.normal, 1f - Mathf.Exp(-climbSnapSpeed * deltaTime));
        climbCollider = surfaceHit.collider;
        climbAllowSideways = climbable == null || climbable.allowSideways;
        climbSpeedMultiplier = climbable != null ? Mathf.Max(0.1f, climbable.speedMultiplier) : 1f;

        Quaternion targetRotation = Quaternion.LookRotation(-climbNormal, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-climbSnapSpeed * deltaTime));
        SnapToClimbSurface(surfaceHit.point, false);

        SetAnimatorBool(ClimbingHash, true);
        SetAnimatorFloat(ClimbInputHash, climbAnimationInput);
        SetAnimatorFloat(SpeedHash, Mathf.Abs(climbAnimationInput));
    }

    float ApplyClimbDeadZone(float value)
    {
        return Mathf.Abs(value) >= climbInputDeadZone ? value : 0f;
    }

    bool TryStartWallJump(float sideInput)
    {
        if (!enableWallJump || isParkouring)
            return false;

        Vector3 climbSide = Vector3.Cross(climbNormal, Vector3.up);
        if (climbSide.sqrMagnitude > 0.001f)
            climbSide.Normalize();

        Vector3 jumpDirection = climbNormal + climbSide * (sideInput * wallJumpSideSteer);
        jumpDirection.y = 0f;
        jumpDirection.Normalize();

        Vector3 origin = transform.position + Vector3.up * wallCheckHeight + jumpDirection * 0.05f;
        bool foundTarget = TryFindWallJumpTarget(origin, jumpDirection, out RaycastHit targetHit, out ClimbableSurface targetClimbable);

        if (!foundTarget && Mathf.Abs(sideInput) > 0.01f)
        {
            jumpDirection = climbNormal;
            jumpDirection.y = 0f;
            jumpDirection.Normalize();
            origin = transform.position + Vector3.up * wallCheckHeight + jumpDirection * 0.05f;
            foundTarget = TryFindWallJumpTarget(origin, jumpDirection, out targetHit, out targetClimbable);
        }

        if (!foundTarget)
            return false;

        Vector3 endPosition = targetHit.point + targetHit.normal * GetClimbSurfaceOffset();
        endPosition.y = transform.position.y + wallJumpVerticalRise;

        if (!HasParkourClearance(endPosition, targetHit.collider))
            return false;

        StartCoroutine(WallJumpMove(targetHit, targetClimbable, endPosition));
        return true;
    }

    bool TryFindWallJumpTarget(Vector3 origin, Vector3 direction, out RaycastHit bestHit, out ClimbableSurface climbable)
    {
        float probeRadius = Mathf.Max(0.05f, wallJumpProbeRadius);
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            direction,
            physicsHitBuffer,
            wallJumpDistance,
            parkourMask,
            QueryTriggerInteraction.Collide);
        float bestDistance = float.MaxValue;
        bestHit = default;
        climbable = null;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (hit.collider == climbCollider || !IsValidClimbHit(hit, out ClimbableSurface candidate))
                continue;

            if (Vector3.Dot(hit.normal, -direction) < 0.35f)
                continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                bestHit = hit;
                climbable = candidate;
            }
        }

        return bestDistance < float.MaxValue;
    }

    IEnumerator WallJumpMove(RaycastHit targetHit, ClimbableSurface targetClimbable, Vector3 endPosition)
    {
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        Quaternion endRotation = Quaternion.LookRotation(-targetHit.normal, Vector3.up);
        bool controllerWasEnabled = controller.enabled;
        bool capsuleWasEnabled = legacyCapsuleCollider != null && legacyCapsuleCollider.enabled;

        ExitClimb(false);
        isParkouring = true;
        bodyFlowTraversal = new BodyFlowTraversal(BodyFlowAction.WallJump, targetHit.collider, targetHit.normal, endPosition);
        SetAnimatorBool(ParkourHash, true);
        TriggerAnimator(JumpHash);
        controller.enabled = false;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = false;

        float timer = 0f;
        while (timer < wallJumpDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, wallJumpDuration));
            bodyFlowTraversal.Progress = t;
            float eased = SmoothStep01(t);
            float rotationT = SmoothStep01(Mathf.InverseLerp(0.18f, 0.82f, t));
            Vector3 arc = Vector3.up * Mathf.Sin(eased * Mathf.PI) * wallJumpArcHeight;

            transform.position = Vector3.Lerp(startPosition, endPosition, eased) + arc;
            transform.rotation = Quaternion.Slerp(startRotation, endRotation, rotationT);
            yield return null;
        }

        transform.position = endPosition;
        transform.rotation = endRotation;
        Physics.SyncTransforms();
        controller.enabled = controllerWasEnabled;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = capsuleWasEnabled;

        isParkouring = false;
        bodyFlowTraversal = default;
        SetAnimatorBool(ParkourHash, false);
        EnterClimb(targetHit, targetClimbable, false);
    }

    bool TryFindClimbSurface(Vector3 origin, Vector3 direction, out RaycastHit bestHit, out ClimbableSurface climbable)
    {
        direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
        float bestScore = float.MaxValue;
        bestHit = default;
        climbable = null;

        TryFindClimbSurfaceAtProbe(origin, direction, ref bestScore, ref bestHit, ref climbable);

        float verticalSpread = Mathf.Max(0f, climbProbeVerticalSpread);
        if (verticalSpread > 0.001f)
        {
            TryFindClimbSurfaceAtProbe(origin + Vector3.up * verticalSpread, direction, ref bestScore, ref bestHit, ref climbable);
            TryFindClimbSurfaceAtProbe(origin - Vector3.up * verticalSpread, direction, ref bestScore, ref bestHit, ref climbable);
        }

        Vector3 side = Vector3.Cross(Vector3.up, direction);
        float sideSpread = Mathf.Max(0f, climbProbeSideSpread);
        if (side.sqrMagnitude > 0.001f && sideSpread > 0.001f)
        {
            side.Normalize();
            TryFindClimbSurfaceAtProbe(origin + side * sideSpread, direction, ref bestScore, ref bestHit, ref climbable);
            TryFindClimbSurfaceAtProbe(origin - side * sideSpread, direction, ref bestScore, ref bestHit, ref climbable);
        }

        return bestScore < float.MaxValue;
    }

    void TryFindClimbSurfaceAtProbe(
        Vector3 origin,
        Vector3 direction,
        ref float bestScore,
        ref RaycastHit bestHit,
        ref ClimbableSurface bestClimbable)
    {
        float probeRadius = Mathf.Max(0.01f, wallProbeRadius);
        float contactOffset = GetClimbSurfaceOffset();
        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            probeRadius,
            direction,
            physicsHitBuffer,
            contactOffset + climbDetectDistance,
            parkourMask,
            QueryTriggerInteraction.Collide);
        ClimbableSurface currentOwner = climbCollider != null
            ? climbCollider.GetComponentInParent<ClimbableSurface>()
            : null;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (!IsValidClimbHit(hit, out ClimbableSurface candidate))
                continue;

            float facing = Vector3.Dot(hit.normal, -direction);
            if (facing < 0.15f)
                continue;

            float continuityPenalty = climbNormal.sqrMagnitude > 0.5f
                ? (1f - Mathf.Clamp01(Vector3.Dot(hit.normal, climbNormal))) * Mathf.Max(0f, climbNormalContinuityWeight)
                : 0f;
            float score = hit.distance + continuityPenalty;

            if (hit.collider == climbCollider)
                score -= 0.12f;
            else if (currentOwner != null && candidate == currentOwner)
                score -= 0.07f;

            if (score >= bestScore)
                continue;

            bestScore = score;
            bestHit = hit;
            bestClimbable = candidate;
        }
    }

    bool IsValidClimbHit(RaycastHit hit, out ClimbableSurface climbable)
    {
        climbable = null;

        if (hit.collider == null || IsSelf(hit.collider))
            return false;

        if (Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > climbMaxSurfaceAngle)
            return false;

        climbable = hit.collider.GetComponentInParent<ClimbableSurface>();
        if (requireClimbableMarker && (climbable == null || !climbable.canClimb))
            return false;

        return climbable == null || climbable.canClimb;
    }

    void SnapToClimbSurface(Vector3 wallPoint, bool instant = true)
    {
        Vector3 target = wallPoint + climbNormal * GetClimbSurfaceOffset();
        // Por una escala se sube al medio: los tanteos a los lados lo corrían hacia la orilla.
        if (!climbAllowSideways && !instant)
        {
            Vector3 across = Vector3.Cross(Vector3.up, climbNormal);
            target += across * Vector3.Dot(climbCollider.bounds.center - target, across);
        }
        target.y = transform.position.y;
        Vector3 delta = target - transform.position;
        delta.y = 0f;

        if (!instant)
            delta *= 1f - Mathf.Exp(-climbSnapSpeed * Time.deltaTime);

        controller.Move(delta);
    }

    float GetClimbSurfaceOffset()
    {
        return Mathf.Max(climbSurfaceOffset, GetControllerWorldRadius() + controller.skinWidth);
    }

    bool TryFindClimbTop(out Vector3 topOutPoint)
    {
        topOutPoint = transform.position;
        Vector3 highProbe = transform.position + Vector3.up * climbTopProbeHeight;

        float highProbeScore = float.MaxValue;
        RaycastHit highProbeHit = default;
        ClimbableSurface highProbeSurface = null;
        TryFindClimbSurfaceAtProbe(highProbe, -climbNormal, ref highProbeScore, ref highProbeHit, ref highProbeSurface);
        if (highProbeScore < float.MaxValue)
            return false;

        float worldRadius = GetControllerWorldRadius();
        float minimumForwardDistance = Mathf.Max(climbTopForwardOffset, worldRadius + landingClearance);
        float probeStep = Mathf.Max(0.2f, worldRadius * 0.5f);
        Vector3 climbSide = Vector3.Cross(climbNormal, Vector3.up);
        if (climbSide.sqrMagnitude > 0.001f)
            climbSide.Normalize();

        for (int lateralIndex = 0; lateralIndex < 3; lateralIndex++)
        {
            int lateralSign = lateralIndex == 0 ? 0 : (lateralIndex == 1 ? -1 : 1);
            Vector3 lateralOffset = climbSide * (lateralSign * worldRadius * 0.7f);

            for (int probeIndex = 0; probeIndex < 4; probeIndex++)
            {
                float forwardDistance = minimumForwardDistance + probeStep * probeIndex;
                Vector3 groundProbe = transform.position - climbNormal * forwardDistance + lateralOffset + Vector3.up * (climbTopProbeHeight + 0.25f);

                if (!TryFindGround(groundProbe, out Vector3 groundPoint))
                    continue;

                if (groundPoint.y < transform.position.y + 0.25f)
                    continue;

                topOutPoint = groundPoint;
                return true;
            }
        }

        return false;
    }

    void ExitClimb(bool pushAway)
    {
        if (!isClimbing)
            return;

        isClimbing = false;
        LeaveLedge();
        climbInput = 0f;
        climbAnimationInput = 0f;
        climbContactLostTimer = 0f;
        climbCollider = null;
        verticalVelocity = -2f;
        currentPlanarSpeed = 0f;
        currentPlanarVelocity = Vector3.zero;
        SetAnimatorBool(ClimbingHash, false);
        SetAnimatorFloat(ClimbInputHash, 0f);

        if (pushAway)
            controller.Move(climbNormal * 0.25f);
    }

    IEnumerator TopOutMove(Vector3 endPosition, Vector3 facingDirection, Collider surface, Vector3 normal)
    {
        isParkouring = true;
        climbNormal = normal;
        bodyFlowTraversal = new BodyFlowTraversal(BodyFlowAction.TopOut, surface, normal, endPosition);
        SetAnimatorBool(ParkourHash, true);
        TriggerAnimator(TopOutHash);

        bool controllerWasEnabled = controller.enabled;
        bool capsuleWasEnabled = legacyCapsuleCollider != null && legacyCapsuleCollider.enabled;
        controller.enabled = false;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = false;

        Vector3 startPosition = transform.position;
        // Primero se pega al muro con las manos en el canto; sube ahí mismo y recién entonces entra.
        Vector3 hug = ApproachLip(endPosition, normal, out float duration);
        bool scripted = duration > 0f;
        Quaternion startRotation = transform.rotation;
        facingDirection.y = 0f;
        Quaternion endRotation = facingDirection.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(facingDirection.normalized, Vector3.up)
            : startRotation;
        float timer = 0f;
        // Con el clip, el cuerpo se dibuja solo sobre el canto: aquí se sube parejo, que es lo que sigue la cámara, y se avanza cuando pasan los pies.
        if (!scripted) duration = Mathf.Max(0.1f, wallTopOutDuration);

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            bodyFlowTraversal.Progress = t;
            float verticalT = SmoothStep01(Mathf.InverseLerp(wallTopOutVerticalStart, wallTopOutVerticalEnd, t));
            float forwardT = SmoothStep01(Mathf.InverseLerp(wallTopOutForwardStart, wallTopOutForwardEnd, t));
            if (scripted)
            {
                verticalT = SmoothStep01(t / 0.9f);
                forwardT = OverTravel(OverTime);
            }
            Vector3 position = Vector3.Lerp(Vector3.Lerp(startPosition, hug, SmoothStep01(timer / 0.3f)), endPosition, forwardT);
            position.y = Mathf.Lerp(startPosition.y, endPosition.y, verticalT);
            if (!scripted) position.y += Mathf.Sin(forwardT * Mathf.PI) * wallTopOutArcHeight;

            transform.position = position;
            transform.rotation = Quaternion.Slerp(startRotation, endRotation, verticalT);
            yield return null;
        }

        transform.position = endPosition;
        transform.rotation = endRotation;
        Physics.SyncTransforms();
        controller.enabled = controllerWasEnabled;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = capsuleWasEnabled;

        if (controllerWasEnabled)
            SettleControllerAfterTopOut();
        perch = Physics.Raycast(transform.position, -normal, 1.6f, movementCollisionMask, QueryTriggerInteraction.Ignore) ? transform.position : null;

        verticalVelocity = -2f;
        // Con la tecla apretada se sale caminando, sin partir de cero.
        currentPlanarSpeed = canMove && Input.GetAxisRaw("Vertical") > 0.1f ? walkSpeed : 0f;
        currentPlanarVelocity = transform.forward * currentPlanarSpeed;
        airborneAnimationTime = 0f;
        lastAirborneVerticalSpeed = 0f;
        landingAnimationQueued = false;
        isAirRolling = false;
        SetAnimatorBool(FallingHash, false);
        ResetAnimatorTrigger(LandHash);
        isParkouring = false;
        bodyFlowTraversal = default;
        SetAnimatorBool(ParkourHash, false);
        // El Animator sigue en su propia subida, que dura más que ésta: sin cortarla, el cuerpo volvía a elevarse al llegar.
        if (scripted) animator.Play(currentPlanarSpeed > 0f ? WalkState : IdleState, 0, 0f);
    }

    void SettleControllerAfterTopOut()
    {
        float snapDistance = Mathf.Max(0.12f, landingClearance + controller.skinWidth + 0.05f);
        CollisionFlags collision = controller.Move(Vector3.down * snapDistance);
        bool grounded = (collision & CollisionFlags.Below) != 0 || controller.isGrounded;

        if (!grounded && TryFindGround(transform.position, out Vector3 groundedPosition))
        {
            controller.enabled = false;
            transform.position = groundedPosition;
            Physics.SyncTransforms();
            controller.enabled = true;
            collision = controller.Move(Vector3.down * snapDistance);
            grounded = (collision & CollisionFlags.Below) != 0 || controller.isGrounded;
        }

        wasGrounded = grounded;
    }

    float SmoothStep01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    IEnumerator ParkourMove(Vector3 endPosition, float duration, float arcHeight, int triggerHash, Vector3 facingDirection,
        RaycastHit surface, Vector3 crest, float depth)
    {
        isParkouring = true;
        bodyFlowTraversal = new BodyFlowTraversal(BodyFlowAction.Vault, surface.collider, surface.normal, endPosition);
        SetAnimatorBool(ParkourHash, true);
        TriggerAnimator(triggerHash);

        bool controllerWasEnabled = controller.enabled;
        bool capsuleWasEnabled = legacyCapsuleCollider != null && legacyCapsuleCollider.enabled;
        controller.enabled = false;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = false;

        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        // Quien llega corriendo sale corriendo: el salto no se come el impulso.
        float carried = currentPlanarSpeed;
        float flow = 0.7f * Mathf.InverseLerp(walkSpeed * 0.5f, sprintSpeed, carried);
        facingDirection.y = 0f;
        Quaternion endRotation = facingDirection.sqrMagnitude > 0.01f ? Quaternion.LookRotation(facingDirection.normalized, Vector3.up) : startRotation;
        float travel = Vector3.ProjectOnPlane(endPosition - startPosition, Vector3.up).magnitude;
        // Quien llega corriendo cruza corriendo.
        duration = Mathf.Clamp(travel / Mathf.Max(0.1f, carried * 0.9f), duration * 0.72f, duration);
        BeginVault(crest, depth, startPosition, endRotation * Vector3.forward, travel);
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));
            bodyFlowTraversal.Progress = t;
            float eased = Mathf.Lerp(t * t * (3f - 2f * t), t, flow);
            // El punto más alto queda sobre el obstáculo, no a mitad del viaje.
            vaultPhase = VaultPhaseAt(eased * travel);
            vaultArc = Mathf.Sin(vaultPhase * Mathf.PI) * arcHeight;

            transform.position = Vector3.Lerp(startPosition, endPosition, eased) + Vector3.up * vaultArc;
            transform.rotation = Quaternion.Slerp(startRotation, endRotation, eased);

            // Al llegar sigue de inmediato: esperar un cuadro más se notaba como un tirón.
            if (timer < duration) yield return null;
        }

        transform.position = endPosition;
        transform.rotation = endRotation;

        Physics.SyncTransforms();
        controller.enabled = controllerWasEnabled;

        if (legacyCapsuleCollider != null)
            legacyCapsuleCollider.enabled = capsuleWasEnabled;

        if (controllerWasEnabled)
            controller.Move(Vector3.down * Mathf.Max(0.01f, landingClearance * 0.5f));

        verticalVelocity = -2f;
        currentPlanarSpeed = carried * (Fleeing ? 0.92f : 0.85f);
        currentPlanarVelocity = endRotation * Vector3.forward * currentPlanarSpeed;
        isParkouring = false;
        bodyFlowTraversal = default;
        SetAnimatorBool(ParkourHash, false);
        // El clip termina sobre un pie: la carrera sigue desde ese mismo apoyo.
        if (vaultReel != null) animator.Play(WalkState, 0, vaultMirrored ? 0.98f : 0.48f);
    }

    bool IsSelf(Collider other)
    {
        return other != null && other.transform.IsChildOf(transform);
    }

    void UpdateCamera()
    {
        if (cameraTransform == null)
            return;

        float deltaTime = Mathf.Max(Time.deltaTime, 0.0001f);

        if (!cameraStateInitialized)
            InitializeCameraState();

        if (graffitiMode)
        {
            UpdateGraffitiCamera(deltaTime);
        }
        else if (skating && advancedSkating && advancedSkating.IsActive && skatePresentation && skatePresentation.IsActive)
            UpdateSkatingCamera(deltaTime);
        else
            UpdateThirdPersonCamera(deltaTime);

        lastCameraWorldPosition = cameraTransform.position;
        lastCameraWorldRotation = cameraTransform.rotation;
    }

    void UpdateSkatingCamera(float deltaTime)
    {
        Vector3 foot = advancedSkating.Frame.FootPosition + advancedSkating.ViewOffset;
        Quaternion yaw = Quaternion.Euler(0f, cameraYaw, 0f);
        Vector3 forward = yaw * Vector3.forward;
        if (skatePresentation.UseFirstPerson)
        {
            Vector3 eye = foot + Vector3.up * (1.80f + skatePresentation.HeightOffset) + forward * 0.22f;
            cameraTransform.SetPositionAndRotation(eye, Quaternion.Euler(
                Mathf.Clamp(cameraPitch + 11f + skatePresentation.PitchOffset, -55f, 78f), cameraYaw,
                skatePresentation.Roll));
            cameraDistance = -1f;
        }
        else
        {
            bool trackCarve = advancedSkating.Profile.useBoardTuning;
            Vector3 lead = forward * 0.35f;
            if (trackCarve)
            {
                Vector3 planarTravel = Vector3.ProjectOnPlane(advancedSkating.Frame.Velocity, Vector3.up);
                lead += Vector3.ClampMagnitude(planarTravel * 0.045f, 0.6f);
            }
            Vector3 target = foot + Vector3.up * (0.94f + skatePresentation.HeightOffset) + lead;
            Quaternion orbit = Quaternion.Euler(Mathf.Clamp(cameraPitch, -12f, 31f), cameraYaw, 0f);
            Vector3 desired = target + orbit * new Vector3(1.06f, 0.98f, trackCarve ? -4.15f : -3.45f);
            Vector3 resolved = ResolveCameraCollision(target, desired, deltaTime);
            Quaternion view = Quaternion.LookRotation(target - resolved, Vector3.up);
            view *= Quaternion.Euler(skatePresentation.PitchOffset * 0.4f, 0f, skatePresentation.Roll * 0.38f);
            if (skatePresentation.DeckDeploymentProgress < 0.80f)
            {
                float blend = 1f - Mathf.Exp(-17f * deltaTime);
                resolved = Vector3.Lerp(lastCameraWorldPosition, resolved, blend);
                view = Quaternion.Slerp(lastCameraWorldRotation, view, blend);
            }
            cameraTransform.SetPositionAndRotation(resolved, view);
        }
        UpdateCameraFov(thirdPersonFov + skatePresentation.FovOffset, deltaTime);
        smoothedCameraTarget = transform.position + cameraTargetOffset;
        cameraLookAhead = Vector3.zero;
        previousCameraPlayerPosition = transform.position;
    }

    void UpdateGraffitiCamera(float deltaTime)
    {
        Vector3 desiredPosition = ledge ? LedgePaintEye : transform.TransformPoint(firstPersonOffset);
        Quaternion desiredRotation = Quaternion.Euler(pitch, ledge ? orbitYaw : transform.eulerAngles.y, 0f);
        float blend = 1f - Mathf.Exp(-cameraModeBlendSpeed * deltaTime);

        // The camera is a child of Player. Use the last presented world pose so a
        // parent rotation is not applied again as part of the smoothing.
        cameraTransform.position = Vector3.Lerp(lastCameraWorldPosition, desiredPosition, blend);
        cameraTransform.rotation = Quaternion.Slerp(lastCameraWorldRotation, desiredRotation, blend);
        UpdateCameraFov(graffitiFov, deltaTime);

        cameraYaw = orbitYaw;
        cameraPitch = pitch;
        cameraDistance = -1f;
        smoothedCameraTarget = transform.position + cameraTargetOffset;
        cameraLookAhead = Vector3.zero;
        previousCameraPlayerPosition = transform.position;
    }

    public void ApplyGraffitiLookDelta(float yawDelta, float pitchDelta)
    {
        if (!graffitiMode)
            return;

        if (ledge) { AimFromLedge(yawDelta, pitchDelta); return; }
        orbitYaw += yawDelta;
        float minimumPitch = Mathf.Min(graffitiMinPitch, graffitiMaxPitch);
        float maximumPitch = Mathf.Max(graffitiMinPitch, graffitiMaxPitch);
        pitch = Mathf.Clamp(pitch + pitchDelta, minimumPitch, maximumPitch);
        transform.rotation = Quaternion.Euler(0f, orbitYaw, 0f);
    }

    bool Scaling => isClimbing || isParkouring && bodyFlowTraversal.Action == BodyFlowAction.TopOut;
    bool AgainstWall => Scaling || perch.HasValue && (transform.position - perch.Value).sqrMagnitude < 1f;
    float WallYaw => Quaternion.LookRotation(-climbNormal).eulerAngles.y;

    void UpdateCameraOrbit(float deltaTime)
    {
        if (Scaling)
        {
            float aside = Mathf.DeltaAngle(WallYaw, orbitYaw);
            if (Mathf.Abs(aside) > ClimbLook)
                orbitYaw = Mathf.SmoothDampAngle(orbitYaw, WallYaw + Mathf.Sign(aside) * ClimbLook, ref climbLookVelocity, 0.1f, Mathf.Infinity, deltaTime);
        }
        cameraYaw = Mathf.SmoothDampAngle(cameraYaw, orbitYaw, ref cameraYawVelocity, thirdPersonYawSmoothTime, Mathf.Infinity, deltaTime);
        cameraPitch = Mathf.SmoothDamp(cameraPitch, pitch, ref cameraPitchVelocity, thirdPersonPitchSmoothTime, Mathf.Infinity, deltaTime);
    }

    void UpdateThirdPersonCamera(float deltaTime)
    {
        Vector3 playerDelta = transform.position - previousCameraPlayerPosition;
        Vector3 target = GetDesiredThirdPersonTarget(deltaTime);

        Quaternion orbit = Quaternion.Euler(cameraPitch, cameraYaw, 0f);
        // Trepando se abre un poco, para ver los agarres de alrededor.
        climbView = Mathf.MoveTowards(climbView, AgainstWall ? 1f : 0f, deltaTime / 0.45f);
        // Al subirse, el cuerpo entra casi al muro: lo que sigue la cámara se queda afuera, con aire alrededor.
        climbOut = Vector3.SmoothDamp(climbOut, AgainstWall ? climbNormal * 0.7f : Vector3.zero, ref climbOutVelocity, 0.12f, Mathf.Infinity, deltaTime);
        target += climbOut;
        Vector3 offset = thirdPersonOffset + thirdPersonShoulderOffset + Vector3.back * (climbCameraBack * Mathf.SmoothStep(0f, 1f, climbView));
        orbit = SwingClear(target, orbit, offset, deltaTime);
        Vector3 desiredPosition = target + orbit * offset;
        Vector3 resolvedPosition = ResolveCameraCollision(target, desiredPosition, deltaTime);
        // Mira paralela al hombro, no al cuerpo: el jugador queda a un lado y el camino, despejado, al centro.
        Vector3 lookDirection = orbit * new Vector3(0f, -offset.y, -offset.z);

        Quaternion desiredRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
        if (cameraModeTransitioning)
        {
            float rotationBlend = 1f - Mathf.Exp(-thirdPersonRotationSharpness * deltaTime);
            Vector3 blendedPosition = Vector3.SmoothDamp(lastCameraWorldPosition + playerDelta,
                resolvedPosition, ref cameraPositionVelocity, thirdPersonPositionSmoothTime, Mathf.Infinity, deltaTime);
            // Smoothing a mode change must not place the camera beyond a wall.
            Vector3 boom = blendedPosition - target;
            cameraTransform.position = target + Vector3.ClampMagnitude(boom, Vector3.Distance(target, resolvedPosition));
            cameraTransform.rotation = Quaternion.Slerp(lastCameraWorldRotation, desiredRotation, rotationBlend);
            cameraModeTransitioning = Vector3.SqrMagnitude(cameraTransform.position - resolvedPosition) > 0.0001f ||
                Quaternion.Angle(cameraTransform.rotation, desiredRotation) > 0.2f;
        }
        else
        {
            // Orbit angles and vertical follow are already filtered. A second world
            // position/rotation filter causes sideways drag when steering at speed.
            cameraTransform.SetPositionAndRotation(resolvedPosition, desiredRotation);
        }
        UpdateCameraFov(GetTargetThirdPersonFov(), deltaTime);
    }

    // En el muro, si algo tapa la cámara no se le acerca al cuerpo: gira hacia la vista de frente a la pared, lo justo para tener aire detrás.
    Quaternion SwingClear(Vector3 target, Quaternion orbit, Vector3 offset, float deltaTime)
    {
        if (!AgainstWall && climbSwing.sqrMagnitude < 0.01f) return orbit;
        Vector2 needed = Vector2.zero;
        if (AgainstWall)
        {
            float widest = 0f, length = offset.magnitude, aside = Mathf.DeltaAngle(cameraYaw, WallYaw);
            // Primero a la altura en que se mira; con una cornisa encima, desde más abajo.
            for (int low = 0; low < 2; low++)
            for (float swing = 0f; swing <= 1f && widest < ClimbClear; swing += 0.125f)
            {
                var turn = swing * new Vector2((low == 1 ? -28f : Mathf.Clamp(cameraPitch, -5f, 20f)) - cameraPitch, aside);
                float room = ClearDistance(target, Quaternion.Euler(cameraPitch + turn.x, cameraYaw + turn.y, 0f) * offset / length, length);
                if (room > widest + 0.1f) (widest, needed) = (room, turn);
            }
        }
        climbSwing = Vector2.SmoothDamp(climbSwing, needed, ref climbSwingVelocity, needed.sqrMagnitude > climbSwing.sqrMagnitude ? 0.07f : 0.3f, Mathf.Infinity, deltaTime);
        return Quaternion.Euler(cameraPitch + climbSwing.x, cameraYaw + climbSwing.y, 0f);
    }

    Vector3 GetDesiredThirdPersonTarget(float deltaTime)
    {
        Vector3 playerDelta = transform.position - previousCameraPlayerPosition;
        previousCameraPlayerPosition = transform.position;
        playerDelta.y = 0f;

        // Carry horizontal travel immediately; smooth only framing and vertical steps.
        smoothedCameraTarget += playerDelta;

        Vector3 planarVelocity = playerDelta / deltaTime;
        // Subirse a un borde es un paso corto y rápido hacia una pared: adelantarse ahí mete la cámara en el muro.
        Vector3 desiredLookAhead = isParkouring && bodyFlowTraversal.Action == BodyFlowAction.TopOut ? Vector3.zero : CalculateThirdPersonLookAhead(planarVelocity, cameraYaw);

        cameraLookAhead = Vector3.SmoothDamp(cameraLookAhead, desiredLookAhead, ref cameraLookAheadVelocity, thirdPersonLookAheadSmoothTime, Mathf.Infinity, deltaTime);

        Vector3 desiredTarget = transform.position + cameraTargetOffset + cameraLookAhead;
        if (IsCrouched)
            desiredTarget.y -= crouchCameraDrop * Mathf.Abs(transform.lossyScale.y);

        if (hasCombatLockPoint)
            desiredTarget = GetCombatCameraTarget(desiredTarget);

        smoothedCameraTarget = Vector3.SmoothDamp(smoothedCameraTarget, desiredTarget, ref cameraTargetVelocity, thirdPersonTargetSmoothTime, Mathf.Infinity, deltaTime);
        return smoothedCameraTarget;
    }

    Vector3 CalculateThirdPersonLookAhead(Vector3 planarVelocity, float yaw)
    {
        planarVelocity.y = 0f;
        float deadZone = Mathf.Max(0f, thirdPersonLookAheadDeadZone);

        if (planarVelocity.sqrMagnitude <= deadZone * deadZone)
            return Vector3.zero;

        Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 cameraForward = yawRotation * Vector3.forward;
        Vector3 cameraRight = yawRotation * Vector3.right;
        float forwardSpeed = Vector3.Dot(planarVelocity, cameraForward);
        float lateralSpeed = Vector3.Dot(planarVelocity, cameraRight);
        float referenceSpeed = Mathf.Max(0.1f, sprintSpeed);
        float forwardAmount = Mathf.Clamp(forwardSpeed / referenceSpeed, -1f, 1f);
        float lateralAmount = Mathf.Clamp(lateralSpeed / referenceSpeed, -1f, 1f);

        if (forwardAmount < 0f)
            forwardAmount *= Mathf.Clamp01(thirdPersonBackwardLookAheadMultiplier);

        lateralAmount *= Mathf.Clamp01(thirdPersonLateralLookAheadMultiplier);
        return (cameraForward * forwardAmount + cameraRight * lateralAmount) * Mathf.Max(0f, thirdPersonLookAheadDistance);
    }

    Vector3 GetCombatCameraTarget(Vector3 playerTarget)
    {
        float framing = Mathf.Clamp01(combatLockCameraFraming);
        Vector3 target = Vector3.Lerp(playerTarget, combatLockPoint, framing);
        target.y = Mathf.Lerp(playerTarget.y, combatLockPoint.y, framing * 0.65f);
        return target;
    }

    float GetTargetThirdPersonFov()
    {
        float sprintAmount = Mathf.InverseLerp(walkSpeed, sprintSpeed, currentPlanarSpeed);
        float totalOffset = externalThirdPersonFovOffset + musicPlayerFovOffset + combatLockFovOffset;
        return Mathf.Clamp(Mathf.Lerp(thirdPersonFov, sprintFov, sprintAmount) + totalOffset, 35f, 95f);
    }

    void UpdateCameraFov(float targetFov, float deltaTime)
    {
        if (playerCamera == null)
            return;

        playerCamera.fieldOfView = Mathf.SmoothDamp(playerCamera.fieldOfView, targetFov, ref cameraFovVelocity, cameraFovSmoothTime, Mathf.Infinity, deltaTime);
    }

    Vector3 ResolveCameraCollision(Vector3 target, Vector3 desiredPosition, float deltaTime)
    {
        Vector3 direction = desiredPosition - target;
        float distance = direction.magnitude;

        if (distance <= 0.01f)
            return desiredPosition;

        direction /= distance;
        float bestDistance = ClearDistance(target, direction, distance);
        float minimumDistance = Mathf.Min(thirdPersonMinCameraDistance, bestDistance);

        if (cameraDistance < 0f)
            cameraDistance = bestDistance;

        if (bestDistance < cameraDistance)
        {
            cameraDistance = bestDistance;
            cameraDistanceVelocity = 0f;
        }
        else
            cameraDistance = Mathf.SmoothDamp(cameraDistance, bestDistance, ref cameraDistanceVelocity,
                cameraCollisionReturnSmoothTime, Mathf.Infinity, deltaTime);
        cameraDistance = Mathf.Clamp(cameraDistance, minimumDistance, bestDistance);

        return target + direction * cameraDistance;
    }

    float ClearDistance(Vector3 target, Vector3 direction, float distance)
    {
        int hitCount = Physics.SphereCastNonAlloc(target, cameraCollisionRadius, direction, physicsHitBuffer,
            distance, cameraCollisionMask, QueryTriggerInteraction.Ignore);
        float bestDistance = distance;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (IsSelf(hit.collider))
                continue;
            // La esfera parte tocando lo que el jugador tiene encima o al lado: sólo cuenta si de verdad queda en medio.
            if (hit.distance <= 0f && !hit.collider.Raycast(new Ray(target, direction), out hit, distance))
                continue;

            bestDistance = Mathf.Min(bestDistance, Mathf.Max(0.1f, hit.distance - cameraCollisionPadding));
        }
        return bestDistance;
    }

    void ApplyModeInstant()
    {
        if (cameraTransform == null)
            return;

        InitializeCameraState();

        if (graffitiMode)
        {
            cameraTransform.position = ledge ? LedgePaintEye : transform.TransformPoint(firstPersonOffset);
            cameraTransform.rotation = Quaternion.Euler(pitch, ledge ? orbitYaw : transform.eulerAngles.y, 0f);

            if (playerCamera != null)
                playerCamera.fieldOfView = graffitiFov;
        }
        else
        {
            Vector3 target = transform.position + cameraTargetOffset;
            Quaternion orbit = Quaternion.Euler(cameraPitch, cameraYaw, 0f);
            Vector3 offset = thirdPersonOffset + thirdPersonShoulderOffset;

            cameraTransform.position = target + orbit * offset;
            cameraTransform.rotation = Quaternion.LookRotation(orbit * new Vector3(0f, -offset.y, -offset.z), Vector3.up);
            cameraDistance = Vector3.Distance(target, cameraTransform.position);

            if (playerCamera != null)
                playerCamera.fieldOfView = thirdPersonFov;
        }

        ResetCameraVelocities();
        lastCameraWorldPosition = cameraTransform.position;
        lastCameraWorldRotation = cameraTransform.rotation;
    }

    void InitializeCameraState()
    {
        cameraYaw = orbitYaw;
        cameraPitch = pitch;
        previousCameraPlayerPosition = transform.position;
        cameraLookAhead = Vector3.zero;
        smoothedCameraTarget = transform.position + cameraTargetOffset;
        cameraDistance = -1f;
        cameraStateInitialized = true;
        cameraModeTransitioning = false;
        lastCameraWorldPosition = cameraTransform.position;
        lastCameraWorldRotation = cameraTransform.rotation;
    }

    void ResetCameraVelocities()
    {
        cameraYawVelocity = 0f;
        cameraPitchVelocity = 0f;
        cameraDistanceVelocity = 0f;
        cameraFovVelocity = 0f;
        cameraTargetVelocity = Vector3.zero;
        cameraPositionVelocity = Vector3.zero;
        cameraLookAheadVelocity = Vector3.zero;
    }

    void UpdateAnimator()
    {
        if (animator == null)
            return;

        UpdateAirborneAnimator();
        float locomotionSpeed = bodyFlow ? bodyFlow.LocomotionBlendSpeed(currentPlanarSpeed, MeasuredStride ? velocidadDeLosClips.x : walkSpeed,
                MeasuredStride ? velocidadDeLosClips.y : sprintSpeed) :
            currentPlanarSpeed;
        SetAnimatorFloat(SpeedHash, isClimbing ? Mathf.Abs(climbAnimationInput) : locomotionSpeed, isClimbing ? 0f : 0.08f);
        SetAnimatorFloat(LocomotionRateHash, IsCrouched ? GetCrouchPlaybackRate() : GetLocomotionPlaybackRate(currentPlanarSpeed), 0.12f);
        SetAnimatorFloat(VerticalSpeedHash, verticalVelocity);
        SetAnimatorBool(GroundedHash, stableGrounded || ledgeStanding);
        SetAnimatorBool(CrouchedHash, IsCrouched && stableGrounded);
        SetAnimatorFloat(CrouchMoveHash, IsCrouched ? currentPlanarSpeed / CrouchWorldSpeed : 0f, 0.08f);
        SetAnimatorBool(GraffitiModeHash, graffitiMode);
        SetAnimatorBool(SkatePushingHash, skating && skatePushing);
        SetAnimatorBool(ParkourHash, isParkouring);
        SetAnimatorBool(ClimbingHash, isClimbing && !ledgeStanding);
        SetAnimatorFloat(ClimbInputHash, climbAnimationInput);
    }

    // El clip agachado se animó para 0,6: acompaña la velocidad sin llegar a verse acelerado.
    float GetCrouchPlaybackRate() =>
        Mathf.Lerp(1f, Mathf.Clamp(crouchSpeed / 0.605f, 1f, 1.7f), currentPlanarSpeed / CrouchWorldSpeed) *
        Mathf.Max(1f, currentPlanarSpeed / CrouchWorldSpeed);

    bool MeasuredStride => velocidadDeLosClips.x > 0f && velocidadDeLosClips.y > velocidadDeLosClips.x;

    float GetLocomotionPlaybackRate(float actualSpeed)
    {
        if (MeasuredStride)
        {
            // La mezcla ya avanza a la velocidad pedida; el ritmo sólo corrige los extremos.
            float stride = Mathf.Clamp(actualSpeed, velocidadDeLosClips.x, velocidadDeLosClips.y);
            return Mathf.Clamp(actualSpeed / stride, 0.35f, 1.4f);
        }
        float blend = Mathf.InverseLerp(walkSpeed, sprintSpeed, actualSpeed);
        float referenceSpeed = Mathf.Lerp(walkAnimationReferenceSpeed, runAnimationReferenceSpeed, blend);
        // Preserve the authored cadence instead of speeding up the entire pose to
        // compensate for a faster capsule. Traversal speeds are tuned to these clips.
        return Mathf.Clamp(actualSpeed / Mathf.Max(0.1f, referenceSpeed), 0.1f, 1.15f);
    }

    void UpdateAirborneAnimator()
    {
        bool grounded = stableGrounded;
        bool canUseAirborneAnimations = !skating && !graffitiMode && !isParkouring && !isClimbing;

        if (isAirRolling && (grounded || !canUseAirborneAnimations || Time.time >= airRollEndTime))
            isAirRolling = false;

        float currentBottomY = GetControllerBottomY();

        if (grounded)
        {
            airborneAnimationTime = 0f;
        }
        else
        {
            if (wasGrounded)
            {
                airbornePeakBottomY = currentBottomY;
                airborneDropDistance = 0f;
            }

            airbornePeakBottomY = Mathf.Max(airbornePeakBottomY, currentBottomY);
            airborneDropDistance = Mathf.Max(airborneDropDistance, airbornePeakBottomY - currentBottomY);
            airborneAnimationTime += Time.deltaTime;
        }

        bool falling = ShouldPlayFallingAnimation(
            canUseAirborneAnimations,
            grounded,
            airborneAnimationTime,
            minimumFallingAirTime,
            airborneDropDistance,
            minimumFallingDistance,
            verticalVelocity,
            fallingAnimationVelocity);

        if (!grounded)
            lastAirborneVerticalSpeed = verticalVelocity;

        // Lo que pasa por debajo de la pirueta no es dónde va a caer: el giro se termina.
        bool clearing = isAirRolling && airRollSpeed > 0f;
        if (falling && !clearing && !landingAnimationQueued && IsLandingImminent())
        {
            isAirRolling = false;
            landingAnimationQueued = true;
            TriggerAnimator(LandHash);
        }

        if (grounded && !wasGrounded)
        {
            isAirRolling = false;

            if (canUseAirborneAnimations && !landingAnimationQueued &&
                airborneDropDistance >= Mathf.Max(0f, minimumFallingDistance) &&
                lastAirborneVerticalSpeed <= fallingAnimationVelocity)
                TriggerAnimator(LandHash);

            landingAnimationQueued = false;
        }
        else if (!canUseAirborneAnimations)
        {
            landingAnimationQueued = false;
        }

        // En el suelo no queda nada del salto: ni un gatillo pendiente ni el clip a medias, que se vería como otro salto.
        if (grounded && wasGrounded && canUseAirborneAnimations && animator.isInitialized)
        {
            ResetAnimatorTrigger(JumpHash);
            ResetAnimatorTrigger(RollHash);
            int state = (animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0)).shortNameHash;
            if (state == JumpHash || state == AirRollState) FadeToLocomotion();
        }

        SetAnimatorBool(FallingHash, falling && !landingAnimationQueued && !isAirRolling);
        wasGrounded = grounded;
    }

    void FadeToLocomotion()
    {
        int walking = Animator.StringToHash("Base Layer.Walk");
        if (currentPlanarSpeed > 0.5f && animator.HasState(0, walking))
            animator.CrossFadeInFixedTime(walking, 0.10f, 0);
        else animator.CrossFadeInFixedTime("Idle", 0.10f, 0);
    }

    static bool ShouldPlayFallingAnimation(
        bool canUseAirborneAnimations,
        bool grounded,
        float airTime,
        float requiredAirTime,
        float dropDistance,
        float requiredDropDistance,
        float downwardVelocity,
        float velocityThreshold)
    {
        return
            canUseAirborneAnimations &&
            !grounded &&
            airTime >= Mathf.Max(0f, requiredAirTime) &&
            dropDistance >= Mathf.Max(0f, requiredDropDistance) &&
            downwardVelocity <= velocityThreshold;
    }

    bool IsLandingImminent()
    {
        float maxDistance = Mathf.Max(0.1f, landingAnimationProbeDistance);
        float probePadding = Mathf.Max(0.02f, landingClearance);
        Vector3 origin = transform.position;
        origin.y = GetControllerBottomY() + probePadding;

        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.down,
            physicsHitBuffer,
            maxDistance + probePadding,
            movementCollisionMask,
            QueryTriggerInteraction.Ignore);

        float closestGroundDistance = float.MaxValue;

        for (int index = 0; index < hitCount; index++)
        {
            RaycastHit hit = physicsHitBuffer[index];
            if (IsSelf(hit.collider) || !IsWalkableGroundNormal(hit.normal))
                continue;

            float distance = Mathf.Max(0f, origin.y - hit.point.y - probePadding);
            closestGroundDistance = Mathf.Min(closestGroundDistance, distance);
        }

        if (closestGroundDistance == float.MaxValue)
            return false;

        float downwardSpeed = Mathf.Max(0.01f, -verticalVelocity);
        float gravityMagnitude = Mathf.Max(0.01f, -gravity);
        float timeToImpact =
            (-downwardSpeed + Mathf.Sqrt(downwardSpeed * downwardSpeed + 2f * gravityMagnitude * closestGroundDistance)) /
            gravityMagnitude;

        return timeToImpact <= Mathf.Max(0.05f, landingAnimationLeadTime);
    }

    void UpdateVisualState()
    {
        if (groundContactShadow != null)
            groundContactShadow.SetGrounded(stableGrounded && !graffitiMode);

        if (visualRoot == null || !hideVisualInGraffitiMode)
            return;

        // Colgado se ven las manos: una sostiene, la otra pinta.
        bool shouldBeActive = !graffitiMode || ledge && !ledgeStanding;

        if (visualRoot.gameObject.activeSelf != shouldBeActive)
            visualRoot.gameObject.SetActive(shouldBeActive);
    }

    void UpdateCursorState()
    {
        // The spray origin is no longer the centre of the screen. A world-space
        // marker owned by GraffitiPainter shows the actual nozzle hit instead.
        if (graffitiCursorCanvas != null && graffitiCursorCanvas.activeSelf)
            graffitiCursorCanvas.SetActive(false);
        bool menuOpen = (graffitiMenu != null && graffitiMenu.IsMenuOpen) ||
            (quickGraffiti != null && quickGraffiti.BookOpen);
        Cursor.lockState = graffitiMode && !menuOpen ? CursorLockMode.Locked : CursorLockMode.Confined;
        Cursor.visible = graffitiMode && menuOpen;
    }

    void SetAnimatorFloat(int hash, float value, float dampTime = 0f)
    {
        if (animatorParameters.Contains(hash))
        {
            if (dampTime > 0f && Time.deltaTime > 0f)
                animator.SetFloat(hash, value, dampTime, Time.deltaTime);
            else
                animator.SetFloat(hash, value);
        }
    }

    void SetAnimatorBool(int hash, bool value)
    {
        if (animatorParameters.Contains(hash))
            animator.SetBool(hash, value);
    }

    void TriggerAnimator(int hash)
    {
        if (animatorParameters.Contains(hash))
            animator.SetTrigger(hash);
    }

    public void SetTeleportTransition(bool active)
    {
        teleportTransitionActive = active;
        if (!active) return;
        SetSkating(false);
        if (skatePresentation) skatePresentation.CancelDeckPickup();
        EndFlip();
        bool interruptedParkour = isParkouring;
        StopAllCoroutines();

        if (controller == null)
            controller = GetComponent<CharacterController>();

        if (interruptedParkour)
        {
            if (controller != null)
                controller.enabled = true;

            if (legacyCapsuleCollider != null)
                legacyCapsuleCollider.enabled = true;
        }

        ExitClimb(false);
        isParkouring = false;
        bodyFlowTraversal = default;
        ResetMovementAnimator();
    }

    public void SetPauseInputSuspended(bool suspended)
    {
        pauseInputSuspended = suspended;
        jumpPressedTime = -999f;
        if (advancedSkating) advancedSkating.FlushInput();
        if (skatePresentation) skatePresentation.SetPaused(suspended);

        if (suspended)
        {
            resumeInputBlockFrames = 0;
            resumeJumpInputGuard = false;
            return;
        }

        // UI interaction and cursor movement can leave legacy input edges/deltas alive for
        // the frame in which gameplay resumes. Flush them and skip that frame completely.
        Input.ResetInputAxes();
        resumeInputBlockFrames = 1;
        resumeJumpInputGuard = true;
        previousCameraPlayerPosition = transform.position;
        ResetCameraVelocities();
    }

    // Los marcadores representan el suelo, no el centro de la capsula.
    public bool TryTeleportToGround(Transform destination)
    {
        if (destination == null)
            return false;

        if (controller == null)
            controller = GetComponent<CharacterController>();

        Physics.SyncTransforms();
        if (!TryFindGround(destination.position, out Vector3 position))
            return false;

        position.x = destination.position.x;
        position.z = destination.position.z;
        TeleportTo(position, destination.rotation);
        return true;
    }

    // Retoma el control ya corriendo, como venía en la película.
    public void ResumeRunning(Transform destination)
    {
        if (!TryTeleportToGround(destination)) return;
        // Pudo llegar agachado: la película ya lo muestra corriendo.
        TrySetCrouched(false);
        currentPlanarVelocity = transform.forward * sprintSpeed;
    }

    public void TeleportTo(Vector3 position, Quaternion rotation)
    {
        SetSkating(false);
        if (skatePresentation) skatePresentation.CancelDeckPickup();
        EndFlip();
        bool interruptedParkour = isParkouring;
        StopAllCoroutines();

        if (controller == null)
            controller = GetComponent<CharacterController>();

        // Vault y top-out desactivan temporalmente ambos colliders. Si una
        // transicion corta la coroutine, su bloque final no alcanza a
        // restaurarlos; el teletransporte debe apropiarse de esa limpieza.
        if (interruptedParkour)
        {
            if (controller != null)
                controller.enabled = true;

            if (legacyCapsuleCollider != null)
                legacyCapsuleCollider.enabled = true;
        }

        ExitClimb(false);
        isParkouring = false;
        isAirRolling = false;
        bodyFlowTraversal = default;
        airRollEndTime = -999f;
        verticalVelocity = 0f;
        currentPlanarSpeed = 0f;
        currentPlanarVelocity = Vector3.zero;
        turnVelocity = 0f;
        jumpPressedTime = lastGroundedTime = -999f;
        groundAlignmentFramesRemaining = alignFeetToGroundOnStart ? 12 : 0;
        groundAlignmentSettles = Time.time + 1.2f;
        airborneAnimationTime = lastAirborneVerticalSpeed = 0f;
        airborneDropDistance = 0f;
        stableGrounded = false;
        hasStableGroundHit = false;
        lastMovementCollisionFlags = CollisionFlags.None;
        wasGrounded = false;
        landingAnimationQueued = false;
        hasCombatLockPoint = false;
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = wasEnabled;
        Physics.SyncTransforms();
        airbornePeakBottomY = GetControllerBottomY();
        orbitYaw = rotation.eulerAngles.y;
        perch = null;
        climbSwing = climbSwingVelocity = Vector2.zero;
        climbOut = climbOutVelocity = Vector3.zero;
        ResetMovementAnimator();
        ApplyModeInstant();
    }

    public void SetThirdPersonFovOffset(float offset)
    {
        externalThirdPersonFovOffset = offset;
    }

    public void SetMusicPlayerFovOffset(float offset)
    {
        musicPlayerFovOffset = offset;
    }

    public void SetCombatLockFovOffset(float offset)
    {
        combatLockFovOffset = offset;
    }

    public void SetCombatLockPoint(Vector3 worldPoint)
    {
        hasCombatLockPoint = true;
        combatLockPoint = worldPoint;
    }

    public void ClearCombatLockPoint()
    {
        hasCombatLockPoint = false;
    }

    public bool HasCombatLockPoint()
    {
        return hasCombatLockPoint;
    }

    void ResetAnimatorTrigger(int hash)
    {
        if (animatorParameters.Contains(hash))
            animator.ResetTrigger(hash);
    }

    Vector3 PaintEye => transform.TransformPoint(Vector3.up * firstPersonOffset.y);

    public void EnterGraffitiMode()
    {
        if (!GraffitiAvailable || (IsCrouched && !TrySetCrouched(false)))
            return;
        // Varias teclas y menús llegan hasta aquí: ninguno debe soltar a quien trepa.
        if (!graffitiMode && (isParkouring || isClimbing && !CanPaintFromLedge))
            return;
        if (!graffitiMode && ledge && !ledgeStanding && FindStand(out float spot))
        {
            StartCoroutine(StandUp(ledge, spot, true));
            return;
        }

        SetSkating(false);
        if (skatePresentation) skatePresentation.CancelDeckPickup();
        cameraModeTransitioning = false;
        bool enteringNewMode = !graffitiMode;

        if (ledge && enteringNewMode)
            pitch = LedgePaintPitch;
        else if (enteringNewMode && graffitiRaycast != null && graffitiRaycast.TryFindWall(PaintEye, out var wall))
        {
            // El cuerpo puede estar de espaldas: se da vuelta hacia el muro antes de mirar por sus ojos.
            var view = Quaternion.LookRotation(wall - PaintEye).eulerAngles;
            transform.rotation = Quaternion.Euler(0f, view.y, 0f);
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, view.x), graffitiMinPitch, graffitiMaxPitch);
        }

        graffitiMode = true;
        if (enteringNewMode)
            lastGraffitiModeEnterFrame = Time.frameCount;
        // Cada trazo vuelve a pasar por aquí: colgado conserva hacia dónde miraba.
        if (enteringNewMode || !ledge)
            orbitYaw = transform.eulerAngles.y;
        cameraYaw = orbitYaw;
        cameraPitch = pitch;
        cameraDistance = -1f;
        ResetCameraVelocities();
        currentPlanarSpeed = 0f;
        currentPlanarVelocity = Vector3.zero;
    }

    public void ExitGraffitiMode()
    {
        graffitiMode = false;
        if (ledge)
            pitch = 0f;
        cameraModeTransitioning = true;
        focusMode = false;
        canMove = true;
        orbitYaw = transform.eulerAngles.y;
        cameraYaw = orbitYaw;
        cameraPitch = pitch;
        cameraDistance = -1f;
        smoothedCameraTarget = transform.position + cameraTargetOffset;
        previousCameraPlayerPosition = transform.position;
        ResetCameraVelocities();
    }

    public void SetGraffitiMode(bool value)
    {
        if (value)
            EnterGraffitiMode();
        else
            ExitGraffitiMode();
    }

    public BodyFlowMotionIntent ReadBodyFlowIntent()
    {
        bool freshMovement = bodyFlowMovementFrame == Time.frameCount;
        bool eligible = isActiveAndEnabled && canMove && !ledge && controller != null && !IsCrouched && !skating && !graffitiMode &&
            !teleportTransitionActive && !pauseInputSuspended && groundAlignmentFramesRemaining <= 0 &&
            (freshMovement || isClimbing || isParkouring);
        bool grounded = freshMovement && stableGrounded && !isClimbing && !isParkouring;
        BodyFlowTraversal traversal = bodyFlowTraversal;
        if (isClimbing)
            traversal = new BodyFlowTraversal(BodyFlowAction.Climb, climbCollider, climbNormal, Vector3.zero);
        else if (!isParkouring)
            traversal.Action = isAirRolling ? BodyFlowAction.AirRoll : landingAnimationQueued ? BodyFlowAction.Landing :
                grounded ? BodyFlowAction.Ground : BodyFlowAction.Airborne;

        return new BodyFlowMotionIntent(eligible, grounded, freshMovement ? actualBodyFlowVelocity : Vector3.zero,
            verticalVelocity, eligible ? GetControllerBottomY() : 0f, traversal);
    }

    public bool IsGraffitiMode()
    {
        return graffitiMode;
    }

    public bool EnteredGraffitiModeThisFrame()
    {
        return graffitiMode && lastGraffitiModeEnterFrame == Time.frameCount;
    }

    public bool IsInFirstPerson()
    {
        return graffitiMode || (skating && skatePresentation && skatePresentation.IsActive && skatePresentation.UseFirstPerson);
    }

    public bool IsThirdPersonMode()
    {
        return !IsInFirstPerson();
    }

    public bool IsClimbing()
    {
        return isClimbing;
    }

    public bool IsParkouring()
    {
        return isParkouring;
    }

    public void SetPaintingAnimatorState(bool value)
    {
        SetAnimatorBool(PaintHash, value);
    }
}
