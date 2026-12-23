using System.Collections.Generic;
using UnityEngine;

// Extra routes along the south face of the Obra_L01 site. X/Z are world metres.
// All traversals use the player's normal jump, climb and top-out probes.
internal sealed class ObraAscent
{
    readonly CharacterController body;
    readonly FPSController player;
    readonly Transform root;
    readonly Material[] finishes;
    readonly Mesh[] meshes;
    readonly List<CombineInstance>[] batches;
    readonly Mesh cube;
    readonly List<Step> scaffold = new(), crane = new();
    int route, next;
    bool onRoof;
    Transform loose;
    Vector3 rest;
    float slip = -1;

    const int Steel=0, Paint=1, Timber=2, Orange=3;
    const float Ground=35, Roof=75.15f;
    sealed class Step
    {
        public Transform start, stand;
        public Bounds area;
        public string label;
    }

    public Transform Marker { get; private set; }
    public bool Choosing => route==0;
    public Transform Checkpoint { get; private set; }
    public string Hint { get; private set; }

    public ObraAscent(Transform parent, FPSController player)
    {
        this.player=player;
        body=player.GetComponent<CharacterController>();
        root=new GameObject("Obra · Subidas del patio").transform;
        root.SetParent(parent,false);
        finishes=new[] { Finish(32,56,76), Finish(34,186,169), Finish(148,99,62), Finish(253,167,34) };
        meshes=new Mesh[finishes.Length];
        batches=new List<CombineInstance>[finishes.Length];
        for(int i=0;i<batches.Length;i++) batches[i]=new List<CombineInstance>();
        var plank=GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube=plank.GetComponent<MeshFilter>().sharedMesh;
        loose=plank.transform;
        loose.SetParent(root,false);
        loose.name="Tabla suelta";
        loose.localScale=new Vector3(2.1f,.12f,.37f);
        loose.GetComponent<MeshRenderer>().sharedMaterial=finishes[Timber];
        loose.GetComponent<BoxCollider>().enabled=false;
        loose.localPosition=rest=new Vector3(229.9f,55,-991.45f);
        BuildScaffold();
        BuildCrane();
        // Hundreds of rungs, braces and planks, but just four static meshes.
        for(int i=0;i<batches.Length;i++)
        {
            var mesh=meshes[i]=new Mesh { name="Obra · Perfiles "+i };
            mesh.CombineMeshes(batches[i].ToArray(),true,true);
            batches[i]=null;
            var group=Point(mesh.name,Vector3.zero);
            group.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            group.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finishes[i];
        }
    }

    static Material Finish(byte r,byte g,byte b)
    {
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color=new Color32(r,g,b,255);
        mat.SetFloat("_Smoothness",.24f);
        return mat;
    }

    Transform Point(string name, Vector3 position)
    {
        var node=new GameObject(name).transform;
        node.SetParent(root,false);
        node.localPosition=position;
        return node;
    }

    void Bar(int material, Vector3 position, Vector3 size, float yaw=0)
    {
        batches[material].Add(new CombineInstance { mesh=cube,
            transform=Matrix4x4.TRS(position,Quaternion.Euler(0,yaw,0),size) });
    }

    void Strut(int material, Vector3 a, Vector3 b, float width=.12f)
    {
        var axis=b-a;
        batches[material].Add(new CombineInstance { mesh=cube,transform=Matrix4x4.TRS(
            (a+b)*.5f,Quaternion.LookRotation(axis),new Vector3(width,width,axis.magnitude)) });
    }

    void BuildScaffold()
    {
        // The original mesh and its cross-braces stop short of the roof.
        // An outboard run skips the bracing without changing the authored colliders.
        const float z=-989.85f;
        float y=Ground;
        for(int i=0;i<4;i++)
        {
            float x=218.2f+i*8.3f;
            if(i>0)
                Deck(scaffold,"Salta al tablón verde",new(x-1.3f,y,z),2.6f,2.75f);
            float top=i==3 ? Roof : y+10;
            Deck(scaffold,"Trepa por los peldaños",new(x+1.95f,top,z),3.9f,2.75f,
                new Vector3(x,y,z),Vector3.right);
            for(int side=-1;side<=1;side+=2)
            {
                float postX=x+(side<0 ? .28f : 3.65f);
                for(float h=Ground;h<y+1;h+=5)
                {
                    float high=Mathf.Min(h+5,top);
                    Strut(Steel,new(postX,h,z-1.19f),new(postX,high,z+1.19f));
                    Bar(Steel,new(postX,h,z+1.95f),new(.15f,.16f,6.4f));
                }
                foreach(float dz in new[]{-1.19f,1.19f})
                    Bar(Steel,new(postX,(top+Ground)/2,z+dz),new(.14f,top-Ground,.14f));
            }
            y=top;
        }
        Deck(scaffold,"Cruza la pasarela",new(245,Roof,-985.5f),2.8f,6);
        RoofExit(scaffold,245);
    }

    void BuildCrane()
    {
        // Two opposite climbs on the service platforms, then jump the suspended loads.
        Deck(crane,"Sube a la grúa",new(222.8f,53,-1002),3.4f,3,
            new Vector3(222.8f,Ground,-1000.5f),Vector3.back);
        Deck(crane,"Salta a la izquierda",new(215.4f,53,-1002),4,4.4f);
        Deck(crane,"Sube por el otro lado",new(215.4f,66,-997.9f),2.3f,3.8f,
            new Vector3(215.4f,53,-999.8f),Vector3.forward);
        Deck(crane,"Salta al palé colgante",new(215.4f,66,-991.8f),2.1f,3);
        Deck(crane,"Apunta al último palé",new(215.4f,66,-986.6f),2.1f,3.2f);
        Deck(crane,"Trepa hasta la losa",new(215.4f,Roof,-983.76f),2.1f,2.48f,
            new Vector3(215.4f,66,-985),Vector3.forward);
        RoofExit(crane,215.4f);
        // The jib extension carries the chains outside the player's jump lane.
        Bar(Orange,new(215.4f,83,-997),1.1f*Vector3.right+new Vector3(0,.6f,26));
        for(int side=-1;side<=1;side+=2)
        {
            float x=215.4f+side*1.22f;
            foreach(float z in new[]{-991.8f,-986.6f})
            {
                Strut(Steel,new(x,66,z),new(x,78,z),.068f);
                Strut(Steel,new(x,78,z),new(215.4f,83,z),.068f);
                Bar(Orange,new(x,65.78f,z),new(.36f,.57f,.28f));
            }
            foreach(float x2 in new[]{215.4f,222.8f})
                Strut(Orange,new(x2+1.45f*side,52.7f,-1002),
                    new(x2+1.45f*side,48.2f,-1008),.22f);
        }
    }

    void RoofExit(List<Step> steps,float x)
    {
        var point=Point("Salta a la azotea",new(x,Roof,-979.8f));
        steps.Add(new Step { start=point,stand=point,label=point.name,
            area=new Bounds(new(x,Roof,-977.6f),new(7,1.6f,8.2f)) });
    }

    void Deck(List<Step> steps,string label,Vector3 center,float width,float depth,
        Vector3? foot=null,Vector3 forward=default)
    {
        int tint=steps==scaffold ? Paint : Orange;
        var stand=Point(label,center);
        var floor=Point("Piso · "+label,center).gameObject.AddComponent<BoxCollider>();
        floor.size=new Vector3(width,.32f,depth);
        floor.center=Vector3.down*.16f;
        var start=stand;
        if(foot.HasValue)
        {
            Vector3 low=foot.Value;
            float h=center.y-low.y;
            start=Point(label,low+Vector3.up*1.1f);
            var ladder=Point("Escala de servicio",low+Vector3.up*h*.5f+forward*.13f);
            ladder.rotation=Quaternion.LookRotation(forward);
            ladder.gameObject.layer=LayerMask.NameToLayer("Parkour");
            ladder.gameObject.AddComponent<BoxCollider>().size=new Vector3(2,h,.26f);
            ladder.gameObject.AddComponent<ClimbableSurface>().speedMultiplier=1.29f;
            for(int side=-1;side<=1;side+=2)
                Bar(tint,ladder.localPosition+ladder.right*.91f*side,new(.15f,h,.15f));
            for(float t=.35f;t<h;t+=.54f)
                Bar(tint,low+Vector3.up*t+forward*.086f,new(1.87f,.102f,.14f),ladder.eulerAngles.y);
        }
        var top=new Bounds(center,new(width+.45f,1.5f,depth+.45f));
        steps.Add(new Step { area=top,stand=stand,start=start,label=label });
        if(steps.Count>1)
        {
            var prev=steps[steps.Count-2].stand;
            var heading=Vector3.ProjectOnPlane(center-prev.position,Vector3.up);
            if(heading.sqrMagnitude>.1f) prev.rotation=Quaternion.LookRotation(heading);
        }
        int boards=Mathf.CeilToInt(width/.46f);
        float span=width/boards;
        for(int i=0;i<boards;i++)
            Bar(Timber,center+new Vector3(-width*.5f+span*(i+.5f),-.102f,0),new(span-.018f,.2f,depth));
        for(int sign=-1;sign<=1;sign+=2)
        {
            Bar(tint,center+new Vector3(0,-.18f,sign*(depth*.5f-.08f)),new(width,.37f,.175f));
            Bar(tint,center+new Vector3(sign*(width*.5f-.08f),-.18f,0),new(.175f,.37f,depth));
        }
    }

    public void Select(int choice)
    {
        if(onRoof || choice==route || body.bounds.min.y>Ground+2) return;
        route=choice;
        next=0;
        Hint=null;
        Marker=Checkpoint=null;
    }

    public int Tick()
    {
        if(onRoof) return 0;
        if(slip>=0)
        {
            slip+=Time.deltaTime;
            loose.localPosition=rest+new Vector3(0,-4.9f*slip*slip,-slip);
            loose.rotation=Quaternion.Euler(167*slip,34*slip,53*slip);
            if(slip>2)
            {
                loose.localPosition=rest;
                loose.rotation=Quaternion.identity;
                slip=-1;
            }
        }
        if(!body.enabled) return 0;
        var feet=body.bounds.center;
        feet.y=body.bounds.min.y;
        if(feet.y<Ground+2 && !player.IsClimbing() && !player.IsGraffitiMode())
        {
            if(next>0) { route=0;next=0;Marker=Checkpoint=null;Hint=null; }
            if(Input.GetKeyDown(KeyCode.Alpha1)) Select(1);
            else if(Input.GetKeyDown(KeyCode.Alpha2)) Select(2);
            else if(Input.GetKeyDown(KeyCode.Alpha3)) Select(3);
            else if((feet-scaffold[0].start.position).sqrMagnitude<6) Select(2);
            else if((feet-crane[0].start.position).sqrMagnitude<6) Select(3);
        }
        if(route<2) return 0;
        var steps=route==2 ? scaffold : crane;
        Step target=steps[next];
        if(body.isGrounded && target.area.Contains(root.InverseTransformPoint(feet)))
        {
            Checkpoint=target.stand;
            if(route==2 && next==2 && slip<0) slip=0;
            next++;
            if(next==steps.Count)
            {
                onRoof=true;
                Hint=null;
                Marker=null;
                return route;
            }
            target=steps[next];
        }
        bool climbing=player.IsClimbing();
        Marker=climbing ? target.stand : target.start;
        Hint=climbing ? "Mantén [W] para subir" : target.label;
        return 0;
    }

    public void Dispose()
    {
        if(root) Object.Destroy(root.gameObject);
        foreach(var mesh in meshes) if(mesh) Object.Destroy(mesh);
        foreach(var material in finishes) if(material) Object.Destroy(material);
    }
}
