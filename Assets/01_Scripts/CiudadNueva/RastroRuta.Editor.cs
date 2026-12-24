#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class RastroRuta
{
    [Header("Recalcular")]
    [SerializeField] Bounds zona = new(new Vector3(163, 62, -1862), new Vector3(250, 70, 550));

    [Tooltip("Orilla del muro junto al skatepark: el primer rastro va por el medio del pasaje y dobla abierto hacia la mochila.")]
    [SerializeField] Bounds evitar = new(new Vector3(221, 36, -2056), new Vector3(4, 6, 70));

    [ContextMenu("Recalcular caminos")]
    void Recalcular() => Debug.Log(Bake(), this);

    // Devuelve el estado de cada tramo de las misiones.
    public string Bake()
    {
        Physics.SyncTransforms();
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(zona, Solid, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || c is CharacterController || c.attachedRigidbody ||
            c.GetComponentInParent<CharacterController>() || c.GetComponentInParent<StealthPatrol>() || c.GetComponentInParent<Animator>()));
        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, transform = Matrix4x4.Translate(evitar.center), size = evitar.size, area = Evitar });
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = .72f; settings.agentHeight = 3; settings.agentClimb = .5f; settings.agentSlope = 46;
        settings.overrideVoxelSize = true; settings.voxelSize = .2f; settings.minRegionArea = 1.5f;
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, zona, Vector3.zero, Quaternion.identity);
        data.name = "Caminos del rastro";
        string scene = gameObject.scene.path, folder = scene.Substring(0, scene.Length-6), file = folder+"/CaminosRastro.asset";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(scene), System.IO.Path.GetFileNameWithoutExtension(scene));
        OnDisable();
        if (malla && AssetDatabase.GetAssetPath(malla) == file) { EditorUtility.CopySerialized(data, malla); DestroyImmediate(data); }
        else { AssetDatabase.CreateAsset(data, file); malla = data; }

        var log = new StringBuilder();
        var found = new List<Salto>();
        saltos = new Salto[0];
        OnEnable();
        void Link(Vector3 a, Vector3 b, string why, bool oneWay = false)
        {
            var salto = new Salto { desde = a, hasta = b, soloIda = oneWay };
            found.Add(salto);
            Connect(salto);
            log.AppendLine($"  salto {why} {a} > {b}");
        }
        bool Spot(Vector3 p, out Vector3 spot)
        {
            Ground(p+Vector3.up, 12, out var floor);
            bool ok = NavMesh.SamplePosition(floor, out var hit, 3, NavMesh.AllAreas);
            spot = hit.position; return ok;
        }

        var stops = new List<(string name, Vector3 at)>();
        void Add(Object owner, string list)
        {
            if (!owner) return;
            var p = new SerializedObject(owner).FindProperty(list);
            if (!p.isArray) { if (p.objectReferenceValue is Transform one) stops.Add((one.name, one.position)); return; }
            for (int i = 0; i < p.arraySize; i++)
            {
                var item = p.GetArrayElementAtIndex(i);
                var t = (Transform)(item.propertyType == SerializedPropertyType.ObjectReference ? item : item.FindPropertyRelative("target")).objectReferenceValue;
                var at = t.position;
                if (list == "interior" && item.FindPropertyRelative("grip").objectReferenceValue is BoxCollider grip)
                {
                    // Pie del agarre, fuera del tablón, y apoyo encima. Más atrás si hay cajas que trepar delante.
                    Vector3 low = default; bool usable = false;
                    foreach (float away in new[] { 1.2f, .8f, 1.7f, 2.3f, 3.5f, 4.5f, 5.5f })
                    {
                        var foot = grip.bounds.center - t.forward*away; foot.y = grip.bounds.max.y+.3f;
                        if (!Ground(foot, 12, out var floor) || !NavMesh.SamplePosition(floor, out var spot, 1.5f, NavMesh.AllAreas) || at.y-spot.position.y < 1.2f || usable && spot.position.y < low.y+1) continue;
                        low = spot.position; usable = true;
                    }
                    if (usable && Spot(at, out var high) && high.y-low.y > 1.2f) Link(low, high, t.name);
                    else log.AppendLine($"  sin enlace de trepada: {t.name}");
                }
                stops.Add((t.name, at));
            }
        }
        var intro = FindFirstObjectByType<CiudadNuevaIntro>(FindObjectsInactive.Include);
        var obra = FindFirstObjectByType<ObraMission>(FindObjectsInactive.Include);
        var barrio = FindFirstObjectByType<ObraBarrio>(FindObjectsInactive.Include);
        void Chain(string title)
        {
            log.AppendLine("== "+title);
            for (int i = 1; i < stops.Count; i++)
            {
                var (_, a) = stops[i-1]; var (name, b) = stops[i];
                if (!Spot(a, out var from) || !Spot(b, out var to)) { log.AppendLine($"  SIN SUELO {stops[i-1].name} > {name} {a} {b}"); continue; }
                Leg(from, to);
                float straight = Vector3.Distance(from, to);
                bool detour = path.status != NavMeshPathStatus.PathComplete || Length() > straight*1.25f+2;
                if (detour && Direct(from, to, new List<Vector3>())) { log.AppendLine($"  directo {stops[i-1].name} > {name}"); continue; }
                // Caída desde un borde cuando el destino está abajo.
                if (detour && from.y-to.y > 3 && from.y-to.y < 8 && NavMesh.Raycast(from, to, out var brink, NavMesh.AllAreas) &&
                    Ground(brink.position+Vector3.ProjectOnPlane(to-from, Vector3.up).normalized*1.8f+Vector3.up*.5f, 9, out var fall) &&
                    NavMesh.SamplePosition(fall, out var landing, 1.5f, NavMesh.AllAreas) && landing.position.y < brink.position.y-2)
                { Link(brink.position, landing.position, "caída "+stops[i-1].name+" / "+name, true); Leg(from, to); }
                // Un salto corto entre los dos bordes evita rodeos que nadie haría.
                if ((path.status != NavMeshPathStatus.PathComplete || Length() > straight*2.5f+6) &&
                    NavMesh.Raycast(from, to, out var near, NavMesh.AllAreas) && NavMesh.Raycast(to, from, out var far, NavMesh.AllAreas) &&
                    (near.position-far.position).magnitude < 7.5f && Mathf.Abs(near.position.y-far.position.y) < 3)
                { Link(near.position, far.position, "borde "+stops[i-1].name+" / "+name); Leg(from, to); }
                for (int tries = 0; tries < 4 && path.status != NavMeshPathStatus.PathComplete; tries++)
                {
                    int n = path.GetCornersNonAlloc(buffer); var p = n > 0 ? buffer[n-1] : from;
                    var back = new NavMeshPath(); NavMesh.CalculatePath(to, p, NavMesh.AllAreas, back);
                    var q = back.corners.Length > 0 ? back.corners[^1] : to;
                    if ((p-q).magnitude > 8 || (p-q).magnitude < .05f) break;
                    // Una trepada larga parte en el hito anterior, no debajo de la plataforma.
                    if (q.y-p.y > 3 && Mathf.Abs(from.y-p.y) < 1 && (from-to).magnitude < 9) p = from;
                    Link(p, q, stops[i-1].name+" / "+name); Leg(from, to);
                }
                log.AppendLine($"  {(path.status == NavMeshPathStatus.PathComplete ? "ok" : "INCOMPLETO")} {stops[i-1].name} > {name} recto {Vector3.Distance(from, to):0} camino {Length():0}");
            }
            stops.Clear();
        }
        if (intro) { Add(intro, "entrance"); Add(intro, "aerosolRoute"); Add(intro, "backpack"); foreach (var n in new[] { "practiceSign", "exitSign" }) stops.Add((n, ((GameObject)new SerializedObject(intro).FindProperty(n).objectReferenceValue).transform.position)); Add(obra, "approach"); Chain("Mochila y camino"); }
        if (obra)
        {
            Add(obra, "approach"); Add(obra, "infiltration"); Add(obra, "primerMarkers"); Add(obra, "interior"); Chain("Obra");
            Add(obra, "bajadaCartel"); var stop = new SerializedObject(obra).FindProperty("interior"); int guarded = new SerializedObject(obra).FindProperty("pisoVigilado").intValue;
            for (int i = stop.arraySize-2; i >= guarded; i--) { var t = (Transform)stop.GetArrayElementAtIndex(i).FindPropertyRelative("target").objectReferenceValue; stops.Add((t.name, t.position)); }
            Add(obra, "fugaAndamio"); Add(obra, "returnRoute"); Add(obra, "district"); Add(barrio, "recorrido"); Chain("Bajada, fuga y barrio");
        }
        if (barrio) { Add(barrio, "bajada"); Add(barrio, "cancha"); Add(obra, "pasarela"); Chain("Crew y pasarela"); }
        OnDisable();
        saltos = found.ToArray();
        if (isActiveAndEnabled && Application.isPlaying) OnEnable();
        EditorUtility.SetDirty(this); EditorSceneManager.MarkSceneDirty(gameObject.scene); AssetDatabase.SaveAssets();
        return log.ToString();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (var salto in saltos) { Gizmos.DrawLine(salto.desde, salto.hasta); Gizmos.DrawWireSphere(salto.hasta, .25f); }
    }
}
#endif
