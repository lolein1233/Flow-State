using UnityEngine;

// Route choices and consequences are local to this run. The reputation system owns the receipts.
public sealed partial class ObraMission
{
    ObraAscent ascent;
    ObraMorning morning;
    QuickGraffitiPiece lastPiece;
    int climb = 1;
    float dawn;
    bool spotted;
    Transform court, conversation;
    [System.NonSerialized] internal bool recordProgress = true;

    void ClimbRoute()
    {
        // La pasarela del cartel es larga: vale subirse por cualquier punto.
        if (OnWalkway && body.isGrounded && !player.IsClimbing() && !player.IsParkouring() && PlanarDistance(billboardMarker) < 11)
        {
            recovery = interior[interior.Length-1].target;
            ChangeStep(Step.Sign);
            return;
        }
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
        morning ??= new ObraMorning(transform.position);
        dawn = Mathf.Min(1,dawn + Time.deltaTime/32);
        morning.Tick(dawn);
    }

    void Reward(string receipt,int fame,int respect)
    {
        if (!recordProgress) return;
        ReputationSystem.GrantMissionReward("primeraMarca."+receipt,new Vector3(fame,respect,0));
        if (receipt == "crew")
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
            case Step.Leave: RunFromGuards(); break;
            case Step.Explore: ResetStreet(); ChangeStep(Step.Escape); break;
            case Step.Court:
                recovery=court;
                ChangeStep(Step.Car);
                Reward("crew",2,4);
                break;
            case Step.Car:
                recovery=techoAuto.transform;
                ChangeStep(Step.Alley);
                break;
            case Step.Roof: StartCoroutine(Finish()); break;
        }
    }

    // Del último techo, directo a los dos personajes de la calle.
    void ReachCrew()
    {
        court=barrio.cancha;
        conversation=barrio.conversacion;
        sequence.PrepareBlock(barrio,spotted);
        Reward("fuga",spotted ? 5 : 2,spotted ? 0 : 5);
        recovery=barrio.bajada;
        ChangeStep(Step.Court);
    }

    [Tooltip("La misma burbuja con [E] de los útiles, sobre los personajes con los que se habla.")]
    [SerializeField] CiudadNuevaWorldCue burbujaCrew;
    bool CanTalk => CurrentStep == Step.Court && !player.IsGraffitiMode() && body.isGrounded && Near(court,5);

    void VisitCrew()
    {
        if (CanTalk && Input.GetKeyDown(KeyCode.E)) TalkToCrew();
    }

    // De cerca manda la burbuja; de lejos, el rastro y su máscara.
    bool OfferTalk(bool blocked)
    {
        if (!burbujaCrew) return false;
        bool offer = !blocked && CanTalk;
        if (offer) burbujaCrew.Show(view,(barrio.lector.position+invitacion.fena.position)*.5f+Vector3.up*3.9f,"Hablar");
        else burbujaCrew.Hide();
        return offer;
    }

    void TalkToCrew()
    {
        // The approach is open on all sides. Keep the reader's close-up clear.
        player.TryTeleportToGround(conversation);
        fallPeak=player.transform.position.y;
        sequence.StartEnding(billboard);
    }

    [Header("Camino a la Torre Pardel")]
    [Tooltip("Centro del paso nivel. Hay que cruzar por arriba para que valga.")]
    [SerializeField] Transform pasarela;
    [Tooltip("El objeto va en el suelo, al pie del auto; su caja cubre el techo. Muévelo a otro vehículo para cambiar la meta.")]
    [SerializeField] BoxCollider techoAuto;

    void HeadToCar()
    {
        if (!body.isGrounded || player.IsGraffitiMode()) return;
        if (routeIndex == 0)
        {
            if (!Near(pasarela,8)) return;
            recovery=pasarela;
            routeIndex=1;
            return;
        }
        var foot = body.bounds.center;
        foot.y = Feet+.1f;
        if ((techoAuto.ClosestPoint(foot)-foot).sqrMagnitude > .0001f) return;
        Reward("auto",1,2);
        // Turno de Ciudad Clara: mismo uniforme que los guardias de la obra.
        if (!whistle) whistle = Whistle();
        if (!uniform) uniform = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color32(24,34,66,255) };
        sequence.ShowArrest(detencion,barrio.lector,uniform,whistle,quick.artworkMaterial,quick.library);
    }

    [Header("El callejón")]
    [Tooltip("Lo que usa la película de la detención.")]
    [SerializeField] ObraSequence.Arresto detencion;
    [Tooltip("El borde del muro de ladrillo, el suelo al otro lado y el pie de las cornisas, hacia el este.")]
    [SerializeField] Transform[] callejon;

    void HeadDownAlley()
    {
        if (!body.isGrounded) return;
        // Vale desde que pisa el callejón, caiga donde caiga.
        if (routeIndex < 2 && Feet < callejon[1].position.y+1.2f && player.transform.position.z < callejon[0].position.z-1)
        {
            recovery=callejon[1];
            routeIndex=2;
        }
        else if (routeIndex == 0 && Feet > callejon[0].position.y-.6f && Near(callejon[0],4)) routeIndex=1;
        if (routeIndex < 2 || !Near(callejon[2],5)) return;
        recovery=callejon[2];
        Reward("callejon",0,3);
        if (subida.Length > 0) { ChangeStep(Step.Ledge); return; }
        Debug.LogWarning("La escena abierta no trae las cornisas: vuelve a abrir Obra_L01 sin guardar la que está en memoria.",this);
        escapedAt=Time.time;
        ChangeStep(Step.FreePractice);
    }

    [Header("La subida por las cornisas")]
    [Tooltip("Contenedor, bordes y balcón, en el orden en que se suben.")]
    [SerializeField] Transform[] subida;

    Cornisa lastLedge;
    float lastLedgeAt;
    int savedIndex = -1;

    // Desde lo alto no se espera a tocar la calle: se vuelve al último borde seguro.
    bool CatchFall()
    {
        if (!lastLedge || body.isGrounded || player.IsClimbing() || player.IsParkouring() ||
            player.transform.position.y > lastLedge.Height-9) return false;
        ResetToCheckpoint();
        return true;
    }

    // En práctica libre la fachada sigue siendo segura y los carteles siguen contando.
    void PracticeOnFacade()
    {
        TagFreeWalls();
        if (CatchFall()) return;
        if (player.Ledge && player.Ledge.Height > callejon[2].position.y+9)
        {
            lastLedge=player.Ledge;
            lastLedgeAt=player.LedgeAt;
        }
        else if (body.isGrounded) lastLedge=null;
    }

    void ClimbLedges()
    {
        TagFreeWalls();
        if (player.IsGraffitiMode()) return;
        if (CatchFall()) return;
        int next = ReachedPoint(subida,routeIndex);
        if (player.Ledge && routeIndex != savedIndex && routeIndex > FirstCheckpoint)
        {
            savedIndex=routeIndex;
            lastLedge=player.Ledge;
            lastLedgeAt=player.LedgeAt;
        }
        if (next < subida.Length) routeIndex=next;
        else if (body.isGrounded && !player.IsClimbing() && !player.IsParkouring())
        {
            escapedAt=Time.time;
            Reward("cornisas",1,3);
            ReachRoof();
            return;
        }
        // De vuelta en el suelo se empieza otra vez.
        if (body.isGrounded && !player.IsClimbing() && Feet < callejon[2].position.y+1.2f) { routeIndex=0; lastLedge=null; }
    }

    // Los primeros bordes están a un salto del suelo; de ahí en adelante se guarda cada tramo.
    const int FirstCheckpoint = 4;

    // Vale el punto más alto que ya tenga a mano. Devuelve el que sigue.
    int ReachedPoint(Transform[] points, int from)
    {
        var chest = player.transform.position+Vector3.up*.6f;
        for (int i=points.Length-1; i>=from; i--)
            if ((points[i].position-chest).sqrMagnitude < 2.7f*2.7f) return i+1;
        return from;
    }

    void ShowClimb(string goal)
    {
        const string title = "POR LA CORNISA";
        if (player.IsOnLedge || player.IsParkouring()) sticker.Show(title,goal,player.LedgeHintTo(CurrentMarker().position));
        else sticker.Show(title,"Cuélgate del borde",player.LedgeInReach ? "[ESPACIO]   Salta" : "Acércate al muro");
    }

    void ShowLedges()
    {
        if (ShowFreeWall(player.IsGraffitiMode())) return;
        if (routeIndex == 0 && !player.IsOnLedge) sticker.Show("POR LA CORNISA","Trepa al basurero",Near(subida[0],7) ? GrabHint : TrailHint);
        else ShowClimb("Sube a la azotea");
    }

    void ShowAlley()
    {
        string action = routeIndex == 0 ? "Salta el muro" : routeIndex == 1 ? "Baja al callejón" : "Huye por el callejón";
        sticker.Show("SIN QUE TE VEAN",action,routeIndex > 1 ? TrailHint : routeIndex == 1 ? "[ESPACIO]   Salta" :
            Feet < techoAuto.bounds.min.y ? "Sube al auto rojo" : GrabHint);
    }

    void ShowCar()
    {
        if (routeIndex == 0)
            // Del otro lado y por la calzada, el paso nivel sigue pendiente.
            sticker.Show("A LA TORRE PARDEL",player.transform.position.z < pasarela.position.z-22 ? "Sube a la pasarela" : "Cruza la pasarela",TrailHint);
        else sticker.Show("EL AUTO ROJO","Súbete al techo",Vector3.Distance(player.transform.position,techoAuto.bounds.center) < 7 ? player.IsOnLedge ? player.LedgeHint : "[ESPACIO]   Salta" : TrailHint);
    }
}
