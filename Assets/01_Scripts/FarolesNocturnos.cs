using System.Collections.Generic;
using UnityEngine;

// Los postes de la ciudad: luz real cerca de la cámara y un halo barato para todos.
[DisallowMultipleComponent, DefaultExecutionOrder(400)]
public sealed class FarolesNocturnos : MonoBehaviour
{
    [SerializeField] Light[] faroles;
    [Tooltip("Metros a los que un farol queda apagado. Se desvanece en el último cuarto. Forward+ admite 256 luces visibles.")]
    [SerializeField, Min(20)] float alcance = 160;
    [SerializeField, Range(0, 6)] float halo = 2.4f;
    internal float Alcance { get => alcance; set => alcance = value; }

    float[] power;
    Camera view;
    Mesh glow;
    Material glass;
    GameObject lenses;

    void OnEnable()
    {
        power = new float[faroles.Length];
        var bulbs = new List<(Vector3, Color, float)>();
        for (int i = 0; i < faroles.Length; i++)
        {
            if (!faroles[i]) continue;
            power[i] = faroles[i].intensity;
            bulbs.Add((faroles[i].transform.position, faroles[i].color, halo));
        }
        var shader = Resources.Load<Shader>("UI/ObraGlow");
        if (!shader || halo <= 0 || bulbs.Count == 0) return;
        glow = ObraMission.GlowMesh(transform, bulbs, .8f);
        glass = new Material(shader);
        lenses = new GameObject("Halos de los faroles", typeof(MeshFilter), typeof(MeshRenderer));
        lenses.transform.SetParent(transform, false);
        lenses.GetComponent<MeshFilter>().sharedMesh = glow;
        var renderer = lenses.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = glass;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void LateUpdate()
    {
        if (!view) view = Camera.main;
        if (!view) return;
        Vector3 eye = view.transform.position;
        for (int i = 0; i < faroles.Length; i++)
        {
            var farol = faroles[i];
            if (!farol) continue;
            float level = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(alcance * .75f, alcance, Vector3.Distance(eye, farol.transform.position)));
            if (farol.enabled != level > 0) farol.enabled = level > 0;
            farol.intensity = power[i] * level;
        }
    }

    void OnDisable()
    {
        for (int i = 0; i < faroles.Length; i++)
            if (faroles[i]) { faroles[i].enabled = true; faroles[i].intensity = power[i]; }
        if (lenses) Destroy(lenses);
        if (glow) Destroy(glow);
        if (glass) Destroy(glass);
    }
}
