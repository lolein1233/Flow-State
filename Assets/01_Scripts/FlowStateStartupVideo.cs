using System.Collections;
using FlowState.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays the branded startup film once per application session, then the demo notice, and cuts to the main menu on the drop of its song.
/// The UI is created at runtime so the menu scene remains untouched.
/// </summary>
[DefaultExecutionOrder(-20000)]
public sealed class FlowStateStartupVideo : MonoBehaviour
{
    private const string MainMenuScenePath = "Assets/02_Escenas/MainMenu_FlowState.unity";
    private const string IntroResourcePath = "Video/FlowStateIntro";
    private const float SkipDelay = 0.75f;
    private const float PrepareTimeout = 10f;
    private const float FadeDuration = 0.45f;
    // Second of the film where the studio logo lights up: the menu song starts there.
    private const float LogoTime = 0.7f;

    private static bool hasPlayedThisSession;

    private CanvasGroup canvasGroup;
    private RawImage videoImage;
    private VideoPlayer videoPlayer;
    private AudioSource videoAudio;
    private RenderTexture renderTexture;
    private MenuInput menuInput;
    private MenuAudio menuAudio;
    private bool musicStarted;
    private float musicStartedAt;
    private bool menuInputWasEnabled;
    private bool previousAudioPause;
    private bool stateRestored;
    private bool prepared;
    private bool finishing;
    private float startedAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasPlayedThisSession = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (hasPlayedThisSession || SceneManager.GetActiveScene().path != MainMenuScenePath)
            return;

        if (Object.FindFirstObjectByType<FlowStateStartupVideo>(FindObjectsInactive.Include) != null)
            return;

        hasPlayedThisSession = true;
        new GameObject("FLOW STATE · Startup Video").AddComponent<FlowStateStartupVideo>();
    }

    private void Awake()
    {
        menuInput = Object.FindFirstObjectByType<MenuInput>(FindObjectsInactive.Include);
        menuInputWasEnabled = menuInput != null && menuInput.enabled;

        if (menuInputWasEnabled)
            menuInput.enabled = false;

        previousAudioPause = AudioListener.pause;
        AudioListener.pause = true;
        menuAudio = Object.FindFirstObjectByType<MenuAudio>(FindObjectsInactive.Include);

        if (menuAudio != null)
            menuAudio.music.Stop();

        BuildOverlay();
    }

    private void Start()
    {
        VideoClip clip = Resources.Load<VideoClip>(IntroResourcePath);

        if (clip == null)
        {
            Debug.LogError($"FLOW STATE intro video was not found at Resources/{IntroResourcePath}.", this);
            FinishImmediately();
            return;
        }

        int textureWidth = clip.width > 0 ? Mathf.Min((int)clip.width, 1920) : 1920;
        int textureHeight = clip.height > 0 ? Mathf.Min((int)clip.height, 1080) : 1080;
        renderTexture = new RenderTexture(textureWidth, textureHeight, 0, RenderTextureFormat.ARGB32)
        {
            name = "FLOW STATE Intro Render Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        renderTexture.Create();
        videoImage.texture = renderTexture;

        videoAudio = gameObject.AddComponent<AudioSource>();
        videoAudio.playOnAwake = false;
        videoAudio.ignoreListenerPause = true;
        videoAudio.spatialBlend = 0f;

        videoPlayer = gameObject.AddComponent<VideoPlayer>();
        videoPlayer.playOnAwake = false;
        videoPlayer.waitForFirstFrame = true;
        videoPlayer.skipOnDrop = true;
        // Game time caps each hitch; the default clock charges the whole loading freeze at once and jumps to the last frame.
        videoPlayer.timeUpdateMode = VideoTimeUpdateMode.GameTime;
        videoPlayer.isLooping = false;
        videoPlayer.source = VideoSource.VideoClip;
        videoPlayer.clip = clip;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = renderTexture;
        videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;

        if (clip.audioTrackCount > 0)
        {
            videoPlayer.controlledAudioTrackCount = 1;
            videoPlayer.EnableAudioTrack(0, true);
            videoPlayer.SetTargetAudioSource(0, videoAudio);
        }

        videoPlayer.prepareCompleted += HandlePrepared;
        videoPlayer.loopPointReached += HandleCompleted;
        videoPlayer.errorReceived += HandleError;
        startedAt = Time.realtimeSinceStartup;
        videoPlayer.Prepare();
    }

    private void Update()
    {
        if (finishing)
            return;

        if (prepared && videoPlayer.time >= LogoTime)
            StartMusic();

        // loopPointReached is not raised when dropped frames land on the last one.
        if (prepared && videoPlayer.frame >= (long)videoPlayer.frameCount - 1)
        {
            BeginFinish();
            return;
        }

        float elapsed = Time.realtimeSinceStartup - startedAt;

        if (!prepared && elapsed >= PrepareTimeout)
        {
            Debug.LogError("FLOW STATE intro video preparation timed out; continuing to the main menu.", this);
            BeginFinish();
            return;
        }

        if (prepared && elapsed >= SkipDelay &&
            (Input.anyKeyDown || Input.GetMouseButtonDown(0)))
        {
            BeginFinish();
        }
    }

    private void HandlePrepared(VideoPlayer source)
    {
        prepared = true;
        source.Play();
    }

    private void HandleCompleted(VideoPlayer source)
    {
        BeginFinish();
    }

    private void HandleError(VideoPlayer source, string message)
    {
        Debug.LogError($"FLOW STATE intro video could not play: {message}", this);
        BeginFinish();
    }

    private void BeginFinish()
    {
        if (finishing)
            return;

        finishing = true;

        if (videoPlayer != null)
            videoPlayer.Pause();

        StartMusic();
        StartCoroutine(FadeOutAndFinish());
    }

    private IEnumerator FadeOutAndFinish()
    {
        for (float elapsed = 0f; elapsed < FadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            videoImage.color = Color.Lerp(Color.white, Color.black, elapsed / FadeDuration);
            yield return null;
        }
        videoImage.color = Color.black;

        // The notice leaves by itself just before the drop; ENTER brings the drop forward.
        AvisoDemo notice = AvisoDemo.Show();
        notice.HideKey();
        while (!notice.Leaving && MusicTime < Drop - AvisoDemo.Leave)
            yield return null;

        bool skipped = notice.Leaving;
        notice.Dismiss();
        while (notice != null || (!skipped && MusicTime < Drop))
            yield return null;

        if (skipped && menuAudio != null)
            menuAudio.music.time = Drop;

        FinishImmediately();
    }

    private float Drop => menuAudio != null ? menuAudio.drop : 0f;

    // The clock takes over if the song lags over a second, so a machine without audio still reaches the menu.
    private float MusicTime => Mathf.Max(menuAudio != null ? menuAudio.music.time : 0f,
        Time.realtimeSinceStartup - musicStartedAt - 1f);

    private void StartMusic()
    {
        if (musicStarted)
            return;

        musicStarted = true;
        musicStartedAt = Time.realtimeSinceStartup;

        if (menuAudio == null)
            return;

        menuAudio.music.ignoreListenerPause = true;
        menuAudio.music.Play();
    }

    private void FinishImmediately()
    {
        RestoreMenuState();
        Destroy(gameObject);
    }

    private void RestoreMenuState()
    {
        if (stateRestored)
            return;

        stateRestored = true;
        StartMusic();
        AudioListener.pause = previousAudioPause;

        if (menuAudio != null)
            menuAudio.music.ignoreListenerPause = false;

        if (menuInput != null && menuInputWasEnabled)
            menuInput.enabled = true;
    }

    private void OnDestroy()
    {
        RestoreMenuState();

        if (videoPlayer != null)
        {
            videoPlayer.prepareCompleted -= HandlePrepared;
            videoPlayer.loopPointReached -= HandleCompleted;
            videoPlayer.errorReceived -= HandleError;
            videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }

    private void BuildOverlay()
    {
        GameObject canvasObject = new GameObject("Startup Video Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 1;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;

        RectTransform background = CreateFullScreenRect("Black Background", canvasObject.transform);
        Image backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = Color.black;
        backgroundImage.raycastTarget = true;

        RectTransform videoRect = CreateFullScreenRect("Intro Film", background);
        videoImage = videoRect.gameObject.AddComponent<RawImage>();
        videoImage.color = Color.white;
        videoImage.raycastTarget = true;
    }

    private static RectTransform CreateFullScreenRect(string name, Transform parent)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        RectTransform rect = child.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
