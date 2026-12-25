using UnityEngine;

namespace FlowState.Menu
{
    [DisallowMultipleComponent]
    public sealed class MenuBackdropMotion : MonoBehaviour
    {
        [Header("Composition")]
        public Renderer wall;
        public GraffitiMenuPainter painter;
        [Tooltip("Logo layers that share the wall's parallax and can impulse.")]
        public Renderer[] artwork;
        public CanMotion canMotion;
        public FlowStateMenuCameraController cameraController;
        public MenuCameraFeedback accessibility;

        [Header("Holographic mask")]
        [Range(0f, 1f)] public float wallMotion = 0.82f;
        [Range(0f, 1f)] public float hologramIntensity = 0.88f;
        [Range(0f, 1f)] public float foilStrength = 0.74f;
        [Range(0f, 1f)] public float foilDarkness = 0.28f;

        [Header("Option graffiti depth")]
        [Tooltip("How far the painted words travel in front of the wall, in wall UVs.")]
        public Vector2 paintParallax = new Vector2(0.026f, 0.015f);

        public float CanImpulse => canImpulse;

        static readonly int MotionAmountId = Shader.PropertyToID("_BackdropMotion");
        static readonly int CanImpulseId = Shader.PropertyToID("_BackdropImpulse");
        static readonly int CanDirectionId = Shader.PropertyToID("_BackdropDirection");
        static readonly int ParallaxId = Shader.PropertyToID("_BackdropParallax");
        static readonly int PaintOffsetId = Shader.PropertyToID("_PaintOffset");
        static readonly int HologramIntensityId = Shader.PropertyToID("_BackdropHoloIntensity");
        static readonly int FoilStrengthId = Shader.PropertyToID("_BackdropFoilStrength");
        static readonly int FoilDarknessId = Shader.PropertyToID("_BackdropFoilDarkness");

        MaterialPropertyBlock wallProperties;
        float canImpulse;
        float canDirection;
        float impulseAge = float.PositiveInfinity;

        void Awake()
        {
            wallProperties = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            if (canMotion)
                canMotion.RotationStarted += OnCanRotationStarted;
        }

        void OnDisable()
        {
            if (canMotion)
                canMotion.RotationStarted -= OnCanRotationStarted;
        }

        void OnCanRotationStarted(int direction, float duration)
        {
            canDirection = Mathf.Sign(direction);
            canImpulse = 1f;
            impulseAge = 0f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            impulseAge += dt;
            if (!float.IsPositiveInfinity(impulseAge))
            {
                float decay = Mathf.Exp(-impulseAge * 3.45f);
                float graffitiSnap = 0.82f + Mathf.Sin(impulseAge * 24f) * 0.18f;
                canImpulse = Mathf.Max(0f, decay * graffitiSnap);
                if (canImpulse < 0.002f)
                {
                    canImpulse = 0f;
                    impulseAge = float.PositiveInfinity;
                }
            }

            float reducedMotion = accessibility ? accessibility.motionScale : 1f;
            Vector2 parallax = cameraController ? cameraController.Response : Vector2.zero;

            if (painter)
            {
                // Nearer than the wall, farther than the can: slides against the camera, floats and recoils with each turn.
                float t = Time.unscaledTime;
                Vector2 drift = new Vector2(Mathf.Sin(t * 0.7f) * 0.003f - canDirection * canImpulse * 0.01f, Mathf.Sin(t * 0.95f) * 0.004f);
                painter.SurfaceOffset = (drift - Vector2.Scale(parallax, paintParallax)) * reducedMotion;
            }
            if (wall)
                Push(wall, reducedMotion, parallax);
            foreach (Renderer layer in artwork)
                if (layer)
                    Push(layer, reducedMotion, parallax);
        }

        void Push(Renderer target, float reducedMotion, Vector2 parallax)
        {
            target.GetPropertyBlock(wallProperties);
            wallProperties.SetFloat(MotionAmountId, wallMotion * reducedMotion);
            wallProperties.SetFloat(HologramIntensityId, hologramIntensity);
            wallProperties.SetFloat(FoilStrengthId, foilStrength);
            wallProperties.SetFloat(FoilDarknessId, foilDarkness);
            wallProperties.SetFloat(CanImpulseId, canImpulse * reducedMotion);
            wallProperties.SetFloat(CanDirectionId, canDirection);
            wallProperties.SetVector(ParallaxId, new Vector4(parallax.x, parallax.y, 0f, 0f));
            if (painter)
                wallProperties.SetVector(PaintOffsetId, painter.SurfaceOffset);
            target.SetPropertyBlock(wallProperties);
        }
    }
}
