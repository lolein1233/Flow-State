using System.Collections.Generic;
using UnityEngine;

// Los semáforos alternan verde, amarillo y rojo. Los dos ejes de la calle van cruzados: uno avanza mientras el otro espera.
[DisallowMultipleComponent]
public sealed class Semaforos : MonoBehaviour
{
    [SerializeField] MeshRenderer[] ejeNorteSur;
    [SerializeField] MeshRenderer[] ejeEsteOeste;
    [Header("Rojo, amarillo, verde")]
    [SerializeField] Material[] originales = new Material[3];
    [SerializeField] Material[] encendidos = new Material[3];
    [SerializeField] Material[] apagados = new Material[3];
    [Header("Segundos")]
    [SerializeField, Min(1)] float verde = 8;
    [SerializeField, Min(.5f)] float amarillo = 2;
    [Tooltip("Pausa con los dos ejes en rojo.")]
    [SerializeField, Min(0)] float despeje = 1;

    readonly List<(MeshRenderer renderer, int[] colours, bool second)> heads = new();
    int first = -1, second = -1;

    void Awake()
    {
        Collect(ejeNorteSur, false);
        Collect(ejeEsteOeste, true);
    }

    void Collect(MeshRenderer[] group, bool other)
    {
        foreach (var renderer in group)
            if (renderer) heads.Add((renderer, System.Array.ConvertAll(renderer.sharedMaterials, m => System.Array.IndexOf(originales, m)), other));
    }

    // 0 rojo, 1 amarillo, 2 verde.
    int Colour(float time) => time < verde ? 2 : time < verde+amarillo ? 1 : 0;

    // Los focos del grupo ejeNorteSur miran al este y al oeste: los obedece quien cruza en ese sentido.
    internal bool Verde(bool esteOeste)
    {
        float half = verde+amarillo+despeje;
        return Colour((Time.time+(esteOeste ? 0 : half)) % (half*2)) == 2;
    }

    void Update()
    {
        float half = verde+amarillo+despeje, time = Time.time % (half*2);
        int a = Colour(time), b = Colour((time+half) % (half*2));
        if (a == first && b == second) return;
        first = a; second = b;
        foreach (var (renderer, colours, other) in heads)
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (colours[i] >= 0) materials[i] = (colours[i] == (other ? b : a) ? encendidos : apagados)[colours[i]];
            renderer.sharedMaterials = materials;
        }
    }
}
