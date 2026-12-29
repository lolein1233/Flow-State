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
        sequence.ConfigureStory(elaborate,exposed);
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
            case Step.Alley: RunFromAgents(); break;
            case Step.Roof: StartCoroutine(Finish()); break;
        }
    }

    // De la cornisa, por el techo, a los dos personajes de la calle.
    void ReachCrew()
    {
        court=barrio.cancha;
        conversation=barrio.conversacion;
        sequence.PrepareBlock(barrio,invitacion.fena,spotted);
        Reward("fuga",spotted ? 5 : 2,spotted ? 0 : 5);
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
        sequence.ShowArrest(detencion,quick.artworkMaterial,quick.library);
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
            // Los que se llevaron al otro todavía están ahí.
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            sequence.ShowChase(callejon[1],Sprint);
            return;
        }
        else if (routeIndex == 0 && Feet > callejon[0].position.y-.6f && Near(callejon[0],4)) routeIndex=1;
        if (routeIndex < 2 || !Near(callejon[2],5)) return;
        recovery=callejon[2];
        Reward("callejon",0,3);
        if (subida.Length > 0) { ChangeStep(Step.Ledge); return; }
        Debug.LogWarning("La escena abierta no trae las cornisas: vuelve a abrir Obra_L01 sin guardar la que está en memoria.",this);
        escapedAt=Time.time;
        DismissGuards(false);
        ChangeStep(Step.FreePractice);
    }

    // Más adelante por el callejón y mirando a las cornisas: donde el jugador retoma el control, con ellos detrás.
    Transform sprint;
    Transform Sprint
    {
        get
        {
            if (sprint) return sprint;
            sprint=new GameObject("Callejón · Carrera").transform;
            sprint.SetParent(transform,false);
            var from=callejon[1].TransformPoint(1.2f,0,16);
            sprint.SetPositionAndRotation(from,Quaternion.LookRotation(Vector3.ProjectOnPlane(callejon[2].position-from,Vector3.up)));
            return sprint;
        }
    }

    // Lo que sigue a la película: él ya corre y los dos de Ciudad Clara le pisan los talones.
    void RunFromAgents()
    {
        player.ResumeRunning(Sprint);
        fallPeak=player.transform.position.y;
        prints.Clear();
        for (int i=0; i<2; i++)
        {
            var agent=new ObraGuardia(reparto.guardia,transform,null,i*1.3f);
            agent.Root.name="Agente de Ciudad Clara";
            agent.Place(ObraSequence.HuntStart(Sprint,i),Sprint.position);
            agent.Pursue(prints);
            guards.Add(agent);
        }
    }

    // Corren detrás hasta el pie del edificio. Con él ya trepando se quedan alumbrándolo desde abajo. Devuelve true si lo agarraron.
    bool Hunted()
    {
        if (guards.Count == 0) return false;
        float ground=callejon[1].position.y;
        if (Feet > ground+25) { DismissGuards(false); return false; }
        bool low=Feet < ground+1.2f, hold=Time.time-caughtAt < Grace, caught=false;
        if (low) LeavePrint();
        var feet=body.bounds.center;
        feet.y=Feet;
        for (int i=0; i<guards.Count; i++)
        {
            // Acorralado contra el muro ya no corren: queda tiempo para encontrar el borde.
            if (low && CurrentStep == Step.Ledge) guards[i].Stumble(.1f);
            caught |= guards[i].Chase(player,feet,ground-1,hold ||
                i > 0 && (guards[i].Root.position-guards[0].Root.position).sqrMagnitude < 5.3f,Time.deltaTime);
        }
        if (!caught || !low || !body.isGrounded || player.IsParkouring() || player.IsClimbing()) return false;
        if (player.IsGraffitiMode()) player.ExitGraffitiMode();
        ResetToCheckpoint();
        return true;
    }

    // Vuelven a salir desde el auto azul, con ventaja para el jugador.
    void RegroupHunt()
    {
        if (guards.Count == 0 || lastLedge) return;
        caughtAt=Time.time;
        prints.Clear();
        var car=new Vector3(detencion.maletero.position.x+2,callejon[1].position.y,callejon[2].position.z);
        for (int i=0; i<guards.Count; i++) guards[i].Regroup(new[] { car, recovery.position },15+4*i);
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

    bool ShowHunt()
    {
        if (guards.Count == 0 || Time.time-caughtAt > Grace) return false;
        sticker.Show("TE PILLARON","Prueba de nuevo","");
        return true;
    }

    void ShowLedges()
    {
        if (ShowHunt() || ShowFreeWall(player.IsGraffitiMode())) return;
        if (routeIndex == 0 && !player.IsOnLedge) sticker.Show("POR LA CORNISA","Trepa al basurero",Near(subida[0],7) ? GrabHint : TrailHint);
        else ShowClimb("Sube a la azotea");
    }

    void ShowAlley()
    {
        if (ShowHunt()) return;
        if (routeIndex > 1) { sticker.Show("TE VIERON","¡Al edificio!","[SHIFT]   Corre"); return; }
        sticker.Show("SIN QUE TE VEAN",routeIndex == 0 ? "Salta el muro" : "Baja al callejón",routeIndex == 1 ? "[ESPACIO]   Salta" :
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
