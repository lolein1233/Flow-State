using System.Collections;

using TMPro;
using UnityEngine;

[DefaultExecutionOrder(240)]
public sealed class CiudadNuevaWorld : MonoBehaviour
{
    public CiudadNuevaMission mission;
    public CiudadNuevaIntro intro;
    public CiudadNuevaPaintBridge paint;
    public CiudadNuevaRielEncounter encounter;
    public FPSController player;
    public CharacterController body;
    public Camera view, ending;
    public TMP_Text prompt, subtitle;
    public CiudadNuevaWorldCue interactionCue;
    public GameObject operation, gate, latch, crate;
    public Transform whitewash;
    public Transform[] rollers, checkpoints;
    public Transform[] nameplates=System.Array.Empty<Transform>();
    readonly RaycastHit[] hits=new RaycastHit[40];
    Vector3 whiteScale,whiteCenter;
    bool heardLata,showingCleanup;
    float nextWitnessCheck;
    float expires,fallApex,previousHeight;
    CiudadNuevaPoint focused;
    string previousPrompt;
    string focusedAction, previousFocusedHint;
    Vector3 focusedMarker;
    SprayResourceSystem supplies;
    DiegeticMusicPlayer music;

    void Start(){
        whiteScale=whitewash.localScale;whiteCenter=whitewash.position;
        supplies=player.GetComponent<SprayResourceSystem>();
        music=player.GetComponent<DiegeticMusicPlayer>();
        GraffitiSurfaceCanvas.StampApplied+=ObservePaint;
        encounter.Resolved+=Resolved;encounter.Defeated+=Defeated;
        encounter.Feedback+=Say;encounter.AttentionChanged+=mission.RecordAttention;
        mission.Changed+=Sync;mission.ChapterReset+=ResetWorld;
        encounter.RestoreAttention(mission.LocalAttention);
        Restore(); Sync();
        if (mission.Act == CnAct.Offer && (!intro || !intro.IsActive)) InviteToWorkshop();
    }
    void LateUpdate()
    {
        Transform cameraTransform=ending.enabled?ending.transform:view.transform;
        PresentInteraction();
        foreach (var plate in nameplates)
        {
            if (!plate || !plate.parent.gameObject.activeInHierarchy) continue;
            Vector3 direction=plate.position-cameraTransform.position;
            bool close=direction.sqrMagnitude<144f;
            if (plate.gameObject.activeSelf!=close) plate.gameObject.SetActive(close);
            direction.y=0f;
            if (close && direction.sqrMagnitude>.01f) plate.rotation=Quaternion.LookRotation(direction);
        }
    }

    void PresentInteraction()
    {
        if (interactionCue == null) return;
        if (PauseMenuController.GameplayInputBlocked || ending.enabled)
        {
            interactionCue.Hide(true);
            return;
        }

        if (intro && intro.IsActive)
        {
            if (intro.TryGetInteraction(out var marker, out var action))
                interactionCue.Show(view, marker, action);
            else
                interactionCue.Hide();
            return;
        }

        if (focused && !string.IsNullOrEmpty(focusedAction))
            interactionCue.Show(view, focusedMarker, focusedAction);
        else
            interactionCue.Hide();
    }

    void OnDestroy(){
        GraffitiSurfaceCanvas.StampApplied-=ObservePaint;
        if(mission){mission.Changed-=Sync;mission.ChapterReset-=ResetWorld;}
        if(encounter){encounter.Resolved-=Resolved;encounter.Defeated-=Defeated;encounter.Feedback-=Say;if(mission)encounter.AttentionChanged-=mission.RecordAttention;}
    }
    void ObservePaint(GraffitiSurfaceCanvas canvas, Vector3? hit){
        if (!hit.HasValue || Time.time<nextWitnessCheck || (intro && intro.IsActive)) return;
        nextWitnessCheck=Time.time+1f;
        encounter.ObserveMark(hit.Value,3f);
    }
    void Restore(){
        Transform target = intro && intro.IsActive
            ? intro.Entrance
            : System.Array.Find(checkpoints, t => t.name == mission.CheckpointId);
        if(!target)return;
        player.SetGraffitiMode(false);
        player.TeleportTo(target.position+Vector3.up*(body.height*player.transform.lossyScale.y*.5f+.07f),target.rotation);
        previousHeight=fallApex=player.transform.position.y;
    }
    internal void ContinueFromIntro()
    {
        Restore();
        InviteToWorkshop();
    }

    void InviteToWorkshop() => Say("Ciudad Nueva, 1993. Lata te espera en el taller. Acércate y pulsa E para hablar.");

    void ResetWorld(){
        StopAllCoroutines();ending.enabled=false;view.enabled=true;player.SetPauseInputSuspended(false);showingCleanup=false;heardLata=false;
        encounter.StopEncounter();Restore();Sync();
    }
    void Resolved(bool defended){mission.ResolveEncounter(defended?CnOutcome.Defended:CnOutcome.Escaped);Say("Desde la plaza sube olor a cal. Vuelve por las gradas.");}
    void Defeated(){Restore();encounter.StopEncounter();encounter.Begin((int)mission.Decision);Say("Recuperaste el aliento. Tu pieza sigue en el cartel.");}
    void Sync(){
        gate.SetActive(!mission.Has(CnEvent.Latch));latch.SetActive(gate.activeSelf);
        crate.SetActive(!mission.Has(CnEvent.BoxPickup));
        bool revealed=mission.Has(CnEvent.CleanupFinished);
        operation.SetActive(revealed||mission.Has(CnEvent.PlazaReturn));
        if(!showingCleanup)Erase(revealed?1f:0f);
        if(mission.Act==CnAct.Conflict&&!encounter.IsRunning)encounter.Begin((int)mission.Decision);
        if(!revealed&&!showingCleanup&&mission.Has(CnEvent.PlazaReturn))StartCoroutine(Cleanup());
    }
    void Erase(float amount){
        whitewash.gameObject.SetActive(amount>.001f);
        whitewash.localScale=new Vector3(whiteScale.x*amount,whiteScale.y,whiteScale.z);
        whitewash.position=whiteCenter+Vector3.left*(whiteScale.x*(1-amount)*.5f);
    }
    IEnumerator Cleanup(){
        showingCleanup=true;Say("Eliana: «Mira el muro junto al puente. Otra vez la cuadrilla.»");
        for(float t=0;t<12;t+=Time.deltaTime){
            Erase(t/12);foreach(var roller in rollers)roller.localRotation=Quaternion.Euler(13*Mathf.Sin(t*2.4f),0,0);
            if(t>=3&&t-Time.deltaTime<3)Say("Valdés: «No estamos borrando arte. Estamos recuperando espacios que nadie les entregó».");
            if(t>=8&&t-Time.deltaTime<8)Say("Pipa, de RIEL: «Ese muro lo pintó mi hermana. ¿También van a decir que era de ellos?»");
            yield return null;
        }
        showingCleanup=false;Erase(1);mission.Signal(CnEvent.CleanupFinished);
    }
    public void Say(string line){subtitle.text=line;expires=Time.time+Mathf.Clamp(line.Length*.073f,4,12);}
    public void Visit(CiudadNuevaPoint p){
        if(p.action==CnEvent.UpperPlatform && mission.Act==CnAct.Explore)mission.Signal(CnEvent.TowerPerimeter);
        if(mission.Signal(p.action)&&!string.IsNullOrEmpty(p.line))Say(p.line);
    }
    void Update(){
        focused = null;
        if(!mission||PauseMenuController.GameplayInputBlocked||ending.enabled){SetPrompt("");return;}
        if(Time.time>expires && subtitle.text.Length>0)subtitle.text="";
        float y=player.transform.position.y;
        if(Mathf.Abs(y-previousHeight)>10f)fallApex=y;
        previousHeight=y;
        if(body.isGrounded||player.IsClimbing()||player.IsParkouring())fallApex=y;else fallApex=Mathf.Max(fallApex,y);
        if(y<5 || fallApex-y>20){Restore();if (!intro || !intro.IsActive) Say("Vuelves al último descanso seguro.");}
        if (intro && intro.IsActive){SetPrompt("");return;}
        if(!player.canMove||player.IsGraffitiMode()||player.IsParkouring()||player.IsClimbing()||(music&&music.IsOpen())){SetPrompt("");return;}
        focused=Focus();
        string hint = focused ? focused.prompt : "";
        if (focused && focused.name == "CN_A04_ArtworkConfirmation")
            hint = interactionCue == null ? paint.PreviewText + "   [E] Confirmar" : "Confirmar obra";
        if (focused && focused.action == CnEvent.Accept && heardLata && mission.Act == CnAct.Offer)
            hint = "[E] Aceptar Pisar el cielo";
        if (interactionCue == null || !focused)
            SetPrompt(!focused && encounter.IsRunning ? encounter.ControlsHint : hint);
        else
        {
            if (previousFocusedHint != hint)
            {
                focusedAction = hint.StartsWith("[E] ", System.StringComparison.Ordinal) ? hint.Substring(4) : hint;
                previousFocusedHint = hint;
            }
            SetPrompt(focused.name == "CN_A04_ArtworkConfirmation" ? paint.PreviewText : "");
        }

        if (focused && Input.GetKeyDown(KeyCode.E)) Use(focused);
    }
    void SetPrompt(string s){if(s!=previousPrompt){previousPrompt=s;prompt.text=s;}}
    CiudadNuevaPoint Focus(){
        var ray=view.ViewportPointToRay(new Vector3(.5f,.5f));
        int count=Physics.SphereCastNonAlloc(ray,.23f,hits,12,~0,QueryTriggerInteraction.Ignore);
        float best=float.MaxValue;Collider nearest=null;
        for(int i=0;i<count;i++){
            var h=hits[i];if(h.transform.IsChildOf(player.transform)||h.distance>=best)continue;
            nearest=h.collider;best=h.distance;
        }
        if (!nearest) return null;
        var point=nearest.GetComponentInParent<CiudadNuevaPoint>();
        if (!point || point.volume || (nearest.ClosestPoint(body.bounds.center) - body.bounds.center).sqrMagnitude > 5.2f * 5.2f)
            return null;
        Bounds bounds = nearest.bounds;
        focusedMarker = new Vector3(bounds.center.x, bounds.max.y + 0.36f, bounds.center.z);
        return point;
    }
    public void Use(CiudadNuevaPoint p){
        if(p.name=="CN_A04_ArtworkConfirmation"){if(!paint.TryConfirm())Say(paint.PreviewText);return;}
        switch(p.action){
            case CnEvent.Accept:
                if(mission.Act==CnAct.Homecoming){
                    mission.Signal(CnEvent.Debrief);Say(ClosingLine());StartCoroutine(FinalShot());return;}
                if(mission.Act!=CnAct.Offer){Say(CiudadNuevaNotes.Objective(mission.State));return;}
                if(!heardLata){heardLata=true;Say(p.line);return;}
                mission.Signal(CnEvent.Accept);Say("Lata: «Ya, Maikol. Arma la lata y sal cuando estís listo»." );return;
            case CnEvent.Nina:
                if(mission.Has(CnEvent.CleanupFinished)){Say("Nina: «Anda a mirar desde la fuente. Tu pieza todavía está arriba. La de abajo ya no».");return;}
                if(encounter.AttentionTier>=2){Say("Nina: «Corrió la voz en el quiosco. Mejor vuelve por los techos y deja que se calme la cosa».");return;}
                break;
            case CnEvent.ServiceRoad:
                if(mission.Decision!=CnDecision.None){
                    Say(mission.Decision==CnDecision.Overpaint?"RIEL: «Te vi tapar nuestras letras. La próxima, habla primero».":mission.Decision==CnDecision.Respect?"RIEL: «Dejaste nuestra pieza al lado de la tuya. Eso se respeta».":"RIEL: «Desde acá se ve dónde les contestaste. La franja blanca era de la cuadrilla».");
                    return;
                }
                if(encounter.AttentionTier>=1){Say("RIEL: «Te andan buscando por la pasarela. Ya me preguntaron dos veces por tu firma».");return;}
                break;
            case CnEvent.Map:mission.OpenJournal();return;
            case CnEvent.Supplies:if(!supplies)supplies=player.GetComponent<SprayResourceSystem>();if(supplies)supplies.Restock();break;
            case CnEvent.Kiosk:
                if(mission.Has(CnEvent.BoxPickup) && mission.Signal(CnEvent.BoxDelivery)){Say("Quiosquero: «¡Esa misma! Las boquillas que separé son tuyas».");if(supplies)supplies.Restock();return;}
                if(mission.Has(CnEvent.BoxDelivery)){Say("Quiosquero: «Gracias por lo de la caja, Maikol».");return;}break;
            case CnEvent.BoxPickup:if(!mission.Has(CnEvent.Kiosk)){Say("Una caja del quiosco. El dueño está en la plaza.");return;}break;
            case CnEvent.Neighbor:if(!mission.Has(CnEvent.Mural)){Say("Eliana: «Mira primero qué le hicieron al muro acá al lado».");return;}break;
            case CnEvent.Latch:if(Vector3.Dot(player.transform.position-p.transform.position,Vector3.forward)>0){Say("El pestillo se abre desde el andén interior.");return;}break;
        }
        mission.Signal(p.action);if(!string.IsNullOrEmpty(p.line))Say(p.line);
    }
    string ClosingLine(){
        string reply=mission.Decision==CnDecision.Overpaint?"Creí que pisarlos arreglaba algo. Mientras tanto nos borran a todos.":mission.Decision==CnDecision.Respect?"Dejaste su pieza en pie. Después de lo de la plaza, empiezo a entenderte.":"Arriba quedó claro quién anda tapando los muros.";
        return "Lata: «"+reply+(mission.Outcome==CnOutcome.Escaped?" Hiciste bien en volver».":" Ya tuvimos suficiente pelea».");}
    IEnumerator FinalShot(){
        yield return new WaitForSeconds(1);ending.enabled=true;view.enabled=false;player.SetPauseInputSuspended(true);
        yield return new WaitForSeconds(4);ending.enabled=false;view.enabled=true;player.SetPauseInputSuspended(false);
    }
}

