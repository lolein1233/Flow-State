using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Geometry uses surveyed world-space anchors from the imported Ciudad Nueva model.
public static partial class CiudadNuevaLayout
{
    const string ScenePath = "Assets/02_Escenas/CiudadNueva_L01.unity";
    const string RootName = "FLOWSTATE_CiudadNueva_L01";
    const string MeshFolder = "Assets/02_Escenas/CiudadNueva_Geometria";
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static TMP_FontAsset font;
    static TMP_FontAsset hand;
    static Transform root, zone;
    static Transform[] zones;
    static Vector3 P(float x,float y,float z) => new Vector3(x,y,z);

    [MenuItem("FLOWSTATE/Ciudad Nueva/1 · Montar arquitectura ausente")]
    public static void BuildGeometry()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) throw new InvalidOperationException("Abre CiudadNueva_L01.");
        if (GameObject.Find(RootName)) return;
        var city = GameObject.Find("Escenario_MejoradoFase1");
        if (!city || !city.GetComponentInChildren<MeshCollider>()) throw new InvalidOperationException("Falta la ciudad física.");
        PrepareMaterials(city);
        root = Node(RootName,null,Vector3.zero);
        string[] names={"00_LevelSystems","01_CrewBase","02_FountainPlaza","03_Rooftops","04_ServiceRoad","05_TowerAscent","06_TowerBillboard","07_Riel","08_CiudadClara","09_Cinematics","10_Checkpoints"};
        zones=names.Select(n=>Node(n,root,Vector3.zero)).ToArray();
        BuildStreet();
        BuildRooftops();
        BuildService();
        BuildTower();
        BuildFinale();
        var spawn=zones[10].Find("CN_A01_Checkpoint");
        var fps=Object.FindFirstObjectByType<FPSController>();
        var cc=fps.GetComponent<CharacterController>();
        fps.transform.SetPositionAndRotation(spawn.position+Vector3.up*(cc.bounds.extents.y+.08f),spawn.rotation);
        var commands=fps.GetComponent<PresentationLocationCommands>();
        if(commands) commands.enabled=false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(fps.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void PrepareMaterials(GameObject city)
    {
        mats.Clear();
        foreach(var r in city.GetComponentsInChildren<Renderer>())
            foreach(var material in r.sharedMaterials)
                if(material) mats[material.name]=material;
        font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/05_Tipografias/SpaceGrotesk-Bold SDF.asset");
        hand=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/05_Tipografias/owned SDF.asset");
        if(!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/02_Escenas","CiudadNueva_Geometria");
    }

    static Transform Node(string name, Transform parent,Vector3 pos)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false); t.position=pos; return t;
    }

    static Transform Box(string name,Vector3 pos,Vector3 size,string mat, Transform parent=null,bool collision=true)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name=name; go.transform.SetParent(parent?parent:zone,false);
        go.transform.position=pos; go.transform.localScale=size;
        go.GetComponent<Renderer>().sharedMaterial=mats[mat];
        if(!collision) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        else go.layer=8;
        return go.transform;
    }

    // Every volume is serialized in the scene. The footprint and its base are authored in metres.
    static Transform Volume(string id, Vector3 floor,Vector3 footprint)
    {
        var t=Node(id,zone,floor+Vector3.up*(footprint.y*.5f));
        var c=t.gameObject.AddComponent<BoxCollider>(); c.size=footprint; c.isTrigger=true;
        return t;
    }

    static Transform Check(string id,Vector3 p,float yaw)
    {
        var t=Node(id,zones[10],p); t.rotation=Quaternion.Euler(0,yaw,0);return t;
    }

    static void Label(string caption,Vector3 position,float height,float width,float yaw=180,bool tag=false,Color? color=null,Transform parent=null)
    {
        var t=Node(caption.Split('\n')[0],parent?parent:zone,position);
        t.rotation=Quaternion.Euler(0,yaw,0);
        var tmp=t.gameObject.AddComponent<TextMeshPro>();tmp.font=tag?hand:font;
        tmp.rectTransform.sizeDelta=new Vector2(width,height*2.5f);
        tmp.textWrappingMode=TextWrappingModes.NoWrap;tmp.fontSize=height*9;
        tmp.text=caption;tmp.alignment=TextAlignmentOptions.Center;
        tmp.color=color??new Color(.96f,.89f,.73f);
    }

    static Transform Deck(string name,Vector3 top,float w,float depth,string mat="BLK_Plataformas")
        => Box(name,top-Vector3.up*.16f,P(w,.32f,depth),mat);

    static void Beam(string name,Vector3 a,Vector3 b,float w,float h,string mat,bool solid=false)
    {
        var t=Box(name,(a+b)*.5f,P(w,h,Vector3.Distance(a,b)),mat,null,solid);
        t.rotation=Quaternion.LookRotation(b-a,Vector3.up);
    }

    // Rendered treads share a mesh by section. A continuous inclined collider avoids capsule snags.
    static void Stairs(string name,Vector3 low,Vector3 high,float width,bool rails=true)
    {
        var d=high-low;var flat=Vector3.ProjectOnPlane(d,Vector3.up);float length=flat.magnitude;
        var t=Node(name,zone,low);t.rotation=Quaternion.LookRotation(flat);
        var key=FormattableString.Invariant($"Escalera_{width:F2}_{length:F2}_{d.y:F2}").Replace('.','_');
        string path=MeshFolder+"/"+key+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!mesh){
            var vs=new List<Vector3>();var tris=new List<int>();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 e){
                int k=vs.Count;vs.AddRange(new[]{a,b,c,e});tris.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});}
            int count=Mathf.CeilToInt(d.y/.26f);float l=-width*.5f,r=-l;
            for(int i=0;i<count;i++){
                float z=length*i/count,next=length*(i+1)/count,y=d.y*(i+1)/count,prev=d.y*i/count;
                Quad(P(l,y,z),P(l,y,next),P(r,y,next),P(r,y,z));
                Quad(P(l,prev,z),P(l,y,z),P(r,y,z),P(r,prev,z));
            }
            mesh=new Mesh{name=key};mesh.SetVertices(vs);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
        }
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mats["BLK_Plataformas"];
        var slope=Node("Colisión continua",t,(low+high)*.5f);
        slope.rotation=Quaternion.LookRotation(d);
        slope.position-=slope.up*.13f;slope.gameObject.layer=8;
        slope.gameObject.AddComponent<BoxCollider>().size=P(width,.26f,d.magnitude+.04f);
        var right=t.right*width*.5f;
        foreach(var side in new[]{-1,1}){
            var edge=right*side;
            Beam("Zanca",low+edge,high+edge,.14f,.48f,"BLK_Metal");
            if(!rails)continue;
            Beam("Pasamanos",low+edge+Vector3.up,high+edge+Vector3.up,.10f,.12f,"BLK_Grind",true);
            for(int i=0;i<=4;i++){var foot=Vector3.Lerp(low,high,i*.25f)+edge;
                Box("Montante",foot+Vector3.up*.5f,P(.12f,1,.12f),"BLK_Metal",null,false);}
        }
    }

    static void Ladder(string name,Vector3 bottom,float height,float w)
    {
        var t=Box(name,bottom+Vector3.up*height*.5f,P(w,height,.34f),"BLK_Escalable");
        t.gameObject.AddComponent<ClimbableSurface>();
        for(float h=.7f;h<height;h+=.85f)
            Box("Peldaño",bottom+P(0,h,.23f),P(w*.83f,.12f,.21f),"BLK_Grind",null,false);
    }

    static Transform Panel(string id,Vector3 center,float width,float height,string mat)
    {
        var t=Box(id,center,P(width,height,.20f),mat);
        // Text/decals sit between the backing and the paint deposition plane.
        t.GetComponent<BoxCollider>().center=P(0,0,.34f); t.gameObject.layer=3;return t;
    }

    static Transform Person(string id,Vector3 floor,float yaw,string name)
    {
        var t=Node(id,zone,floor);
        var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06_Modelos/MAIKOL/manolo@Happy Idle.fbx");
        var actor=(GameObject)PrefabUtility.InstantiatePrefab(model,t);actor.name="Modelo provisional";
        actor.transform.localPosition=Vector3.zero;actor.transform.localRotation=Quaternion.Euler(0,yaw,0);
        actor.transform.localScale=Vector3.one*1.22f;
        var anim=actor.GetComponent<Animator>();if(!anim)anim=actor.AddComponent<Animator>();
        if(anim){anim.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(name==null?"Assets/06_Modelos/MAIKOL/MAIKOL.controller":"Assets/06_Modelos/MAIKOL/enemigos.controller");anim.applyRootMotion=false;}
        var c=t.gameObject.AddComponent<CapsuleCollider>(); c.center=P(0,1.5f,0);c.height=3;c.radius=.7f;
        if(name!=null) Label(name,floor+Vector3.up*2.55f,.42f,5,yaw+180,false,null,t);
        return t;
    }
}

