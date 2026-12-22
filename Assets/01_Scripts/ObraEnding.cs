using UnityEngine;
using TMPro;
using System.Collections.Generic;

internal sealed partial class ObraSequence
{
    bool large, exposed, detected, evening;
    int ending, painted;
    StealthPatrol model;
    Transform block, municipal, roller, handle, reader, skater;
    RectTransform ticket;
    TMP_Text dialogue;
    AudioSource bgm;
    float oldVolume;
    bool rolling;
    Vector3 right, skateOrigin;
    Quaternion skateHeading;
    Transform court;
    Collider sign;
    GraffitiSurfaceCanvas primer;
    Material paint, blue;
    readonly List<Material> finishes=new();

    public void ConfigureStory(StealthPatrol actor,bool elaborate,bool seen)
    {
        model=actor;
        large=elaborate;
        exposed=seen;
    }

    Material Finish(Color32 color)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color=color;
        m.SetFloat("_Smoothness",.13f);
        finishes.Add(m);
        return m;
    }

    Transform Prop(string name,Vector3 pt,Vector3 size,Material ink,Transform parent=null,float angle=0)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.GetComponent<Collider>().enabled=false;
        obj.name=name;
        obj.transform.SetParent(parent ? parent:block,false);
        obj.transform.localPosition=pt;
        obj.transform.localScale=size;
        obj.transform.localRotation=Quaternion.Euler(0,angle,0);
        obj.GetComponent<Renderer>().sharedMaterial=ink;
        return obj.transform;
    }

    public void PrepareBlock(ObraBarrio scene,bool identified)
    {
        detected=identified;
        block=new GameObject("Brigada de aseo").transform;
        blue=Finish(new Color32(25,118,127,255));
        paint=Finish(new Color32(242,230,197,255));
        court=scene.cancha;
        reader=scene.lector;
        skater=scene.patinador;
        // La portada sólo sale en el plano animado, nunca colgada de Lucho.
        if(scene.diario) scene.diario.gameObject.SetActive(false);
        if(skater)
        {
            skateOrigin=skater.position;
            skateHeading=skater.rotation*Quaternion.Euler(0,-90,0);
            var animator=skater.GetComponent<Animator>();
            if(animator && animator.HasState(0,Animator.StringToHash("Base Layer.SkateRide")))
                animator.Play("Base Layer.SkateRide");
        }
        var radio=scene.radio;
        var song=GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
        if(radio && song && song.clip && song.isPlaying)
        {
            var speaker=radio.gameObject.AddComponent<AudioSource>();
            speaker.clip=song.clip;
            speaker.loop=true;
            speaker.volume=.38f;
            speaker.spatialBlend=1;
            speaker.minDistance=5;
            speaker.maxDistance=34;
            speaker.rolloffMode=AudioRolloffMode.Linear;
            speaker.timeSamples=song.timeSamples;
            radio.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency=330;
            radio.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=4300;
            speaker.Play();
        }
        BuildBrigade();
    }

    public void Skate()
    {
        if (!skater) return;
        float t=Time.time*1.15f;
        skater.SetPositionAndRotation(skateOrigin+skateHeading*new Vector3(3*Mathf.Sin(t),.04f,2*Mathf.Cos(t)),
            skateHeading*Quaternion.LookRotation(new Vector3(3*Mathf.Cos(t),0,-2*Mathf.Sin(t))));
    }

    void BuildBrigade()
    {
        right=Vector3.Cross(normal,Vector3.up);
        var actor=Object.Instantiate(model.GetComponentInChildren<Animator>(true),
            wall+normal*1.3f-Vector3.up*5.36f,Quaternion.LookRotation(-normal),block);
        actor.name="Brigada de aseo";
        actor.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        municipal=actor.transform;
        municipal.localScale=model.transform.lossyScale;
        roller=Prop("Rodillo",wall,new(1.78f,.39f,.39f),paint);
        handle=Prop("Pértiga",wall,Vector3.one,blue);
        municipal.gameObject.SetActive(false);
        roller.gameObject.SetActive(false);
        handle.gameObject.SetActive(false);
    }

    public void StartEnding(bool crew,Collider target)
    {
        ending=crew?2:1;
        sign=target;
        paused=rolling=false;
        secondShot=false;
        shutter.color=Color.black;
        LockShot();
        if(!crew)
        {
            var free=player.GetComponent<Pintando>();
            GraffitiSurfaceCanvas.BeginArtworkLayer(sign.transform);
            if(free) primer=GraffitiSurfaceCanvas.GetOrCreate(sign.transform,free.StampMaterial);
            municipal.gameObject.SetActive(true);
            roller.gameObject.SetActive(true);
            handle.gameObject.SetActive(true);
            Wash(0);
            if(address) sound.PlayOneShot(address,.115f);
            bgm=GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
            if (bgm) oldVolume=bgm.volume;
        }
        else
        {
            SecondEdition();
            ticket=Stripe(screen,0,-900,658,248,new Color32(249,231,169,255));
            Label(ticket,0,50,612,94,print,64,Ink).text="RADIO SUR";
            Label(ticket,0,-37,605,59,print,40,Ink).text="PASAJE LA RADIO 94    /    20 H";
            Label(ticket,0,-91,605,39,print,25,Ink).text="TRÁETE LA LIBRETA";
        }
        dialogue=Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle=FontStyles.Bold;
        dialogue.outlineWidth=.25f;
        dialogue.outlineColor=Color.black;
        dialogue.text="";
        shutter.transform.SetAsLastSibling();
    }

    const int Rows=28, Passes=10;
    void Wash(float u)
    {
        int total=Mathf.FloorToInt(Rows*Passes*u);
        Vector3 Spot(int i)
        {
            int strip=i/Rows;
            int row=i%Rows;
            if(strip%2!=0) row=Rows-1-row;
            return wall+right*((strip-4.5f)*1.716f)+Vector3.up*((row-13.5f)*.277f);
        }
        while(painted<total)
        {
            var point=Spot(painted++);
            if(primer && sign.Raycast(new Ray(point+normal*2,-normal),out var hit,3))
                primer.AddStamp(hit.point+normal*.006f,normal,right,1.93f,.53f,
                    new Color32(237,231,207,255),Vector4.zero,new Vector4(GraffitiContactPainter.PrimerStampMode,0,0,0));
        }
        var pt=Spot(Mathf.Min(total,Rows*Passes-1));
        var basePoint=wall+right*Mathf.Lerp(-7.42f,7.42f,u)+normal*1.06f-Vector3.up*5.36f;
        municipal.position=basePoint;
        var hand=basePoint+Vector3.up*1.88f-normal*.32f;
        roller.SetPositionAndRotation(pt+normal*.25f,Quaternion.LookRotation(-normal));
        var end=roller.position;
        handle.SetPositionAndRotation((end+hand)*.5f,Quaternion.LookRotation(end-hand));
        handle.localScale=new Vector3(.09f,.09f,(end-hand).magnitude);
    }

    void EndingShot()
    {
        if (ending==2) { CrewShot(); return; }
        if(bgm) bgm.volume=oldVolume*(1-.95f*Ease(time/2.2f)+.95f*Ease((time-8.1f)/1.6f));
        if(time<2.4f)
        {
            var eye=player.transform.position+Vector3.up*3.4f+new Vector3(-5,0,2);
            Shot(eye,wall,Mathf.Lerp(33,14,Ease(time/2.4f)),0);
            return;
        }
        if(!rolling)
        {
            sound.clip=Resources.Load<AudioClip>("Graffiti/FriccionRodillo");
            sound.loop=true;
            sound.volume=.46f;
            if(sound.clip) sound.Play();
            rolling=true;
        }
        var u=Mathf.Clamp01((time-2.4f)/6.3f);
        Wash(u);
        if (u>=1 && sound.loop) { sound.Stop(); sound.loop=false; sound.volume=1; if(rustle)sound.PlayOneShot(rustle,.37f); }
        var slide=Ease(u);
        Shot(wall+normal*(16+6*slide)+right*(-8+13*slide)+Vector3.up*(2+slide),
            wall+right*Mathf.Lerp(-5,0,slide)-Vector3.up,42,-2*motion*(1-slide));
    }

    void CrewShot()
    {
        FrontPage((time-3.95f)*1.28f);
        Vector3 At(float x,float y,float z) => court.TransformPoint(new Vector3(x,y+2,z));
        if(time<4.7f)
            Shot(At(2.65f,1.6f,6-3*Ease(time/4.7f)),At(0,0,-2),46,0);
        else if(time<9.3f)
            Shot(At(-.2f,.23f,1.75f),reader.position+Vector3.up*1.94f,36,0);
        else Shot(At(-.6f,.6f,4),At(1,0,0),42,0);
        dialogue.text=time<.48f ? "" : time<3.5f ? "¿Viste lo que pintaron arriba de la obra?" :
            time<5.8f ? "Dicen que fue un cabro solo." :
            time<8.45f ? (detected ? "Le sacaron hasta una foto." : "Y ni los pacos lo vieron.") :
            time<11.3f ? "¿Tú eres el de la máscara?" :
            "Pásate por la radio esta noche.";
        var handoff=Ease((time-11.3f)/.57f);
        ticket.anchoredPosition=new Vector2(78*(1-handoff),Mathf.Lerp(-890,-135,handoff));
        ticket.localRotation=Quaternion.Euler(0,0,6+12*motion*(1-handoff));
    }

    void FinishEnding()
    {
        if(ending==1)
        {
            Wash(1);
            if(bgm) bgm.volume=oldVolume;
            municipal.gameObject.SetActive(false);
            roller.gameObject.SetActive(false);
            handle.gameObject.SetActive(false);
        }
        sound.loop=false;
        sound.volume=1;
        sound.clip=null;
        if(dialogue) Object.Destroy(dialogue.gameObject);
        if(ticket) Object.Destroy(ticket.gameObject);
        ending=0;
    }

    void DisposeBlock()
    {
        if(block) Object.Destroy(block.gameObject);
        foreach(var m in finishes) Object.Destroy(m);
    }
}
