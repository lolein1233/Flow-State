using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[DefaultExecutionOrder(250)]
public sealed class GraffitiSurfaceCanvas : MonoBehaviour
{
    static int nextPaintOrder = 24;
    public const int MaxCanvasesPerSurface = 8;
    public const int MaxCanvasesTotal = 64;
    static readonly Dictionary<int, GraffitiSurfaceCanvas> activeCanvases = new Dictionary<int, GraffitiSurfaceCanvas>();
    static readonly HashSet<GraffitiSurfaceCanvas> liveCanvases = new HashSet<GraffitiSurfaceCanvas>();

    [Min(1)]
    public int maxStampCount = 4096;

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<Color32> colors = new List<Color32>();
    readonly List<Vector4> profiles = new List<Vector4>();
    readonly List<Vector4> spraySettings = new List<Vector4>();
    readonly List<int> triangles = new List<int>();

    Mesh mesh;
    MeshRenderer meshRenderer;
    bool meshDirty;
    int stampCount;

    int PaintOrder => meshRenderer.sortingOrder;

    public bool IsFull => stampCount >= Mathf.Max(1, maxStampCount);
    // The optional centre identifies a direct spray hit. Runoff is visual paint too,
    // but must not earn additional coverage for holding the nozzle still.
    public static event System.Action<GraffitiSurfaceCanvas, Vector3?> StampApplied;

    public struct Stamp
    {
        public Vector3 bottomLeft, bottomRight, topRight, topLeft;
        public Color32 color;
        public Vector4 profile, spray;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuntimeCache()
    {
        activeCanvases.Clear();
        liveCanvases.Clear();
        StampApplied = null;
        nextPaintOrder = 24;
    }

    internal static bool HasNewerFreePaint(Transform surface, int order) =>
        surface != null && activeCanvases.TryGetValue(surface.GetInstanceID(), out var canvas) &&
        canvas != null && canvas.stampCount > 0 && canvas.PaintOrder > order;

    internal static int BeginArtworkLayer(Transform surface)
    {
        if (surface != null) activeCanvases.Remove(surface.GetInstanceID());
        return nextPaintOrder++;
    }

    public static GraffitiSurfaceCanvas GetOrCreate(Transform surface, Material material)
    {
        if (surface == null)
            return null;

        int surfaceId = surface.GetInstanceID();
        if (activeCanvases.TryGetValue(surfaceId, out GraffitiSurfaceCanvas cached) &&
            cached != null && cached.transform.parent == surface && !cached.IsFull)
        {
            cached.SetMaterial(material);
            return cached;
        }

        GraffitiSurfaceCanvas[] canvases = surface.GetComponentsInChildren<GraffitiSurfaceCanvas>(true);
        GraffitiSurfaceCanvas available = null;
        GraffitiSurfaceCanvas empty = null;
        int canvasCount = 0;
        int lastArtworkOrder = 0;
        foreach (Transform child in surface)
            if (child.TryGetComponent(out QuickGraffitiPiece piece))
                lastArtworkOrder = Mathf.Max(lastArtworkOrder, piece.PaintOrder);

        foreach (GraffitiSurfaceCanvas canvas in canvases)
        {
            if (canvas == null || canvas.transform.parent != surface)
                continue;

            canvasCount++;
            canvas.SetMaterial(material);
            if (canvas.stampCount == 0) empty = canvas;
            if (!canvas.IsFull && canvas.PaintOrder > lastArtworkOrder &&
                (available == null || canvas.PaintOrder > available.PaintOrder))
                available = canvas;
        }

        if (available != null)
        {
            activeCanvases[surfaceId] = available;
            return available;
        }

        if (empty != null)
        {
            empty.meshRenderer.sortingOrder = nextPaintOrder++;
            activeCanvases[surfaceId] = empty;
            return empty;
        }

        if (canvasCount >= MaxCanvasesPerSurface || liveCanvases.Count >= MaxCanvasesTotal)
            return null; // Never erase old work or allocate unbounded mesh chunks.

        GraffitiSurfaceCanvas created = CreateCanvas(surface, material, canvasCount);
        activeCanvases[surfaceId] = created;
        return created;
    }

    static GraffitiSurfaceCanvas CreateCanvas(Transform surface, Material material, int canvasIndex)
    {
        string canvasName = canvasIndex == 0
            ? "__Graffiti Surface Canvas"
            : $"__Graffiti Surface Canvas {canvasIndex + 1}";
        GameObject canvasObject = new GameObject(canvasName);
        canvasObject.layer = surface.gameObject.layer;
        canvasObject.transform.SetParent(surface, false);
        canvasObject.transform.localPosition = Vector3.zero;
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one;

        GraffitiSurfaceCanvas canvas = canvasObject.AddComponent<GraffitiSurfaceCanvas>();
        canvas.Initialize();
        canvas.SetMaterial(material);
        return canvas;
    }

    void Awake()
    {
        liveCanvases.Add(this);
        Initialize();
    }

    void Initialize()
    {
        if (mesh != null) return;

        if (mesh == null)
        {
            mesh = new Mesh
            {
                name = "Runtime Graffiti Surface Mesh",
                indexFormat = IndexFormat.UInt32
            };
            mesh.MarkDynamic();

            MeshFilter filter = GetComponent<MeshFilter>();
            if (filter == null)
                filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
        }

        if (meshRenderer == null)
        {
            meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null)
                meshRenderer = gameObject.AddComponent<MeshRenderer>();

            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.allowOcclusionWhenDynamic = false;
        }

        meshRenderer.sortingOrder = nextPaintOrder++;
    }

    public void SetMaterial(Material material)
    {
        if (material != null && meshRenderer != null && meshRenderer.sharedMaterial != material)
            meshRenderer.sharedMaterial = material;
    }

    public bool AddStamp(
        Vector3 worldPoint,
        Vector3 worldNormal,
        Vector3 worldTangent,
        float width,
        float height,
        Color color,
        Vector4 profile,
        Vector4 spray,
        Vector3? directHit = null)
    {
        if (IsFull || width <= 0f || height <= 0f)
            return false;

        Vector3 normal = worldNormal.normalized;
        Vector3 tangent = Vector3.ProjectOnPlane(worldTangent, normal).normalized;
        if (tangent.sqrMagnitude < 0.0001f)
            tangent = Vector3.Cross(normal, Vector3.up).normalized;
        if (tangent.sqrMagnitude < 0.0001f)
            tangent = Vector3.Cross(normal, Vector3.forward).normalized;

        Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
        Vector3 halfTangent = tangent * (width * 0.5f);
        Vector3 halfBitangent = bitangent * (height * 0.5f);

        AppendLocalStamp(new Stamp {
            bottomLeft = transform.InverseTransformPoint(worldPoint - halfTangent - halfBitangent),
            bottomRight = transform.InverseTransformPoint(worldPoint + halfTangent - halfBitangent),
            topRight = transform.InverseTransformPoint(worldPoint + halfTangent + halfBitangent),
            topLeft = transform.InverseTransformPoint(worldPoint - halfTangent + halfBitangent),
            color = color, profile = profile, spray = spray
        });
        StampApplied?.Invoke(this, directHit);
        return true;
    }

    internal Stamp GetLocalStamp(int index)
    {
        int vertex = 4 * index;
        return new Stamp {
            bottomLeft = vertices[vertex], bottomRight = vertices[vertex + 1],
            topRight = vertices[vertex + 2], topLeft = vertices[vertex + 3],
            color = colors[vertex], profile = profiles[vertex], spray = spraySettings[vertex]
        };
    }

    // Replay restores exact mesh data without generating another gameplay event.
    internal void AppendLocalStamp(Stamp stamp)
    {
        int startVertex = vertices.Count;
        vertices.Add(stamp.bottomLeft);
        vertices.Add(stamp.bottomRight);
        vertices.Add(stamp.topRight);
        vertices.Add(stamp.topLeft);

        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(0f, 1f));

        for (int i = 0; i < 4; i++)
        {
            colors.Add(stamp.color);
            profiles.Add(stamp.profile);
            spraySettings.Add(stamp.spray);
        }

        triangles.Add(startVertex);
        triangles.Add(startVertex + 1);
        triangles.Add(startVertex + 2);
        triangles.Add(startVertex);
        triangles.Add(startVertex + 2);
        triangles.Add(startVertex + 3);

        stampCount++;
        meshDirty = true;
    }

    internal void ClearStamps()
    {
        vertices.Clear();
        uvs.Clear();
        colors.Clear();
        profiles.Clear();
        spraySettings.Clear();
        triangles.Clear();
        stampCount = 0;
        meshDirty = true;
    }

    void LateUpdate()
    {
        if (!meshDirty || mesh == null)
            return;

        mesh.Clear(false);
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetUVs(1, profiles);
        mesh.SetUVs(2, spraySettings);
        mesh.SetTriangles(triangles, 0, true);
        mesh.RecalculateBounds();
        meshDirty = false;
    }

    public int GetStampCount()
    {
        return stampCount;
    }

    void OnDestroy()
    {
        liveCanvases.Remove(this);
        Transform surface = transform.parent;
        if (surface != null &&
            activeCanvases.TryGetValue(surface.GetInstanceID(), out GraffitiSurfaceCanvas cached) &&
            cached == this)
        {
            activeCanvases.Remove(surface.GetInstanceID());
        }

        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
