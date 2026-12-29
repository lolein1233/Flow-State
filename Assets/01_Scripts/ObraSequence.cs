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
    readonly TMP_FontAsset voice;
    readonly float motion;
    RectTransform screen, upper, lower, poster;
    Image shutter;
    Material mural, originalNotice;
    RawImage billboardImage;
    public Reparto Cast { get; set; }
    bool official, couldMove, couldPaint, secondShot;
    Vector3 initialPosition, focus, wall, normal;
    readonly Vector3 site;
    Quaternion initialRotation;
    float initialFov, time, framing;
    public bool Playing { get; private set; }
    // El cartel gira dos veces: primero aparece la pieza, después la misma foto con la orden encima. Y una tercera para volver a la campaña.
    const float ReturnStart = 5.12f, FlipSeconds = 1.48f, OrderStart = 1.05f, OrderSeconds = 2.85f;
    const float CampaignCut = ReturnStart + FlipSeconds + .9f, SweepDuration = 5.2f;
    public bool ShowSweep => ending==0 && official && secondShot;
    // El diario ya tapó la pantalla: al irse queda el juego.
    public bool PaperLeaves => Playing && ending==0 && !official && secondShot;
    public bool WitnessingArrest => Playing && ending==5;
    public bool Spotting => Playing && ending==7 && time>Spotted;
    public float SweepTime => Ease((time-CampaignCut)/SweepDuration);

    public ObraSequence(FPSController player, Camera camera, TMP_FontAsset voice,
        Transform notice, Vector3 site)
    {
        this.player = player;
        this.camera = camera;
        this.voice = voice;
        this.notice = notice;
        this.site = site;
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion", 1f));
        BindNotice();
    }

    public void Begin(bool broadcast, Bounds art, Collider billboard)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        shutter.color = Color.black;
        official = broadcast;
        secondShot = false;
        pieza = art;
        if (broadcast && !negative) art = billboard.bounds;
        focus = art.center;
        wall = billboard.bounds.center;
        normal = billboard.transform.forward;
        float width = new Vector2(art.size.x,art.size.z).magnitude;
        framing = Mathf.Clamp(Mathf.Max(art.size.y * 2.35f, width * 1.3f), 4f, 18f);
        Shoot(art);
        if (broadcast)
        {
            billboardImage.texture=negative;
            PresentNotice(0);
        }
        LockShot();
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
        if (PauseMenuController.GameplayInputBlocked) return false;
        time += Time.deltaTime;
        float cut = official ? CampaignCut : PaperCut;
        float duration = ending==1 ? CrewSeconds : ending==3 ? MarkSeconds : ending==4 ? siteSeconds : ending==5 ? ArrestSeconds : ending==6 ? InviteSeconds + CardSeconds : ending==7 ? MeetSeconds : ending==8 ? ChaseSeconds : official ? CampaignCut + SweepDuration : PaperGone;
        bool skip = time > .5f && Input.GetKeyDown(KeyCode.Space);
        // Saltarse la invitación no se salta la frase que cierra.
        if (skip && ending==6 && time < InviteSeconds) { time = InviteSeconds; skip = false; }
        if (time >= duration || skip)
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
        float cover = PaperLeaves ? 1 : Mathf.Min(time,duration-time);
        shutter.color = new Color(0,0,0,ending==6 ? InviteBlack() : ending>=3 ? 0 : 1-Ease((cover-.08f)/.26f));
        // Con la frase que cierra, la pantalla se abre entera.
        float bars = Mathf.Min(Ease(time / .3f), Ease(((ending==6 ? InviteSeconds : duration) - time) / .35f));
        upper.anchoredPosition = Vector2.up * (1 - bars) * 96;
        lower.anchoredPosition = Vector2.down * (1 - bars) * 96;
        // El encuentro y la persecución empiezan y terminan en vistas distintas: manejan la cámara de punta a punta.
        if (cover < .08f && ending<7)
        {
            camera.transform.SetPositionAndRotation(initialPosition, initialRotation);
            camera.fieldOfView = initialFov;
        }
        else if (ending!=0) EndingShot();
        else if (official) Broadcast(u);
        else
        {
            // Detrás del diario ya está la vista del jugador.
            if (next)
            {
                camera.transform.SetPositionAndRotation(initialPosition, initialRotation);
                camera.fieldOfView = initialFov;
            }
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

    // The public notice is already on the wall when the player arrives.
    void Broadcast(float u)
    {
        if (!secondShot)
        {
            float printPass = Mathf.Clamp01((time-OrderStart)/OrderSeconds);
            float back = Mathf.Clamp01((time-ReturnStart)/FlipSeconds);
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
        orbs?.Dispose();
        DisposeCard();
        DisposeBlock();
        if (screen) Object.Destroy(screen.gameObject);
        if (billboardImage)
        {
            billboardImage.material = originalNotice;
            if (billboardImage.texture == negative) billboardImage.texture = null;
        }
        if (mural) Object.Destroy(mural);
        if (portrait) Object.Destroy(portrait);
        ReleasePrint();
    }

    // El texto de lo que se dice, abajo, sobre la franja negra.
    void Subtitle()
    {
        dialogue = Label(screen,0,-486,1700,76,voice,31,Color.white);
        dialogue.outlineWidth = .2f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";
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
