using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vista de la obra al salir del pasaje: el cartel, los muros secundarios piso a piso y los obreros de la entrada.
internal sealed partial class ObraSequence
{
    struct SiteShot
    {
        public Vector3 from, to, look;
        public float fov, endFov, seconds;
        public StealthPatrol guard;
    }

    const float TurnSeconds = 1.3f, SignSeconds = 2.5f, WallSeconds = .7f, HallSeconds = 1.2f, GateSeconds = 1.5f, GuardSeconds = 1.05f, HomeSeconds = 1.3f;
    static readonly Color32 SprayRed = new(255, 52, 64, 255);
    readonly List<SiteShot> siteShots = new();
    readonly List<RectTransform> arrows = new();
    StealthPatrol[] guards;
    float siteSeconds, signEnd, wallsEnd, guardsEnd;
    int sprayed, followed;
    Vector3 guardEye;
    public bool ShowsSite => ending == 4;

    // marks: máscaras de adentro, de abajo hacia arriba. sentries: los obreros que cuidan la entrada.
    public void ShowSite(Collider sign, Renderer[] marks, StealthPatrol[] sentries)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        ending = 4;
        official = paused = secondShot = false;
        sprayed = 0;
        followed = -1;
        LockShot();
        dialogue = Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle = FontStyles.Bold;
        dialogue.outlineWidth = .25f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";
        PlanSite(sign,marks,sentries);
        if (hiss) sound.PlayOneShot(hiss,.3f);
    }

    void PlanSite(Collider sign, Renderer[] marks, StealthPatrol[] sentries)
    {
        siteShots.Clear();
        var centre = sign.bounds.center;
        var face = sign.transform.forward;
        var side = Vector3.Cross(Vector3.up,face);
        siteShots.Add(new SiteShot { from = Open(centre,centre+face*26+side*4-Vector3.up*5,6), to = Open(centre,centre+face*18+side*2-Vector3.up,6),
            look = centre, fov = 36, endFov = 33, seconds = SignSeconds });

        // Las máscaras que comparten pared se ven en un solo plano.
        var order = new List<Transform>();
        foreach (var mark in marks) order.Add(mark.transform);
        order.Sort((a,b) => Mathf.Abs(a.position.y-b.position.y) > 3 ? a.position.y.CompareTo(b.position.y) : 0);
        while (order.Count > 0)
        {
            var mark = order[0];
            var group = order.FindAll(m => Mathf.Abs(m.position.y-mark.position.y) < 3 && Vector3.Distance(m.position,mark.position) < 10 && Vector3.Dot(m.forward,mark.forward) > .9f);
            order.RemoveAll(group.Contains);
            var middle = Vector3.zero;
            foreach (var m in group) middle += m.position/group.Count;
            Vector3 eye = default;
            bool seen = false;
            // De costado se entiende la sala. Se queda con el ángulo más despejado.
            float best = 3.2f;
            foreach (float slide in new[]{5f,-5f,3f,-3f,1f,-1f})
            {
                var place = middle-mark.forward*7.5f+Vector3.Cross(Vector3.up,mark.forward)*slide+Vector3.up*.7f;
                float free = Clearance(middle-mark.forward*.6f,ref place);
                if (free <= best+.5f) continue;
                best = free;
                eye = place;
                seen = true;
            }
            if (!seen) continue;
            siteShots.Add(new SiteShot { from = eye, to = Vector3.Lerp(eye,middle,.07f), look = middle, fov = 60, endFov = 58,
                seconds = group.Count > 1 ? HallSeconds : WallSeconds });
        }

        guards = sentries;
        var watch = Vector3.zero;
        foreach (var guard in guards) watch += guard.transform.position/guards.Length;
        // Primero la entrada entera, desde la calle; después cada guardia de cerca.
        var gate = watch+new Vector3(-6,21,-34);
        siteShots.Add(new SiteShot { from = gate, to = gate+new Vector3(0,-3,6), look = watch, fov = 48, endFov = 44, seconds = GateSeconds });
        foreach (var guard in guards) siteShots.Add(new SiteShot { guard = guard, fov = 40, endFov = 36, seconds = GuardSeconds });

        signEnd = TurnSeconds+SignSeconds;
        siteSeconds = TurnSeconds+HomeSeconds;
        foreach (var shot in siteShots) siteSeconds += shot.seconds;
        guardsEnd = siteSeconds-HomeSeconds;
        wallsEnd = guardsEnd-GateSeconds-GuardSeconds*guards.Length;
        foreach (var _ in guards)
        {
            var arrow = Panel("Flecha",screen,0,0,0,0);
            arrow.pivot = new Vector2(.5f,.13f);
            arrow.sizeDelta = new Vector2(216,270);
            var paint = arrow.gameObject.AddComponent<RawImage>();
            paint.raycastTarget = false;
            paint.material = new Material(Resources.Load<Shader>("Graffiti/FlechaAerosol"));
            paint.material.SetColor("_Main",SprayRed);
            paint.material.SetFloat("_ZTest",8);
            paint.material.SetFloat("_Seed",arrows.Count);
            paint.material.SetFloat("_Reduced",motion < .8f ? 1 : 0);
            arrow.gameObject.SetActive(false);
            arrows.Add(arrow);
        }
    }

    static bool InView(StealthPatrol guard, Vector3 eye) =>
        !Physics.Linecast(guard.transform.position+Vector3.up*3.2f,eye,~0,QueryTriggerInteraction.Ignore);

    // Si algo tapa la vista, subir la cámara.
    static Vector3 Open(Vector3 target, Vector3 eye, float lift) =>
        Physics.Linecast(eye,Vector3.Lerp(target,eye,.12f),~0,QueryTriggerInteraction.Ignore) ? eye+Vector3.up*lift : eye;

    // Acercar la cámara hasta el primer obstáculo y decir cuánto quedó de distancia.
    static float Clearance(Vector3 from, ref Vector3 eye)
    {
        var way = eye-from;
        if (Physics.CheckSphere(from,.3f,~0,QueryTriggerInteraction.Ignore)) return 0;
        if (!Physics.SphereCast(from,.3f,way.normalized,out var hit,way.magnitude,~0,QueryTriggerInteraction.Ignore)) return way.magnitude;
        eye = from+way.normalized*Mathf.Max(0,hit.distance-.4f);
        return hit.distance;
    }

    // Siguen su ronda durante la película: el ángulo se elige recién al llegar a cada uno.
    void FindGuard(StealthPatrol guard)
    {
        var chest = guard.transform.position+Vector3.up*2;
        float best = 0;
        guardEye = chest+new Vector3(-2,4,-8);
        for (int i = 0; i < 8; i++)
        {
            var place = chest+Quaternion.Euler(0,i*45,0)*new Vector3(-2,4,-8);
            float free = Clearance(chest+(place-chest).normalized*1.4f,ref place);
            if (free <= best+1) continue;
            best = free;
            guardEye = place;
        }
        guardEye -= guard.transform.position;
    }

    void SiteShotNow()
    {
        dialogue.text = time > TurnSeconds+.2f && time < signEnd ? "Ese cartel, arriba de todo. Ahí va tu firma." :
            time > wallsEnd+.2f && time < guardsEnd-.1f ? "Obreros en la entrada. Que no te vean." : "";
        if (time < TurnSeconds)
        {
            float turn = Ease(time/TurnSeconds)*motion;
            var eye = initialPosition+Vector3.up*(1.2f*turn);
            camera.transform.SetPositionAndRotation(eye,Quaternion.Slerp(initialRotation,Quaternion.LookRotation(siteShots[0].look-eye),turn));
            camera.fieldOfView = Mathf.Lerp(initialFov,20,turn*turn);
            return;
        }
        float start = TurnSeconds;
        var shot = siteShots[^1];
        int current = 0;
        for (; current < siteShots.Count; current++)
        {
            if (time < start+siteShots[current].seconds) { shot = siteShots[current]; break; }
            start += siteShots[current].seconds;
        }
        if (shot.guard)
        {
            if (current < siteShots.Count && followed != current) { followed = current; FindGuard(shot.guard); }
            shot.look = shot.guard.transform.position+Vector3.up*2;
            shot.from = shot.to = shot.guard.transform.position+guardEye;
        }
        if (time >= guardsEnd)
        {
            ShowArrows(false);
            float home = motion > .5f ? Ease((time-guardsEnd)/HomeSeconds) : 1;
            camera.transform.SetPositionAndRotation(Vector3.Lerp(shot.to,initialPosition,home),
                Quaternion.Slerp(Quaternion.LookRotation(shot.look-shot.to),initialRotation,home));
            camera.fieldOfView = Mathf.Lerp(shot.endFov,initialFov,home);
            return;
        }
        float u = Mathf.Clamp01((time-start)/shot.seconds);
        var at = Vector3.Lerp(shot.from,shot.to,u*motion);
        camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(shot.look-at));
        camera.fieldOfView = Mathf.Lerp(shot.fov,shot.endFov,u*motion);
        ShowArrows(time >= wallsEnd);
    }

    // Una flecha de aerosol sobre cada guardia, una tras otra, siguiendo su ronda.
    void ShowArrows(bool on)
    {
        for (int i = 0; i < arrows.Count; i++)
        {
            float age = time-wallsEnd-.3f-.3f*i;
            var head = guards[i].transform.position+Vector3.up*3.8f;
            bool shown = on && age > 0 && InView(guards[i],camera.transform.position);
            if (arrows[i].gameObject.activeSelf != shown) arrows[i].gameObject.SetActive(shown);
            if (!shown) continue;
            if (sprayed <= i) { sprayed = i+1; if (hiss) sound.PlayOneShot(hiss,.22f); }
            Vector2 view = camera.WorldToViewportPoint(head);
            arrows[i].anchoredPosition = Vector2.Scale(view-Vector2.one*.5f,screen.rect.size)+Vector2.up*(7*motion*Mathf.Sin(time*7));
            // Se pinta de un tirón, da el golpe al llegar la punta y queda meciéndose.
            float hit = motion*Mathf.Exp(-9*Mathf.Max(0,age-.34f))*(age > .34f ? 1 : 0);
            arrows[i].localScale = Vector3.one*(1+.16f*hit);
            arrows[i].localRotation = Quaternion.Euler(0,0,(i%2 == 0 ? 5 : -5)+motion*(2*Mathf.Sin(time*3+i)-6*hit));
            arrows[i].GetComponent<RawImage>().material.SetFloat("_Beat",age);
        }
    }

    void FinishSite()
    {
        foreach (var arrow in arrows)
        {
            if (!arrow) continue;
            Object.Destroy(arrow.GetComponent<RawImage>().material);
            Object.Destroy(arrow.gameObject);
        }
        arrows.Clear();
    }
}
