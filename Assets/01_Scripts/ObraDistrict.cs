using UnityEngine;

// La escena conserva las piezas del barrio. Solo el haz móvil pertenece a esta carrera.
internal sealed class ObraDistrict
{
    readonly ObraBarrio barrio;
    readonly ObraReflector lamp = new();
    public readonly Transform[] route;
    public readonly Collider[] walls;
    const float Radius = 4.5f;
    float clock, exposure, grace, caught;
    public bool Seen => exposure > 0;
    public bool Caught => caught > 0;
    public float Exposure => exposure;
    public string Hint { get; private set; }
    public bool CutPower => streetSwitch.off || roofSwitch.off;
    public bool Shortcut { get; private set; }

    readonly Breaker streetSwitch, roofSwitch;
    bool enteredBalcony, sheltered;

    public ObraDistrict(ObraBarrio scene)
    {
        barrio = scene;
        route = scene.recorrido;
        walls = scene.muros;
        streetSwitch = new Breaker(scene,0);
        roofSwitch = new Breaker(scene,1);
    }

    sealed class Breaker
    {
        readonly Transform lever;
        readonly MeshRenderer indicator;
        public bool off { get; private set; }

        public Breaker(ObraBarrio scene, int index)
        {
            indicator = scene.pilotos[index];
            lever = scene.palancas[index];
        }

        public bool Nearby(Vector3 p) => lever && (p-lever.position).sqrMagnitude < 2.48f*2.48f;

        public void Trip(Material dark)
        {
            off = true;
            lever.localPosition -= Vector3.up*.47f;
            if (indicator) indicator.sharedMaterial = dark;
        }
    }

    // Sweep points are relative to the barrio root, so they follow it when the city moves.
    Vector3 At(float x,float y,float z) => barrio.transform.TransformPoint(new Vector3(x,y,z));

    public int Detour(Vector3 player, int index)
    {
        Hint = null;
        var line = barrio.tendederos[index >= 11 ? 1 : 0].InverseTransformPoint(player);
        bool nearby = (index <= 2 || index >= 11) && Mathf.Abs(line.x)<9 && Mathf.Abs(line.z)<6;
        sheltered = nearby && Mathf.Abs(line.x)<2.95f && line.z < -.05f && line.z > -2.9f && line.y<2.82f;
        var flat = barrio.departamento;
        var hall = flat ? flat.InverseTransformPoint(player) : Vector3.zero;
        if (sheltered) Hint = "A cubierto entre la ropa";
        else if (nearby) Hint = "Escóndete tras la ropa";
        else if (index == 2 && barrio.transform.InverseTransformPoint(player).x<107) Hint = "[K]   Escapa en skate";
        else if (flat && index >= 7 && index <= 9 && Mathf.Abs(hall.x)<1.68f && hall.y>-.31f)
        {
            if (hall.z < 2.4f && hall.z > -2.6f)
            {
                enteredBalcony = true;
                Hint = "[CTRL]   Bajo la cortina";
            }
            else if (hall.z <= 15.7f) Hint = "Cruza el departamento";
            else if (enteredBalcony && hall.z < 19.9f)
            {
                Hint = "Salta a la galería";
                Shortcut = true;
                index = 9;
            }
        }
        else if (flat && index == 7 && hall.z > -6.6f) Hint = "Atajo por el balcón";

        Breaker box = index <= 2 ? streetSwitch : index >= 6 && index <= 9 ? roofSwitch : null;
        if (box != null && box.Nearby(player))
        {
            if (!box.off && Input.GetKeyDown(KeyCode.E)) box.Trip(barrio.apagado);
            Hint = box.off ? "Foco desconectado" : "[E]   Corta la luz";
        }
        return index;
    }

    public void Reset(bool failed = false)
    {
        enteredBalcony = sheltered = false;
        Hint = null;
        grace = 2.5f;
        exposure = 0;
        caught = failed ? 1.6f : 0;
        // During scene unload Unity may have destroyed the district before the mission.
        lamp.Hide();
    }

    public void Reveal(float progress, Vector3 player)
    {
        var goal = Vector3.Lerp(player,At(149,35.3f,-978),Mathf.SmoothStep(0,1,(progress-.2f)/.8f));
        goal.y = 35.37f;
        lamp.Illuminate(barrio.reflectores[0].position,goal,1,Radius);
    }

    // Sweeps have fixed paths so the player can read the rhythm and cross in the dark.
    public bool Sweep(Vector3 player,int index,float dt)
    {
        clock += dt * (Seen ? .2f : 1);
        grace -= dt;
        caught -= dt;
        int site;
        Vector3 target;
        if (index <= 1 && barrio.transform.InverseTransformPoint(player).x > 141)
        {
            site = 0;
            target = At(150,35.38f,-967-11*Mathf.Sin(clock*.85f));
        }
        else if (index <= 2)
        {
            site = 1;
            target = At(109+17*Mathf.Cos(clock*.74f),35.26f,-979.2f);
        }
        else if (index >= 6 && index <= 9)
        {
            site = 2;
            float z = -949 + 14*Mathf.Sin(clock*.81f);
            target = At(73.5f,z < -949 ? 40.54f : z < -937 ? 41.09f : 41.94f,z);
        }
        else if (index >= 11)
        {
            site = 3;
            target = At(79,35.32f,-919+14*Mathf.Cos(clock*.82f));
        }
        else
        {
            Reset();
            return false;
        }
        if ((site == 1 && streetSwitch.off) || (site == 2 && roofSwitch.off))
        {
            lamp.Hide();
            exposure = 0;
            return false;
        }
        Vector3 origin = barrio.reflectores[site].position;
        Vector3 axis = target-origin;
        Vector3 delta = player-origin;
        float depth = Vector3.Dot(delta,axis)/axis.sqrMagnitude;
        bool lit = !sheltered && grace <= 0 && depth > 0 && depth < 1.12f &&
            (delta-axis*depth).magnitude < Radius*depth+.52f &&
            (!Physics.Raycast(origin,delta.normalized,out var hit,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<FPSController>());
        exposure = Mathf.Clamp01(exposure + dt*(lit ? .4f : -.69f));
        lamp.Illuminate(origin,target,exposure,Radius);
        return exposure >= 1;
    }

    public void Dispose() => lamp.Dispose();
}
