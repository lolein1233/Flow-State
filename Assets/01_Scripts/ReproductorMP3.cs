using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// El reproductor que se saca con la M: la carcasa con su cruceta que se hunde y la pantalla que pinta la canción que está sonando.
public sealed class ReproductorMP3 : MonoBehaviour
{
    [Serializable]
    public sealed class Cancion
    {
        public string titulo;
        public AudioClip clip;
        [Tooltip("Pintura, borde y brillo de su pantalla.")]
        public Color pintura = Color.white, borde = Color.black, brillo = Color.white;
    }

    public Cancion[] canciones;
    [SerializeField] Transform cruceta;
    [SerializeField] RectTransform pantalla;
    [Tooltip("La letra gruesa de los títulos y la escrita a mano: las del cartel de misión.")]
    [SerializeField] TMP_FontAsset titleFont, textFont;

    // Barras de onda por segundo de canción, y cuántas se ven a la vez.
    const int Rate = 6, Shown = 44, Before = 21;
    static readonly int Barras = Shader.PropertyToID("_Barras"), Song = Shader.PropertyToID("_Song"), State = Shader.PropertyToID("_State"),
        Paint = Shader.PropertyToID("_Paint"), Dark = Shader.PropertyToID("_Dark"), Light = Shader.PropertyToID("_Light");
    static readonly Color32 Ink = new(22,12,32,255), Pink = new(244,46,112,255), Bone = new(246,236,210,255);

    readonly float[] bars = new float[Shown], heard = new float[256];
    float[][] waves;
    float[] loudest, chunk;
    Material screen;
    readonly System.Collections.Generic.List<Material> papers = new();
    RectTransform band, edge;
    TMP_Text title, elapsed, total;
    LetraViva titleLetters, stateLetters, keyLetters;
    LetraViva.Regla titleRule, stateRule, keyRule;
    Quaternion padRest;
    Vector3 padHome;
    Vector2 pressed;
    float clock, opened, changed = 9, pressAge = 9, live = 1, beat, motion;
    int shown = -1, second = -1;

    public float Beat => beat;

    void Awake()
    {
        motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1));
        padRest = cruceta.localRotation;
        padHome = cruceta.localPosition;
        waves = new float[canciones.Length][];
        loudest = new float[canciones.Length];
        screen = new Material(Resources.Load<Shader>("Reproductor/ReproductorPantalla"));
        var wall = BackpackPresentation.Rect("Onda",pantalla,Vector2.zero,pantalla.sizeDelta).gameObject.AddComponent<RawImage>();
        wall.raycastTarget = false;
        wall.material = screen;

        var state = Scrap("Estado",new(-170,258),new(190,46),3,Bone,3);
        stateLetters = Letters(state,textFont,"",new(180,44),30);
        edge = Scrap("Canto del título",new(-254,186),new(400,74),-1.6f,Pink,9);
        band = Scrap("Tira del título",new(-256,192),new(400,70),-.8f,Ink,11);
        band.pivot = edge.pivot = new(0,.5f);
        titleLetters = Letters(band,titleFont,"",new(500,70),45);
        title = band.GetComponentInChildren<TMP_Text>();
        elapsed = BackpackPresentation.Text("Va",pantalla,textFont,"",new(-198,-190),new(100,40),32,Bone);
        total = BackpackPresentation.Text("Dura",pantalla,textFont,"",new(198,-190),new(100,40),32,Bone);
        total.alignment = TextAlignmentOptions.MidlineRight;
        keyLetters = Letters(Scrap("Teclas",new(0,-254),new(520,54),-1.2f,Bone,5),textFont,"",new(510,50),29);
        titleRule = (i,_) => LetraViva.Titular(i,changed < opened ? changed-.3f : opened-.25f,clock,Mathf.Max(0,changed-.5f),motion,default);
        stateRule = (i,since) => LetraViva.Manuscrita(i,Mathf.Min(since,opened-.2f),clock,motion);
        keyRule = (i,_) => LetraViva.Tecla(i,opened-.4f,clock,motion,keyLetters.Text);
        // Va pegado a la cámara: la pantalla se dibuja encima de la carcasa, que ya tapa al mundo.
        foreach (var piece in pantalla.GetComponentsInChildren<Graphic>(true))
        {
            var ink = piece is TMP_Text text ? text.fontMaterial : piece.material;
            ink.SetFloat("unity_GUIZTestMode",(float)UnityEngine.Rendering.CompareFunction.Always);
            if (piece is TMP_Text) papers.Add(ink);
        }
    }

    RectTransform Scrap(string name, Vector2 at, Vector2 size, float tilt, Color tone, float seed)
    {
        var piece = BackpackPresentation.Paper(name,pantalla,at,size,tilt,tone,seed,out var stock);
        if (stock) papers.Add(stock);
        return piece;
    }

    static LetraViva Letters(RectTransform paper, TMP_FontAsset font, string value, Vector2 size, float points)
    {
        var text = BackpackPresentation.Text("Texto",paper,font,value,new(0,-1),size,points,Ink);
        text.alignment = TextAlignmentOptions.Center;
        return new LetraViva(text);
    }

    public void Open()
    {
        opened = 0;
        shown = second = -1;
        stateLetters.Write("");
        keyLetters.Write("[FLECHAS] canción y volumen   [P] pausa");
    }

    // Hunde la cruceta hacia ese lado; sin lado, el botón del medio.
    public void Press(Vector2 side)
    {
        pressed = side;
        pressAge = 0;
    }

    public void Tick(AudioSource source, int song, float volume, float dt)
    {
        clock += dt;
        opened += dt;
        changed += dt;
        pressAge += dt;
        bool playing = source && source.isPlaying;
        if (song != shown)
        {
            changed = shown < 0 ? 9 : 0;
            shown = song;
            var track = canciones[song];
            screen.SetColor(Paint,track.pintura);
            screen.SetColor(Dark,track.borde);
            screen.SetColor(Light,track.brillo);
            titleLetters.Write(track.titulo);
            float wide = title.textBounds.size.x+48;
            Stretch(band,wide,70);
            Stretch(edge,wide+4,74);
            total.text = Clock(track.clip ? track.clip.length : 0);
            second = -1;
        }
        stateLetters.Write(playing ? "Suena ahora" : "En pausa");
        titleLetters.Move(titleRule,dt);
        stateLetters.Move(stateRule,dt);
        keyLetters.Move(keyRule,dt);

        live = Mathf.MoveTowards(live,playing ? 1 : 0,dt*3.5f);
        Listen(source,playing,dt);
        float time = source && source.clip ? source.timeSamples/(float)source.clip.frequency : 0, bar = time*Rate;
        if ((int)time != second)
        {
            second = (int)time;
            elapsed.text = Clock(time);
        }
        Wave(source ? source.clip : null,song,(int)bar,dt);
        screen.SetFloatArray(Barras,bars);
        screen.SetVector(Song,new(source && source.clip ? time/source.clip.length : 0,bar-(int)bar,(int)bar-Before,motion*beat));
        screen.SetVector(State,new(clock*motion,live,volume,motion > 0 ? changed : 9));

        float sink = Mathf.Clamp01(1-pressAge/.22f);
        sink *= sink;
        cruceta.localRotation = padRest*Quaternion.Euler(-pressed.y*9*sink,-pressed.x*9*sink,0);
        cruceta.localPosition = padHome-new Vector3(0,0,(pressed == Vector2.zero ? .035f : .012f)*sink);
    }

    // El golpe sale de lo que de verdad se oye, sin importar el volumen.
    void Listen(AudioSource source, bool playing, float dt)
    {
        float peak = 0;
        if (playing && source.volume > .001f)
        {
            source.GetOutputData(heard,0);
            foreach (float s in heard) peak = Mathf.Max(peak,Mathf.Abs(s));
            peak = Mathf.Clamp01(peak/source.volume);
            peak *= peak;
        }
        beat = peak > beat ? Mathf.Lerp(beat,peak,1-Mathf.Exp(-30*dt)) : Mathf.MoveTowards(beat,peak,dt*2.6f);
    }

    // La forma real de la canción alrededor de donde va. Cada barra se mide una vez, unas pocas por cuadro.
    void Wave(AudioClip clip, int song, int bar, float dt)
    {
        int budget = 6;
        for (int k = 0; k < Shown; k++)
        {
            float level = 0;
            if (clip && clip.loadState == AudioDataLoadState.Loaded)
            {
                var wave = waves[song] ??= Empty(Mathf.Max(1,Mathf.FloorToInt(clip.length*Rate)));
                int at = ((bar-Before+k)%wave.Length+wave.Length)%wave.Length;
                if (wave[at] < 0 && budget-- > 0)
                {
                    wave[at] = Measure(clip,at);
                    loudest[song] = Mathf.Max(loudest[song],wave[at]);
                }
                level = Mathf.Pow(Mathf.Max(0,wave[at])/Mathf.Max(.02f,loudest[song]),1.7f);
            }
            bars[k] = level*Mathf.Lerp(.12f,1,live);
        }
    }

    static float[] Empty(int length)
    {
        var wave = new float[length];
        Array.Fill(wave,-1);
        return wave;
    }

    float Measure(AudioClip clip, int bar)
    {
        int frames = clip.frequency/Rate, size = frames*clip.channels;
        if (chunk == null || chunk.Length != size) chunk = new float[size];
        int from = bar*frames;
        if (from+frames > clip.samples || !clip.GetData(chunk,from)) return 0;
        float sum = 0;
        int count = 0;
        for (int i = 0; i < size; i += 7, count++) sum += chunk[i]*chunk[i];
        return Mathf.Sqrt(sum/count);
    }

    static string Clock(float seconds) => $"{(int)seconds/60}:{(int)seconds%60:00}";

    static void Stretch(RectTransform piece, float width, float height)
    {
        BackpackPresentation.Stretch(piece,width,height);
        var text = piece.GetComponentInChildren<TMP_Text>();
        if (text) text.rectTransform.anchoredPosition = new(0,-1);
    }

    void OnDestroy()
    {
        if (screen) Destroy(screen);
        foreach (var stock in papers) if (stock) Destroy(stock);
    }
}
