using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Drives the gameplay camera so the live wall canvas, lighting and decals stay in the shot.
internal sealed partial class ObraSequence
{
    static readonly Color32 Ink = new(9, 9, 11, 255);
    readonly Camera camera;
    readonly FPSController player;
    readonly Transform notice;
    readonly AudioClip hiss;
    readonly TMP_FontAsset print;
    readonly float motion;
    RectTransform screen, upper, lower, poster;
    Image shutter;
    Material mural, originalNotice;
    RawImage billboardImage;
    AudioSource sound;
    public Reparto Cast { get; set; }
    AudioClip address, clatter, orderClatter;
    bool flipping, returning;
    bool official, couldMove, couldPaint, secondShot, paused;
    Vector3 initialPosition, focus, wall, street, normal;
    readonly Vector3 site;
    Quaternion initialRotation;
    float initialFov, time, framing;
    public bool Playing { get; private set; }
    // El cartel gira de ida en dos tiempos, para leer BO y después RRAR; de vuelta, de corrido.
    const float ReturnStart = 5.12f, FlipSeconds = 1.48f, OrderStart = 1.36f, OrderSeconds = 2.49f;
    const float CampaignCut = ReturnStart + FlipSeconds + .9f, SweepDuration = 5.2f;
    public bool ShowSweep => ending==0 && official && secondShot;
    public bool WitnessingArrest => Playing && ending==5;
    public bool Spotting => Playing && ending==7 && time>Spotted;
    public float SweepTime => Ease((time-CampaignCut)/SweepDuration);

    public ObraSequence(FPSController player, Camera camera, TMP_FontAsset print,
        Transform notice, AudioClip hiss, Vector3 site)
    {
        this.player = player;
        this.camera = camera;
        this.print = print;
        this.notice = notice;
        this.hiss = hiss;
        this.site = site;
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        BindNotice();
    }

    public void Begin(bool broadcast, Bounds art, Collider billboard, Vector3 destination)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        shutter.color = Color.black;
        official = broadcast;
        paused = secondShot = flipping = returning = false;
        if (broadcast && !negative) art = billboard.bounds;
        focus = art.center;
        wall = billboard.bounds.center;
        normal = billboard.transform.forward;
        street = destination;
        float width = new Vector2(art.size.x,art.size.z).magnitude;
        framing = Mathf.Clamp(Mathf.Max(art.size.y * 2.35f, width * 1.3f), 4f, 18f);
        Shoot(art);
        if (broadcast)
        {
            billboardImage.texture=negative;
            PresentNotice(0);
        }
        LockShot();
        if (official && address) sound.PlayOneShot(address,.225f);
        else if (hiss) sound.PlayOneShot(hiss,.38f);
    }

    void LockShot()
    {
        initialPosition = camera.transform.position;
        initialRotation = camera.transform.rotation;
        initialFov = camera.fieldOfView;
        couldMove = player.canMove;
        couldPaint = player.GraffitiAvailable;
        player.SetTeleportTransition(true);
        player.GraffitiAvailable = player.canMove = false;
        time = 0;
        Playing = true;
        screen.gameObject.SetActive(true);
    }

    public bool Advance()
    {
        if (PauseMenuController.GameplayInputBlocked)
        {
            if (!paused) sound.Pause();
            paused=true;
            return false;
        }
        if (paused) { sound.UnPause(); paused=false; }
        time += Time.deltaTime;
        float cut = official ? CampaignCut : PaperCut;
        float duration = ending==1 ? CrewSeconds : ending==3 ? MarkSeconds : ending==4 ? siteSeconds : ending==5 ? ArrestSeconds : ending==6 ? InviteSeconds : ending==7 ? MeetSeconds : official ? CampaignCut + SweepDuration : 15.25f;
        if (time >= duration || (time > .5f && Input.GetKeyDown(KeyCode.Space)))
        {
            Stop();
            return true;
        }

        bool next = time >= cut;
        secondShot = next;
        float local = next ? time - cut : time;
        float length = next ? duration - cut : cut;
        float u = Ease(local / length);
        // Cut under the passing sheet or directly from the face on the wall to the street.
        float cover = Mathf.Min(time,duration-time);
        shutter.color = new Color(0,0,0,ending==6 ? InviteBlack() : ending>=3 ? 0 : 1-Ease((cover-.08f)/.26f));
        float bars = Mathf.Min(Ease(time / .3f), Ease((duration - time) / .35f));
        upper.anchoredPosition = Vector2.up * (1 - bars) * 96;
        lower.anchoredPosition = Vector2.down * (1 - bars) * 96;
        // El encuentro empieza y termina en vistas distintas: maneja la cámara de punta a punta.
        if (cover < .08f && ending!=7)
        {
            camera.transform.SetPositionAndRotation(initialPosition, initialRotation);
            camera.fieldOfView = initialFov;
        }
        else if (ending!=0) EndingShot();
        else if (official) Broadcast(u);
        else
        {
            if (next) Panorama(u);
            else Artwork(Ease(time/5.4f));
            FrontPage(time-PaperIn);
        }
        return false;
    }

    void Artwork(float u)
    {
        // Work in the plane of the painted face, including rotated roof signs.
        Vector3 tangent = Vector3.Cross(Vector3.up, normal);
        float pull = Ease((u - .27f) / .73f);
        float slide = Mathf.Lerp(-.58f,.28f,Ease(u*1.7f))*framing*motion;
        Vector3 detail = focus + normal*framing + tangent*slide + Vector3.up*.95f;
        Vector3 wide = wall + normal*22 + tangent*(6*motion) + Vector3.up*6;
        Vector3 eye = Vector3.Lerp(detail,wide,pull);
        Vector3 target = Vector3.Lerp(focus,wall-Vector3.up*1.25f,pull);
        Shot(eye,target,Mathf.Lerp(32,42,pull),motion*Mathf.Lerp(-4,0,Ease(u*1.6f)));
    }

    void Panorama(float u)
    {
        Vector3 eye = site + Vector3.Lerp(new Vector3(206, 79, -991), new Vector3(199, 59, -939), u);
        Vector3 target = Vector3.Lerp(site + new Vector3(176, 36, -1025), street + new Vector3(-7, 21, 0), Ease(u * 1.18f));
        Shot(eye, target, Mathf.Lerp(65, 56, u), 0);
    }

    // The public notice is already on the wall when the player arrives.
    void Broadcast(float u)
    {
        if (!secondShot)
        {
            float printPass = Mathf.Clamp01((time-OrderStart)/OrderSeconds);
            if (!flipping && printPass > 0 && printPass < 1)
            {
                flipping = true;
                sound.PlayOneShot(orderClatter,.21f);
            }
            float back = Mathf.Clamp01((time-ReturnStart)/FlipSeconds);
            if (back > 0 && back < 1 && !returning)
            {
                returning = true;
                sound.PlayOneShot(clatter,.21f);
            }
            // La orden va impresa en las mismas láminas que la pieza: una mitad trae BO y la otra RRAR.
            if (back >= 1) ResetNotice();
            else PresentNotice(printPass,back);

            // Subir desde la calle y acercarse al centro sin cortar los extremos de la pieza.
            float rise=Ease(time/2.32f);
            float zoom=Ease((time-2.72f)/1.9f) * (1-.76f*Ease((time-ReturnStart)/2));
            float drift=motion*(1-rise);
            Vector3 target=poster.TransformPoint(new Vector3(-1.35f*drift,-.65f*drift,0)/.012f);
            Vector3 eye=poster.TransformPoint(new Vector3(-8.4f*drift+1.1f*motion*zoom,
                -6.4f*drift+.36f*motion*zoom,-(19.4f+1.6f*drift-2.35f*zoom))/.012f);
            float ratio=Mathf.Min(1,39/Mathf.Max(.1f,Vector3.Distance(eye,target)));
            float lens=Mathf.Lerp(35,34,zoom);
            eye=Vector3.Lerp(target,eye,ratio);
            lens=2*Mathf.Atan(Mathf.Tan(lens*.5f*Mathf.Deg2Rad)/ratio)*Mathf.Rad2Deg;
            Shot(eye,target,lens,-2.2f*drift);
            return;
        }

        // También al avanzar el reloj directamente al segundo plano.
        ResetNotice();
        var body = player.transform.position;
        var corner = site + new Vector3(148,36.7f,-978);
        float crane = Ease((u-.033f)/.3f);
        float track = Ease((u-.26f)/.6f);
        var facing = player.transform.forward;
        var side = player.transform.right;
        var close = facing*2.85f + side*(side.z < 0 ? -1.2f : 1.2f);
        // Keep the lens clear of the Ocre even if the player hugged the facade.
        close.x = Mathf.Max(close.x,notice.position.x+.84f-body.x);
        if (close.sqrMagnitude < 3) close = new Vector3(1,0,2.5f);
        var above = new Vector3(13,0,10);
        var orbit = Vector3.Slerp(close,above,crane);
        orbit.x = Mathf.Max(orbit.x,notice.position.x+.84f-body.x);
        var streetEye = Vector3.Lerp(body+orbit+Vector3.up*Mathf.Lerp(1.05f,10,crane),
            corner+new Vector3(6,2.8f,0),track);
        Vector3 streetTarget = Vector3.Lerp(body+Vector3.up*(1-crane)*.94f,
            site + new Vector3(135,36.5f,-978),Ease((u-.27f)/.57f));
        Shot(streetEye,streetTarget,Mathf.Lerp(31,48,crane),motion*2*Mathf.Sin(u*Mathf.PI));
    }

    void ResetNotice()
    {
        if (mural && mural.GetFloat("_Reveal")>0) PresentNotice(0);
    }

    void PresentNotice(float reveal,float back=0)
    {
        mural.SetFloat("_Reveal",reveal);
        mural.SetFloat("_Return",back);
    }

    void BindNotice()
    {
        billboardImage = notice.GetComponentInChildren<RawImage>(true);
        poster = billboardImage.rectTransform;
        // Older versions of Obra_L01 carry the slogan as a separate TMP label.
        var oldLabel = poster.Find("Texto · Limpiemos Santiago");
        if (oldLabel) oldLabel.gameObject.SetActive(false);
        originalNotice = billboardImage.material;
        mural = new Material(originalNotice);
        billboardImage.material = mural;
        PresentNotice(0);
        address = Resources.Load<AudioClip>("CiudadNueva/ClaraAltavoz");
        int rows = Mathf.Clamp(Mathf.RoundToInt(mural.GetFloat("_Rows")),3,10);
        clatter = MakeClatter(rows,FlipSeconds,new(.27f,.49f,.235f));
        orderClatter = MakeClatter(rows,OrderSeconds,new(.57f,.291f,.14f));
    }

    // Two short, damped impacts per leaf. Share one clip across all cells and pauses.
    // beat: retardo de la segunda mitad, de la última fila y lo que tarda una lámina, como en el shader.
    static AudioClip MakeClatter(int rows, float seconds, Vector3 beat)
    {
        const int hz = 24000;
        var samples = new float[(int)((seconds+.06f) * hz)];
        var rng = new System.Random(94);
        for (int bank=0; bank<2; ++bank)
        for (int row=0; row<rows; ++row)
        {
            // Liberación de la bisagra y golpe al encajar, a la par de ObraSplitFlap.
            float delay = beat.x*bank + beat.y*row/(rows-1);
            for (int edge=0; edge<2; ++edge)
            {
                int start = (int)(hz * seconds * (delay + beat.z*(edge==0 ? .04f : .92f)));
                float pitch = (float)rng.NextDouble()*380 + 740;
                for (int j=0; j<hz/31 && start+j<samples.Length; ++j)
                {
                    float t = (float)j/hz;
                    float snap = ((float)rng.NextDouble()-.5f) * Mathf.Exp(-530*t);
                    float tap = Mathf.Sin(2*Mathf.PI*pitch*t) * Mathf.Exp(-167*t);
                    samples[start+j] += (.26f*snap + .039f*tap) * (edge==1 ? 1.65f : .96f);
                }
            }
        }
        var clip = AudioClip.Create("Solapas · Ocre",samples.Length,1,hz,false);
        clip.SetData(samples,0);
        return clip;
    }

    void Shot(Vector3 eye, Vector3 target, float fov, float roll)
    {
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye) * Quaternion.Euler(0,0,roll));
        camera.fieldOfView = Mathf.Max(fov, 2 * Mathf.Atan(Mathf.Tan(fov * Mathf.Deg2Rad * .5f)
            * 1.65f / camera.aspect) * Mathf.Rad2Deg);
    }

    public void Stop()
    {
        if (!Playing) return;
        Playing = false;
        CloseEdition();
        if (sound) sound.Stop();
        if (official && mural) PresentNotice(0);
        if (ending==6) { FinishInvitation(); return; }
        if (ending!=0) FinishEnding();
        if (screen) screen.gameObject.SetActive(false);
        if (camera)
        {
            camera.transform.SetPositionAndRotation(initialPosition, initialRotation);
            camera.fieldOfView = initialFov;
        }
        if (!player) return;
        player.SetTeleportTransition(false);
        player.canMove = couldMove;
        player.GraffitiAvailable = couldPaint;
    }

    public void Dispose()
    {
        Stop();
        DisposeAura();
        DisposeBlock();
        if (screen) Object.Destroy(screen.gameObject);
        if (billboardImage)
        {
            billboardImage.material = originalNotice;
            if (billboardImage.texture == negative) billboardImage.texture = null;
        }
        if (mural) Object.Destroy(mural);
        if (clatter) Object.Destroy(clatter);
        if (orderClatter) Object.Destroy(orderClatter);
        if (portrait) Object.Destroy(portrait);
        ReleasePrint();
    }

    static float Ease(float value) => Mathf.SmoothStep(0, 1, value);

    void BuildOverlay()
    {
        screen = Panel("FLOW STATE · Secuencia", null, 0, 0, 0, 0);
        var canvas = screen.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 240;
        var scaler = screen.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        scaler.matchWidthOrHeight = 1;
        sound = screen.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        upper = Stripe(screen, 0, 0, 1, 96, Ink);
        lower = Stripe(screen, 0, 0, 1, 96, Ink);
        upper.anchorMin = new Vector2(0,1);
        upper.anchorMax = upper.pivot = Vector2.one;
        lower.anchorMin = lower.pivot = Vector2.zero;
        lower.anchorMax = Vector2.right;
        upper.sizeDelta = lower.sizeDelta = new Vector2(0,96);
        BuildEdition();
        shutter = Stripe(screen,0,0,0,0,Color.black).GetComponent<Image>();
        shutter.rectTransform.anchorMin = Vector2.zero;
        shutter.rectTransform.anchorMax = Vector2.one;
    }

    static RectTransform Panel(string name, Transform parent, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(w,h);
        r.anchoredPosition = new Vector2(x,y);
        return r;
    }

    static RectTransform Stripe(Transform parent, float x, float y, float w, float h, Color color)
    {
        var r = Panel("Tinta",parent,x,y,w,h);
        var image = r.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return r;
    }

    static TMP_Text Label(Transform parent, float x, float y, float w, float h, TMP_FontAsset font, float size, Color color)
    {
        var label = Panel("Rótulo",parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 18;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }
}
