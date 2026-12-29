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
    Transform block, roller, reader, skater, note, arm, forearm, hand;
    Quaternion readerRest;
    RectTransform ticket;
    TMP_Text dialogue;
    AudioSource bgm;
    float oldVolume;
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
        roller=new GameObject("Rodillo").transform;
        roller.SetParent(block,false);
        municipal.Show(false);
        roller.gameObject.SetActive(false);
    }

    // Una sola toma: la brigada tapa la firma mientras la crew comenta, y Lucho entrega la nota.
    public void StartEnding(Collider target)
    {
        ending=1;
        sign=target;
        secondShot=false;
        shutter.color=Color.black;
        LockShot();
        var free=player.GetComponent<Pintando>();
        GraffitiSurfaceCanvas.BeginArtworkLayer(sign.transform);
        if(free) primer=GraffitiSurfaceCanvas.GetOrCreate(sign.transform,free.StampMaterial);
        municipal.Show(true);
        roller.gameObject.SetActive(true);
        MeasurePatch();
        Wash(0);

        readerRest=reader.rotation;
        reader.rotation=court.rotation*Quaternion.Euler(0,-35,0);
        foreach(var bone in reader.GetComponentsInChildren<Transform>())
            if(bone.name.EndsWith(":RightArm")) arm=bone;
            else if(bone.name.EndsWith(":RightForeArm")) forearm=bone;
            else if(bone.name.EndsWith(":RightHand")) hand=bone;
        note=Prop("Nota",Vector3.zero,new(.34f,.22f,.012f),Finish(NotePaper));
        note.gameObject.SetActive(false);
        BuildNote();

        Subtitle();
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

    // La brigada tapa sólo la pieza: franjas verticales del ancho del rodillo, con una pértiga que no cambia de largo.
    const int Rows=28, Seen=7;
    const float Walkway=5.36f, Lane=.74f, Nap=.13f, Hem=.1f, Sidestep=.55f, Grip=.7f, Sway=.24f;
    Bounds pieza;
    Rect patch;
    int lanes, covered, laps;
    float pole, step, lowHand, highHand, stance;

    // Un punto del cartel: x hacia la derecha de quien lo mira, y desde la pasarela, z hacia afuera.
    Vector3 OnBoard(float x,float y,float z) => wall+right*x+Vector3.up*(y-Walkway)+normal*z;

    void MeasurePatch()
    {
        var edge=sign.bounds.extents;
        float width=new Vector2(edge.x,edge.z).magnitude-.05f, half=1.4f, tall=.9f, x=0, y=2.9f;
        if(pieza.size.sqrMagnitude>.01f)
        {
            half=new Vector2(pieza.size.x,pieza.size.z).magnitude*.5f;
            tall=pieza.size.y*.5f;
            x=Vector3.Dot(pieza.center-wall,right);
            y=pieza.center.y-wall.y+Walkway;
        }
        // Abajo baja un poco más: ahí cuelgan los chorreos.
        patch=Rect.MinMaxRect(Mathf.Max(x-half-Hem,-width),Mathf.Max(y-tall-2.4f*Hem,Walkway-edge.y+.04f),
            Mathf.Min(x+half+Hem,width),Mathf.Min(y+tall+Hem,Walkway+edge.y-.04f));
        // Las franjas se montan un poco: así caben justo en la pieza.
        lanes=Mathf.Max(1,Mathf.CeilToInt(patch.width/Lane));
        step=lanes>1 ? (patch.width-Lane)/(lanes-1) : 0;
        // Si pintó medio cartel, cuando empieza la película ya llevan un buen pedazo.
        covered=Mathf.Max(0,lanes-Seen);
        laps=Mathf.Clamp(Mathf.FloorToInt(9.9f/(lanes-covered)),1,6);
        // El palo cruza por delante del pecho: con esa guata y esos brazos, más abajo no lo alcanza.
        float size=municipal.Root.lossyScale.y;
        lowHand=(1.7f+Mathf.Clamp((1.9f-patch.yMin)*.3f,0,.14f))*size;
        highHand=1.74f*size;
        pole=Mathf.Clamp(new Vector2(patch.yMax-highHand,2.7f).magnitude+Grip*.5f,3.2f,5.9f);
        stance=Mathf.Min((Away(0)+Away(1))*.5f,Mathf.Min(Away(0),Away(1))+Sway*size);
        BuildRoller();
    }

    float Bottom(int lane) => patch.yMin+.07f*Mathf.Sin(lane*2.4f+1);
    float Top(int lane) => patch.yMax+.07f*Mathf.Sin(lane*3.7f);
    float LaneAt(int lane) => patch.center.x+(lane-(lanes-1)*.5f)*step;
    // Cuánto se separa del muro el medio de las dos manos, con el rodillo a esa altura de la franja.
    float Away(float high)
    {
        float drop=Mathf.Lerp(patch.yMin,patch.yMax,high)-Mathf.Lerp(lowHand,highHand,high), arm=pole-Grip*.5f;
        return Mathf.Sqrt(Mathf.Max(.25f,arm*arm-drop*drop));
    }

    void BuildRoller()
    {
        foreach(Transform old in roller) Object.Destroy(old.gameObject);
        const float side=Lane*.5f+.05f;
        // El eje azul va por la pértiga, del rodillo a las manos.
        Transform Tube(string name,Vector3 at,float length,float thick,Material ink,Vector3 turn)
        {
            var tube=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tube.GetComponent<Collider>().enabled=false;
            tube.name=name;
            tube.transform.SetParent(roller,false);
            tube.transform.localPosition=at;
            tube.transform.localRotation=Quaternion.Euler(turn);
            tube.transform.localScale=new Vector3(thick,length*.5f,thick);
            tube.GetComponent<Renderer>().sharedMaterial=ink;
            return tube.transform;
        }
        Vector3 across=new(0,0,90), along=new(90,0,0);
        var iron=Finish(new Color32(78,84,92,255));
        Tube("Felpa",Vector3.zero,Lane,Nap*2,paint,across);
        Tube("Eje",new(side*.5f,0,0),side,.045f,iron,across);
        Tube("Brazo",new(side,0,.13f),.3f,.04f,iron,along);
        Tube("Cuello",new(side*.5f,0,.27f),side+.04f,.04f,iron,across);
        Tube("Mango",new(0,0,.42f),.32f,.085f,blue,along);
        Tube("Pértiga",new(0,0,(pole+.8f)*.5f),pole-.3f,.058f,Finish(new Color32(222,178,104,255)),along);
    }

    void Wash(float u)
    {
        int live=lanes-covered;
        float beat=laps+Sidestep, at=Mathf.Clamp01(u)*live*beat;
        int turn=Mathf.Min((int)(at/beat),live-1), lane=covered+turn;
        float local=at-turn*beat, moved=Mathf.Clamp01(local/Sidestep), stroke=Mathf.Max(0,local-Sidestep);
        int lap=Mathf.Min((int)stroke,laps-1);
        float run=Ease(stroke-lap);
        bool Rising(int lap) => lap%2==0;
        float high=Rising(turn*laps+lap) ? run : 1-run;

        int total=lane*Rows+(lap>0 ? Rows : Mathf.FloorToInt(run*Rows+.001f));
        while(painted<total)
        {
            int strip=painted/Rows, row=painted%Rows;
            if(strip>=covered && !Rising((strip-covered)*laps)) row=Rows-1-row;
            painted++;
            float x=LaneAt(strip), low=Bottom(strip), top=Top(strip);
            var point=OnBoard(x,Mathf.Lerp(low,top,(row+.5f)/Rows),0);
            if(primer && sign.Raycast(new Ray(point+normal*2,-normal),out var hit,3))
                primer.AddStamp(hit.point+normal*.006f,normal,right,Lane+.07f,(top-low)/Rows*2.4f,
                    new Color32(246,243,231,255),Vector4.zero,new Vector4(GraffitiContactPainter.PrimerStampMode,0,0,0));
        }

        // De una franja a la otra despega el rodillo y se corre un paso: primero el pie de ese lado, después el otro.
        int before=turn>0 ? lane-1 : lane;
        float slide=Ease(moved), from=LaneAt(before), to=LaneAt(lane), spot=Mathf.Lerp(from,to,slide);
        float height=Mathf.Lerp(Mathf.Lerp(Bottom(before),Bottom(lane),slide),Mathf.Lerp(Top(before),Top(lane),slide),high);
        float lift=turn>0 ? .2f*Mathf.Sin(Mathf.PI*moved) : .3f*(1-slide);
        var contact=OnBoard(spot,height,Nap+.01f+lift);
        float away=Away(high), palm=Mathf.Lerp(lowHand,highHand,high);
        var way=(OnBoard(spot,palm,Nap+away)-OnBoard(spot,height,Nap)).normalized;
        roller.SetPositionAndRotation(contact,Quaternion.LookRotation(way,Vector3.Cross(way,right)));

        // De costado: el hombro izquierdo al muro y el palo delante del pecho. La cadera va y vuelve con él.
        float size=municipal.Root.lossyScale.y, effort=Mathf.Sin(Mathf.PI*Mathf.Clamp01(stroke-lap)), sway=Mathf.Clamp((away-stance)/size,-Sway,Sway);
        municipal.Place(OnBoard(spot-.46f*size,0,stance+Nap+.1f*size),Quaternion.LookRotation(right).eulerAngles.y-8);
        var push=ObraActor.Pose.Stand;
        push.hips=new Vector3(sway,1.27f-.05f*Mathf.Abs(sway)-.02f*effort,.02f*effort);
        push.turn=new Vector3(0,0,-14*sway);
        push.bend=5+3*effort-4*high;
        push.left=new Vector3(-.26f,1.7f+.15f*high,.46f);
        push.right=new Vector3(.26f,1.62f,.46f);
        Vector3 Foot(float x,float z,float part)
        {
            part=Mathf.Clamp01(part);
            return new Vector3(x,.24f+(turn>0 ? .13f*Mathf.Sin(Mathf.PI*part) : 0),z+(Mathf.Lerp(from,to,Ease(part))-spot)/size);
        }
        push.leftFoot=Foot(-.34f,.05f,moved*1.9f-.9f);
        push.rightFoot=Foot(.34f,-.04f,moved*1.9f);
        municipal.Take(push);
        if(municipal.Look) municipal.Look.Mirar(contact,1);
        // En una pieza muy alta la cadera no alcanza: al bajar, el palo corre entre las manos.
        float held=Mathf.Min(pole,(stance+sway*size)/Mathf.Max(.2f,Vector3.Dot(way,normal))+Grip*.5f);
        municipal.Hold(0,contact+way*(held-Grip),way,Vector3.down,58);
        municipal.Hold(1,contact+way*held,way,Vector3.up,58);
    }

    const float CrewSeconds=18.8f, WashStart=.4f, WashEnd=9, CrewCut=9.4f, HandCut=11.6f, NoteAt=13.4f, TowerAt=15.7f;

    void EndingShot()
    {
        if (ending==3) { MarkShot(); return; }
        if (ending==4) { SiteShotNow(); return; }
        if (ending==5) { ArrestShot(); return; }
        if (ending==6) { InviteShot(); return; }
        if (ending==7) { MeetShot(); return; }
        if (ending==8) { HuntShot(); return; }
        Talk();
        CrewFaces(fenaFace,readerFace);
        if(time<CrewCut) { CoverMural(); return; }
        if(painted<Rows*lanes) CoverMural();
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
        float u=Mathf.Clamp01((time-WashStart)/(WashEnd-WashStart));
        Wash(u);
        float size=Mathf.Max(patch.width*.8f,patch.height), x=patch.center.x, y=patch.center.y;
        if(time<5)
        {
            // De costado, para que el cuerpo no tape la pieza: se ve lo que falta y lo que ya no está.
            float near=Ease(time/5);
            Shot(OnBoard(x+3.6f-.7f*near+size*.3f,y+.5f,4.2f+size*.75f-.5f*near),OnBoard(x-.1f,Mathf.Lerp(y,1.9f,.42f),.75f),44,0);
            return;
        }
        // Y de lejos: un parche blanco en medio de un cartel entero.
        float slide=Ease((time-5)/4.4f);
        Shot(OnBoard(x*.4f-6.5f+2*slide,Walkway+1.2f+slide,13.5f+3*slide),OnBoard(x*.45f,Walkway-1.3f,0),42,0);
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
            ticket.gameObject.SetActive(true);
        float open=Ease((time-NoteAt)/.5f);
        ticket.localScale=Vector3.one*Mathf.Lerp(.15f,1,open);
        ticket.anchoredPosition=new Vector2(0,Mathf.Lerp(-20,20,open));
        ticket.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(8,-3,open));
    }

    void FinishEnding()
    {
        // Al salir de la escena a mitad de película ya no queda nada que ordenar.
        if(ending==1 && block)
        {
            Wash(1);
            municipal.Show(false);
            roller.gameObject.SetActive(false);
            reader.rotation=readerRest;
            if(note) Object.Destroy(note.gameObject);
            if(lamps) lamps.Alcance=lampReach;
            lamps=null;
            if(moon) Object.Destroy(moon.gameObject);
        }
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
