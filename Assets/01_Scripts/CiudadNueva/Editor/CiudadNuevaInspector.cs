using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class CiudadNuevaInspector : EditorWindow
{
    CiudadNuevaMission mission;
    CnMissionState preview;
    CnEvent action;
    CnDecision decision=CnDecision.Respect;
    CnOutcome outcome=CnOutcome.Escaped;
    string report="";
    bool paths=true;
    Vector2 scroll;

    [MenuItem("FLOWSTATE/Ciudad Nueva/Inspeccionar misión y rutas")]
    static void Open()=>GetWindow<CiudadNuevaInspector>("Ciudad Nueva");
    void OnEnable(){SceneView.duringSceneGui+=DrawRoutes;}
    void OnDisable(){SceneView.duringSceneGui-=DrawRoutes;}
    void DrawRoutes(SceneView view){
        if(!paths||!mission)return;
        var w=mission.GetComponent<CiudadNuevaWorld>();if(!w||!w.encounter)return;
        Handles.color=Color.yellow;
        var points=w.encounter.navigationPoints;
        for(int i=1;i<points.Length;i++)if(points[i]&&points[i-1])Handles.DrawLine(points[i-1].position,points[i].position,2f);
        foreach(var pin in mission.mapPins)if(pin.anchor)Handles.Label(pin.anchor.position,pin.point.ToString());
    }
    void OnGUI(){
        if(!mission)mission=FindFirstObjectByType<CiudadNuevaMission>();
        if(!mission){EditorGUILayout.HelpBox("Abre CiudadNueva_L01.",MessageType.Info);return;}
        var world=mission.GetComponent<CiudadNuevaWorld>();
        if(!world)return;
        scroll=EditorGUILayout.BeginScrollView(scroll);
        paths=EditorGUILayout.Toggle("Rutas y zonas",paths);
        if(Application.isPlaying){
            EditorGUILayout.LabelField("Acto",mission.Act.ToString());
            EditorGUILayout.LabelField("Punto de retorno",mission.CheckpointId);
            var nearest=mission.mapPins.Where(p=>p.anchor).OrderBy(p=>(p.anchor.position-world.player.transform.position).sqrMagnitude).FirstOrDefault();
            EditorGUILayout.LabelField("Referencia más cercana",nearest.point.ToString());
            var rep=ReputationSystem.Data;
            EditorGUILayout.LabelField("Reconocimiento / Crew / Impacto",$"{rep.Recognition:F0} / {rep.CrewRespect:F0} / {rep.CityImpact:F0}");
            EditorGUILayout.LabelField("RIEL / Ciudad Clara / Confianza",$"{mission.RielRelationship} / {mission.CiudadClaraAttention} / {mission.CrewTrust}");
            EditorGUILayout.LabelField("Atención",world.encounter.Attention.ToString("F0"));
            if(GUILayout.Button("Volver al checkpoint actual")){
                var anchor=Array.Find(world.checkpoints,t=>t && t.name==mission.CheckpointId);
                if(anchor)world.player.TryTeleportToGround(anchor);
            }
            EditorGUILayout.LabelField("Obra",world.paint.PreviewDecision.ToString());
            foreach(var r in world.encounter.rivals)EditorGUILayout.LabelField(r.name,r.State.ToString());
            EditorGUILayout.HelpBox(string.Join(", ",mission.State.History),MessageType.None);
            if(GUILayout.Button("Reiniciar capítulo y borrar sus obras")&&EditorUtility.DisplayDialog("Reiniciar capítulo","Borrar el progreso y las obras de esta partida local.","Reiniciar","Volver"))mission.ResetChapterForDevelopment();
        }
        if(GUILayout.Button("Validar referencias, disparadores y superficies")){
            var points=world.transform.root.GetComponentsInChildren<CiudadNuevaPoint>(true);
            var walls=world.transform.root.GetComponentsInChildren<CiudadNuevaPaintSurface>(true);
            var issues=points.Where(p=>!p.world||!p.GetComponent<Collider>()).Select(p=>"Referencia: "+p.name)
                .Concat(points.GroupBy(p=>p.name).Where(g=>g.Count()>1).Select(g=>"Duplicado: "+g.Key))
                .Concat(walls.Where(p=>p.gameObject.layer!=LayerMask.NameToLayer("Wall")||!p.GetComponent<Collider>()).Select(p=>"Superficie: "+p.name)).ToArray();
            report=issues.Length==0?$"{points.Length} disparadores y acciones; {walls.Length} superficies enlazadas.":string.Join("\n",issues);
        }
        if(report.Length>0)EditorGUILayout.HelpBox(report,MessageType.Info);
        EditorGUILayout.LabelField("Simulación independiente de la partida",EditorStyles.boldLabel);
        if(preview==null||GUILayout.Button("Reiniciar simulación"))preview=new CnMissionState(mission.definition);
        action=(CnEvent)EditorGUILayout.EnumPopup("Evento",action);
        if(GUILayout.Button("Aplicar evento a la simulación"))preview.Signal(action);
        decision=(CnDecision)EditorGUILayout.EnumPopup("Intervención",decision);
        if(GUILayout.Button("Ensayar confirmación"))preview.ConfirmArtwork(decision);
        outcome=(CnOutcome)EditorGUILayout.EnumPopup("Desenlace",outcome);
        if(GUILayout.Button("Ensayar resolución"))preview.ResolveEncounter(outcome);
        EditorGUILayout.LabelField(preview.Act+" · "+preview.CheckpointId);EditorGUILayout.EndScrollView();
    }
}

