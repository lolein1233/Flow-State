using System.Collections.Generic;
using UnityEngine;

// Only the meshes in the pickup participate. Keep every submesh's original
// material so the inventory, other props and the equipped card remain untouched.
internal sealed class BackpackInkImpact
{
    static readonly int Beat = Shader.PropertyToID("_Beat");
    static readonly int InkSpace = Shader.PropertyToID("_InkSpace");
    readonly Dictionary<MeshRenderer, Material[]> originals = new();
    readonly Dictionary<Material, Material> inks = new();
    readonly Transform bag;
    readonly Matrix4x4 localToInk;
    readonly AudioSource spray;
    readonly MeshFilter strokes;
    readonly Material paint;
    bool wasPaused;

    internal BackpackInkImpact(Transform bag, float height, Vector3 towardPlayer, AudioClip sound, bool reduced)
    {
        this.bag = bag;
        if (sound)
        {
            spray = bag.gameObject.AddComponent<AudioSource>();
            spray.playOnAwake = false;
            spray.clip = sound;
            spray.volume = .52f;
            spray.Play();
        }

        var shader = Resources.Load<Shader>("Graffiti/BackpackImpact");
        if (!shader || !shader.isSupported) return;
        // Common paint coordinates stay attached to the swinging bag, including
        // when the FBX uses a different up axis or import scale from its contents.
        localToInk = Matrix4x4.TRS(bag.position, Quaternion.LookRotation(-towardPlayer),
            Vector3.one * height).inverse * bag.localToWorldMatrix;
        var strokeShader = Resources.Load<Shader>("Graffiti/BackpackStrokes");
        if (strokeShader && strokeShader.isSupported)
        {
            paint = new Material(strokeShader);
            paint.SetFloat("_Reduced", reduced ? 1f : 0f);
            strokes = MakeStrokes(bag, height, towardPlayer, paint);
        }
        foreach (var part in bag.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.enabled || part.sharedMaterial == paint) continue;
            var slots = part.sharedMaterials;
            originals.Add(part, (Material[])slots.Clone());
            for (int i = 0; i < slots.Length; i++)
            {
                var source = slots[i];
                if (!source) continue;
                if (!inks.TryGetValue(source, out var ink))
                {
                    ink = new Material(shader);
                    ink.SetFloat("_Reduced", reduced ? 1f : 0f);
                    if (source.HasProperty("_BaseMap")) ink.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                    ink.SetColor("_Dye", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") :
                        source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
                    inks.Add(source, ink);
                }
                slots[i] = ink;
            }
            part.sharedMaterials = slots;
        }
    }

    // Individual ribbons splay in depth around the model. Their roots and tips
    // travel independently in the vertex shader, with no camera-facing canvas.
    static MeshFilter MakeStrokes(Transform bag, float height, Vector3 towardPlayer, Material paint)
    {
        const int count = 26;
        var positions = new Vector3[count * 4];
        var uv = new Vector2[count * 4];
        var indices = new int[count * 6];
        for (int i = 0; i < count; i++)
        {
            float angle = (i + .24f * Mathf.Sin(i * 7.6f)) * (2f * Mathf.PI / count);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), .22f * Mathf.Sin(5f * i));
            int start = i * 4;
            for (int j = 0; j < 4; j++)
            {
                positions[start + j] = direction;
                uv[start + j] = new Vector2(j / 2, j % 2 * 2 - 1);
            }
            int k = i * 6;
            indices[k] = start;
            indices[k + 1] = indices[k + 3] = start + 1;
            indices[k + 2] = indices[k + 4] = start + 2;
            indices[k + 5] = start + 3;
        }
        var mesh = new Mesh { name = "Trazos de impacto", vertices = positions, uv = uv, triangles = indices };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);
        var obj = new GameObject("Trazos de pintura", typeof(MeshFilter), typeof(MeshRenderer));
        obj.layer = bag.gameObject.layer;
        obj.transform.SetPositionAndRotation(bag.position + Vector3.up * (.60f * height), Quaternion.LookRotation(-towardPlayer));
        obj.transform.localScale = Vector3.one * height;
        obj.transform.SetParent(bag, true);
        var filter = obj.GetComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return filter;
    }

    internal void Present(float time, bool paused)
    {
        if (spray && paused != wasPaused)
        {
            if (paused) spray.Pause();
            else spray.UnPause();
            wasPaused = paused;
        }
        if (paused) return;
        if (paint)
        {
            paint.SetFloat(Beat, time);
            if (time > 1f && strokes.gameObject.activeSelf) strokes.gameObject.SetActive(false);
        }
        var frame = localToInk * bag.worldToLocalMatrix;
        foreach (var ink in inks.Values)
        {
            ink.SetMatrix(InkSpace, frame);
            ink.SetFloat(Beat, time);
        }
    }

    internal void Release()
    {
        foreach (var pair in originals)
            if (pair.Key) pair.Key.sharedMaterials = pair.Value;
        foreach (var ink in inks.Values) Object.Destroy(ink);
        if (strokes)
        {
            Object.Destroy(strokes.sharedMesh);
            Object.Destroy(strokes.gameObject);
        }
        if (paint) Object.Destroy(paint);
        if (spray) Object.Destroy(spray);
    }
}
