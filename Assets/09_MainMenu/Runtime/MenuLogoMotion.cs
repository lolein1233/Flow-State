using UnityEngine;

namespace FlowState.Menu
{
    // Plays the baked graffiti strokes of the logo, then tears it off and repaints it on a loop. Never blocks input.
    [DisallowMultipleComponent]
    public sealed class MenuLogoMotion : MonoBehaviour
    {
        public MainMenuController menu;
        public MenuCameraFeedback accessibility;
        public Renderer[] layers;
        [Min(0f)] public float startDelay = 0.15f;
        [Tooltip("Seconds from one painting to the next.")]
        [Min(LockSeconds + ExitSeconds)] public float repeatSeconds = 15f;

        public const float LockSeconds = 4.4f;
        internal const float ExitSeconds = 0.7f;

        public float Clock { get; private set; }
        public bool IsPlaying => started && Clock < LockSeconds;

        static readonly int ClockId = Shader.PropertyToID("_LogoClock");
        static readonly int ExitId = Shader.PropertyToID("_LogoExit");
        static readonly int TravelId = Shader.PropertyToID("_LogoTravel");

        MaterialPropertyBlock properties;
        bool started;

        void Awake()
        {
            properties = new MaterialPropertyBlock();
            Evaluate(-1f);
        }

        void LateUpdate()
        {
            if (!started)
            {
                // The startup video covers the menu and holds MenuInput disabled until it fades out.
                if (!menu || !menu.HasEntered || !menu.input.isActiveAndEnabled)
                    return;
                started = true;
                Clock = -startDelay;
            }
            float next = Clock + Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Evaluate(next < repeatSeconds ? next : 0f);
        }

        // Deterministic: any frame of the animation can be inspected directly.
        public void Evaluate(float seconds)
        {
            Clock = seconds;
            float exit = Mathf.Clamp01((Clock - repeatSeconds) / ExitSeconds + 1f);
            // Reduced motion still paints the logo, with shorter jumps, like the rest of the menu.
            float travel = accessibility ? accessibility.motionScale : 1f;
            foreach (Renderer layer in layers)
            {
                if (!layer)
                    continue;
                layer.GetPropertyBlock(properties);
                properties.SetFloat(ClockId, Clock);
                properties.SetFloat(ExitId, exit);
                properties.SetFloat(TravelId, travel);
                layer.SetPropertyBlock(properties);
            }
        }
    }
}
