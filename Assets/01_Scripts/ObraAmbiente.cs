using System.Collections.Generic;
using UnityEngine;
using FlowState.Rendering;

public sealed partial class ObraMission
{
    [Header("Ambiente de la obra")]
    [SerializeField, Range(0, 2)] float intensidadFoco = 1;
    [Tooltip("Cámaras de la subida: cada una con dos hijos, los extremos del barrido sobre el piso.")]
    [SerializeField] Transform[] camaras;
    [Tooltip("Cámaras de la calle frente al portón derecho, activas en la huida. Misma forma que las de la subida; un tercer hijo marca el muro o poste del que cuelgan.")]
    [SerializeField] Transform[] camarasCalle = new Transform[0];
    [SerializeField] Light[] reflectores;
    Transform site;
    Material lens, pilot;
    readonly List<Object> siteAssets = new();
    Renderer concrete;
    readonly List<(int index, MaterialPropertyBlock block)> surfaceDefaults = new();
    Mesh bannerCone;
    Material housingInk, warmGlass, coolGlass, warmDust, coolDust;
    Light key, fill;
    Color keyColor, fillColor;
    float keyPower, fillPower;
    FlowStatePaletteController palette;
    FlowEmotion initialEmotion;
    FlowEmotion? directed;
    readonly List<ObraVigilancia> cameras = new(), street = new();
    float streetExposure, streetGrace;
    float exposure, reprieve, adrenaline, eluded;

    void PrepareSite()
    {
        palette = FindFirstObjectByType<FlowStatePaletteController>();
        if (palette) initialEmotion = palette.CurrentEmotion;
        directed = null;
        site = new GameObject("Obra · Turno de noche").transform;
        site.SetParent(transform, true);
        LightSite();
        LightNotice();

        if (!usarAndamiosInteriores || interior == null) return;
        AlignScaffoldStops();
        if (!barrio || barrio.reflectores == null ||
            barrio.reflectores.Length == 0 || !barrio.reflectores[0]) return;
        lens = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color32(14,23,32,255) };
        pilot = new Material(lens) { color = new Color(2.5f,.06f,.02f) };
        if (camaras == null) return;
        Mount(camaras,cameras);
        Mount(camarasCalle,street);
    }

    void Mount(Transform[] rigs, List<ObraVigilancia> list)
    {
        for (int i=0; i<rigs.Length; i++)
        {
            var rig = rigs[i];
            if (rig && rig.childCount > 1)
                list.Add(new ObraVigilancia(site,barrio.reflectores[0],lens,pilot,
                    rig.position,rig.GetChild(0).position,rig.GetChild(1).position,i*1.7f,
                    rig.childCount > 2 ? rig.GetChild(2).position : null));
        }
    }

    void ResetStreet()
    {
        foreach (var camera in street) camera.Reset();
        streetExposure = 0;
        streetGrace = 3;
    }

    // Vigilan el cruce desde el portón hasta el pasaje. Doblada la esquina ya no alcanzan.
    bool WatchStreet()
    {
        if (routeIndex > FirstMural)
        {
            if (streetExposure > 0) ResetStreet();
            return false;
        }
        streetGrace -= Time.deltaTime;
        streetExposure = 0;
        foreach (var camera in street)
            streetExposure = Mathf.Max(streetExposure,camera.Tick(player,body.bounds,Time.deltaTime,streetGrace > 0));
        return streetExposure >= 1;
    }

    // Al recolocar un andamio cambian sus tablones, pero la entrada y la salida
    // siguen en la losa del edificio. Ajustar sólo esos marcadores durante la partida.
    void AlignScaffoldStops()
    {
        for (int i=0; i<interior.Length; i++)
        {
            var stop = interior[i];
            if (!stop.target || stop.platform) continue;
            bool entrance = i+1 < interior.Length && interior[i+1].platform;
            bool exit = stop.grip && i > 0 && interior[i-1].platform;
            if (!entrance && !exit) continue;
            Vector3 point = stop.target.position;
            if (Physics.Raycast(point+Vector3.up, Vector3.down, out var floor, 2, ~0, QueryTriggerInteraction.Ignore)
                && floor.normal.y > .8f && !floor.collider.GetComponentInParent<FPSController>())
                stop.target.position = floor.point;
        }
    }

    void ResetWatch()
    {
        foreach (var camera in cameras) camera.Reset();
        exposure = reprieve = adrenaline = eluded = 0;
    }

    bool ScanBuilding()
    {
        float dt = Time.deltaTime;
        reprieve = Mathf.Max(0,reprieve-dt);
        adrenaline = Mathf.Max(0,adrenaline-dt);
        eluded = Mathf.Max(0,eluded-dt);
        exposure = 0;
        var bounds = body.bounds;
        for (int i=0; i<cameras.Count; i++)
        {
            exposure = Mathf.Max(exposure,cameras[i].Tick(player,bounds,dt,reprieve>0));
            if (!cameras[i].Eluded) continue;
            eluded = 1.6f;
            Reward("camara"+i,0,1);
        }
        if (exposure > .18f) adrenaline = 1.2f;
        if (exposure > .45f) spotted = true;
        if (exposure < 1 || !body.isGrounded || player.IsClimbing() || player.IsParkouring()) return false;
        if (player.IsGraffitiMode()) player.ExitGraffitiMode();
        if (!player.TryTeleportToGround(recovery)) return false;
        fallPeak = player.transform.position.y;
        routeIndex = 0;
        for (int i=0; i<interior.Length-1; i++)
            if (interior[i].target == recovery) { routeIndex = i+1; break; }
        ResetWatch();
        reprieve = 3.8f;
        return true;
    }

    // Con la lata en la mano, flow máximo. Huyendo o mientras lo buscan, ira. Cuando se llevan al otro grafitero, cómic en blanco y negro,
    // y de ahí sigue con rabia hasta llegar a la azotea. Todo lo demás, neutral.
    FlowEmotion Mood()
    {
        if (sequence.WitnessingArrest) return FlowEmotion.Comic;
        if (player.IsGraffitiMode()) return FlowEmotion.CreativeFlow;
        switch (CurrentStep)
        {
            // La pieza terminada y la película que la muestra.
            case Step.Sign when billboardComplete: return FlowEmotion.CreativeFlow;
            case Step.Stealth when WorkerIsAlerted() || sneakGrace > 0:
            case Step.Climb when adrenaline > 0 || reprieve > 2.4f:
            case Step.Prime when adrenaline > 0 || reprieve > 2.4f:
            case Step.Leave when sequence.Spotting:
            case Step.Evade when !atGroundAfterSign:
            case Step.Explore when sequence.ShowSweep:
            case Step.Escape:
            case Step.Alley:
            case Step.Ledge: return FlowEmotion.Anger;
            default: return FlowEmotion.Neutral;
        }
    }

    void DirectEmotion()
    {
        if (!palette || PauseMenuController.GameplayInputBlocked) return;
        var target = Mood();
        if (directed == target) return;
        directed = target;
        if (palette.CurrentEmotion != target)
            palette.SetEmotion(target, target == FlowEmotion.Anger ? .29f : target == FlowEmotion.Neutral ? 1.15f : .7f);
    }

    void CloseSite()
    {
        if (palette && directed.HasValue && palette.CurrentEmotion == directed.Value)
            palette.SetEmotion(initialEmotion,0);
        ResetWatch();
        foreach (var camera in cameras) camera.Dispose();
        foreach (var camera in street) camera.Dispose();
        cameras.Clear();
        street.Clear();
        if (site) { site.gameObject.SetActive(false); Destroy(site.gameObject); }
        if (key) { key.color = keyColor; key.intensity = keyPower; }
        if (fill) { fill.color = fillColor; fill.intensity = fillPower; }
        if (lens) Destroy(lens);
        if (pilot) Destroy(pilot);
        if (concrete)
            foreach (var entry in surfaceDefaults)
                concrete.SetPropertyBlock(entry.block.isEmpty ? null : entry.block,entry.index);
        surfaceDefaults.Clear();
        foreach (var asset in siteAssets) Destroy(asset);
        siteAssets.Clear();
        if (bannerCone) Destroy(bannerCone);
        if (housingInk) Destroy(housingInk);
        if (warmGlass) Destroy(warmGlass);
        if (coolGlass) Destroy(coolGlass);
        if (warmDust) Destroy(warmDust);
        if (coolDust) Destroy(coolDust);
    }

    void LightSite()
    {
        key = RenderSettings.sun;
        if (key)
        {
            keyColor = key.color;
            keyPower = key.intensity;
            key.color = Color.Lerp(keyColor,new Color(.76f,.81f,1),.58f);
            key.intensity = keyPower * .74f;
        }
        fill = GameObject.Find("SKY | Late afternoon open-sky fill")?.GetComponent<Light>();
        if (fill && fill != key)
        {
            fillColor = fill.color;
            fillPower = fill.intensity;
            fill.color = new Color(.47f,.63f,.92f);
            fill.intensity = fillPower * .73f;
        }
        else fill = null;

        if (!billboard || intensidadFoco <= 0) return;
        ShadeConcrete();
        var amber = new Color(1,.63f,.26f);
        var steel = new Color(.56f,.8f,1);
        var lamp = new Color(1,.8f,.49f);
        var bulbs = new List<(Vector3 center, Color color, float radius)>();
        var powder = Resources.Load<Shader>("UI/ObraDust");

        void Spot(string id, Vector3 from, Vector3 to, Color tint, float angle, float strength,
                  float haze = 0, bool shadows = false, bool skylight = false)
        {
            var light = new GameObject(id,typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(site,false);
            var axis = to-from;
            light.transform.SetPositionAndRotation(from,Quaternion.LookRotation(axis));
            light.type = LightType.Spot;
            light.color = tint;
            light.range = axis.magnitude*1.42f;
            light.spotAngle = angle;
            light.innerSpotAngle = angle*.34f;
            light.intensity = axis.sqrMagnitude * strength * intensidadFoco;
            if (shadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = .81f;
            }
            Dust(light.transform,angle,axis.magnitude,tint,haze,skylight);
        }

        void Dust(Transform source, float angle, float length, Color tint, float haze, bool skylight = false)
        {
            if (haze <= 0 || !powder) return;
            var cone = BuildCone(angle,length,Mathf.Min(.54f,length*.032f));
            var dust = new Material(powder);
            tint.a = haze * intensidadFoco;
            dust.color = tint;
            dust.SetFloat("_Drift",1);
            if (skylight) dust.SetFloat("_FadeIn",.34f);
            siteAssets.Add(cone);
            siteAssets.Add(dust);
            var haz = new GameObject("Polvo",typeof(MeshFilter),typeof(MeshRenderer));
            haz.transform.SetParent(site,false);
            haz.transform.SetPositionAndRotation(source.position,source.rotation);
            DressCone(haz,cone,dust);
        }

        var anchor = billboard.bounds.center;
        var crane = anchor + new Vector3(2,-5.65f,-32.2f);
        Spot("Grúa · Sodio",crane,anchor+new Vector3(11,-33,-6),amber,48,6.4f,1.05f,true);
        bulbs.Add((crane,lamp,7));
        Spot("Andamios · Contraluz",anchor+new Vector3(56,-14,-21),
            anchor+new Vector3(31,-29,-7),new Color(.39f,.77f,1),63,4.6f);

        var gate = GameObject.Find("Obra_pieza_003")?.GetComponent<Renderer>();
        if (gate)
        {
            var b = gate.bounds;
            var head = new Vector3(b.min.x+.36f,b.max.y-.29f,b.min.z-.5f);
            bulbs.Add((head,lamp,2.6f));
            Spot("Acceso · Portón",head,head+new Vector3(-4.4f,-7.24f,-2),
                new Color(1,.71f,.35f),84,4.4f,.36f);
        }

        // La luz de cada reflector ya está en la escena: aquí sólo se suman el polvo y los cuatro cristales.
        if (reflectores != null)
            foreach (var farol in reflectores)
            {
                if (!farol) continue;
                var t = farol.transform.parent;
                Dust(farol.transform,71,8.7f,farol.color,.42f);
                foreach (float y in new[]{1.46f,1.84f})
                    foreach (float z in new[]{-.25f,.16f})
                        bulbs.Add((t.TransformPoint(new Vector3(-.1f,y,z)),farol.color,1.6f));
            }
        Spot("Ventanal · Segundo piso",anchor+new Vector3(50,-32,42),
            anchor+new Vector3(29,-41,33),steel,54,1.8f);
        Spot("Ventanal · Luz rasante",anchor+new Vector3(16,-23,-7),
            anchor+new Vector3(24,-31,7),amber,39,5.1f,.58f,true);

        // Un par de tablones por subida. La dirección sigue al andamio si se recoloca.
        if (usarAndamiosInteriores && interior != null)
        {
            for (int i=1; i<interior.Length; i++)
            {
                var lower = interior[i-1];
                var upper = interior[i];
                if (!lower.platform || !upper.platform || !lower.target || !upper.target) continue;
                Vector3 step = lower.target.position;
                Vector3 climb = Vector3.ProjectOnPlane(upper.target.position-step,Vector3.up).normalized;
                Vector3 side = Vector3.Cross(Vector3.up,climb);
                Spot("Tablones · Borde",step+Vector3.up*4.75f-climb*5.6f+side*2,
                    step+climb*2,new Color(1,.64f,.32f),71,5.4f);
                Spot("Hueco · Luz de cielo",step+climb*5+Vector3.up*8-side*2,
                    step-Vector3.up*3+side*2,steel,66,1.9f,.62f,skylight:true);
            }
        }

        Spot("Azotea · Contraluz",anchor+new Vector3(16,2,32),
            anchor+new Vector3(13,-10.6f,9),steel,68,2.5f);
        // Las dos lámparas de la marquesina bañan la pasarela por delante del dibujo.
        var frame = billboard.transform.parent;
        if (frame)
        {
            foreach (float x in new[]{-1.952f,2.048f})
            {
                var head = frame.TransformPoint(new Vector3(x,4.391f,.365f));
                bulbs.Add((head,lamp,3.6f));
                Spot("Marquesina · Pasarela",head,head+billboard.transform.forward*4-Vector3.up*10,
                    new Color(1,.86f,.63f),52,.8f,.25f);
            }
        }
        BuildLampGlows(bulbs);
    }

    // Reducir la luz de ambiente plana sólo en la malla de la obra, sin tocar el barrio.
    void ShadeConcrete()
    {
        concrete = GameObject.Find("Edificio Constru Grande")?.GetComponent<MeshRenderer>();
        if (!concrete) return;
        var mats = concrete.sharedMaterials;
        var block = new MaterialPropertyBlock();
        for (int i=0; i<mats.Length; ++i)
        {
            var mat = mats[i];
            if (!mat || !mat.HasProperty("_BaseColor")) continue;
            Color shade;
            switch (mat.name)
            {
                case "FS_Hormigon_Obra": shade = new Color(.74f,.79f,.88f); break;
                case "FS_Losa_Obra": shade = new Color(.67f,.72f,.81f); break;
                case "FS_Tierra_Compacta": shade = new Color(.74f,.73f,.8f); break;
                default: continue;
            }
            var saved = new MaterialPropertyBlock();
            concrete.GetPropertyBlock(saved,i);
            surfaceDefaults.Add((i,saved));
            concrete.GetPropertyBlock(block,i);
            if (block.isEmpty) concrete.GetPropertyBlock(block);
            block.SetColor("_BaseColor",mat.GetColor("_BaseColor") * Color.Lerp(Color.white,shade,intensidadFoco));
            concrete.SetPropertyBlock(block,i);
        }
    }

    // Los difusores comparten una malla. El shader los orienta sin actualizar transforms.
    void BuildLampGlows(List<(Vector3 center, Color color, float radius)> bulbs)
    {
        var shader = Resources.Load<Shader>("UI/ObraGlow");
        if (!shader || bulbs.Count == 0) return;
        var mesh = GlowMesh(site,bulbs,intensidadFoco);
        var glass = new Material(shader);
        var go = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(site,false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = glass;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        siteAssets.Add(mesh);
        siteAssets.Add(glass);
    }

    internal static Mesh GlowMesh(Transform space, List<(Vector3 center, Color color, float radius)> bulbs, float gain)
    {
        var vertices = new Vector3[4*bulbs.Count];
        var uv = new Vector2[vertices.Length];
        var colors = new Color[vertices.Length];
        var indices = new int[6*bulbs.Count];
        float radius = 0;
        for (int i=0; i<bulbs.Count; i++)
        {
            var b = bulbs[i];
            radius = Mathf.Max(radius,b.radius);
            for (int j=0; j<4; j++)
            {
                int k = 4*i+j;
                vertices[k] = space.InverseTransformPoint(b.center);
                uv[k] = new Vector2(j<2 ? -1 : 1,j==0 || j==3 ? -1 : 1);
                colors[k] = b.color*gain;
                colors[k].a = b.radius;
            }
            int v = 4*i, t = 6*i;
            indices[t] = v; indices[t+1] = v+1; indices[t+2] = v+2;
            indices[t+3] = v; indices[t+4] = v+2; indices[t+5] = v+3;
        }
        var mesh = new Mesh {name="Lentes · Turno de noche", vertices=vertices, uv=uv, colors=colors, triangles=indices};
        var bounds = mesh.bounds;
        bounds.Expand(2*radius);
        mesh.bounds = bounds;
        return mesh;
    }

    void LightNotice()
    {
        var canvas = notice ? notice.GetComponentInChildren<UnityEngine.UI.RawImage>(true) : null;
        if (!canvas) return;
        var panel = canvas.rectTransform;
        float width = panel.rect.width * panel.lossyScale.x;
        float height = panel.rect.height * panel.lossyScale.y;
        var rig = new GameObject("Ocre · Iluminación de la pancarta").transform;
        rig.SetParent(site,false);
        rig.SetPositionAndRotation(panel.TransformPoint(panel.rect.center),panel.rotation);
        rig.localScale = Vector3.one * height;
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        housingInk = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color32(33,39,51,255) };
        warmGlass = new Material(unlit) { color = new Color(3,1.8f,.72f) };
        coolGlass = new Material(unlit) { color = new Color(.67f,1.5f,2.8f) };
        warmDust = new Material(Resources.Load<Shader>("UI/ObraDust")) { color = new Color(1,.67f,.33f,.52f) };
        coolDust = new Material(warmDust) { color = new Color(.32f,.65f,1,.42f) };
        const float angle = 49;
        bannerCone = BuildCone(angle,.32f,.018f);
        Transform Part(string label, Transform parent, Vector3 offset, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent,false);
            part.transform.localPosition = offset;
            part.transform.localScale = size;
            return part.transform;
        }
        void Lamp(float x, bool top)
        {
            float side = top ? 1 : -1;
            var head = new Vector3(x*width/height,.518f*side,-.079f);
            Part("Brazo",rig,head+Vector3.forward*.04f,new Vector3(.014f,.014f,.09f),housingInk);
            Part("Visera",rig,head,new Vector3(.125f,.038f,.044f),housingInk);
            Part("Difusor",rig,head+new Vector3(0,-side*.015f,-.022f),
                new Vector3(.104f,.014f,.007f),top ? warmGlass : coolGlass);
            var spot = new GameObject("Foco",typeof(Light)).GetComponent<Light>();
            spot.transform.SetParent(rig,false);
            spot.transform.localPosition = head-Vector3.up*(side*.02f);
            spot.transform.localRotation = Quaternion.LookRotation(new Vector3(0,-side*.30f,.084f));
            spot.type = LightType.Spot;
            spot.color = top ? new Color(1,.78f,.52f) : new Color(.5f,.76f,1);
            spot.range = height*.55f;
            spot.spotAngle = angle;
            spot.innerSpotAngle = 23;
            spot.intensity = height*height*.20f;
            AttachCone(spot,bannerCone,top ? warmDust : coolDust);
        }
        Lamp(-.34f,true);
        Lamp(0,true);
        Lamp(.34f,true);
        Lamp(-.245f,false);
        Lamp(.245f,false);
    }

    // Los focos de la pancarta comparten la misma malla sin colisión.
    static Mesh BuildCone(float angleDegrees, float length, float aperture=.48f)
    {
        const int count = 40;
        var points = new Vector3[count*2];
        var normals = new Vector3[points.Length];
        var uv = new Vector2[points.Length];
        var indices = new int[count*6];
        float radius = length * Mathf.Tan(angleDegrees*Mathf.Deg2Rad*.5f);
        for (int i=0; i<count; i++)
        {
            float angle = i*2*Mathf.PI/count;
            int a = i*2, b = (a+2)%points.Length;
            var side = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            points[a] = side*aperture;
            points[a+1] = side*radius + Vector3.forward*length;
            normals[a] = normals[a+1] = side;
            uv[a+1] = Vector2.up;
            indices[6*i] = a; indices[6*i+1] = b; indices[6*i+2] = a+1;
            indices[6*i+3] = b; indices[6*i+4] = b+1; indices[6*i+5] = a+1;
        }
        return new Mesh { name="Polvo en suspensión", vertices=points, normals=normals, uv=uv, triangles=indices };
    }

    static void AttachCone(Light light,Mesh mesh,Material material)
    {
        light.gameObject.AddComponent<MeshFilter>();
        light.gameObject.AddComponent<MeshRenderer>();
        DressCone(light.gameObject,mesh,material);
    }

    static void DressCone(GameObject beam,Mesh mesh,Material material)
    {
        beam.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = beam.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
