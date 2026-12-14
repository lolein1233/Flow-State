using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(FPSController))]
[DefaultExecutionOrder(50)]
public sealed class StealthListenFocus : MonoBehaviour
{
    const float EnvironmentLevel = 0.28f;
    const float FadeInSeconds = 0.2f;
    const float FadeOutSeconds = 0.26f;
    static readonly int Intensity = Shader.PropertyToID("_Intensity");

    static StealthListenFocus audioOwner;
    internal static float UnduckedVolume => audioOwner != null ? audioOwner.savedListenerVolume : AudioListener.volume;

    FPSController player;
    Volume focusVolume;
    VolumeProfile focusProfile;
    Canvas vignette;
    Material halftone;
    float savedListenerVolume;
    float weight;

    void Awake()
    {
        player = GetComponent<FPSController>();
        var effects = new GameObject("Modo escucha");
        effects.transform.SetParent(transform, false);
        focusVolume = effects.AddComponent<Volume>();
        focusVolume.isGlobal = true;
        focusVolume.priority = 250f;
        focusVolume.weight = 0f;

        focusProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var color = focusProfile.Add<ColorAdjustments>(false);
        color.saturation.Override(-60f);
        focusVolume.sharedProfile = focusProfile;

        // FPSController adds this component at runtime. Keep the shared material unchanged.
        var template = Resources.Load<Material>("StealthHalftone");
        if (!template)
        {
            Debug.LogError("Missing StealthHalftone material.", this);
            return;
        }

        halftone = new Material(template);
        halftone.SetFloat(Intensity, 0f);
        var overlay = new GameObject("Semitono de escucha", typeof(Canvas));
        vignette = overlay.GetComponent<Canvas>();
        vignette.renderMode = RenderMode.ScreenSpaceOverlay;
        vignette.sortingOrder = -100;
        vignette.enabled = false;

        var image = new GameObject("Viñeta", typeof(RawImage)).GetComponent<RawImage>();
        image.raycastTarget = false;
        image.material = halftone;
        var rect = image.rectTransform;
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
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
        if (weight != target)
        {
            weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime / duration);
            SetVisuals(Mathf.SmoothStep(0f, 1f, weight));
        }

        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume * Mathf.Lerp(1f, EnvironmentLevel, weight);
            if (weight <= 0f && !listening)
                audioOwner = null;
        }
    }

    void SetVisuals(float value)
    {
        if (focusVolume) focusVolume.weight = value;
        if (!vignette) return;
        halftone.SetFloat(Intensity, value);
        vignette.enabled = value > 0f;
    }

    void OnDisable()
    {
        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume;
            audioOwner = null;
        }
        weight = 0f;
        SetVisuals(0f);
    }

    void OnDestroy()
    {
        if (vignette) Destroy(vignette.gameObject);
        if (halftone) Destroy(halftone);
        if (focusProfile != null) Destroy(focusProfile);
        if (focusVolume != null) Destroy(focusVolume.gameObject);
    }
}
