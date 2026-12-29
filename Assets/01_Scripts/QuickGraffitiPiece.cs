using UnityEngine;
using UnityEngine.Rendering;

[System.Serializable]
public sealed class QuickGraffitiEntry
{
    public string title;
    public Sprite sprite;
    public bool rotateArtwork;
    public Color sprayColor = Color.white;
    [Min(0.2f)] public float width = 1.8f;
    [Min(0.2f)] public float paintSeconds = 3.5f;
    // Lo que de verdad demora una pieza suelta: casi tres veces lo anotado en la libreta.
    public float Seconds => Mathf.Max(.2f, paintSeconds) * 2.72f;

    public Vector2 Size
    {
        get
        {
            if (sprite == null) return Vector2.one * width;
            float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            if (rotateArtwork) aspect = 1f / aspect;
            return new Vector2(width, width / aspect);
        }
    }
}

/// <summary>Una pieza en la pared que se pinta con una boquilla: la lata la recorre sola o el jugador la guía. Soltar pausa.</summary>
public sealed class QuickGraffitiPiece : MonoBehaviour
{
    Mesh mesh;
    MeshRenderer meshRenderer;
    MaterialPropertyBlock properties;
    QuickGraffitiEntry entry;
    // Pasadas de la lata, de arriba abajo, y los puntos por los que pasa la boquilla en cada una.
    public const int Rows = 5;
    const int Points = 26, MapWidth = 112;
    // Desde aquí un punto del mapa ya se ve cubierto.
    const byte Covered = 214;
    // Con esta carga el dibujo ya se ve pintado, y con esta parte del dibujo a la vista la pieza está lista: el resto lo cierra el último toque.
    const byte Seen = 118;
    const float Enough = .9f;
    const float DrySeconds = .9f, FinishSeconds = .35f, DripSeconds = 1.6f, DripRoom = .24f;
    // Dos valores por punto: cuánta pintura hay y qué tan fresca está.
    byte[] map;
    // Dónde hay dibujo: el aire alrededor de las letras no se pinta ni se cuenta.
    bool[] art;
    int mapHeight, next, artCells;
    Texture2D paint;
    readonly System.Collections.Generic.List<Texture2D> earlier = new();
    float handIdle = 1, finish, drip, room, mist;
    bool started, sample;
    // Dónde apunta la boquilla, de 0 a 1 sobre la pieza.
    public Vector2 Nozzle { get; private set; } = SweepUV(0);
    internal float Brush => Size.y / Rows * .95f;
    // Cuántas veces la pintura de una pieza suelta hay que gastar aquí.
    float coats = 1f;
    float Pace => (Rows * Size.x + Size.y) / (entry.Seconds * .95f * coats);
    internal int PaintOrder => meshRenderer != null ? meshRenderer.sortingOrder : 0;
    public float Progress { get; private set; }
    public bool IsComplete => Progress >= 1f;
    // Terminada, pero todavía secándose y chorreando.
    public bool Settling => IsComplete && enabled;
    public QuickGraffitiEntry Entry => entry;
    public Collider Surface { get; private set; }
    public float SizeMultiplier { get; private set; } = 1f;
    public Vector2 Size => entry.Size * SizeMultiplier;

    public void Initialize(QuickGraffitiEntry artwork, Material material, RaycastHit hit, bool preview = false, float sizeMultiplier = 1f, float coats = 1f)
    {
        this.coats = Mathf.Max(1f, coats);
        entry = artwork;
        sample = preview;
        SizeMultiplier = Mathf.Max(0.01f, sizeMultiplier);
        Surface = hit.collider;
        transform.SetPositionAndRotation(hit.point + hit.normal * (preview ? 0.024f : 0.018f),
            Quaternion.LookRotation(hit.normal, SurfaceUp(hit.normal)));
        if (!preview && hit.collider != null) transform.SetParent(hit.collider.transform, true);
        meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.sortingOrder = preview ? short.MaxValue : 0;
        mesh = new Mesh { name = "Quick graffiti surface quad" };
        // Bajo la pieza queda sitio para los chorreados, si ahí sigue habiendo pared.
        var below = hit.point - SurfaceUp(hit.normal) * (Size.y * .5f + DripRoom);
        if (!preview && hit.collider != null && hit.collider.Raycast(new Ray(below + hit.normal * .1f, -hit.normal), out _, .2f)) room = DripRoom;
        UpdateSizeGeometry();
        float under = -room / Size.y;
        mesh.uv = new[] { new Vector2(0f, under), new Vector2(1f, under), Vector2.one, Vector2.up };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        properties = new MaterialPropertyBlock();
        Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(entry.sprite);
        properties.SetVector("_UVRect", new Vector4(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
        properties.SetTexture("_MainTex", entry.sprite.texture);
        properties.SetFloat("_RotateArtwork", entry.rotateArtwork ? 1f : 0f);
        var ink = entry.sprayColor;
        ink.a = preview ? 0f : 1f;
        properties.SetColor("_Spray", ink);
        properties.SetTexture("_Before", Texture2D.blackTexture);
        properties.SetTexture("_Paint", preview ? Texture2D.whiteTexture : Texture2D.blackTexture);
        enabled = false;
        SetPresentation(preview ? 0.32f : 1f, Color.white);
    }

    public void SetPreviewSize(float multiplier)
    {
        multiplier = Mathf.Max(0.01f, multiplier);
        if (Mathf.Approximately(SizeMultiplier, multiplier)) return;
        SizeMultiplier = multiplier;
        UpdateSizeGeometry();
    }

    void UpdateSizeGeometry()
    {
        Vector2 size = Size * 0.5f;
        mesh.vertices = new[] { new Vector3(-size.x, -size.y - room, 0f), new Vector3(size.x, -size.y - room, 0f),
            new Vector3(size.x, size.y, 0f), new Vector3(-size.x, size.y, 0f) };
        mesh.RecalculateBounds();
    }

    public static Vector3 SurfaceUp(Vector3 normal)
    {
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
        return up.sqrMagnitude > 0.001f ? up.normalized : Vector3.forward;
    }

    // 'hand': metros que el jugador movió la lata, hacia su derecha y hacia arriba. Sin mano, la lata sigue sola por lo que falta.
    public void Advance(float seconds, Vector2 hand = default)
    {
        if (seconds <= 0f || IsComplete) return;
        PrepareLayer();
        mist = 1f;
        handIdle = hand.sqrMagnitude > .000001f ? 0f : handIdle + seconds;
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds * 90f));
        float step = seconds / steps;
        var size = Size;
        for (int i = 0; i < steps && next < Rows * Points; i++)
        {
            if (handIdle < .3f)
                // La pieza mira hacia afuera del muro: la derecha del jugador es su izquierda.
                Nozzle += new Vector2(-hand.x / size.x, hand.y / size.y) / steps;
            else
                Nozzle = Vector2.Scale(Vector2.MoveTowards(Vector2.Scale(Nozzle, size), Vector2.Scale(Route(next), size), Pace * step), new Vector2(1f / size.x, 1f / size.y));
            Nozzle = new Vector2(Mathf.Clamp01(Nozzle.x), Mathf.Clamp01(Nozzle.y));
            Spray(step);
            while (next < Rows * Points && IsCovered(Route(next))) next++;
        }
        int done = 0;
        for (int i = 0; i < art.Length; i++) if (art[i] && map[2 * i] >= Seen) done++;
        Progress = next >= Rows * Points ? 1f : Mathf.Min(1f, done / (Enough * artCells));
        // Fuera del juego no hay cuadros que animen el cierre.
        if (IsComplete && !Application.isPlaying) finish = drip = 1f;
        enabled = true;
        Upload();
    }

    static Vector2 Route(int point) => SweepUV(point / (float)(Rows * Points));

    int MapIndex(Vector2 uv) => 2 * (Mathf.Min(MapWidth - 1, (int)(uv.x * MapWidth)) + MapWidth * Mathf.Min(mapHeight - 1, (int)(uv.y * mapHeight)));
    bool IsCovered(Vector2 uv) => map[MapIndex(uv)] >= Covered;

    // Una boquilla redonda: carga al centro y se deshace hacia el borde.
    void Spray(float seconds)
    {
        var size = Size;
        float radius = Brush, load = 255f * 1.35f * Pace / radius * seconds;
        int x0 = Mathf.Max(0, (int)((Nozzle.x - radius / size.x) * MapWidth)), x1 = Mathf.Min(MapWidth - 1, (int)((Nozzle.x + radius / size.x) * MapWidth));
        int y0 = Mathf.Max(0, (int)((Nozzle.y - radius / size.y) * mapHeight)), y1 = Mathf.Min(mapHeight - 1, (int)((Nozzle.y + radius / size.y) * mapHeight));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = ((x + .5f) / MapWidth - Nozzle.x) * size.x, dy = ((y + .5f) / mapHeight - Nozzle.y) * size.y;
                float fall = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Sqrt(dx * dx + dy * dy) / radius - .12f) / .88f);
                if (fall <= 0f) continue;
                int i = 2 * (x + MapWidth * y);
                map[i] = (byte)Mathf.Min(255f, map[i] + load * fall + .5f);
                map[i + 1] = (byte)Mathf.Max(map[i + 1], 255f * fall);
            }
    }

    void PrepareLayer()
    {
        Transform surface = Surface != null ? Surface.transform : null;
        if (!started)
        {
            started = true;
            mapHeight = Mathf.Max(24, Mathf.RoundToInt(MapWidth * Size.y / Size.x));
            map = new byte[2 * MapWidth * mapHeight];
            FindArt();
            NewPaint();
            meshRenderer.sortingOrder = GraffitiSurfaceCanvas.BeginArtworkLayer(surface);
        }
        else if (GraffitiSurfaceCanvas.HasNewerFreePaint(surface, PaintOrder))
        {
            // Keep earlier passes below any paint placed while this piece was paused.
            Dry(1f);
            Upload();
            // La plantilla la lleva sólo la capa de más arriba.
            properties.SetFloat("_Guide", 0f);
            meshRenderer.SetPropertyBlock(properties);
            earlier.Add(paint);
            properties.SetTexture("_Before", paint);
            NewPaint();
            var layer = new GameObject("Continuación de pintura") { layer = gameObject.layer };
            layer.transform.SetParent(transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = meshRenderer.sharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = GraffitiSurfaceCanvas.BeginArtworkLayer(surface);
            meshRenderer = renderer;
        }
    }

    void FindArt()
    {
        const int side = 128;
        Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(entry.sprite);
        var target = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.ARGB32);
        var active = RenderTexture.active;
        Graphics.Blit(entry.sprite.texture, target, new Vector2(uv.z - uv.x, uv.w - uv.y), new Vector2(uv.x, uv.y));
        RenderTexture.active = target;
        var copy = new Texture2D(side, side, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, side, side), 0, 0);
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(target);
        var pixels = copy.GetPixels32();
        Discard(copy);
        art = new bool[MapWidth * mapHeight];
        artCells = 0;
        for (int y = 0; y < mapHeight; y++)
            for (int x = 0; x < MapWidth; x++)
            {
                // El mismo giro que hace el shader: la pieza mira hacia afuera del muro.
                var face = new Vector2(1f - (x + .5f) / MapWidth, (y + .5f) / mapHeight);
                if (entry.rotateArtwork) face = new Vector2(1f - face.y, face.x);
                if (pixels[(int)(face.x * side) + side * (int)(face.y * side)].a < 128) continue;
                art[x + MapWidth * y] = true;
                artCells++;
            }
        if (artCells > 0) return;
        System.Array.Fill(art, true);
        artCells = art.Length;
    }

    void NewPaint()
    {
        paint = new Texture2D(MapWidth, mapHeight, TextureFormat.RG16, false, true) { name = "Pasadas de la lata", wrapMode = TextureWrapMode.Clamp };
        properties.SetTexture("_Paint", paint);
    }

    // Devuelve si todavía queda pintura fresca.
    bool Dry(float amount)
    {
        bool wet = false;
        int less = Mathf.CeilToInt(255f * amount);
        for (int i = 1; i < map.Length; i += 2)
        {
            if (map[i] == 0) continue;
            map[i] = (byte)Mathf.Max(0, map[i] - less);
            wet |= map[i] > 0;
        }
        return wet;
    }

    void Upload()
    {
        paint.SetPixelData(map, 0);
        paint.Apply(false);
        // Al terminarse da un destello.
        SetPresentation(1f, Color.white * (1f + .6f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(drip * DripSeconds / .45f))));
    }

    // Seca, cierra los huecos al terminar y deja caer los chorreados. Después no gasta nada.
    void Update()
    {
        bool wet = Dry(Time.deltaTime / DrySeconds);
        mist = Mathf.MoveTowards(mist, 0f, Time.deltaTime / .22f);
        if (IsComplete)
        {
            finish = Mathf.MoveTowards(finish, 1f, Time.deltaTime / FinishSeconds);
            drip = Mathf.MoveTowards(drip, 1f, Time.deltaTime / DripSeconds);
        }
        Upload();
        if (wet || IsComplete && drip < 1f) return;
        enabled = false;
        if (!IsComplete) return;
        properties.SetTexture("_Paint", Texture2D.whiteTexture);
        SetPresentation(1f, Color.white);
        Discard(paint);
        map = null;
    }

    public void SetPreviewPose(RaycastHit hit, bool valid)
    {
        transform.SetPositionAndRotation(hit.point + hit.normal * 0.024f,
            Quaternion.LookRotation(hit.normal, SurfaceUp(hit.normal)));
        SetPresentation(valid ? 0.32f : 0.18f, valid ? Color.white : new Color(1f, 0.25f, 0.35f));
    }

    // El recorrido de la mano: pasadas de lado a lado, algo curvas.
    public static Vector2 SweepUV(float progress)
    {
        float pass = Mathf.Clamp(progress, 0f, 0.99999f) * Rows;
        int row = Mathf.FloorToInt(pass);
        float x = pass - row;
        if ((row & 1) != 0) x = 1f - x;
        return new Vector2(x, 1f - (row + 0.5f + 0.24f * Mathf.Sin(x * 6f + row * 1.9f)) / Rows);
    }

    public Vector3 SweepWorldPoint()
    {
        return transform.TransformPoint(new Vector3((Nozzle.x - 0.5f) * Size.x, (Nozzle.y - 0.5f) * Size.y, 0f));
    }

    void SetPresentation(float opacity, Color tint)
    {
        properties.SetVector("_Size", Size);
        // La nube donde pega el chorro, que se deshace apenas se suelta la válvula.
        properties.SetVector("_Nozzle", new Vector4((1f - Nozzle.x) * Size.x, Nozzle.y * Size.y, Brush * 1.25f, mist));
        properties.SetFloat("_Finish", finish);
        properties.SetFloat("_Drip", drip);
        // Mientras falte pintura se ve calcado lo que viene.
        properties.SetFloat("_Guide", sample ? 0f : 1f - finish);
        properties.SetFloat("_Opacity", opacity);
        properties.SetColor("_Tint", tint);
        meshRenderer.SetPropertyBlock(properties);
    }

    static void Discard(Object thing)
    {
        if (thing == null) return;
        if (Application.isPlaying) Destroy(thing); else DestroyImmediate(thing);
    }

    void OnDestroy()
    {
        Discard(mesh);
        Discard(paint);
        foreach (var layer in earlier) Discard(layer);
    }
}
