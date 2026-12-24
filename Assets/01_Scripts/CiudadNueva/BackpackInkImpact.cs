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
    readonly GameObject mural;
    readonly Material wall;
    readonly Vector3 middle;
    readonly float end;
    bool wasPaused;

    // Centro en medias alturas de pantalla: ahí se sostiene lo recogido.
    internal static readonly Vector2 Focus = new(0, -.29f);

    internal BackpackInkImpact(Transform bag, float height, Vector3 towardPlayer, AudioClip sound, bool reduced,
        BackpackItem item = BackpackItem.Aerosol, float end = 2)
    {
        this.end = end;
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
        wall = MakeMural(item, end, reduced, bag.gameObject.layer, out mural);
        var box = new Bounds(bag.position, Vector3.zero);
        foreach (var part in bag.GetComponentsInChildren<MeshRenderer>()) box.Encapsulate(part.bounds);
        middle = bag.InverseTransformPoint(box.center);
        foreach (var part in bag.GetComponentsInChildren<MeshRenderer>())
        {
            if (!part.enabled) continue;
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
                    ink.SetFloat("_Clear", item == BackpackItem.Aerosol ? 99f : 1.2f);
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

    // Un solo plano para toda la pantalla, del color de cada útil y con manchas distintas.
    static Material MakeMural(BackpackItem item, float end, bool reduced, int layer, out GameObject obj)
    {
        obj = null;
        var shader = Resources.Load<Shader>("Graffiti/PickupMural");
        if (!shader || !shader.isSupported) return null;
        var material = new Material(shader);
        material.SetFloat("_End", end);
        material.SetFloat("_Reduced", reduced ? 1f : 0f);
        material.SetColor("_A", ObraFicha.Tone(item));
        material.SetFloat("_Tool", item == BackpackItem.Plumon ? 1f : item == BackpackItem.Rodillo ? 2f : 0f);
        var mesh = new Mesh
        {
            name = "Mural de recogida",
            vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
            bounds = new Bounds(Vector3.zero, Vector3.one * 100000f)
        };
        obj = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        obj.layer = layer;
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return material;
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
        if (wall)
        {
            wall.SetFloat(Beat, time);
            if (time > end && mural.activeSelf) mural.SetActive(false);
        }
        var frame = localToInk * bag.worldToLocalMatrix;
        Vector4 centre = bag.TransformPoint(middle);
        centre.w = .03f;
        foreach (var ink in inks.Values)
        {
            ink.SetMatrix(InkSpace, frame);
            ink.SetFloat(Beat, time);
            ink.SetVector("_Centre", centre);
        }
    }

    internal void Release()
    {
        foreach (var pair in originals)
            if (pair.Key) pair.Key.sharedMaterials = pair.Value;
        foreach (var ink in inks.Values) Object.Destroy(ink);
        if (mural)
        {
            Object.Destroy(mural.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(mural);
        }
        if (wall) Object.Destroy(wall);
        if (spray) Object.Destroy(spray);
    }
}
