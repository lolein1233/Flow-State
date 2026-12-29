using FlowState.Rendering;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(FPSController))]
[DefaultExecutionOrder(50)]
public sealed class StealthListenFocus : MonoBehaviour
{
    const float EnvironmentLevel = 0.28f;
    const float FadeInSeconds = 0.32f;
    const float FadeOutSeconds = 0.24f;
    const float CrouchSeconds = 0.25f;
    // El índice de emoción pierde el color entre .5 (nada) y 0 (Cómic entero): a la mitad queda medio Cómic.
    const float ColorIndex = .5f, HalfComicIndex = .25f;
    static readonly int Intensity = Shader.PropertyToID("_Intensity"), Crouch = Shader.PropertyToID("_Crouch"),
        Emotion = Shader.PropertyToID("_FSSRS_EmotionIndex");

    static StealthListenFocus audioOwner;
    internal static float UnduckedVolume => audioOwner != null ? audioOwner.savedListenerVolume : AudioListener.volume;

    FPSController player;
    FlowStatePaletteController palette;
    Material halftone;
    float savedListenerVolume;
    float weight, crouch;

    void Awake()
    {
        player = GetComponent<FPSController>();
        palette = FindFirstObjectByType<FlowStatePaletteController>();

        // FPSController adds this component at runtime. Keep the shared material unchanged.
        var template = Resources.Load<Material>("StealthHalftone");
        if (!template)
        {
            Debug.LogError("Missing StealthHalftone material.", this);
            return;
        }

        halftone = new Material(template);
        halftone.SetFloat("_Motion", Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f)));
    }

    void LateUpdate()
    {
        bool listening = player.IsListening;
        if (listening && audioOwner == null)
        {
            savedListenerVolume = AudioListener.volume;
            audioOwner = this;
        }

        float target = listening ? 1f : 0f;
        float duration = listening ? FadeInSeconds : FadeOutSeconds;
        weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime / duration);
        // Agacharse le quita al mundo la mitad del color; la trama del borde es sólo para escuchar.
        float before = crouch;
        crouch = Mathf.MoveTowards(crouch, player.IsCrouched ? 1f : 0f, Time.unscaledDeltaTime / CrouchSeconds);
        if (crouch > 0f || weight > 0f) Draw();
        else if (before > 0f) RestoreColor();

        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume * Mathf.Lerp(1f, EnvironmentLevel, weight);
            if (weight <= 0f && !listening)
                audioOwner = null;
        }
    }

    void Draw()
    {
        float low = Mathf.SmoothStep(0f, 1f, crouch);
        // En Cómic el mundo ya no tiene color que quitar.
        if (palette && palette.CurrentEmotion != FlowEmotion.Comic)
            Shader.SetGlobalFloat(Emotion, Mathf.Lerp(ColorIndex, HalfComicIndex, low));
        if (!halftone) return;
        halftone.SetFloat(Crouch, low);
        halftone.SetFloat(Intensity, weight);
        var sheet = new RenderParams(halftone) { worldBounds = new Bounds(transform.position, Vector3.one * 2000f) };
        Graphics.RenderPrimitives(sheet, MeshTopology.Triangles, 3);
    }

    void RestoreColor()
    {
        if (palette) Shader.SetGlobalFloat(Emotion, (float)palette.CurrentEmotion);
    }

    void OnDisable()
    {
        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume;
            audioOwner = null;
        }
        if (crouch > 0f) RestoreColor();
        weight = crouch = 0f;
    }

    void OnDestroy()
    {
        if (halftone) Destroy(halftone);
    }
}
