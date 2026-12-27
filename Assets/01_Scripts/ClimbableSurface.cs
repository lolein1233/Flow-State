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

    float[] FindRungs()
    {
        var body = GetComponentInChildren<Collider>().bounds;
        var found = new List<float> { body.min.y, body.max.y };
        foreach (var bar in GetComponentsInChildren<Renderer>())
            if (bar.bounds.size.y < .12f) found.Add(bar.bounds.center.y);
        if (found.Count == 2)
            for (float y = body.min.y+rungGap; y < body.max.y-.2f; y += rungGap) found.Add(y);
        return found.ToArray();
    }
}
