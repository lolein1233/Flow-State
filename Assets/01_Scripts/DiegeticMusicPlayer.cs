using UnityEngine;

// Saca y guarda el reproductor, y maneja la música del juego: canción, volumen y pausa.
public class DiegeticMusicPlayer : MonoBehaviour
{
    [Header("Referencias")]
    public FPSController fps;
    public Transform cameraTransform;
    [Tooltip("El aparato viejo de la escena: sólo marca dónde va colgado el nuevo.")]
    public GameObject deviceRoot;

    [Header("Input")]
    public KeyCode toggleKey = KeyCode.M;
    public KeyCode playKey = KeyCode.P;

    [Header("Pose diegetica")]
    public Vector3 shownLocalPosition = new Vector3(-0.32f, -0.025f, 0.72f);
    public Vector3 hiddenLocalPosition = new Vector3(-1.02f, -0.08f, 0.82f);
    public Vector3 shownLocalEuler = new Vector3(-2f, -36f, -1.2f);
    public Vector3 hiddenLocalEuler = new Vector3(3f, -58f, -8f);
    public float shownScale = 0.56f;
    public float hiddenScale = 0.43f;
    public float openSmooth = 7.5f;

    [Header("Zoom al abrir")]
    public bool applyCameraZoom = true;
    public float openFovOffset = -4f;

    const int Loudest = 10;

    ReproductorMP3 device;
    AudioSource music;
    float usualVolume;
    int song, volume = Loudest / 2;
    bool isOpen;
    float openAmount;

    void Awake()
    {
        if (fps == null)
            fps = GetComponent<FPSController>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (deviceRoot != null)
            deviceRoot.SetActive(false);
    }

    void Update()
    {
        if (PauseMenuController.GameplayInputBlocked) return;
        bool canUseDevice = fps == null || (!fps.IsGraffitiMode() && !fps.IsClimbing());

        if (!canUseDevice && isOpen)
            SetOpen(false);

        if (canUseDevice && Input.GetKeyDown(toggleKey))
            SetOpen(!isOpen);

        if (isOpen)
            HandleDeviceInput();

        UpdateDevicePose();

        if (fps != null)
            fps.SetMusicPlayerFovOffset(applyCameraZoom ? openFovOffset * GetEasedOpenAmount() : 0f);
    }

    void OnDisable()
    {
        if (fps == null) return;
        fps.SetMusicPlayerFovOffset(0f);
        fps.arrowsBusy = false;
    }

    void SetOpen(bool value)
    {
        if (value && !Prepare()) return;
        isOpen = value;
        if (fps != null) fps.arrowsBusy = value;
        if (!value) return;
        device.gameObject.SetActive(true);
        device.Open();
    }

    public void ShowDevice()
    {
        SetOpen(true);
    }

    public void HideDevice()
    {
        SetOpen(false);
    }

    public bool IsOpen()
    {
        return isOpen;
    }

    // Se arma la primera vez que se saca: quien no lo usa no lo paga.
    bool Prepare()
    {
        if (device == null)
        {
            var model = Resources.Load<ReproductorMP3>("Reproductor/Reproductor");
            var hand = deviceRoot != null ? deviceRoot.transform.parent : cameraTransform;
            if (model == null || hand == null) return false;
            device = Instantiate(model, hand, false);
        }

        if (music == null)
        {
            // La música de la escena; donde no hay, el reproductor trae la suya.
            var scene = GameObject.Find("Audio Source");
            music = scene != null ? scene.GetComponent<AudioSource>() : null;
            if (music == null)
            {
                music = new GameObject("Música del reproductor").AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.loop = true;
                music.volume = 0.12f;
            }
            usualVolume = music.volume;
            song = System.Array.FindIndex(device.canciones, c => c.clip == music.clip);
            if (song < 0)
            {
                song = 0;
                if (music.clip == null) music.clip = device.canciones[0].clip;
            }
        }
        return true;
    }

    void HandleDeviceInput()
    {
        if (Input.GetKeyDown(playKey)) TogglePlay();
        if (Input.GetKeyDown(KeyCode.RightArrow)) Skip(1);
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Skip(-1);
        if (Input.GetKeyDown(KeyCode.UpArrow)) Turn(1);
        if (Input.GetKeyDown(KeyCode.DownArrow)) Turn(-1);
    }

    void TogglePlay()
    {
        device.Press(Vector2.zero);
        if (music.isPlaying) music.Pause();
        else music.Play();
    }

    void Skip(int step)
    {
        device.Press(new Vector2(step, 0f));
        int count = device.canciones.Length;
        song = (song + step + count) % count;
        // Sin comprimir, cada canción pesa decenas de megas: sólo queda cargada la que suena.
        var last = music.clip;
        music.clip = device.canciones[song].clip;
        if (last != null && last != music.clip) last.UnloadAudioData();
        music.Play();
    }

    void Turn(int step)
    {
        device.Press(new Vector2(0f, step));
        volume = Mathf.Clamp(volume + step, 0, Loudest);
        music.volume = Mathf.Clamp01(usualVolume * volume * 2f / Loudest);
    }

    void UpdateDevicePose()
    {
        if (device == null || !device.gameObject.activeSelf)
            return;

        openAmount = Mathf.MoveTowards(openAmount, isOpen ? 1f : 0f, openSmooth * Time.deltaTime);
        if (openAmount <= 0f && !isOpen)
        {
            device.gameObject.SetActive(false);
            return;
        }

        device.Tick(music, song, volume / (float)Loudest, Time.deltaTime);
        float eased = GetEasedOpenAmount();
        var held = device.transform;
        held.localPosition = Vector3.Lerp(hiddenLocalPosition, shownLocalPosition, eased);
        held.localRotation = Quaternion.Slerp(Quaternion.Euler(hiddenLocalEuler), Quaternion.Euler(shownLocalEuler), eased);
        held.localScale = Vector3.one * (Mathf.Lerp(hiddenScale, shownScale, eased) * (1f + 0.02f * device.Beat));
    }

    float GetEasedOpenAmount()
    {
        return openAmount * openAmount * (3f - 2f * openAmount);
    }
}
