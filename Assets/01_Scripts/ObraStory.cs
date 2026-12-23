using UnityEngine;

// Route choices and consequences are local to this run. The reputation system owns the receipts.
public sealed partial class ObraMission
{
    ObraAscent ascent;
    ObraMorning morning;
    QuickGraffitiPiece lastPiece;
    int climb = 1;
    float dawn;
    bool spotted, onRoof;
    Transform stairs, lookout, court, courtExit, conversation;
    [System.NonSerialized] internal bool recordProgress = true;

    void ClimbRoute()
    {
        if (usarAndamiosInteriores)
        {
            TraverseInterior();
            return;
        }
        ascent ??= new ObraAscent(transform,player);
        if (climb == 1)
        {
            int choice = ascent.Tick();
            if (ascent.Checkpoint) recovery = ascent.Checkpoint;
            if (choice != 0)
            {
                climb = choice;
                routeIndex = interior.Length-3;
            }
            else if (ascent.Marker) return;
        }
        TraverseInterior();
    }

    void PaintMorning()
    {
        morning ??= new ObraMorning(workers[0], transform.position);
        dawn = Mathf.Min(1,dawn + Time.deltaTime/32);
        morning.Tick(dawn);
    }

    void Reward(string receipt,int fame,int respect)
    {
        if (!recordProgress) return;
        ReputationSystem.GrantMissionReward("primeraMarca."+receipt,new Vector3(fame,respect,0));
        if (CurrentStep == Step.FreePractice)
        {
            PlayerPrefs.SetInt("FS.Obra.Invited",1);
            PlayerPrefs.Save();
        }
    }

    void FinishSign()
    {
        bool elaborate = signCoverage.Count>=28 || paintBounds.size.magnitude>=4;
        bool exposed = dawn>=1;
        sequence.ConfigureStory(workers[0],elaborate,exposed);
        Reward("cartel",6,2);
        if (elaborate) Reward("pieza",4,4);
        if (usarAndamiosInteriores || climb>1) Reward("altura",0,3);
        if (climb==3) Reward("grua",2,5);
        if (dawn>=.7f) Reward("riesgo",3,0);
        if (exposed) Reward("identificado",2,-2);
    }

    void AfterFilm()
    {
        switch (CurrentStep)
        {
            case Step.Sign:
                morning?.Dispose();
                morning=null;
                BeginDescent();
                break;
            case Step.Explore: ChangeStep(Step.Escape); break;
            case Step.Lookout: ChangeStep(Step.Court); break;
            case Step.Court:
                escapedAt=Time.time;
                ChangeStep(Step.FreePractice);
                Reward("crew",2,4);
                break;
        }
    }

    void ReachLookout()
    {
        // If the separate entrance was removed, use the street side of the same passage.
        stairs=barrio.acceso ? barrio.acceso : barrio.bajada;
        lookout=barrio.mirador;
        courtExit=barrio.bajada;
        court=barrio.cancha;
        conversation=barrio.conversacion;
        sequence.PrepareBlock(barrio,spotted);
        Reward("fuga",spotted ? 5 : 2,spotted ? 0 : 5);
        if (chase.CutPower) Reward("luz",0,2);
        if (chase.Shortcut) Reward("balcon",0,3);
        ChangeStep(Step.Lookout);
    }

    void VisitBlock()
    {
        if (player.IsGraffitiMode() || !body.isGrounded || !Input.GetKeyDown(KeyCode.E)) return;
        UseBlock();
    }

    void UseBlock()
    {
        if (CurrentStep==Step.Lookout)
        {
            if (!Near(stairs,4) || !player.TryTeleportToGround(lookout)) return;
            onRoof=true;
            recovery=lookout;
            fallPeak=player.transform.position.y;
            sequence.StartEnding(false,billboard);
        }
        else if (onRoof)
        {
            if (!player.TryTeleportToGround(courtExit)) return;
            onRoof=false;
            recovery=courtExit;
            fallPeak=player.transform.position.y;
        }
        else if (Near(court,5))
        {
            // The approach is open on all sides. Keep the reader's close-up clear.
            player.TryTeleportToGround(conversation);
            sequence.StartEnding(true,billboard);
        }
    }
}
