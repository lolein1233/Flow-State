using UnityEngine;
using TMPro;
using System.Collections.Generic;

internal sealed partial class ObraSequence
{
    bool large, exposed, detected;
    int ending, painted;
    Rostro readerFace, fenaFace;
    Mirada readerLook;
    ObraActor municipal;
    Transform block, roller, handle, reader, skater, note, arm, forearm, hand;
    Quaternion readerRest;
    RectTransform ticket;
    TMP_Text dialogue;
    AudioSource bgm;
    float oldVolume;
    bool rolling;
    Vector3 right, skateOrigin;
    Quaternion skateHeading;
    Transform court, towerView;
    Collider sign;
    GraffitiSurfaceCanvas primer;
    Material paint, blue;
    readonly List<Material> finishes=new();

    public void ConfigureStory(bool elaborate,bool seen)
    {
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

    public void PrepareBlock(ObraBarrio scene,Transform fena,bool identified)
    {
        detected=identified;
        block=new GameObject("Brigada de aseo").transform;
        blue=Finish(new Color32(25,118,127,255));
        paint=Finish(new Color32(242,230,197,255));
        court=scene.cancha;
        towerView=scene.vistaTorre;
        reader=scene.lector;
        readerFace=reader.GetComponentInChildren<Rostro>();
        fenaFace=fena.GetComponentInChildren<Rostro>();
        readerLook=reader.GetComponentInChildren<Mirada>();
        skater=scene.patinador;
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
        municipal=new ObraActor("Brigada de aseo",Cast.brigada,block);
        roller=Prop("Rodillo",wall,new(1.78f,.39f,.39f),paint);
        handle=Prop("Pértiga",wall,Vector3.one,blue);
        municipal.Show(false);
        roller.gameObject.SetActive(false);
        handle.gameObject.SetActive(false);
    }

    // Una sola toma: la brigada tapa la firma mientras la crew comenta, y Lucho entrega la nota.
    public void StartEnding(Collider target)
    {
        ending=1;
        sign=target;
        paused=rolling=false;
        secondShot=false;
        shutter.color=Color.black;
        LockShot();
        var free=player.GetComponent<Pintando>();
        GraffitiSurfaceCanvas.BeginArtworkLayer(sign.transform);
        if(free) primer=GraffitiSurfaceCanvas.GetOrCreate(sign.transform,free.StampMaterial);
        municipal.Show(true);
        roller.gameObject.SetActive(true);
        handle.gameObject.SetActive(true);
        Wash(0);
        if(address) sound.PlayOneShot(address,.115f);
        bgm=GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
        if (bgm) oldVolume=bgm.volume;

        readerRest=reader.rotation;
        reader.rotation=court.rotation*Quaternion.Euler(0,-35,0);
        foreach(var bone in reader.GetComponentsInChildren<Transform>())
            if(bone.name.EndsWith(":RightArm")) arm=bone;
            else if(bone.name.EndsWith(":RightForeArm")) forearm=bone;
            else if(bone.name.EndsWith(":RightHand")) hand=bone;
        note=Prop("Nota",Vector3.zero,new(.34f,.22f,.012f),Finish(NotePaper));
        note.gameObject.SetActive(false);
        BuildNote();

        dialogue=Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle=FontStyles.Bold;
        dialogue.outlineWidth=.25f;
        dialogue.outlineColor=Color.black;
        dialogue.text="";
        shutter.transform.SetAsLastSibling();
    }

    static readonly Color32 NotePaper=new(249,231,169,255);

    void BuildNote()
    {
        ticket=Panel("Nota",screen,0,0,760,450);
        Stripe(ticket,9,-11,760,450,new Color32(12,8,20,150));
        Stripe(ticket,0,0,760,450,NotePaper);
        for(int i=0;i<6;i++) Stripe(ticket,0,118-58*i,760,2,new Color32(112,160,206,130));
        Stripe(ticket,-304,0,3,450,new Color32(214,72,66,170));
        // A mano y con lápiz pasta, apoyada en los renglones: la anotó la Feña.
        var hand=GraffitiBackpack.Lettering.TextFont;
        void Line(string copy,float rule,float size,float tilt)
        {
            var line=Label(ticket,30,0,620,size*1.3f,hand,size,new Color32(36,46,122,255));
            line.rectTransform.pivot=new Vector2(0,.5f);
            line.alignment=TextAlignmentOptions.BaselineLeft;
            line.text=copy;
            line.ForceMeshUpdate();
            line.rectTransform.anchoredPosition=new Vector2(-280,rule+4-line.textInfo.lineInfo[0].baseline);
            line.rectTransform.localRotation=Quaternion.Euler(0,0,tilt);
        }
        Line("Torre Pardel",60,112,1.2f);
        Line("Nos vemos en la azotea",-56,62,.6f);
        // Con la letra O: el cero de esta letra va tachado y parece un ocho.
        Line("2O h",-172,96,-1);
        ticket.gameObject.SetActive(false);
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
        municipal.Place(basePoint,Quaternion.LookRotation(-normal).eulerAngles.y);
        var hand=basePoint+Vector3.up*2.05f-normal*.34f;
        roller.SetPositionAndRotation(pt+normal*.25f,Quaternion.LookRotation(-normal));
        var end=roller.position;
        handle.SetPositionAndRotation((end+hand)*.5f,Quaternion.LookRotation(end-hand));
        handle.localScale=new Vector3(.09f,.09f,(end-hand).magnitude);
        // Las dos manos en la pértiga, con el cuerpo cargado hacia el muro.
        var push=ObraActor.Pose.Stand;
        push.bend=8;
        push.nod=-16;
        push.leftFoot=new Vector3(-.22f,.24f,.26f);
        push.rightFoot=new Vector3(.22f,.24f,-.22f);
        municipal.Take(push);
        municipal.GrabRight(hand);
        municipal.GrabLeft(hand+(end-hand).normalized*.55f);
    }

    const float CrewSeconds=18.8f, WashStart=.4f, WashEnd=9, CrewCut=9.4f, HandCut=11.6f, NoteAt=13.4f, TowerAt=15.7f;

    void EndingShot()
    {
        if (ending==3) { MarkShot(); return; }
        if (ending==4) { SiteShotNow(); return; }
        if (ending==5) { ArrestShot(); return; }
        if (ending==6) { InviteShot(); return; }
        if (ending==7) { MeetShot(); return; }
        if(bgm) bgm.volume=oldVolume*(1-.85f*Ease(time/1.2f)+.85f*Ease((time-CrewCut)/1.6f));
        Talk();
        CrewFaces(fenaFace,readerFace);
        if(time<CrewCut) { CoverMural(); return; }
        if(painted<Rows*Passes) CoverMural();
        // Alturas desde el suelo de la calle.
        Vector3 At(float x,float y,float z) => court.TransformPoint(new Vector3(x,y,z));
        if(time<HandCut)
        {
            Shot(At(.6f,2.3f,3.6f),At(-.4f,1.6f,-1),Mathf.Lerp(42,39,Ease((time-CrewCut)/2.2f)),0);
            return;
        }
        // Entran la cara del que habla y el papel.
        Shot(At(1.55f,2.15f,1.5f),At(-1.5f,2.02f,-.82f),Mathf.Lerp(42,35,Ease((time-HandCut)/1.8f)),0);
        // De perfil no se le ve la boca: se vuelve un poco hacia la cámara.
        if (readerLook) readerLook.Mirar(camera.transform.position,.35f*Ease((time-HandCut)/.7f));
        HandOver(At(-1.55f,1.75f,-.82f));
        if(towerView && time>TowerAt) TowerShot(time-TowerAt);
    }

    // Un latigazo del papel a la Torre Pardel: gira hacia ella, corta en pleno giro y cae encima con el lente cerrándose.
    void TowerShot(float t)
    {
        const float swing=.16f, land=.42f;
        if(!moon)
        {
            MoonLight(block,214);
            moon.intensity=0;
            if(rustle) sound.PlayOneShot(rustle,.55f);
            lamps=Object.FindFirstObjectByType<FarolesNocturnos>();
            if(lamps) { lampReach=lamps.Alcance; lamps.Alcance=330; }
        }
        ticket.anchoredPosition+=Vector2.down*1100*Ease(t/.2f);
        bool whip=motion>.5f;
        if(whip && t<swing)
        {
            camera.transform.rotation=Quaternion.Slerp(camera.transform.rotation,towerView.rotation,.5f*t/swing*(t/swing));
            camera.fieldOfView=Mathf.Lerp(camera.fieldOfView,66,t/swing);
            return;
        }
        moon.intensity=.9f;
        float fall=whip ? 1-Mathf.Pow(1-Mathf.Clamp01((t-swing)/land),3) : 1;
        // Sigue el mismo giro: entra desde el lado y se clava en la torre.
        camera.transform.SetPositionAndRotation(towerView.position,towerView.rotation*Quaternion.Euler(9*(1-fall),-46*(1-fall),0));
        camera.fieldOfView=Mathf.Lerp(66,40,fall)-3*Ease((t-swing-land)/2.4f);
    }

    void CoverMural()
    {
        if(!rolling)
        {
            sound.clip=Resources.Load<AudioClip>("Graffiti/FriccionRodillo");
            sound.loop=true;
            sound.volume=.46f;
            if(sound.clip) sound.Play();
            rolling=true;
        }
        float u=Mathf.Clamp01((time-WashStart)/(WashEnd-WashStart));
        Wash(u);
        if (u>=1 && sound.loop) { sound.Stop(); sound.loop=false; sound.volume=1; }
        if(time<5)
        {
            // De cerca: a un lado ya está blanco, al otro sigue la firma.
            float x=Mathf.Lerp(-7.42f,7.42f,u);
            Shot(wall+normal*9+right*(x+1.6f)+Vector3.up*.2f,wall+right*(x+1)-Vector3.up*.6f,46,0);
            return;
        }
        float slide=Ease((time-5)/4.4f);
        Shot(wall+normal*(16+4*slide)+right*Mathf.Lerp(-4,3,slide)+Vector3.up*(2+slide),wall-Vector3.up*.8f,42,0);
    }

    void Talk()
    {
        const string fena="<color=#FF6B5E>FEÑA</color>   ", tono="<color=#6FB7FF>TOÑO</color>   ";
        dialogue.text=time<.5f ? "" : time<2.7f ? fena+"Ya están tapando el de la obra." :
            time<5 ? tono+"Duró menos que el diario." :
            time<7.3f ? fena+"Dicen que fue un cabro solo." :
            time<CrewCut ? tono+(detected ? "Le sacaron hasta una foto." : "Y ni las cámaras lo pillaron.") :
            time<HandCut ? fena+"¿Tú eres el de la máscara?" :
            time<NoteAt+.3f ? tono+"Toma. La Feña te lo anotó." :
            fena+"Te esperamos en la Torre Pardel.";
    }

    // Lucho estira el brazo; al llegar, el papel pasa a primer plano para leerlo.
    void HandOver(Vector3 reach)
    {
        float stretch=Ease((time-HandCut-.2f)/.8f)*(1-Ease((time-NoteAt-.4f)/.7f));
        foreach(var bone in new[]{arm,forearm})
            if(bone && hand) bone.rotation=Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(hand.position-bone.position,reach-bone.position),stretch)*bone.rotation;
        bool held=time<NoteAt;
        if(note.gameObject.activeSelf!=held) note.gameObject.SetActive(held);
        if(held && hand) note.SetPositionAndRotation(hand.position+(reach-hand.position).normalized*.13f,
            Quaternion.LookRotation(camera.transform.forward+Vector3.down*.35f)*Quaternion.Euler(0,0,-8));
        if(held) return;
        if(!ticket.gameObject.activeSelf)
        {
            ticket.gameObject.SetActive(true);
            if(rustle) sound.PlayOneShot(rustle,.4f);
        }
        float open=Ease((time-NoteAt)/.5f);
        ticket.localScale=Vector3.one*Mathf.Lerp(.15f,1,open);
        ticket.anchoredPosition=new Vector2(0,Mathf.Lerp(-20,20,open));
        ticket.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(8,-3,open));
    }

    void FinishEnding()
    {
        if(ending==1)
        {
            Wash(1);
            if(bgm) bgm.volume=oldVolume;
            municipal.Show(false);
            roller.gameObject.SetActive(false);
            handle.gameObject.SetActive(false);
            reader.rotation=readerRest;
            if(note) Object.Destroy(note.gameObject);
            if(lamps) lamps.Alcance=lampReach;
            lamps=null;
            if(moon) Object.Destroy(moon.gameObject);
        }
        sound.loop=false;
        sound.volume=1;
        sound.clip=null;
        if(dialogue) Object.Destroy(dialogue.gameObject);
        if(ticket) Object.Destroy(ticket.gameObject);
        FinishSite();
        FinishArrest();
        FinishEncounter();
        ending=0;
        Mark=null;
    }

    void DisposeBlock()
    {
        if(block) Object.Destroy(block.gameObject);
        foreach(var m in finishes) Object.Destroy(m);
    }
}
