using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(FPSController))]
[DefaultExecutionOrder(50)]
public sealed class StealthListenFocus : MonoBehaviour
{
    const float EnvironmentLevel = 0.28f;
    const float FadeInSeconds = 0.2f;
    const float FadeOutSeconds = 0.26f;

    static StealthListenFocus audioOwner;
    internal static float UnduckedVolume => audioOwner != null ? audioOwner.savedListenerVolume : AudioListener.volume;

    FPSController player;
    Volume focusVolume;
    VolumeProfile focusProfile;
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
        color.saturation.Override(-100f);
        focusVolume.sharedProfile = focusProfile;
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
        focusVolume.weight = weight;

        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume * Mathf.Lerp(1f, EnvironmentLevel, weight);
            if (weight <= 0f && !listening)
                audioOwner = null;
        }
    }

    void OnDisable()
    {
        if (audioOwner == this)
        {
            AudioListener.volume = savedListenerVolume;
            audioOwner = null;
        }
        weight = 0f;
        if (focusVolume != null)
            focusVolume.weight = 0f;
    }

    void OnDestroy()
    {
        if (focusProfile != null) Destroy(focusProfile);
        if (focusVolume != null) Destroy(focusVolume.gameObject);
    }
}
