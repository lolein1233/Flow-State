using System.Collections.Generic;
using UnityEngine;

public class ClimbableSurface : MonoBehaviour
{
    public bool canClimb = true;
    public bool allowSideways = true;
    public float speedMultiplier = 1f;
    [Tooltip("Escalas: metros entre peldaños, contados desde abajo. Si cada peldaño es un objeto hijo, se usan esos.")]
    [Min(.1f)] public float rungGap = .75f;

    float[] rungs;

    // Altura del peldaño más cercano. El piso y el borde de arriba también sirven para apoyarse.
    public float RungNear(float height)
    {
        rungs ??= FindRungs();
        float best = rungs[0];
        foreach (float rung in rungs)
            if (Mathf.Abs(rung-height) < Mathf.Abs(best-height)) best = rung;
        return best;
    }

    // La misma escala contada en peldaños: 2.5 es a medio camino entre el tercero y el cuarto. Más allá de los bordes sigue contando, pero no hay de dónde tomarse.
    public float Count(float height)
    {
        rungs ??= FindRungs();
        if (height <= rungs[0]) return (height-rungs[0])/rungGap;
        for (int i = 1; i < rungs.Length; i++)
            if (height < rungs[i]) return i-1+Mathf.InverseLerp(rungs[i-1],rungs[i],height);
        return rungs.Length-1+(height-rungs[^1])/rungGap;
    }

    public float Height(int rung)
    {
        rungs ??= FindRungs();
        return rungs[Mathf.Clamp(rung,0,rungs.Length-1)];
    }

    float[] FindRungs()
    {
        var body = GetComponentInChildren<Collider>().bounds;
        var found = new List<float> { body.min.y, body.max.y };
        foreach (var bar in GetComponentsInChildren<Renderer>())
            if (bar.bounds.size.y < .12f) found.Add(bar.bounds.center.y);
        if (found.Count == 2)
            for (float y = body.min.y+rungGap; y < body.max.y-.2f; y += rungGap) found.Add(y);
        found.Sort();
        return found.ToArray();
    }
}
