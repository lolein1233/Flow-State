#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;

public sealed class CiudadNuevaScenePlayTests
{
    // Gameplay belongs to Assembly-CSharp. Tests in a named assembly discover its serialized
    // components by type, as moving all legacy player scripts to an asmdef would change the project.
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    Component world, mission;
    GameObject Get(string name)=>GameObject.Find(name);
    Type Gameplay(string name)=>Type.GetType(name+", Assembly-CSharp",true);
    string Act=>mission.GetType().GetProperty("Act").GetValue(mission).ToString();

    static readonly string[] TutorialFinished =
        { "tutorial.SprayCollected", "tutorial.WallPainted", "tutorial.Completed" };

    string[] initialEvents;
    bool startInTutorial;
    void Isolate(Scene scene,LoadSceneMode mode){
            if(scene.name!="CiudadNueva_L01")return;
            mission=Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaMission"));
            var type=mission.GetType();
            type.GetField("storageBlocked",Private).SetValue(mission,true);
            var definition=type.GetField("definition").GetValue(mission);
            var history = new System.Collections.Generic.List<string>();
            if (!startInTutorial) history.AddRange(TutorialFinished);
            if (initialEvents != null) history.AddRange(initialEvents);
            type.GetField("state",Private).SetValue(mission,Activator.CreateInstance(Gameplay("CnMissionState"),new object[]{definition,history}));
        }

    [UnityTest]
    public IEnumerator PracticeAlleyUnlocksGraffitiOnPickupAndReturnsToTheWorkshop()
    {
        startInTutorial = true;
        initialEvents = null;
        SceneManager.sceneLoaded += Isolate;
        try
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForFixedUpdate();
            var player = Get("Player");
            var body = player.GetComponent<CharacterController>();
            var fps = player.GetComponent(Gameplay("FPSController"));
            var intro = Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaIntro"));
            var introType = intro.GetType();
            var pickUp = introType.GetMethod("TryCollect");
            var exit = introType.GetMethod("TryContinue");

            for (int frame = 0; frame < 15 && !body.isGrounded; frame++) yield return new WaitForFixedUpdate();
            Assert.That(player.transform.position.x, Is.EqualTo(237f).Within(0.5f));
            Assert.That(player.transform.position.z, Is.EqualTo(-1390f).Within(0.5f));
            Assert.That(player.transform.position.y, Is.GreaterThan(36f));
            Assert.That(body.isGrounded, Is.True, "El arranque debe apoyar al jugador sobre el suelo del pasaje.");
            Assert.That(Get("03 · Aerosol"), Is.Not.Null);
            Assert.That(Get("05 · Camino al taller"), Is.Null);
            Assert.That(pickUp.Invoke(intro, null), Is.EqualTo(false));
            fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
            Assert.That(fps.GetType().GetMethod("IsGraffitiMode").Invoke(fps, null), Is.EqualTo(false));

            var route = Get("Ruta peatonal hasta el aerosol").transform;
            Assert.That(route.childCount, Is.GreaterThan(2));
            foreach (Transform waypoint in route)
                yield return WalkTo(body, waypoint.position);

            var cue = Get("Burbuja de interacción").GetComponent(Gameplay("CiudadNuevaWorldCue"));
            var worldComponent = Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaWorld"));
            var view = (Camera)worldComponent.GetType().GetField("view").GetValue(worldComponent);
            var anchor = Get("03 · Aerosol").transform.position;
            view.transform.LookAt(anchor);
            worldComponent.GetType().GetMethod("LateUpdate", Private).Invoke(worldComponent, null);
            Assert.That(cue.GetType().GetProperty("IsVisible").GetValue(cue), Is.EqualTo(true));
            Assert.That(pickUp.Invoke(intro, null), Is.EqualTo(true));
            Assert.That(Get("Aerosol equipado"), Is.Not.Null);
            Assert.That(pickUp.Invoke(intro, null), Is.EqualTo(false));
            Assert.That(Get("04 · Pared de práctica"), Is.Not.Null);
            fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
            Assert.That(fps.GetType().GetMethod("IsGraffitiMode").Invoke(fps, null), Is.EqualTo(true));
            Assert.That(exit.Invoke(intro, null), Is.EqualTo(false));

            var wall = Get("Ladrillos (procedurales).046").GetComponent<Collider>();
            Assert.That(wall.gameObject.layer, Is.EqualTo(3));
            Assert.That(wall.Raycast(new Ray(new Vector3(224f,37.8f,-1191f), Vector3.left), out var hit, 5f), Is.True);
            var paint = player.GetComponent(Gameplay("Pintando"));
            paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[] { hit, 0.08f });
            Assert.That(Get("05 · Camino al taller"), Is.Not.Null);

            fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return WalkTo(body, new Vector3(224.7f,0,-1185.8f));
            Assert.That(exit.Invoke(intro, null), Is.EqualTo(true));
            Assert.That(player.transform.position.x, Is.EqualTo(-240f).Within(1.5f));
            Assert.That(Act, Is.EqualTo("Offer"));
        }
        finally
        {
            SceneManager.sceneLoaded -= Isolate;
            startInTutorial = false;
        }
    }

    [UnityTest]
    public IEnumerator MovementCardsAppearInOrderWithoutBlockingTheRoute()
    {
        startInTutorial = true;
        initialEvents = null;
        SceneManager.sceneLoaded += Isolate;
        try
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Get("MUÉVETE") == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Get("MUÉVETE"), Is.Not.Null);
            Assert.That(Get("TOMA IMPULSO"), Is.Null);

            float closeDeadline = Time.realtimeSinceStartup + 5f;
            while (Get("MUÉVETE") != null && Time.realtimeSinceStartup < closeDeadline) yield return null;
            Assert.That(Get("MUÉVETE"), Is.Null);
            Assert.That(Get("TOMA IMPULSO"), Is.Null, "El segundo aviso espera a que avance el jugador.");

            var body = Get("Player").GetComponent<CharacterController>();
            yield return WalkTo(body, Get("Salida de la explanada").transform.position);
            yield return null;
            Assert.That(Get("TOMA IMPULSO"), Is.Not.Null);
            Assert.That(Get("MUÉVETE"), Is.Null);
            var fps = body.GetComponent(Gameplay("FPSController"));
            Assert.That(fps.GetType().GetField("canMove").GetValue(fps), Is.EqualTo(true));
        }
        finally
        {
            SceneManager.sceneLoaded -= Isolate;
            startInTutorial = false;
        }
    }

    static IEnumerator WalkTo(CharacterController body, Vector3 target)
    {
        int steps = Mathf.CeilToInt(Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up).magnitude / .16f) + 64;
        for (int step = 0; step < steps; step++)
        {
            var direction = Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up);
            if (direction.sqrMagnitude < .04f) break;
            body.Move(Vector3.ClampMagnitude(direction, .16f) + Vector3.down * .07f);
            if (step % 8 == 0) yield return new WaitForFixedUpdate();
        }
        Assert.That(Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up).magnitude,
            Is.LessThan(.35f), "Tramo bloqueado hacia " + target);
    }

    [UnityTest]
    public IEnumerator ConstructionBeginsWithTheOriginalTutorialAndContinuesOnFoot()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForFixedUpdate();

        var player = Get("Player");
        var body = player.GetComponent<CharacterController>();
        var fps = player.GetComponent(Gameplay("FPSController"));
        var tutorial = Get("Misión 1 · Pasaje de práctica").GetComponent(Gameplay("CiudadNuevaIntro"));
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        mission.GetType().GetField("recordProgress", Private).SetValue(mission, false);
        var notice = (Transform)mission.GetType().GetField("notice", Private).GetValue(mission);
        var poster = notice.GetComponentInChildren<Canvas>();
        Assert.IsNotNull(poster, "El afiche municipal debe estar en el Ocre desde el tutorial.");
        Assert.AreEqual(RenderMode.WorldSpace, poster.renderMode);
        var presentation = Get("Tutorial · Presentación cinematográfica")
            .GetComponent(Gameplay("CiudadNuevaTutorialPresentation"));
        var phase = mission.GetType().GetProperty("CurrentStep");
        var introType = tutorial.GetType();
        var pickUp = introType.GetMethod("TryCollect");
        var continueToSite = introType.GetMethod("TryContinue");

        Assert.That(player.transform.position.x, Is.EqualTo(237f).Within(0.5f));
        Assert.That(player.transform.position.z, Is.EqualTo(-1390f).Within(0.5f));
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Tutorial"));
        Assert.That(pickUp.Invoke(tutorial, null), Is.False);
        Assert.That(continueToSite.Invoke(tutorial, null), Is.False);

        float deadline = Time.realtimeSinceStartup + 5f;
        while (Get("MUÉVETE") == null && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Get("MUÉVETE"), Is.Not.Null);
        deadline = Time.realtimeSinceStartup + 5f;
        while (Get("MUÉVETE") != null && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Get("MUÉVETE"), Is.Null);

        var route = Get("Ruta peatonal hasta la mochila").transform;
        var bag = Get("Mochila_Oscura");
        foreach (string item in new[] { "Modelo Rodillo", "Modelo Plumón", "Modelo Libreta", "Spray Test update (2)" })
            Assert.That(bag.transform.Find(item).gameObject.activeInHierarchy, Is.True, item);
        var inventory = (Behaviour)player.GetComponent(Gameplay("GraffitiBackpack"));
        Assert.That(inventory.enabled, Is.False);
        yield return WalkTo(body, route.GetChild(0).position);
        yield return null;
        Assert.That(Get("TOMA IMPULSO"), Is.Not.Null);
        Assert.That(fps.GetType().GetField("canMove").GetValue(fps), Is.True);
        for (int i = 1; i < route.childCount; i++)
            yield return WalkTo(body, route.GetChild(i).position);

        var zone = Get("03 · Tomar mochila").GetComponent<BoxCollider>();
        Assert.That(zone.isTrigger, Is.True);
        var interact = introType.GetMethod("TryGetInteraction");
        var args = new object[] { null, null };
        Assert.That(interact.Invoke(tutorial, args), Is.True);
        Assert.That(args[1], Is.EqualTo("Tomar mochila"));
        var center = zone.center;
        zone.center += Vector3.up * 8f;
        Physics.SyncTransforms();
        Assert.That(interact.Invoke(tutorial, args), Is.False);
        Assert.That(pickUp.Invoke(tutorial, null), Is.False);
        zone.center = center;
        Physics.SyncTransforms();
        var parts = bag.GetComponentsInChildren<MeshRenderer>();
        var materials = Array.ConvertAll(parts, part => part.sharedMaterials);
        var tools = new[] { "Modelo Rodillo", "Modelo Plumón", "Modelo Libreta", "Spray Test update (2)" };
        var resting = Array.ConvertAll(tools, name => bag.transform.Find(name).localPosition);
        float pickupStart = Time.time;
        Assert.That(pickUp.Invoke(tutorial, null), Is.True);
        Assert.That(pickUp.Invoke(tutorial, null), Is.False);
        Assert.That(introType.GetField("revealing", Private).GetValue(tutorial), Is.True);
        var pickup = presentation.GetType().GetField("pickup", Private).GetValue(presentation) as CanvasGroup;
        Assert.That(pickup.gameObject.activeInHierarchy, Is.False);
        Assert.That(bag.activeInHierarchy, Is.True);
        deadline = Time.realtimeSinceStartup + 10f;
        while (Time.time - pickupStart < 1.35f && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(bag.activeInHierarchy, Is.True);
        foreach (var part in parts)
            foreach (var mat in part.sharedMaterials)
                Assert.That(mat.shader.name, Is.EqualTo("FLOWSTATE/Graffiti/BackpackImpact"), part.name);
        for (int i = 0; i < tools.Length; i++)
            Assert.That(bag.transform.Find(tools[i]).localPosition, Is.Not.EqualTo(resting[i]), tools[i]);
        var rays = bag.transform.Find("Trazos de pintura");
        Assert.That(rays, Is.Not.Null);
        Assert.That(rays.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported, Is.True);
        Assert.That(bag.GetComponentInChildren<Canvas>(), Is.Null);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.False);
        Assert.That(inventory.enabled, Is.False);
        while (bag.activeInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Time.time - pickupStart, Is.InRange(2.4f, 3.3f));
        yield return null;
        Assert.That(rays == null, Is.True);
        for (int i = 0; i < parts.Length; i++)
            CollectionAssert.AreEqual(materials[i], parts[i].sharedMaterials, parts[i].name);
        for (int i = 0; i < tools.Length; i++)
            Assert.That(bag.transform.Find(tools[i]).localPosition, Is.EqualTo(resting[i]), tools[i]);
        Assert.That(bag.activeInHierarchy, Is.False);
        Assert.That(inventory.enabled, Is.True);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.True);
        Assert.That(continueToSite.Invoke(tutorial, null), Is.False);

        var wall = Get("Pandereta_concreto_010").GetComponent<MeshCollider>();
        Assert.That(wall.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Wall")));
        yield return WalkTo(body, new Vector3(223f, 37f, -1190.35f));
        Assert.That(Physics.Raycast(body.bounds.center, Vector3.left, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider, Is.EqualTo(wall));
        fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
        var paint = player.GetComponent(Gameplay("Pintando"));
        paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[] { hit, 0.08f });
        fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);

        Assert.That(continueToSite.Invoke(tutorial, null), Is.False);
        yield return WalkTo(body, Get("05 · Ir a la obra").transform.position);
        Vector3 positionBeforeContinuing = player.transform.position;
        Assert.That(continueToSite.Invoke(tutorial, null), Is.True);
        Assert.IsNull(Get("Primera marca · Recortes"), "La salida no debe abrir un editor de firmas.");
        Assert.That(Time.timeScale, Is.GreaterThan(0f));
        Assert.That(player.transform.position, Is.EqualTo(positionBeforeContinuing));
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Approach"));

        var approach = (Transform[])mission.GetType().GetField("approach", Private).GetValue(mission);
        foreach (Transform waypoint in approach)
            yield return WalkTo(body, waypoint.position);
        yield return null;
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Stealth"));
        var primers = (Collider[])mission.GetType().GetField("primerWalls", Private).GetValue(mission);
        foreach (var primer in primers)
        {
            Assert.That(primer.enabled, Is.True);
            Assert.That(primer.gameObject.layer, Is.EqualTo(wall.gameObject.layer));
        }
        var roofSign = Get("Cartel_019 (1)");
        int wallLayer = LayerMask.NameToLayer("Wall");
        Assert.AreEqual(wallLayer, roofSign.layer);
        Assert.IsFalse(Physics.Raycast(new Vector3(241,69,-990), Vector3.forward, 9, 1 << wallLayer));

        // Exercise the real reach, corner probes and coverage event. The previous
        // west collider ended below the standing player's first-person eye.
        var backpack = player.GetComponent(Gameplay("GraffitiBackpack"));
        var equipped = backpack.GetType().GetProperty("Equipped");
        equipped.SetValue(backpack, Enum.Parse(equipped.PropertyType, "Rodillo"));
        var contact = player.GetComponent(Gameplay("GraffitiContactPainter"));
        var tryAim = contact.GetType().GetMethod("TryAim", Private);
        var apply = contact.GetType().GetMethod("ApplyStroke", Private);
        mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission,
            new object[] { Enum.Parse(phase.PropertyType, "Prime") });
        var markers = (Transform[])mission.GetType().GetField("primerMarkers", Private).GetValue(mission);
        var offset = (Vector3)fps.GetType().GetField("firstPersonOffset").GetValue(fps);
        var lens = ((Camera)mission.GetType().GetField("view", Private).GetValue(mission)).transform;
        for (int i = 0; i < primers.Length; i++)
        {
            Vector3 forward = i == 0 ? Vector3.right : Vector3.forward;
            Vector3 origin = markers[i].position - .92f * forward;
            origin.y = body.bounds.center.y + player.transform.lossyScale.y * offset.y;
            // Interpolated deposits are checked from the camera, just like the
            // pointer. Keep both at the same eye instead of back at the gate.
            lens.SetPositionAndRotation(origin, Quaternion.LookRotation(forward));
            for (int j = 0; j <= 16; j++)
            {
                // Start at eye height and sweep the roller up and down. Cover
                // more than four cell widths regardless of the grid origin.
                float slope = j == 0 ? 0 : .35f - .087f * j;
                var ray = new Ray(origin, forward + Vector3.up * slope);
                var probe = new object[] { ray, 3f, null };
                Assert.That(tryAim.Invoke(contact, probe), Is.True, $"Muro {i}, muestra {j}");
                var target = (RaycastHit)probe[2];
                Assert.That(target.collider, Is.EqualTo(primers[i]));
                Assert.That(apply.Invoke(contact, new object[] { target }), Is.True, $"Rodillo {i}, muestra {j}, distancia {target.distance}");
            }
        }
        deadline = Time.realtimeSinceStartup + 1f;
        while (phase.GetValue(mission).ToString() == "Prime" && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Climb"));

        // The exterior ladder can no longer bypass the floors. Start at the second
        // primer, then use the real player capsule for each turn and height change.
        Assert.IsNull(Get("Escalera amarilla · Superficie escalable"));
        var teleport = fps.GetType().GetMethod("TeleportTo");
        teleport.Invoke(fps, new object[]{new Vector3(250, 37.05f, -963), Quaternion.identity});
        yield return WalkTo(body, new Vector3(216.5f, 35.5f, -963));
        var interior = (Array)mission.GetType().GetField("interior", Private).GetValue(mission);
        int scaffoldGrips = 0;
        bool reachedRoof = false;
        foreach (object stop in interior)
        {
            var target = (Transform)stop.GetType().GetField("target").GetValue(stop);
            var grip = (BoxCollider)stop.GetType().GetField("grip").GetValue(stop);
            if (grip || target.position.y > 80)
            {
                if (grip)
                {
                    scaffoldGrips++;
                    yield return WalkTo(body, grip.bounds.center - target.forward * 1.19f);
                }
                Assert.AreEqual("Climb", phase.GetValue(mission).ToString());
                var startClimb = fps.GetType().GetMethod("TryStartParkour", Private);
                var moveClimb = fps.GetType().GetMethod("StepClimbing", Private);
                Assert.IsTrue((bool)startClimb.Invoke(fps, new object[]{target.forward}), "Agarre del borde");
                var climbing = fps.GetType().GetMethod("IsClimbing");
                // The short step between planks goes straight into the mantle animation.
                if (!grip) Assert.IsTrue((bool)climbing.Invoke(fps, null));
                for (int frame = 0; frame < 300 && (bool)climbing.Invoke(fps, null); frame++)
                    moveClimb.Invoke(fps, new object[]{Vector2.up, false, .016f});
                Assert.IsTrue((bool)fps.GetType().GetMethod("IsParkouring").Invoke(fps, null), "Salida al borde");
                deadline = Time.realtimeSinceStartup + 3f;
                while (!body.enabled && Time.realtimeSinceStartup < deadline) yield return null;
            }
            else yield return WalkTo(body, target.position);
            // Wait for the capsule to settle after landing.
            deadline = Time.realtimeSinceStartup + 2f;
            do { yield return new WaitForFixedUpdate(); }
            while (!body.isGrounded && Time.realtimeSinceStartup < deadline);
            yield return null;
            Assert.That(body.bounds.min.y, Is.EqualTo(target.position.y).Within(.65f), target.name);
            if (target.position.y > 75) reachedRoof = true;
            if (!reachedRoof) Assert.AreEqual("Climb", phase.GetValue(mission).ToString());
        }
        Assert.AreEqual(6, scaffoldGrips, "Dos andamios con dos tablones y una salida cada uno");
        Assert.IsTrue(reachedRoof);
        Assert.AreEqual("Sign", phase.GetValue(mission).ToString());
        equipped.SetValue(backpack, Enum.Parse(equipped.PropertyType, "Aerosol"));
        var board = (Collider)mission.GetType().GetField("billboard", Private).GetValue(mission);
        Assert.IsTrue(board.transform.IsChildOf(roofSign.transform));
        Assert.AreEqual(wallLayer, board.gameObject.layer);
        fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
        for (int i = 0; i < 16; i++)
        {
            var origin = body.bounds.center + Vector3.up * 1.1f;
            var direction = -board.transform.forward + board.transform.right * ((i - 7) * .10f);
            Assert.IsTrue(Physics.Raycast(origin, direction, out var mark, 3, ~0, QueryTriggerInteraction.Ignore));
            Assert.AreSame(board, mark.collider);
            paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[]{mark, .08f});
        }
        yield return null;
        Assert.IsTrue((bool)mission.GetType().GetField("billboardComplete", Private).GetValue(mission));
        var palette = mission.GetType().GetField("palette", Private).GetValue(mission);
        Assert.IsNotNull(palette);
        string Emotion() => palette.GetType().GetProperty("CurrentEmotion").GetValue(palette).ToString();
        Assert.AreEqual("CreativeFlow", Emotion(), "Flow máximo en el cartel de la azotea");
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
        yield return null;
        yield return null;
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        var sequence = mission.GetType().GetField("sequence", Private).GetValue(mission);
        var clock = sequence.GetType().GetField("time", Private);
        clock.SetValue(sequence, 5.3f);
        yield return null;
        yield return null;
        Assert.IsNotNull(Get("La Calle · Pliegos"));
        var front = (RenderTexture)sequence.GetType().GetField("front", Private).GetValue(sequence);
        Assert.IsTrue(front && front.IsCreated(), "La portada debe estar impresa antes de desplegarse.");
        clock.SetValue(sequence, 16f);
        yield return null;
        yield return null;
        Assert.IsNull(Get("La Calle · Pliegos"));
        Assert.AreEqual("Leave", phase.GetValue(mission).ToString());
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        var landing = (Transform)mission.GetType().GetField("landing", Private).GetValue(mission);
        yield return WalkTo(body, landing.position);
        Assert.That(body.bounds.min.y, Is.EqualTo(landing.position.y).Within(.35f));
        var descent = (Transform)mission.GetType().GetField("ladder", Private).GetValue(mission);
        mission.GetType().GetField("recovery", Private).SetValue(mission, descent);
        mission.GetType().GetMethod("ResetToCheckpoint", Private).Invoke(mission, null);
        yield return null;
        var exit = (Transform[])mission.GetType().GetField("returnRoute", Private).GetValue(mission);
        foreach (var point in exit) yield return WalkTo(body, point.position);
        yield return null;
        yield return null;
        Assert.AreEqual("Explore", phase.GetValue(mission).ToString());
        var district = (Transform[])mission.GetType().GetField("district", Private).GetValue(mission);
        foreach (var point in district) yield return WalkTo(body, point.position);
        yield return null;
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        var mural = (Material)sequence.GetType().GetField("mural", Private).GetValue(sequence);
        Assert.AreSame(poster, notice.GetComponentInChildren<Canvas>());
        Assert.AreEqual(0f, mural.GetFloat("_Reveal"), "El anuncio empieza con el emblema.");
        clock.SetValue(sequence, 3f);
        yield return null;
        yield return null;
        Assert.AreEqual(1f, mural.GetFloat("_Reveal"), "La alarma debe mostrar el mural de la obra.");
        var image = sequence.GetType().GetField("billboardImage", Private).GetValue(sequence);
        var evidence = sequence.GetType().GetField("negative", Private).GetValue(sequence);
        Assert.IsNotNull(evidence);
        Assert.AreSame(evidence, image.GetType().GetProperty("texture").GetValue(image));
        Assert.AreEqual(0f, mural.GetFloat("_Cross"));
        clock.SetValue(sequence, 4.4f);
        yield return null;
        yield return null;
        Assert.AreEqual(1f, mural.GetFloat("_Cross"), "La orden debe verse sobre la pieza.");
        Assert.IsTrue(mural.GetTexture("_Order") is RenderTexture stamp && stamp.IsCreated());
        clock.SetValue(sequence, 5.6f);
        yield return null;
        yield return null;
        Assert.That(mural.GetFloat("_Return"), Is.InRange(.01f,.99f));
        clock.SetValue(sequence, 7f);
        yield return null;
        yield return null;
        Assert.AreEqual(0f, mural.GetFloat("_Reveal"), "El Ocre vuelve a la campaña antes del corte.");
        clock.SetValue(sequence, 14f);
        yield return null;
        yield return null;
        Assert.AreEqual("Escape", phase.GetValue(mission).ToString());
        Assert.AreEqual("Anger", Emotion(), "Ira durante la persecución");
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        Assert.AreSame(poster, notice.GetComponentInChildren<Canvas>());
        Assert.AreEqual(0f, mural.GetFloat("_Cross"));
        Assert.AreEqual(0f, mural.GetFloat("_Reveal"));

        var chase = mission.GetType().GetField("chase", Private).GetValue(mission);
        var escape = (Transform[])chase.GetType().GetField("route").GetValue(chase);
        mission.GetType().GetField("routeIndex", Private).SetValue(mission, escape.Length - 1);
        mission.GetType().GetMethod("NextBlock", Private).Invoke(mission, null);
        Assert.AreEqual("Lookout", phase.GetValue(mission).ToString());
        var barrio = mission.GetType().GetField("barrio", Private).GetValue(mission);
        var paper = (Behaviour)barrio.GetType().GetField("diario").GetValue(barrio);
        Assert.IsFalse(paper && paper.isActiveAndEnabled);
        var useBlock = mission.GetType().GetMethod("UseBlock", Private);
        var placeOnGround = fps.GetType().GetMethod("TryTeleportToGround", new[] { typeof(Transform) });
        foreach (string place in new[] { "stairs", "court" })
        {
            var marker = mission.GetType().GetField(place, Private).GetValue(mission);
            Assert.IsTrue((bool)placeOnGround.Invoke(fps, new[] { marker }));
            useBlock.Invoke(mission, null);
            Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
            if (place == "court")
            {
                clock.SetValue(sequence, 6f);
                yield return null;
                yield return null;
                Assert.IsFalse(paper && paper.isActiveAndEnabled);
                Assert.IsNotNull(Get("La Calle · Pliegos"));
                var second = (RenderTexture)sequence.GetType().GetField("front", Private).GetValue(sequence);
                Assert.IsTrue(second && second.IsCreated() && second != front);
            }
            clock.SetValue(sequence, 16f);
            yield return null;
            yield return null;
            if (place == "stairs")
            {
                Assert.AreEqual("Court", phase.GetValue(mission).ToString());
                Assert.AreEqual(280, sequence.GetType().GetField("painted", Private).GetValue(sequence));
                useBlock.Invoke(mission, null);
            }
        }
        Assert.AreEqual("FreePractice", phase.GetValue(mission).ToString());
        Assert.AreEqual("Neutral", Emotion(), "La alerta termina antes de volver a la calle");
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
    }

    [UnityTest]
    public IEnumerator WorkshopRequiresConsentAndPhysicalExit()
    {
        initialEvents=null;
        SceneManager.sceneLoaded+=Isolate;
        try{
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;yield return new WaitForFixedUpdate();
            world=Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaWorld"));
            Assert.AreEqual("Offer",Act);
            var player=Get("Player");var body=player.GetComponent<CharacterController>();
            Assert.That(body.isGrounded,Is.True);
            var lata=Get("CN_A01_LataInteraction").GetComponent(Gameplay("CiudadNuevaPoint"));
            var use=world.GetType().GetMethod("Use");
            use.Invoke(world,new object[]{lata});Assert.AreEqual("Offer",Act);
            use.Invoke(world,new object[]{lata});Assert.AreEqual("Workshop",Act);
            var confirm=Get("FLOWSTATE_CiudadNueva_L01").GetComponent(Gameplay("CiudadNuevaPaintBridge"));
            Assert.AreEqual(false,confirm.GetType().GetMethod("TryConfirm").Invoke(confirm,null));
            foreach(Vector3 destination in new[]{new Vector3(-240,0,-1093.5f),new Vector3(-250,0,-1093.5f)}){
                for(int step=0;step<130;step++){
                    var delta=Vector3.ProjectOnPlane(destination-player.transform.position,Vector3.up);
                    if(delta.sqrMagnitude<.06f)break;
                    body.Move(Vector3.ClampMagnitude(delta,.17f)+Vector3.down*.07f);
                    if(step%4==0)yield return new WaitForFixedUpdate();
                }
            }
            yield return new WaitForFixedUpdate();
            Assert.AreEqual("Explore",Act,"La salida debe responder al controlador de Maikol.");
            Assert.IsNull(Get("CN_A05_RielEntry_01"));
            Assert.IsNull(Get("CN_A05_RielEntry_02"));
        }finally{SceneManager.sceneLoaded-=Isolate;}
    }
    [UnityTest]
    public IEnumerator PlazaRouteFromWorkshopToBillboardWithoutTeleport()
    {
        initialEvents=null;
        SceneManager.sceneLoaded+=Isolate;
        try
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return new WaitForFixedUpdate();
            var level=Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaWorld"));
            var lata=Get("CN_A01_LataInteraction").GetComponent(Gameplay("CiudadNuevaPoint"));
            var interact=level.GetType().GetMethod("Use");
            interact.Invoke(level,new object[]{lata});
            interact.Invoke(level,new object[]{lata});
            var player=Get("Player").GetComponent<CharacterController>();
            var route=new System.Collections.Generic.List<Vector3>{
                new Vector3(-240,35.44f,-1093.5f),new Vector3(-253.5f,35.3f,-1093.5f),
                new Vector3(-254.5f,35.2f,-1104),new Vector3(-254.5f,35.2f,-1143),
                new Vector3(-249,35.2f,-1151),new Vector3(-221.5f,35.2f,-1151),
                new Vector3(-221.5f,35.2f,-1153.5f),new Vector3(-221.5f,48.15f,-1184.8f),
                new Vector3(-221.5f,48.15f,-1186.1f),new Vector3(-214,48.15f,-1186.1f)
            };
            const float rise=(183.35f-48.15f)/12;
            for(int flight=0;flight<12;flight++){
                bool west=flight%2==0;
                float y=48.15f+flight*rise,z=west?-1184.8f:-1178.7f;
                route.Add(new Vector3(west?-213.6f:-172.4f,y,z));
                route.Add(new Vector3(west?-172.4f:-213.6f,y+rise,z));
            }
            route.Add(new Vector3(-214,183.35f,-1191));
            route.Add(new Vector3(-196,183.35f,-1192));
            foreach(var target in route){
                for(int step=0;step<500;step++){
                    var d=Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up);
                    if(d.sqrMagnitude<.04f)break;
                    player.Move(Vector3.ClampMagnitude(d,.15f)+Vector3.down*.075f);
                    if(step%12==0)yield return new WaitForFixedUpdate();
                }
                yield return new WaitForFixedUpdate();
                Assert.That(Vector3.Distance(player.bounds.center-Vector3.up*player.bounds.extents.y,target),Is.LessThan(1.75f),"Obstrucción frente a "+target);
            }
            Assert.AreEqual("Paint",Act);
            Assert.IsNull(Get("CN_A05_RielEntry_01"));
        }
        finally{SceneManager.sceneLoaded-=Isolate;}
    }
    [UnityTest]
    public IEnumerator OptionalJobsUseTheirOwnItemsAndKeepTheMainOfferAvailable()
    {
        initialEvents=null;
        SceneManager.sceneLoaded+=Isolate;
        string scratch=System.IO.Path.Combine(Application.temporaryCachePath,"CN-jobs-"+Guid.NewGuid().ToString("N"));
        try{
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;yield return new WaitForFixedUpdate();
            var level=Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaWorld"));
            void Interact(string id){
                var point=Get(id).GetComponent(Gameplay("CiudadNuevaPoint"));
                level.GetType().GetMethod("Use").Invoke(level,new object[]{point});
            }
            var history=(System.Collections.Generic.IReadOnlyList<string>)Gameplay("CnMissionState").GetProperty("History").GetValue(mission.GetType().GetProperty("State").GetValue(mission));
            Interact("CN_A02_MaterialBoxPickup");Interact("CN_A02_NeighborDialogue");
            CollectionAssert.DoesNotContain(history,"BoxPickup");
            CollectionAssert.DoesNotContain(history,"Neighbor");
            Interact("CN_A02_MuralInspection");Interact("CN_A02_NeighborDialogue");
            CollectionAssert.Contains(history,"Neighbor");
            Interact("CN_A02_KioskInteraction");Interact("CN_A02_MaterialBoxPickup");
            Assert.IsNull(Get("CN_A02_MaterialBoxPickup"));
            Interact("CN_A02_KioskInteraction");CollectionAssert.Contains(history,"BoxDelivery");
            var bridge=Get("FLOWSTATE_CiudadNueva_L01").GetComponent(Gameplay("CiudadNuevaPaintBridge"));
            bridge.GetType().GetField("folder",Private).SetValue(bridge,scratch);
            bridge.GetType().GetMethod("ClearArchive").Invoke(bridge,null);
            Interact("CN_A02_FirstTagStart");
            var wall=Get("CN_A02_FirstTagSurface").GetComponent<Collider>();
            var painter=Get("Player").GetComponent(Gameplay("Pintando"));
            for(int i=0;i<12;i++){
                var from=wall.bounds.center+new Vector3(i*.18f-.8f,0,1.5f);
                Assert.IsTrue(wall.Raycast(new Ray(from,Vector3.back),out var hit,3));
                painter.GetType().GetMethod("PaintStroke",Private).Invoke(painter,new object[]{hit,.08f});
            }
            CollectionAssert.Contains(history,"FirstTagPainted");
            Assert.AreEqual("Offer",Act);
            Assert.IsNull(Get("CN_A05_RielEntry_01"));
        }finally{
            SceneManager.sceneLoaded-=Isolate;
            if(System.IO.Directory.Exists(scratch))System.IO.Directory.Delete(scratch,true);
        }
    }
    static readonly string[] BillboardCases={"Overpaint/Defended","Overpaint/Escaped","Respect/Defended","Respect/Escaped","Expose/Defended","Expose/Escaped"};
    [UnityTest]
    public IEnumerator BillboardToDebrief([ValueSource(nameof(BillboardCases))] string branch)
    {
        var pair=branch.Split('/' );
        string decision=pair[0];bool defend=pair[1]=="Defended";
        initialEvents=new[]{"Accept","LeaveBase","TowerPerimeter","UpperPlatform"};
        SceneManager.sceneLoaded+=Isolate;
        string scratch=System.IO.Path.Combine(Application.temporaryCachePath,"CN-scene-"+Guid.NewGuid().ToString("N"));
        try{
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;yield return new WaitForFixedUpdate();
            Assert.AreEqual("Paint",Act);
            var bridge=Get("FLOWSTATE_CiudadNueva_L01").GetComponent(Gameplay("CiudadNuevaPaintBridge"));
            bridge.GetType().GetField("folder",Private).SetValue(bridge,scratch);
            bridge.GetType().GetMethod("ClearArchive").Invoke(bridge,null);
            var collider=Get(decision=="Expose"?"CN_A04_ExposeWhiteStrip":decision=="Overpaint"?"CN_A04_RielMainSurface":"CN_A04_RespectSideSurface").GetComponent<Collider>();
            var painter=Get("Player").GetComponent(Gameplay("Pintando"));
            var sample=painter.GetType().GetMethod("PaintStroke",Private);
            for(int i=0;i<16;i++){
                var from=collider.bounds.center+new Vector3(i*.2f-1f,0,2f);
                Assert.IsTrue(Physics.Raycast(from,Vector3.back,out var hit,3f,1<<3));
                Assert.AreEqual(collider,hit.collider);
                sample.Invoke(painter,new object[]{hit,.08f});
            }
            Assert.AreEqual(decision,bridge.GetType().GetProperty("PreviewDecision").GetValue(bridge).ToString());
            Assert.IsNull(Get("CN_A05_RielEntry_01"));
            Assert.AreEqual(true,bridge.GetType().GetMethod("TryConfirm").Invoke(bridge,null));
            Assert.AreEqual("Conflict",Act);
            var rival=Get("CN_A05_RielEntry_01");
            Assert.IsNotNull(rival);
            var encounter=Get("07_Riel").GetComponent(Gameplay("CiudadNuevaRielEncounter"));
            var advance=encounter.GetType().GetMethod("Advance");
            var meeting=(Transform)encounter.GetType().GetField("billboardMeetingPoint").GetValue(encounter);
            for(int i=0;i<900 && Vector3.Distance(rival.transform.position,meeting.position)>9;i++)
                advance.Invoke(encounter,new object[]{.05f});
            Assert.That(Vector3.Distance(rival.transform.position,meeting.position),Is.LessThan(9f),"El rival debe llegar caminando a la plataforma: "+rival.transform.position);
            Assert.That(System.IO.Directory.Exists(scratch));

            var player=Get("Player");
            var cc=player.GetComponent<CharacterController>();
            if(defend){
                var hit=encounter.GetType().GetMethod("TryStrike");
                var rivals=(Array)encounter.GetType().GetField("rivals").GetValue(encounter);
                for(int tick=0;tick<1200 && Act=="Conflict";tick++){
                    Component target=null;
                    float best=float.MaxValue;
                    foreach(Component r in rivals){
                        if((bool)r.GetType().GetProperty("Withdrew").GetValue(r))continue;
                        var d=(r.transform.position-player.transform.position).sqrMagnitude;
                        if(d<best){target=r;best=d;}
                    }
                    if(target){
                        var d=Vector3.ProjectOnPlane(target.transform.position-player.transform.position,Vector3.up);
                        if(d.sqrMagnitude>.04f)player.transform.rotation=Quaternion.LookRotation(d);
                        if(d.magnitude>1.6f)cc.Move(d.normalized*.1f+Vector3.down*.05f);
                        if(d.magnitude<2.25f)hit.Invoke(encounter,null);
                    }
                    advance.Invoke(encounter,new object[]{.05f});
                }
            }else{
                foreach(var waypoint in new[]{new Vector3(-214,0,-1192),new Vector3(-214,0,-1178.7f),new Vector3(-172.4f,0,-1178.7f),new Vector3(-172.4f,0,-1184.8f),new Vector3(-213.8f,0,-1184.8f)}){
                    for(int tick=0;tick<450&&Act=="Conflict";tick++){
                        var d=Vector3.ProjectOnPlane(waypoint-player.transform.position,Vector3.up);
                        if(d.magnitude<.2f)break;
                        cc.Move(Vector3.ClampMagnitude(d,.20f)+Vector3.down*.12f);
                        advance.Invoke(encounter,new object[]{.05f});
                    }
                }
                for(int i=0;i<200&&Act=="Conflict";i++)advance.Invoke(encounter,new object[]{.05f});
            }
            Assert.AreEqual("Revelation",Act);
            Assert.AreEqual(defend?"Defended":"Escaped",mission.GetType().GetProperty("Outcome").GetValue(mission).ToString());
            // Travel between separately surveyed route sections via their authored checkpoint anchors.
            var fps=player.GetComponent(Gameplay("FPSController"));
            var teleport=fps.GetType().GetMethod("TryTeleportToGround");
            var cps=Get("10_Checkpoints").transform;
            Assert.AreEqual(true,teleport.Invoke(fps,new object[]{cps.Find("CN_A06_PlazaReturn")}));
            yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
            float deadline=Time.realtimeSinceStartup+25f;
            while(Act=="Revelation"&&Time.realtimeSinceStartup<deadline)yield return null;
            Assert.AreEqual("Homecoming",Act,"pos="+player.transform.position+" checkpoint="+mission.GetType().GetProperty("CheckpointId").GetValue(mission)+" operation="+(Get("CN_A06_CleanupOperation")!=null));
            Assert.IsNotNull(Get("CN_A06_MuralErasure"));
            Assert.AreEqual(true,teleport.Invoke(fps,new object[]{cps.Find("CN_A01_Checkpoint")}));
            var w=Get("00_LevelSystems").GetComponent(Gameplay("CiudadNuevaWorld"));
            w.GetType().GetMethod("Use").Invoke(w,new object[]{Get("CN_A01_LataInteraction").GetComponent(Gameplay("CiudadNuevaPoint"))});
            Assert.AreEqual("Complete",Act);
        }finally{
            SceneManager.sceneLoaded-=Isolate;
            if(System.IO.Directory.Exists(scratch)) System.IO.Directory.Delete(scratch,true);
        }
    }
    [UnityTest]
    public IEnumerator RoofLadderAcceptsMaikolAndFindsTopOutBesideTank()
    {
        initialEvents=null;
        SceneManager.sceneLoaded+=Isolate;
        try{
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/CiudadNueva_L01.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;yield return new WaitForFixedUpdate();
            var player=Get("Player");var fps=player.GetComponent(Gameplay("FPSController"));
            var body=player.GetComponent<CharacterController>();
            var ladder=Get("Escala de azotea").GetComponent<BoxCollider>();
            var start=ladder.bounds.center;
            start.y=ladder.bounds.min.y+body.bounds.extents.y+.05f;
            start.z=ladder.bounds.min.z-body.bounds.extents.z-.12f;
            fps.GetType().GetMethod("TeleportTo").Invoke(fps,new object[]{start,Quaternion.identity});
            Assert.IsTrue(ladder.Raycast(new Ray(start,Vector3.forward),out var hit,2f));
            Assert.AreEqual(true,fps.GetType().GetMethod("TryEnterClimb",Private).Invoke(fps,new object[]{hit}));
            var probe=fps.GetType().GetMethod("TryFindClimbTop",Private);
            object[] output={Vector3.zero};bool found=false;
            for(int i=0;i<240&&!found;i++){
                body.Move(Vector3.up*.12f);
                if(player.transform.position.y>ladder.bounds.max.y-2.4f)found=(bool)probe.Invoke(fps,output);
            }
            Assert.IsTrue(found,"Falta espacio de recepción al final de la escala. Raíz "+player.transform.position);
            Assert.Greater(((Vector3)output[0]).y,65f);
        }finally{SceneManager.sceneLoaded-=Isolate;}
    }
}
#endif
