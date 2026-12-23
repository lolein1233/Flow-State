using UnityEngine;
using System.Collections.Generic;

// Local dressing for the street west of the construction site.
internal sealed class ObraMorning
{
    readonly Transform root, bus, truck;
    readonly Light sun=RenderSettings.sun;
    readonly Color moon;
    readonly float intensity, volume;
    readonly Color sky=RenderSettings.ambientSkyColor, horizon=RenderSettings.ambientEquatorColor, floor=RenderSettings.ambientGroundColor, mist=RenderSettings.fogColor;
    readonly float haze=RenderSettings.fogDensity;
    readonly AudioSource music;
    readonly AudioClip diesel;
    readonly AudioSource motor;
    readonly List<Material> paints=new();
    readonly List<GameObject> windows=new();
    readonly List<Transform> wheels=new();
    Material Paint(Color32 c,bool unlit=false)
    {
        var mat=new Material(Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit"));
        mat.color=c;
        paints.Add(mat);
        return mat;
    }
    Transform Part(Transform parent,Vector3 point,Vector3 size,Material mat,PrimitiveType shape=PrimitiveType.Cube)
    {
        var o=GameObject.CreatePrimitive(shape);
        o.GetComponent<Collider>().enabled=false;
        o.GetComponent<Renderer>().sharedMaterial=mat;
        o.transform.SetParent(parent,false);
        o.transform.localPosition=point;
        o.transform.localScale=size;
        return o.transform;
    }

    public ObraMorning(StealthPatrol worker, Vector3 site)
    {
        root=new GameObject("Primera micro · 06 AM").transform;
        root.position=site;
        if(sun){moon=sun.color; intensity=sun.intensity;}
        music=GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
        if(music) volume=music.volume;
        var yellow=Paint(new(255,174,15,255));
        var black=Paint(new(23,29,37,255));
        var glass=Paint(new(60,88,103,255));
        var light=Paint(new(255,213,127,255),true);
        bus=new GameObject("Micro amarilla").transform;
        bus.SetParent(root,false);
        // One seamless low idle, heard from above when the bus passes the site.
        var samples=new float[22050];
        for(int i=0;i<samples.Length;i++)
        {
            float a=2*Mathf.PI*i/samples.Length;
            float phase=56*a+.29f*Mathf.Sin(a*3);
            samples[i]=(.46f*Mathf.Sin(phase)+.22f*Mathf.Sin(phase*2)+.09f*Mathf.Sin(phase*5))
                *(.7f+.26f*Mathf.Sin(a*14));
        }
        diesel=AudioClip.Create("Micro · diésel",samples.Length,1,samples.Length,false);
        diesel.SetData(samples,0);
        motor=bus.gameObject.AddComponent<AudioSource>();
        motor.clip=diesel;
        motor.loop=true;
        motor.spatialBlend=1;
        motor.rolloffMode=AudioRolloffMode.Linear;
        motor.minDistance=45;
        motor.maxDistance=129;
        motor.volume=0;
        motor.Play();
        Part(bus,new(0,2.8f,0),new(4.65f,3.77f,18),yellow);
        Part(bus,new(0,4.04f,0),new(4.7f,2.28f,17.94f),glass);
        Part(bus,new(0,5.38f,0),new(4.78f,.53f,18),yellow);
        Part(bus,new(0,2.43f,0),new(4.71f,.38f,18.06f),black);
        Part(bus,new(0,4,9.02f),new(4.32f,1.98f,.11f),glass);
        for(int i=-8;i<=8;i+=2)Part(bus,new(0,4,i),new(4.76f,2.19f,.14f),black);
        for(int side=-1;side<=1;side+=2)
        {
            Part(bus,new(1.68f*side,1.87f,9),new(.68f,.42f,.1f),light);
            foreach(int axle in new[]{-6,6})
            {
                var wheel=Part(bus,new(2.24f*side,1,axle),new(2,.37f,2),black,PrimitiveType.Cylinder);
                wheel.localRotation=Quaternion.Euler(0,0,90);
                wheels.Add(wheel);
            }
        }
        var car=GameObject.Find("Auto1");
        truck=new GameObject("Aseo municipal").transform;
        truck.SetParent(root,false);
        if(car)
        {
            var auto=Object.Instantiate(car,truck);
            foreach(var c in auto.GetComponentsInChildren<Collider>()) c.enabled=false;
            var r=auto.GetComponent<Renderer>();
            auto.transform.position+=truck.position-r.bounds.center+Vector3.up*r.bounds.extents.y;
            Part(truck,new(0,4.96f,0),new(1.36f,.45f,.68f),light);
        }
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Vector3 b=r.bounds.center-site;
            if(!r.name.StartsWith("Ventana_") || b.x<142.7f || b.x>146 || b.y<43 || b.z< -975 || b.z> -910)continue;
            var w=Part(root,b+Vector3.right*.2f,new(.045f,1.58f,2.45f),light);
            windows.Add(w.gameObject);
            if(windows.Count%5==1)
            {
                var actor=Object.Instantiate(worker.GetComponentInChildren<Animator>(true),site+b+new Vector3(.35f,-2.12f,0),
                    Quaternion.LookRotation(Vector3.right),root);
                actor.transform.localScale=Vector3.one*1.38f;
                foreach(var deco in actor.GetComponentsInChildren<MeshRenderer>()) deco.enabled=false;
                windows.Add(actor.gameObject);
            }
        }
    }

    public void Tick(float t)
    {
        if (sun)
        {
            sun.color=Color.Lerp(moon,new Color(1,.76f,.55f),t);
            // Same dawn whether the shift before it was dusk or full night.
            sun.intensity=Mathf.Lerp(intensity,1.15f,t);
        }
        Air(Color.Lerp(sky,new Color(.45f,.49f,.57f),t),Color.Lerp(horizon,new Color(.3f,.33f,.4f),t),
            Color.Lerp(floor,new Color(.17f,.185f,.23f),t),Color.Lerp(mist,new Color(.22f,.265f,.35f),t),Mathf.Lerp(haze,.0016f,t));
        if(music)music.volume=volume*(1+.33f*t);
        for(int i=0;i<windows.Count;i++)windows[i].SetActive(t*windows.Count>i);
        bus.localPosition=new Vector3(172,35,-1150+277*t);
        motor.volume=.24f*Mathf.Sin(Mathf.PI*t);
        foreach(var wheel in wheels)wheel.localRotation=Quaternion.Euler(t*15000,0,90);
        truck.localPosition=new Vector3(162,35,Mathf.Lerp(-1165,-991,Mathf.SmoothStep(0,1,(t-.34f)*1.55f)));
    }
    static void Air(Color sky,Color horizon,Color floor,Color mist,float haze)
    {
        RenderSettings.ambientSkyColor=sky;
        RenderSettings.ambientEquatorColor=horizon;
        RenderSettings.ambientGroundColor=floor;
        RenderSettings.fogColor=mist;
        RenderSettings.fogDensity=haze;
    }
    public void Dispose()
    {
        if(sun){sun.color=moon;sun.intensity=intensity;}
        Air(sky,horizon,floor,mist,haze);
        if(music)music.volume=volume;
        if(root)Object.Destroy(root.gameObject);
        if(diesel) Object.Destroy(diesel);
        foreach(var m in paints)Object.Destroy(m);
    }
}
