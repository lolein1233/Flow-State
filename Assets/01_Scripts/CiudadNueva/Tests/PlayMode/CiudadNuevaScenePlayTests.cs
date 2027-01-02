#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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

    // La mochila se abre sola con la pintura alrededor de un útil: se elige y se cierra.
    IEnumerator ChooseGuided(string item)
    {
        var bag = Get("Player").GetComponent(Gameplay("GraffitiBackpack"));
        var type = bag.GetType();
        bool Guiding() => (bool)type.GetProperty("Guiding", Private).GetValue(bag);
        float deadline = Time.realtimeSinceStartup + 6;
        while (!Guiding() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(Guiding(), "La mochila se abre sola: " + item);
        Assert.AreEqual(item, type.GetField("focus", Private).GetValue(bag).ToString());
        yield return new WaitForSecondsRealtime(1);
        Assert.IsNotNull(Get("Líquido · " + item), "La pintura señala el útil");
        type.GetMethod("BeginClose", Private).Invoke(bag, new[] { type.GetField("focus", Private).GetValue(bag) });
        while (Guiding() && Time.realtimeSinceStartup < deadline + 3) yield return null;
        Assert.IsFalse(Guiding());
        yield return null;
        yield return null;
    }

    // Algunas pruebas adelantan el reloj.
    [TearDown]
    public void RealTime() => Time.timeScale = 1;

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
            Assert.That(Get("05 · Camino al taller"), Is.Null, "Una gota no es un tag");
            for (int i = 0; i < 64; i++)
            {
                Assert.That(wall.Raycast(new Ray(new Vector3(224f, 37.2f + i / 8 * .22f, -1191.8f + i % 8 * .25f), Vector3.left), out hit, 5f), Is.True);
                paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[] { hit, 0.08f });
            }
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
        var from = body.transform.position;
        yield return WalkStraight(body, target);
        if (Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up).magnitude < .35f) yield break;
        var route = Detour(body, target);
        // Wedged between two props the search has no free first cell: step back and look again.
        if (route.Count == 0) { yield return WalkStraight(body, from); route = Detour(body, target); }
        foreach (var corner in route) yield return WalkStraight(body, corner);
        Assert.That(Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up).magnitude,
            Is.LessThan(.35f), "Tramo bloqueado hacia " + target);
    }

    // Walks the trail the player sees, so a long leg between two stops is a real test of the guide.
    System.Collections.Generic.List<Vector3> Trail(CharacterController body, Vector3 target)
    {
        var trail = new System.Collections.Generic.List<Vector3>();
        var call = new object[] { body.bounds.center + Vector3.down*body.bounds.extents.y, target, 400f, trail, false };
        var trace = Array.Find(Gameplay("RastroRuta").GetMethods(), m => m.Name == "Trace" && m.GetParameters().Length == 5);
        Assert.That(trace.Invoke(null, call), Is.True, "Sin rastro hacia " + target);
        Assert.That(call[4], Is.True, "El rastro no llega a " + target);
        return trail;
    }

    IEnumerator WalkTrail(CharacterController body, Vector3 target)
    {
        var trail = Trail(body, target);
        for (int i = 4; i < trail.Count-6; i += 4) yield return WalkTo(body, trail[i]);
        yield return WalkTo(body, target);
    }

    // Cover and vault props stand on some straight lines. Go around them on foot, never through or over.
    static System.Collections.Generic.List<Vector3> Detour(CharacterController body, Vector3 target)
    {
        const float cell = .3f;
        float scale = body.transform.lossyScale.y, r = body.radius*scale + body.skinWidth, h = body.height*scale, step = body.stepOffset*scale;
        var found = new Collider[16];
        bool Stand(ref Vector3 p)
        {
            var own = body.enabled; body.enabled = false;
            bool ok = Physics.SphereCast(p + Vector3.up*(r+step), r*.5f, Vector3.down, out var floor, r+2.2f*step, ~0, QueryTriggerInteraction.Ignore);
            if (ok)
            {
                p.y = floor.point.y;
                int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up*(r+step), p + Vector3.up*(h-r), r, found, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) ok &= found[i].transform.IsChildOf(body.transform);
            }
            body.enabled = own;
            return ok;
        }
        var start = body.transform.position; start.y = body.bounds.min.y;
        var from = new System.Collections.Generic.Dictionary<Vector2Int, Vector2Int>();
        var spots = new System.Collections.Generic.Dictionary<Vector2Int, Vector3> { [Vector2Int.zero] = start };
        var open = new System.Collections.Generic.Queue<Vector2Int>();
        open.Enqueue(Vector2Int.zero);
        float span = Vector3.Distance(start, target) + 14;
        var route = new System.Collections.Generic.List<Vector3>();
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            if (Vector3.ProjectOnPlane(spots[at] - target, Vector3.up).magnitude < cell)
            {
                for (var c = at; c != Vector2Int.zero; c = from[c]) route.Insert(0, spots[c]);
                route.Add(target);
                break;
            }
            foreach (var move in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var next = at + move;
                if (spots.ContainsKey(next)) continue;
                var p = new Vector3(start.x + next.x*cell, spots[at].y, start.z + next.y*cell);
                if (Vector3.ProjectOnPlane(p - start, Vector3.up).magnitude > span || !Stand(ref p)) continue;
                spots[next] = p; from[next] = at; open.Enqueue(next);
            }
        }
        return route;
    }

    static IEnumerator WalkStraight(CharacterController body, Vector3 target)
    {
        int steps = Mathf.CeilToInt(Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up).magnitude / .16f) + 64;
        for (int step = 0; step < steps; step++)
        {
            var direction = Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up);
            if (direction.sqrMagnitude < .04f) break;
            body.Move(Vector3.ClampMagnitude(direction, .16f) + Vector3.down * .07f);
            if (step % 8 == 0) yield return new WaitForFixedUpdate();
        }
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
        // Traffic has its own test: here a car stopped at a crossing would pass for a closed route.
        Get("Tránsito").SetActive(false);
        // The construction can sit anywhere: its fixed points are relative to the mission root.
        Vector3 At(float x, float y, float z) => mission.transform.TransformPoint(new Vector3(x, y, z));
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

        // El punto exacto se ajusta a mano en la escena: basta con que sea la vereda de la entrada.
        Assert.That(Vector3.Distance(player.transform.position, Get("Inicio · Barrio").transform.position), Is.LessThan(20f));
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Tutorial"));
        Assert.That(pickUp.Invoke(tutorial, null), Is.False);
        Assert.That(continueToSite.Invoke(tutorial, null), Is.False);

        float deadline = Time.realtimeSinceStartup + 5f;
        while (Get("Teclas · MUÉVETE") == null && Time.realtimeSinceStartup < deadline) yield return null;
        // Moverse, mirar, correr y saltar, en una sola tarjeta que no detiene al jugador.
        var card = Get("Teclas · MUÉVETE");
        Assert.That(card, Is.Not.Null);
        var labels = string.Join(" ", Array.ConvertAll(card.GetComponentsInChildren<MaskableGraphic>(), text => text.GetType().GetProperty("text")?.GetValue(text)));
        foreach (string key in new[] { "W A S D", "MOUSE", "SHIFT", "ESPACIO", "CORRE", "SALTA" }) StringAssert.Contains(key, labels);
        Assert.That(card.GetComponentInChildren<RawImage>().material.shader.isSupported, Is.True);
        foreach (var word in card.GetComponentsInChildren<MaskableGraphic>())
            if (word.GetType().GetProperty("text")?.GetValue(word) is string said)
                Assert.AreEqual(said == "MUÉVETE" ? "Neutro-Bold SDF" : "SedgwickAveDisplay SDF", ((UnityEngine.Object)word.GetType().GetProperty("font").GetValue(word)).name, said);
        var sheet = card.GetComponentInChildren<RawImage>();
        // El rectángulo trae aire para la pintura; la lata es lo que mide el material.
        Assert.That(sheet.material.GetVector("_Size").x * sheet.rectTransform.localScale.x, Is.LessThan(830), "No tapa la pantalla");
        Assert.AreEqual(Vector2.one, sheet.rectTransform.anchorMin, "Arriba a la derecha");
        float tilt = sheet.rectTransform.localEulerAngles.z;
        yield return new WaitForSecondsRealtime(.6f);
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(tilt, sheet.rectTransform.localEulerAngles.z)), Is.GreaterThan(.02f), "La tarjeta sigue viva después de entrar");
        deadline = Time.realtimeSinceStartup + 12f;
        while (Get("Teclas · MUÉVETE") != null && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Get("Teclas · MUÉVETE"), Is.Null);
        yield return null;
        Assert.That(Get("Teclas · RASTRO"), Is.Not.Null, "Después de los movimientos, cómo marcar el objetivo");

        var route = Get("Ruta peatonal hasta la mochila").transform;
        var bag = Get("Mochila_Oscura");
        foreach (string item in new[] { "Modelo Libreta", "Spray Test update (2)" })
            Assert.That(bag.transform.Find(item).gameObject.activeInHierarchy, Is.True, item);
        // El rodillo y los lápices se encuentran más adelante.
        foreach (string item in new[] { "Modelo Rodillo", "Modelo Plumón" })
            Assert.That(bag.transform.Find(item).gameObject.activeInHierarchy, Is.False, item);
        var inventory = (Behaviour)player.GetComponent(Gameplay("GraffitiBackpack"));
        Assert.That(inventory.enabled, Is.False);
        // Un solo destino: se camina el mismo trazo que se pinta en el suelo.
        Assert.That(route.childCount, Is.EqualTo(1));
        var trail = new System.Collections.Generic.List<Vector3>();
        Array.Find(Gameplay("RastroRuta").GetMethods(), m => m.Name == "Trace" && m.GetParameters().Length == 5).Invoke(null, new object[] { body.bounds.center + Vector3.down*body.bounds.extents.y, route.GetChild(0).position, 200f, trail, false });
        Assert.That(trail.Count, Is.GreaterThan(100));
        yield return WalkTo(body, trail[30]);
        yield return null;
        Assert.That(Get("TOMA IMPULSO"), Is.Null, "Ya no hay segunda tarjeta");
        Assert.That(fps.GetType().GetField("canMove").GetValue(fps), Is.True);
        for (int i = 40; i < trail.Count; i += 10)
            yield return WalkTo(body, trail[i]);
        yield return WalkTo(body, route.GetChild(0).position);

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
        // Con el movimiento en REDUCIDO la ficha se suaviza, pero no se congela.
        float savedMotion = PlayerPrefs.GetFloat("FS.Menu.Motion", 1);
        PlayerPrefs.SetFloat("FS.Menu.Motion", .6f);
        bool picked = (bool)pickUp.Invoke(tutorial, null);
        PlayerPrefs.SetFloat("FS.Menu.Motion", savedMotion);
        Assert.That(picked, Is.True);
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
        // La portada: el nombre detrás del objeto y todo a la vista en menos de un segundo.
        var cover = Get("Portada · MOCHILA").GetComponent<Canvas>();
        Assert.AreEqual(RenderMode.ScreenSpaceCamera, cover.renderMode);
        Assert.That(cover.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1).Within(.01f));
        Assert.That(Get("Texto · MOCHILA").GetComponent<CanvasGroup>().alpha, Is.EqualTo(1).Within(.05f));
        Assert.That(Get("Mural de recogida").GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported, Is.True);
        Assert.That(Get("Trazo de la ficha").GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported, Is.True, "El trazo líquido");
        var liquid = Get("Trazo de la ficha").GetComponent<MeshRenderer>().sharedMaterial;
        Assert.That(liquid.GetFloat("_Motion"), Is.EqualTo(.6f).Within(.01f));
        while (Time.time - pickupStart < 4f) yield return null;
        float spin = liquid.GetFloat("_Spin");
        while (Time.time - pickupStart < 5f) yield return null;
        Assert.That(liquid.GetFloat("_Spin") - spin, Is.GreaterThan(.3f), "La pintura sigue dando vueltas al objeto");
        Assert.That(bag.GetComponentInChildren<Canvas>(), Is.Null);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.False);
        Assert.That(inventory.enabled, Is.False);
        deadline = Time.realtimeSinceStartup + 15f;
        while (bag.activeInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(Time.time - pickupStart, Is.InRange(9.6f, 11.4f), "Da tiempo a leer la ficha");
        yield return null;
        Assert.That(cover == null, Is.True, "La portada se va con el objeto");
        Assert.IsNull(Get("Trazo de la ficha"), "Y el trazo también");
        for (int i = 0; i < parts.Length; i++)
            CollectionAssert.AreEqual(materials[i], parts[i].sharedMaterials, parts[i].name);
        for (int i = 0; i < tools.Length; i++)
            Assert.That(bag.transform.Find(tools[i]).localPosition, Is.EqualTo(resting[i]), tools[i]);
        Assert.That(bag.activeInHierarchy, Is.False);
        Assert.That(inventory.enabled, Is.True);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.False);
        yield return ChooseGuided("Aerosol");
        Assert.That(continueToSite.Invoke(tutorial, null), Is.False);

        // The practice wall is the brick one beside the backpack.
        var wall = Get("Muro_001").GetComponent<MeshCollider>();
        Assert.That(wall.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Wall")));
        yield return WalkTo(body, new Vector3(wall.bounds.max.x + 1.7f, 37f, -2000f));
        Assert.That(Physics.Raycast(body.bounds.center, Vector3.left, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider, Is.EqualTo(wall));
        fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
        var paint = player.GetComponent(Gameplay("Pintando"));
        for (int i = 0; i < 64; i++)
        {
            Assert.That(Physics.Raycast(body.bounds.center + new Vector3(0, i / 8 * .22f - .4f, i % 8 * .22f - .8f), Vector3.left, out hit, 3f, ~0, QueryTriggerInteraction.Ignore) && hit.collider == wall);
            paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[] { hit, 0.08f });
        }
        fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);

        // Al guardar la lata el objetivo cambia solo: sin volver al cartel ni apretar E.
        Vector3 positionBeforeContinuing = player.transform.position;
        deadline = Time.realtimeSinceStartup + 3f;
        while (phase.GetValue(mission).ToString() == "Tutorial" && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsNull(Get("Primera marca · Recortes"), "La salida no debe abrir un editor de firmas.");
        Assert.That(Time.timeScale, Is.GreaterThan(0f));
        Assert.That(Vector3.Distance(player.transform.position, positionBeforeContinuing), Is.LessThan(.5f));
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Approach"));

        // La primera marca del callejón se presenta sola, una vez.
        var film = mission.GetType().GetField("sequence", Private).GetValue(mission);
        Transform Shown() => (Transform)film.GetType().GetProperty("Mark").GetValue(film);
        var firstMark = ((Renderer[])mission.GetType().GetField("mascarasMuros", Private).GetValue(mission))[0].transform;
        Assert.IsNull(Shown(), "Todavía lejos de la primera marca");
        yield return WalkTo(body, firstMark.position - firstMark.forward * 5 + Vector3.back * 3);
        deadline = Time.realtimeSinceStartup + 2f;
        while (!Shown() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreSame(firstMark, Shown());
        yield return null;
        Assert.IsTrue(firstMark.GetComponent<Renderer>().enabled, "La máscara se ve mientras se explica");
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        film.GetType().GetField("time", Private).SetValue(film, 9.1f);
        deadline = Time.realtimeSinceStartup + 2f;
        while (Shown() && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        Assert.IsNull(Shown(), "Se explica una sola vez");

        var approach = (Transform[])mission.GetType().GetField("approach", Private).GetValue(mission);
        foreach (Transform waypoint in approach)
        {
            yield return WalkTrail(body, waypoint.position);
            yield return null;
            if (waypoint != approach[0]) continue;
            // Al salir del pasaje la cámara presenta la obra, una sola vez.
            var shows = film.GetType().GetProperty("ShowsSite");
            Assert.IsTrue((bool)shows.GetValue(film), "Vista de la obra");
            yield return null;
            var marks = (Renderer[])mission.GetType().GetField("mascarasMuros", Private).GetValue(mission);
            for (int i = 0; i < marks.Length; i++) Assert.AreEqual(i >= 4 && i < 12, marks[i].enabled, "Se ven sólo las marcas de adentro: " + marks[i].name);
            // Cartel, entrada y tres obreros. El resto son muros: ocho marcas, dos en la misma pared.
            Assert.AreEqual(7 + 5, ((IList)film.GetType().GetField("siteShots", Private).GetValue(film)).Count);
            // Mientras se ven los muros no hay texto; en el cartel y los obreros, sí.
            var reel = film.GetType().GetField("time", Private);
            string Caption() { var line = film.GetType().GetField("dialogue", Private).GetValue(film); return (string)line.GetType().GetProperty("text").GetValue(line); }
            float Cut(string name) => (float)film.GetType().GetField(name, Private).GetValue(film);
            foreach (var (at, words) in new[] { (2.5f, "firma"), ((Cut("signEnd") + Cut("wallsEnd")) / 2, ""), (Cut("wallsEnd") + 1, "Obreros") })
            {
                reel.SetValue(film, at);
                yield return null;
                yield return null;
                if (words == "") Assert.AreEqual("", Caption());
                else StringAssert.Contains(words, Caption());
            }
            film.GetType().GetField("time", Private).SetValue(film, 60f);
            yield return null;
            yield return null;
            Assert.IsFalse((bool)shows.GetValue(film));
            Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
            Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Approach"));
        }
        yield return null;
        Assert.That(phase.GetValue(mission).ToString(), Is.EqualTo("Stealth"));
        yield return null;
        Assert.IsNotNull(Get("Teclas · SIGILO"), "La tarjeta de sigilo");
        var primers = (Collider[])mission.GetType().GetField("primerWalls", Private).GetValue(mission);
        foreach (var primer in primers)
        {
            Assert.That(primer.enabled, Is.True);
            Assert.That(primer.gameObject.layer, Is.EqualTo(wall.gameObject.layer));
        }
        var roofSign = Get("Cartel_019 (1)");
        int wallLayer = LayerMask.NameToLayer("Wall");
        Assert.AreEqual(wallLayer, roofSign.layer);
        Assert.IsFalse(Physics.Raycast(At(241,69,-990), Vector3.forward, 9, 1 << wallLayer));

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
        teleport.Invoke(fps, new object[]{At(250, 37.05f, -963), Quaternion.identity});
        yield return WalkTo(body, At(216.5f, 35.5f, -963));
        var interior = (Array)mission.GetType().GetField("interior", Private).GetValue(mission);
        // This walk checks the route. The cameras have their own test and simulation.
        mission.GetType().GetField("reprieve", Private).SetValue(mission, 9999f);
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
                    // Con cajas delante del agarre se llega trepándolas, no a pie.
                    var foot = grip.bounds.center - target.forward * 1.19f;
                    Physics.SphereCast(new Vector3(foot.x, grip.bounds.max.y + .3f, foot.z), .5f, Vector3.down, out var under, 12, 1 | 1 << 8, QueryTriggerInteraction.Ignore);
                    if (under.point.y > body.bounds.min.y + .8f && under.point.y < grip.bounds.max.y - 1) yield return Run(fps, body, under.point, 7);
                    else
                    {
                        Physics.Raycast(new Vector3(foot.x, grip.bounds.min.y + 1, foot.z), Vector3.down, out var ground, 6, 1 | 1 << 8, QueryTriggerInteraction.Ignore);
                        yield return WalkTrail(body, ground.point);
                    }
                }
                Assert.AreEqual("Climb", phase.GetValue(mission).ToString());
                var startClimb = fps.GetType().GetMethod("TryStartParkour", Private);
                var moveClimb = fps.GetType().GetMethod("StepClimbing", Private);
                Assert.IsTrue((bool)startClimb.Invoke(fps, new object[]{target.forward}), "Agarre del borde: " + target.name + " desde " + body.transform.position);
                var climbing = fps.GetType().GetMethod("IsClimbing");
                // The short step between planks goes straight into the mantle animation.
                if (!grip) Assert.IsTrue((bool)climbing.Invoke(fps, null));
                for (int frame = 0; frame < 300 && (bool)climbing.Invoke(fps, null); frame++)
                    moveClimb.Invoke(fps, new object[]{Vector2.up, false, .016f});
                Assert.IsTrue((bool)fps.GetType().GetMethod("IsParkouring").Invoke(fps, null), "Salida al borde");
                deadline = Time.realtimeSinceStartup + 3f;
                while (!body.enabled && Time.realtimeSinceStartup < deadline) yield return null;
            }
            else yield return WalkTrail(body, target.position);
            // Wait for the capsule to settle after landing.
            deadline = Time.realtimeSinceStartup + 2f;
            do { yield return new WaitForFixedUpdate(); }
            while (!body.isGrounded && Time.realtimeSinceStartup < deadline);
            yield return null;
            Assert.That(body.bounds.min.y, Is.EqualTo(target.position.y).Within(.65f), target.name);
            if (target.position.y > 75) reachedRoof = true;
            if (!reachedRoof) Assert.AreEqual("Climb", phase.GetValue(mission).ToString());
        }
        Assert.AreEqual(9, scaffoldGrips, "Tres andamios con dos tablones y una salida cada uno");
        Assert.IsTrue(reachedRoof);
        Assert.AreEqual("Sign", phase.GetValue(mission).ToString());
        equipped.SetValue(backpack, Enum.Parse(equipped.PropertyType, "Aerosol"));
        var board = (Collider)mission.GetType().GetField("billboard", Private).GetValue(mission);
        Assert.IsTrue(board.transform.IsChildOf(roofSign.transform));
        Assert.AreEqual(wallLayer, board.gameObject.layer);
        // The walkway is deeper than the arm: step up to the panel, as the marker asks.
        var spot = (Transform)mission.GetType().GetField("billboardMarker", Private).GetValue(mission);
        yield return ChooseGuided("Libreta");
        var quick = Get("Player").GetComponent(Gameplay("GraffitiQuickPainter"));
        var notebook = quick.GetType().GetField("book").GetValue(quick);
        Assert.IsTrue((bool)notebook.GetType().GetProperty("IsOpen").GetValue(notebook), "Elegirla abre la libreta");
        notebook.GetType().GetMethod("Close").Invoke(notebook, null);
        yield return new WaitForSecondsRealtime(.6f);
        yield return WalkTo(body, spot.position + board.transform.forward * 1.8f);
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
        Assert.IsFalse((bool)mission.GetType().GetField("billboardComplete", Private).GetValue(mission), "Con la lata suelta no basta: el cartel se hace con la libreta");
        Assert.AreEqual("Libreta", backpack.GetType().GetProperty("Suggested", Private).GetValue(backpack).ToString(), "La mochila se abre en la libreta");
        quick.GetType().GetMethod("SetQuickMode", Private, null, new[] { typeof(bool), typeof(bool) }, null).Invoke(quick, new object[] { true, false });
        Assert.IsTrue(Physics.Raycast(body.bounds.center + Vector3.up * 1.1f, -board.transform.forward, out var place, 4, ~0, QueryTriggerInteraction.Ignore));
        Assert.IsTrue((bool)quick.GetType().GetMethod("TryBegin").Invoke(quick, new object[] { place }), "Cabe en el cartel");
        for (int i = 0; i < 400 && !(bool)quick.GetType().GetMethod("Advance").Invoke(quick, new object[] { .05f }); i++) { }
        Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType(Gameplay("GraffitiRemate")), "Al 100 % la pintura rodea la pieza");
        yield return null;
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
        yield return GoBackDownAndEscape(mission, fps, body, interior, phase, Emotion);
        var exit = (Transform[])mission.GetType().GetField("returnRoute", Private).GetValue(mission);
        foreach (var point in exit) yield return WalkTrail(body, point.position);
        Assert.That(body.transform.position.x, Is.LessThan(190), "Se sale por el portón derecho");
        yield return null;
        yield return null;
        Assert.AreEqual("Explore", phase.GetValue(mission).ToString());
        // La película de Ciudad Clara parte al cruzar el portón, sin buscar la fachada.
        deadline = Time.realtimeSinceStartup + 3f;
        while ((bool)fps.GetType().GetField("canMove").GetValue(fps) && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(body.transform.position.x, Is.GreaterThan(172), "Sigue junto al portón");
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        var mural = (Material)sequence.GetType().GetField("mural", Private).GetValue(sequence);
        Assert.AreSame(poster, notice.GetComponentInChildren<Canvas>());
        Assert.AreEqual(0f, mural.GetFloat("_Reveal"), "El anuncio empieza con el emblema.");
        clock.SetValue(sequence, 4f);
        yield return null;
        yield return null;
        Assert.AreEqual(1f, mural.GetFloat("_Reveal"), "La alarma debe mostrar el mural de la obra.");
        var image = sequence.GetType().GetField("billboardImage", Private).GetValue(sequence);
        var evidence = sequence.GetType().GetField("negative", Private).GetValue(sequence);
        Assert.IsNotNull(evidence);
        Assert.AreSame(evidence, image.GetType().GetProperty("texture").GetValue(image));
        Assert.IsTrue(mural.GetTexture("_Order") is RenderTexture stamp && stamp.IsCreated(), "La orden ya viene impresa sobre la pieza");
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
        Assert.AreEqual(0f, mural.GetFloat("_Reveal"));

        var district = mission.GetType().GetField("barrio", Private).GetValue(mission);
        var escape = (Transform[])district.GetType().GetField("recorrido").GetValue(district);
        foreach (string gone in new[] { "Reflector 1", "Reflector 2", "Reflector 3", "Reflector 4", "Interruptor de la calle", "Valla" }) Assert.IsNull(Get(gone), "El pasaje queda libre: " + gone);
        Assert.AreEqual(2, ((System.Collections.ICollection)mission.GetType().GetField("street", Private).GetValue(mission)).Count, "Las cámaras de la calle siguen");
        // Terminada la cornisa se va directo a hablar con los dos personajes.
        var teleportTo = fps.GetType().GetMethod("TeleportTo");
        teleportTo.Invoke(fps, new object[] { escape[8].position + Vector3.up * 1.8f, Quaternion.identity });
        mission.GetType().GetField("fallPeak", Private).SetValue(mission, escape[8].position.y + 1.8f);
        yield return new WaitForSeconds(.5f);
        mission.GetType().GetField("routeIndex", Private).SetValue(mission, 9);
        mission.GetType().GetMethod("NextBlock", Private).Invoke(mission, null);
        Assert.AreEqual("Court", phase.GetValue(mission).ToString());
        var court = (Transform)mission.GetType().GetField("court", Private).GetValue(mission);
        // Bajar de la cornisa al techo y del techo a la calle es parte del camino: no devuelve arriba.
        yield return Run(fps, body, new Vector3(72.5f, 41.95f, -1622), 5);
        yield return new WaitForSeconds(.4f);
        Assert.That(body.bounds.min.y, Is.EqualTo(41.95f).Within(.6f), "Primero el techo");
        yield return Run(fps, body, new Vector3(79.5f, court.position.y, body.transform.position.z), 7);
        yield return new WaitForSeconds(.4f);
        Assert.That(body.bounds.min.y, Is.EqualTo(court.position.y).Within(.5f), "Se baja a la calle de un salto");
        yield return WalkTrail(body, court.position + court.forward * 3);
        mission.GetType().GetMethod("TalkToCrew", Private).Invoke(mission, null);
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        string Line() { var line = sequence.GetType().GetField("dialogue", Private).GetValue(sequence); return (string)line.GetType().GetProperty("text").GetValue(line); }
        // Qué parte de las franjas que caben en la pieza lleva pintada.
        float Painted() => (int)sequence.GetType().GetField("painted", Private).GetValue(sequence) / (28f * (int)sequence.GetType().GetField("lanes", Private).GetValue(sequence));
        clock.SetValue(sequence, 4f);
        yield return null;
        yield return null;
        StringAssert.Contains("TOÑO", Line(), "Conversan mientras tapan el mural");
        Assert.That(Painted(), Is.InRange(.2f, .8f), "La brigada va a medio camino");
        clock.SetValue(sequence, 13f);
        yield return null;
        yield return null;
        Assert.AreEqual(1f, Painted(), "La pieza queda tapada antes de ver a la crew");
        Assert.IsTrue(((Transform)sequence.GetType().GetField("note", Private).GetValue(sequence)).gameObject.activeInHierarchy, "Lucho tiene el papel en la mano");
        clock.SetValue(sequence, 15f);
        yield return null;
        yield return null;
        Assert.IsTrue(((RectTransform)sequence.GetType().GetField("ticket", Private).GetValue(sequence)).gameObject.activeInHierarchy, "La nota se lee en pantalla");
        clock.SetValue(sequence, 30f);
        yield return null;
        yield return null;
        Assert.AreEqual("Car", phase.GetValue(mission).ToString());
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));

        // Por la calzada no vale: hay que pasar por el paso nivel.
        int Leg() => (int)mission.GetType().GetField("routeIndex", Private).GetValue(mission);
        var bridge = (Transform)mission.GetType().GetField("pasarela", Private).GetValue(mission);
        var roof = (BoxCollider)mission.GetType().GetField("techoAuto", Private).GetValue(mission);
        teleportTo.Invoke(fps, new object[] { new Vector3(bridge.position.x, 36.8f, bridge.position.z), Quaternion.identity });
        yield return new WaitForSeconds(.4f);
        Assert.AreEqual(0, Leg(), "Debajo de la pasarela no cuenta");
        Assert.IsTrue((bool)fps.GetType().GetMethod("TryTeleportToGround", new[] { typeof(Transform) }).Invoke(fps, new object[] { court }));
        yield return null;
        yield return WalkTrail(body, bridge.position);
        yield return null;
        yield return null;
        Assert.AreEqual(1, Leg());
        yield return WalkTrail(body, roof.transform.position);
        yield return null;
        Assert.AreEqual("Car", phase.GetValue(mission).ToString(), "Falta subirse");
        yield return Run(fps, body, new Vector3(roof.bounds.center.x, 38.9f, roof.bounds.center.z - .6f), 5);
        // Arriba del auto se ve la detención del otro grafitero.
        deadline = Time.realtimeSinceStartup + 3f;
        while ((bool)fps.GetType().GetField("canMove").GetValue(fps) && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps));
        GameObject stranger = Get("Grafitero de otra crew"), agent = Get("Ciudad Clara 1");
        Assert.IsNotNull(stranger);
        Assert.IsNull(agent, "Los agentes todavía no llegan");
        Transform Hips(GameObject actor) => Array.Find(actor.GetComponentsInChildren<Transform>(), bone => bone.name.EndsWith(":Hips"));
        float street = stranger.transform.position.y;
        Assert.That(Hips(stranger).position.y - street, Is.GreaterThan(1f), "Pinta de pie");
        clock.SetValue(sequence, 11f);
        // El cuerpo llega a la pose nueva desde la que tenía.
        yield return new WaitForSeconds(.3f);
        Assert.That(Hips(stranger).position.y - street, Is.LessThan(.6f), "Lo tienen contra el suelo");
        Assert.IsNotNull(Get("Ciudad Clara 1"));
        Assert.IsNotNull(Get("Ciudad Clara 2"));
        clock.SetValue(sequence, 15f);
        yield return null;
        float before = stranger.transform.position.x;
        yield return new WaitForSeconds(.4f);
        Assert.That(stranger.transform.position.x, Is.LessThan(before - .5f), "Se lo llevan hacia el auto azul");
        clock.SetValue(sequence, 60f);
        yield return null;
        yield return null;
        yield return null;
        Assert.AreEqual("Alley", phase.GetValue(mission).ToString());
        Assert.IsNull(Get("Ciudad Clara 1"));
        Assert.IsNull(Get("Grafitero de otra crew"));
        Assert.IsNotNull(Get("Pieza inconclusa"), "La pieza queda a medias en el muro");
        Assert.IsNotNull(Get("Lata del callejón"));
        // El muro de ladrillo se pasa desde el techo; después, el callejón hacia el este.
        var alley = (Transform[])mission.GetType().GetField("callejon", Private).GetValue(mission);
        var hop = new System.Collections.Generic.List<Vector3>();
        var hopCall = new object[] { body.bounds.center + Vector3.down * body.bounds.extents.y, alley[0].position, 220f, hop, false };
        Array.Find(Gameplay("RastroRuta").GetMethods(), m => m.Name == "Trace" && m.GetParameters().Length == 5).Invoke(null, hopCall);
        Assert.That(hop.Count, Is.InRange(2, 30), "El rastro sube al muro: no da la vuelta a la manzana");
        yield return Run(fps, body, alley[1].position, 5);
        yield return null;
        yield return null;
        Assert.AreEqual(2, Leg());
        // Los que se llevaron al otro lo oyen caer: película, y salen detrás de él.
        Assert.IsNotNull(Get("Persecución en el callejón"));
        clock.SetValue(sequence, 60f);
        yield return null;
        yield return null;
        Assert.IsNull(Get("Persecución en el callejón"));
        Assert.AreEqual("Alley", phase.GetValue(mission).ToString());
        Assert.IsNotNull(Get("Agente de Ciudad Clara"));
        Assert.That(alley[2].position.x, Is.GreaterThan(alley[1].position.x + 40), "En contra de los agentes");
        yield return Run(fps, body, alley[2].position, 7);
        yield return null;
        yield return null;
        Assert.AreEqual("Ledge", phase.GetValue(mission).ToString(), "El callejón termina al pie de las cornisas");
        var climbPoints = (Transform[])mission.GetType().GetField("subida", Private).GetValue(mission);
        teleportTo.Invoke(fps, new object[] { climbPoints[^1].position + Vector3.up * 1.7f, Quaternion.identity });
        mission.GetType().GetField("fallPeak", Private).SetValue(mission, climbPoints[^1].position.y + 1.7f);
        yield return new WaitForSeconds(.6f);
        Assert.AreEqual("Roof", phase.GetValue(mission).ToString());
        Assert.AreEqual("Neutral", Emotion(), "La alerta termina antes de volver a la calle");
        Assert.IsNull(Get("Agente de Ciudad Clara"), "Arriba ya no lo siguen");
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
    }

    [UnityTest]
    public IEnumerator EveryMomentHasItsEmotion()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var palette = mission.GetType().GetField("palette", Private).GetValue(mission);
        Assert.AreEqual("Neutral", palette.GetType().GetProperty("CurrentEmotion").GetValue(palette).ToString(), "Al aparecer en el mapa");
        var mood = mission.GetType().GetMethod("Mood", Private);
        var step = mission.GetType().GetField("<CurrentStep>k__BackingField", Private);
        // Sin la mochila todavía no se puede pintar.
        fps.GetType().GetProperty("GraffitiAvailable").SetValue(fps, true);
        fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
        Assert.IsTrue((bool)fps.GetType().GetMethod("IsGraffitiMode").Invoke(fps, null));
        mission.GetType().GetField("adrenaline", Private).SetValue(mission, 1f);
        var original = step.GetValue(mission);
        foreach (var value in Enum.GetValues(step.FieldType))
        {
            step.SetValue(mission, value);
            Assert.AreEqual("CreativeFlow", mood.Invoke(mission, null).ToString(), "Pintando en " + value);
        }
        // Sin la lata: ira al huir, al ser buscado y después de ver la detención; lo demás, neutral.
        fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
        foreach (var value in Enum.GetValues(step.FieldType))
        {
            step.SetValue(mission, value);
            bool angry = Array.IndexOf(new[] { "Prime", "Climb", "Evade", "Escape", "Alley", "Ledge" }, value.ToString()) >= 0;
            Assert.AreEqual(angry ? "Anger" : "Neutral", mood.Invoke(mission, null).ToString(), "En " + value);
        }
        step.SetValue(mission, original);
        // La detención se ve en blanco y negro.
        var film = mission.GetType().GetField("sequence", Private).GetValue(mission);
        var quick = mission.GetType().GetField("quick", Private).GetValue(mission);
        film.GetType().GetMethod("ShowArrest").Invoke(film, new[] { mission.GetType().GetField("detencion", Private).GetValue(mission), quick.GetType().GetField("artworkMaterial").GetValue(quick), quick.GetType().GetField("library").GetValue(quick) });
        yield return null;
        yield return null;
        Assert.AreEqual("Comic", palette.GetType().GetProperty("CurrentEmotion").GetValue(palette).ToString(), "Mientras se lo llevan");
        film.GetType().GetMethod("Stop").Invoke(film, null);
    }

    [UnityTest]
    public IEnumerator FreeWallsAreReachableAndCountAsTags()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var body = Get("Player").GetComponent<CharacterController>();
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        mission.GetType().GetField("recordProgress", Private).SetValue(mission, false);
        fps.GetType().GetField("canMove").SetValue(fps, true);
        fps.GetType().GetProperty("GraffitiAvailable").SetValue(fps, true);
        mission.GetType().GetField("reprieve", Private).SetValue(mission, 9999f);
        mission.GetType().GetField("maskExplained", Private).SetValue(mission, true);
        void Go(string step) => mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(mission.GetType().GetNestedType("Step"), step) });
        var paint = Get("Player").GetComponent(Gameplay("Pintando"));
        var walls = (Collider[])Read("murosLibres");
        var masks = (Renderer[])Read("mascarasMuros");
        int onTheWay = (int)Read("marcasDelCamino");
        Assert.That(walls.Length, Is.EqualTo(20));
        Assert.That(masks.Length, Is.EqualTo(20));
        // Ninguna derecha, no todas hacia el mismo lado, y enteras sobre su pared.
        var flat = mission.GetType().GetMethod("LiesFlat", BindingFlags.Static | BindingFlags.NonPublic);
        var turns = Array.ConvertAll(masks, mask => Mathf.DeltaAngle(0, mask.transform.eulerAngles.z));
        for (int i = 0; i < masks.Length; i++)
        {
            Assert.That(Mathf.Abs(turns[i]), Is.InRange(6.5f, 21.5f), masks[i].name);
            Assert.IsTrue((bool)flat.Invoke(null, new object[] { masks[i].transform, walls[i] }), "Cortada: " + masks[i].name);
        }
        Assert.That(new System.Collections.Generic.HashSet<int>(Array.ConvertAll(turns, turn => Mathf.RoundToInt(turn * 10))).Count, Is.GreaterThan(12));
        // Las cuatro últimas son los carteles, que se pintan colgado y tienen su propia prueba.
        const int standing = 16;
        Go("Approach");
        for (int i = 0; i < standing; i++)
        {
            var wall = walls[i];
            Assert.That(wall.CompareTag("Wall") && wall.gameObject.layer == LayerMask.NameToLayer("Wall"), wall.name);
            if (i == onTheWay) Go("Climb");
            if (i == 12) Go("Car");
            var face = -masks[i].transform.forward;
            var desk = masks[i].transform.position + face * 1.9f;
            mission.GetType().GetField("fallPeak", Private).SetValue(mission, desk.y);
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { desk, Quaternion.LookRotation(-face) });
            float limit = Time.time + 3;
            do yield return null; while (!body.isGrounded && Time.time < limit);
            Assert.That(Vector3.ProjectOnPlane(body.transform.position - desk, Vector3.up).magnitude, Is.LessThan(.5f), "Sin sitio ante " + wall.name);
            fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
            for (int k = 0; k < 96; k++)
            {
                var from = body.bounds.center + Vector3.up * (.2f + k / 16 * .25f);
                Assert.IsTrue(Physics.Raycast(from, -face + Vector3.Cross(Vector3.up, face) * ((k % 16 - 7) * .1f), out var mark, 4, ~0, QueryTriggerInteraction.Ignore));
                // En los bordes del abanico puede haber un pilar.
                if (mark.collider != wall) continue;
                paint.GetType().GetMethod("PaintStroke", Private).Invoke(paint, new object[] { mark, .08f });
            }
            yield return null;
            yield return null;
            Assert.That(((bool[])Read("tagged"))[i], Is.True, "No contó el tag de " + masks[i].name);
            Assert.That(masks[i].enabled, Is.False);
            if (i+1 < walls.Length) Assert.That(((bool[])Read("tagged"))[i+1], Is.False, "Cada marca cuenta por separado");
            fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return null;
        }
        Assert.That(Array.FindAll((bool[])Read("tagged"), done => done).Length, Is.EqualTo(standing));
        Assert.That(mission.GetType().GetProperty("CurrentStep").GetValue(mission).ToString(), Is.EqualTo("Car"), "Los muros libres no cambian el paso");
    }

    [UnityTest]
    public IEnumerator EnteringGraffitiLooksAtTheWall()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = (Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        var walls = (Collider[])Read("murosLibres");
        var masks = (Renderer[])Read("mascarasMuros");
        mission.enabled = false;
        var type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        type.GetProperty("GraffitiAvailable").SetValue(fps, true);
        var view = Camera.main.transform;
        var wrong = new System.Collections.Generic.List<string>();
        // Hacia dónde quedan el cuerpo y la cámara respecto del muro.
        foreach (var (stands, looks) in new[] { (0f, 0f), (180f, 0f), (110f, 0f), (180f, 180f), (0f, 180f), (180f, 90f) })
            for (int i = 0; i < 12; i += 3)
            {
                var face = -masks[i].transform.forward;
                float yaw = Quaternion.LookRotation(-face).eulerAngles.y;
                type.GetMethod("TeleportTo").Invoke(fps, new object[] { masks[i].transform.position + face * 1.9f, Quaternion.Euler(0, yaw + stands, 0) });
                foreach (string name in new[] { "orbitYaw", "cameraYaw" }) type.GetField(name, Private).SetValue(fps, yaw + looks);
                type.GetField("pitch", Private).SetValue(fps, 8f);
                yield return new WaitForSeconds(.5f);
                string what = masks[i].name + " cuerpo " + stands + " cámara " + looks;
                if (!(bool)type.GetMethod("CanEnterGraffitiMode", Private).Invoke(fps, null)) { wrong.Add(what + ": la Q no entra"); continue; }
                type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
                yield return new WaitForSeconds(.6f);
                if (!Physics.Raycast(view.position, view.forward, out var seen, 4, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || seen.collider != walls[i])
                    wrong.Add(what + ": mira " + (seen.collider ? seen.collider.name : "al aire"));
                type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
                yield return null;
            }
        Assert.IsEmpty(wrong, string.Join("\n", wrong));
    }

    [UnityTest]
    public IEnumerator MasksShowAndFadeWithTheTrail()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        var masks = (Renderer[])Read("mascarasMuros");
        int Shown() => Array.FindAll(masks, mask => mask.enabled).Length;
        Assert.AreEqual(0, Shown(), "En el tutorial no hay marcas");
        fps.GetType().GetField("canMove").SetValue(fps, true);
        mission.GetType().GetField("maskExplained", Private).SetValue(mission, true);
        mission.GetType().GetField("reprieve", Private).SetValue(mission, 9999f);
        ((bool[])Read("tagged"))[4] = true;
        foreach (var (step, expected) in new[] { ("Approach", 4), ("Climb", 7), ("Car", 4) })
        {
            mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(mission.GetType().GetNestedType("Step"), step) });
            yield return null;
            var cue = Read("wayfinder");
            var age = cue.GetType().GetProperty("PulseAge", Private);
            bool on = false, off = false;
            Time.timeScale = 5;
            for (float end = Time.time + 42; Time.time < end;)
            {
                bool pulse = (float)age.GetValue(cue) >= 0;
                Assert.AreEqual(pulse ? expected : 0, Shown(), step);
                on |= pulse; off |= !pulse;
                yield return null;
            }
            Assert.IsTrue(on && off, "En dieciséis segundos se encienden y se apagan");
        }
    }

    [UnityTest]
    public IEnumerator RollerOnlyShowsWhilePainting()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var backpack = (Behaviour)Get("Player").GetComponent(Gameplay("GraffitiBackpack"));
        backpack.enabled = true;
        fps.GetType().GetField("canMove").SetValue(fps, true);
        fps.GetType().GetProperty("GraffitiAvailable").SetValue(fps, true);
        // Frente al muro de la planta baja: el rodillo se dibuja al apuntar.
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(259.2f, 37.05f, -1670.7f), Quaternion.identity });
        yield return new WaitForSeconds(1);
        int Rollers()
        {
            int shown = 0;
            foreach (var part in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (part.name.StartsWith("Rodillo", StringComparison.OrdinalIgnoreCase) && (part.name.EndsWith("equipado") || part.name.EndsWith("primer plano"))) shown++;
            return shown;
        }
        // Se saca de la mochila como en el juego: abrir, elegir y cerrar.
        var item = backpack.GetType().GetProperty("Equipped").PropertyType;
        backpack.GetType().GetMethod("Unlock", Private).Invoke(backpack, new object[] { Enum.Parse(item, "Rodillo") });
        Assert.That(backpack.GetType().GetMethod("TryOpen", Private).Invoke(backpack, new object[] { Enum.Parse(item, "Rodillo"), null }), Is.True);
        yield return new WaitForSeconds(.8f);
        backpack.GetType().GetMethod("BeginClose", Private).Invoke(backpack, new object[] { Enum.Parse(item, "Rodillo") });
        yield return new WaitForSeconds(.8f);
        Assert.AreEqual("Rodillo", backpack.GetType().GetProperty("Equipped").GetValue(backpack).ToString());
        Assert.AreEqual(0, Rollers(), "Fuera del modo graffiti no hay rodillo en la mano");
        for (int i = 0; i < 2; i++)
        {
            fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(1, Rollers(), "Al pintar aparece");
            fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(0, Rollers(), "Al salir desaparece");
        }
    }

    [UnityTest]
    public IEnumerator ToolsAreFoundOnTheWayAndUnlockTheBackpack()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var backpack = (Behaviour)Get("Player").GetComponent(Gameplay("GraffitiBackpack"));
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        var steps = mission.GetType().GetNestedType("Step");
        void Go(string step) => mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(steps, step) });
        string Step() => mission.GetType().GetProperty("CurrentStep").GetValue(mission).ToString();
        var type = backpack.GetType();
        string Equipped() => type.GetProperty("Equipped").GetValue(backpack).ToString();
        var focus = type.GetField("focus", Private);
        // Lo que la mochila deja elegir, dando la vuelta completa.
        string Reachable()
        {
            var seen = new System.Collections.Generic.List<string>();
            focus.SetValue(backpack, Enum.Parse(focus.FieldType, "Aerosol"));
            for (int i = 0; i < 4; i++)
            {
                type.GetMethod("MoveFocus", Private).Invoke(backpack, new object[] { 1 });
                string at = focus.GetValue(backpack).ToString();
                if (!seen.Contains(at)) seen.Add(at);
            }
            seen.Sort();
            return string.Join(" ", seen);
        }
        void Stand(Component tool)
        {
            var at = tool.transform.position + new Vector3(-1.4f, 1.7f, -1.4f);
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.Euler(0, 45, 0) });
            mission.GetType().GetField("fallPeak", Private).SetValue(mission, at.y);
        }
        bool Take(Component tool) => (bool)tool.GetType().GetMethod("TryTake").Invoke(tool, null);
        IEnumerator ReadCard(Component tool)
        {
            var busy = tool.GetType().GetProperty("Presenting");
            Assert.IsTrue((bool)busy.GetValue(tool));
            Assert.IsFalse((bool)fps.GetType().GetField("canMove").GetValue(fps), "Se lee con el jugador quieto");
            yield return new WaitForSeconds(1);
            Assert.IsNotNull(Get("Mural de recogida"));
            float limit = Time.time + 13;
            while ((bool)busy.GetValue(tool) && Time.time < limit) yield return null;
            yield return null;
            Assert.IsNull(Get("Mural de recogida"));
            Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
            Assert.IsTrue((bool)fps.GetType().GetProperty("GraffitiAvailable").GetValue(fps));
        }

        fps.GetType().GetField("canMove").SetValue(fps, true);
        fps.GetType().GetProperty("GraffitiAvailable").SetValue(fps, true);
        backpack.enabled = true;
        // La vista de la mochila hace falta para mover el foco.
        type.GetMethod("EnsureView", Private).Invoke(backpack, null);
        // Aquí sólo importan los útiles: sin las películas del camino.
        foreach (string film in new[] { "maskExplained", "siteShown" }) mission.GetType().GetField(film, Private).SetValue(mission, true);
        var pencils = (Component)Read("lapices");
        var roller = (Component)Read("rodillo");
        Assert.AreEqual("Aerosol Libreta", Reachable());
        Stand(pencils);
        yield return new WaitForSeconds(.5f);
        Assert.IsFalse(Take(pencils), "Antes del primer tag no se recoge nada");
        Go("Approach");
        Assert.IsFalse(Take(roller), "Lejos del rodillo");
        Assert.IsTrue(Take(pencils));
        yield return ReadCard(pencils);
        yield return ChooseGuided("Plumon");
        Assert.AreEqual("Plumon", Equipped());
        Assert.AreEqual("Aerosol Libreta Plumon", Reachable());
        Assert.IsFalse(Take(pencils), "Es único");

        // Tomar el rodillo cierra el sigilo aunque se haya llegado de pie.
        Go("Stealth");
        Stand(roller);
        yield return new WaitForSeconds(.5f);
        Assert.IsTrue(Take(roller));
        Assert.AreEqual("Prime", Step());
        yield return ReadCard(roller);
        yield return ChooseGuided("Rodillo");
        Assert.AreEqual("Rodillo", Equipped());
        Assert.AreEqual("Aerosol Libreta Plumon Rodillo", Reachable());
        Assert.That((float)Read("exposure"), Is.LessThan(.5f));
        Assert.AreEqual("Prime", Step());
    }

    // Las rodillas van al frente: ni abiertas hacia los lados ni plegadas contra el pecho.
    static void AssertHumanLegs(Transform player, string when = "")
    {
        Transform Bone(string id) => Array.Find(player.GetComponentsInChildren<Transform>(), b => b.name.EndsWith(":" + id));
        foreach (var side in new[] { "Left", "Right" })
        {
            Vector3 hip = Bone(side + "UpLeg").position, knee = Bone(side + "Leg").position, foot = Bone(side + "Foot").position;
            Assert.Greater(Vector3.Angle(hip - knee, foot - knee), 55, side + ": pierna demasiado doblada" + when);
            var bend = Vector3.ProjectOnPlane(knee - hip, foot - hip);
            if (bend.magnitude > .08f) Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(bend, Vector3.up), player.forward), 50, side + ": rodilla abierta hacia el lado" + when);
        }
    }

    [UnityTest]
    public IEnumerator ClimbingLegsBendLikeAPerson()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.layer = 3;
        wall.transform.position = new Vector3(0, 600, -1700);
        wall.transform.localScale = new Vector3(12, 40, 1);
        var surface = wall.AddComponent(Gameplay("ClimbableSurface"));
        type.GetField("canMove").SetValue(fps, true);
        // También a pocos cuadros por segundo, donde los pies tienen menos tiempo de seguir al cuerpo.
        foreach (int fpsRate in new[] { 60, 20 })
        foreach (bool ladder in new[] { false, true })
        {
            Time.captureDeltaTime = 1f / fpsRate;
            surface.GetType().GetField("allowSideways").SetValue(surface, !ladder);
            var start = new Vector3(0, 590, -1701.35f);
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { start, Quaternion.identity });
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(start, Vector3.forward, out var hit, 3, 1 << 3));
            Assert.AreEqual(true, type.GetMethod("TryEnterClimb", Private).Invoke(fps, new object[] { hit }));
            // Sólo al agarrarse se le da tiempo de acomodarse: parar y volver a partir también tiene que verse bien.
            float settled = Time.time + .4f;
            foreach (float way in new[] { 0f, 1f, 0f, -1f })
                for (float end = Time.time + 1.2f; Time.time < end;)
                {
                    type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1);
                    type.GetMethod("StepClimbing", Private).Invoke(fps, new object[] { new Vector2(0, way), false, Time.deltaTime });
                    yield return null;
                    Assert.AreEqual(true, type.GetMethod("IsClimbing").Invoke(fps, null), "se soltó del muro");
                    if (Time.time > settled) AssertHumanLegs(fps.transform, $" (escala {ladder}, hacia {way}, {fpsRate} fps)");
                }
            type.GetMethod("ExitClimb", Private).Invoke(fps, new object[] { false });
        }
        Time.captureDeltaTime = 0;
    }

    // Una escala se sube al medio, a paso de persona y con las manos en los peldaños.
    [UnityTest]
    public IEnumerator LaddersAreClimbedRungByRung()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var hands = Array.ConvertAll(new[] { "LeftHand", "RightHand" }, id => Array.Find(fps.GetComponentsInChildren<Transform>(true), b => b.name == "mixamorig:" + id));
        var ladder = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ladder.layer = 3;
        ladder.transform.position = new Vector3(0, 600, -1700);
        ladder.transform.localScale = new Vector3(1.6f, 30, .3f);
        var surface = ladder.AddComponent(Gameplay("ClimbableSurface"));
        surface.GetType().GetField("allowSideways").SetValue(surface, false);
        type.GetField("canMove").SetValue(fps, true);
        Time.captureDeltaTime = 1 / 60f;
        // Entra corrido hacia un lado.
        var start = new Vector3(.45f, 592, -1701);
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { start, Quaternion.identity });
        Physics.SyncTransforms();
        Assert.IsTrue(Physics.Raycast(start, Vector3.forward, out var hit, 3, 1 << 3));
        Assert.AreEqual(true, type.GetMethod("TryEnterClimb", Private).Invoke(fps, new object[] { hit }));
        foreach (float way in new[] { 1f, -1f })
        {
            float from = 0;
            var onRung = new int[2];
            for (int frame = 0; frame < 150; frame++)
            {
                if (frame == 30) from = fps.transform.position.y;
                type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1);
                type.GetMethod("StepClimbing", Private).Invoke(fps, new object[] { new Vector2(0, way), false, Time.deltaTime });
                yield return new WaitForEndOfFrame();
                if (frame < 30) continue;
                for (int i = 0; i < 2; i++)
                    if (Mathf.Abs((float)surface.GetType().GetMethod("RungNear").Invoke(surface, new object[] { hands[i].position.y }) - hands[i].position.y) < .1f) onRung[i]++;
            }
            Assert.That((fps.transform.position.y - from) * way / 2, Is.InRange(1.4f, 1.8f), "Metros por segundo");
            Assert.That(fps.transform.position.x, Is.EqualTo(0).Within(.1f), "No sube por el medio");
            foreach (int held in onRung) Assert.Greater(held, 50, "La mano pasa más tiempo en el aire que en un peldaño");
        }
        Time.captureDeltaTime = 0;
    }

    // La película del cartel termina con el diario: al irse queda la vista del jugador, no la calle.
    [UnityTest]
    public IEnumerator ThePressFilmEndsWithTheNewspaper()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var film = mission.GetType().GetField("sequence", Private).GetValue(mission);
        var board = (Collider)mission.GetType().GetField("billboard", Private).GetValue(mission);
        var clock = film.GetType().GetField("time", Private);
        bool Playing() => (bool)film.GetType().GetProperty("Playing").GetValue(film);
        var view = Camera.main.transform;
        Vector3 home = view.position;
        film.GetType().GetMethod("Begin").Invoke(film, new object[] { false, new Bounds(board.bounds.center, new Vector3(4, 3, 4)), board });
        clock.SetValue(film, 6f);
        yield return null;
        yield return null;
        Assert.IsTrue(Get("La Calle · Pliegos").activeInHierarchy, "El diario se despliega");
        Assert.That(Vector3.Distance(view.position, home), Is.GreaterThan(20), "Detrás sigue el cartel");
        clock.SetValue(film, 8.9f);
        yield return null;
        yield return null;
        Assert.That(Vector3.Distance(view.position, home), Is.LessThan(.1f), "Al irse el diario ya está el jugador");
        for (float end = Time.time + 1.5f; Playing() && Time.time < end;) yield return null;
        Assert.IsFalse(Playing(), "Y ahí termina");
    }

    // Los actores de las películas mueven codos, dedos y pies, y nadie salta de una pose a otra.
    [UnityTest]
    public IEnumerator FilmActorsMoveWithoutJumps()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        Time.captureDeltaTime = 1f / 60;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        var film = Read("sequence");
        var quick = Read("quick");
        var clock = film.GetType().GetField("time", Private);
        bool Playing() => (bool)film.GetType().GetProperty("Playing").GetValue(film);
        // Los cortes de cámara pueden cambiar de lugar a un actor: ahí no se mide.
        IEnumerator Watch(string stage, string[] cast, float[] cuts, float from, float to)
        {
            clock.SetValue(film, from);
            var last = new System.Collections.Generic.Dictionary<string, Quaternion[]>();
            string worst = "";
            float most = 0;
            while (Playing() && (float)clock.GetValue(film) < to)
            {
                yield return null;
                float now = (float)clock.GetValue(film);
                var root = Get(stage);
                if (!root) break;
                foreach (string name in cast)
                {
                    var actor = root.transform.Find(name);
                    if (!actor || !actor.gameObject.activeInHierarchy) { last.Remove(name); continue; }
                    var bones = Array.FindAll(actor.GetComponentsInChildren<Transform>(), bone => bone.name.EndsWith(":Spine2") || bone.name.EndsWith(":LeftArm") || bone.name.EndsWith(":RightArm") || bone.name.EndsWith(":Neck") || bone.name.EndsWith(":LeftUpLeg") || bone.name.EndsWith(":RightUpLeg"));
                    var pose = Array.ConvertAll(bones, bone => bone.localRotation);
                    if (last.TryGetValue(name, out var before) && !Array.Exists(cuts, cut => Mathf.Abs(now - cut) < .05f))
                        for (int i = 0; i < pose.Length; i++)
                        {
                            float turn = Quaternion.Angle(before[i], pose[i]);
                            if (turn > most) { most = turn; worst = name + " " + bones[i].name + " a los " + now; }
                        }
                    last[name] = pose;
                }
            }
            Debug.Log("GIRO MAYOR " + stage + ": " + most + "° por cuadro, " + worst);
            Assert.That(most, Is.LessThan(38), worst);
        }
        film.GetType().GetMethod("ShowEncounter").Invoke(film, new[] { Read("encuentro"), Read("arranque") });
        yield return Watch("Encuentro con los guardias", new[] { "Maikol", "Obrero 1", "Obrero 2" }, new float[0], .1f, 4.8f);
        film.GetType().GetMethod("Stop").Invoke(film, null);
        yield return null;
        film.GetType().GetMethod("ShowArrest").Invoke(film, new[] { Read("detencion"), quick.GetType().GetField("artworkMaterial").GetValue(quick), quick.GetType().GetField("library").GetValue(quick) });
        yield return Watch("Detención en el callejón", new[] { "Grafitero de otra crew", "Ciudad Clara 1", "Ciudad Clara 2" }, new[] { 13f, 16.6f }, 3, 18.5f);
        film.GetType().GetMethod("Stop").Invoke(film, null);
        yield return null;
        film.GetType().GetMethod("ShowChase").Invoke(film, new[] { ((Transform[])Read("callejon"))[1], mission.GetType().GetProperty("Sprint", Private).GetValue(mission) });
        // Los cortes: la cara encandilada y la carrera.
        yield return Watch("Persecución en el callejón", new[] { "Maikol", "Ciudad Clara 1", "Ciudad Clara 2" }, new[] { 2.8f, 3.4f }, .1f, 7.4f);
        film.GetType().GetMethod("Stop").Invoke(film, null);
        Time.captureDeltaTime = 0;
    }

    // La muralla del Mapocho se atraviesa: al cruzarla hacia el poniente para el juego y avisa, y de vuelta no dice nada.
    [UnityTest]
    public IEnumerator CrossingTheMapochoShowsTheDemoNotice()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = Gameplay("AvisoDemo");
        Component Notice() => (Component)UnityEngine.Object.FindFirstObjectByType(type);
        IEnumerator Stand(float x, float z)
        {
            fps.GetType().GetField("canMove").SetValue(fps, true);
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(x, 42.6f, z), Quaternion.Euler(0, 270, 0) });
            for (int i = 0; i < 3; i++) yield return null;
        }
        // Por el puente del medio, por el del norte y por los dos extremos del río.
        foreach (float z in new[] { -1923f, -1743f, -2130f, -1555f })
        {
            yield return Stand(-48, z);
            Assert.IsNull(Notice(), "Antes de la muralla no avisa");
            yield return Stand(-58, z);
            Assert.IsNotNull(Notice(), "Al cruzar avisa en z " + z);
            Assert.AreEqual(0, Time.timeScale, "El juego espera detrás");
            Assert.IsTrue((bool)Gameplay("PauseMenuController").GetProperty("GameplayInputBlocked").GetValue(null));
            if (z == -1923) yield return new WaitForSecondsRealtime(2);
            Assert.IsNotNull(Notice(), "Sin ENTER no se va");
            type.GetField("left", Private).SetValue(Notice(), 0f);
            for (float end = Time.realtimeSinceStartup + 2; Notice() && Time.realtimeSinceStartup < end;) yield return null;
            Assert.IsNull(Notice());
            yield return null;
            Assert.AreEqual(1, Time.timeScale);
            Assert.IsFalse((bool)Gameplay("PauseMenuController").GetProperty("GameplayInputBlocked").GetValue(null));
        }
        yield return Stand(-48, -1923);
        Assert.IsNull(Notice(), "De vuelta a la mitad que se juega no avisa");
    }

    // Al terminar el video de inicio el aviso de la demo se va solo y el menú aparece en el golpe de la canción; con ENTER se adelanta.
    [UnityTest]
    public IEnumerator TheMenuAppearsOnTheDropAfterTheStartupFilm([Values(false, true)] bool enter)
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/MainMenu_FlowState.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var type = Gameplay("AvisoDemo");
        Component Notice() => (Component)UnityEngine.Object.FindFirstObjectByType(type);
        var input = (Behaviour)Array.Find(UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None), script => script.GetType().Name == "MenuInput");
        var menuAudio = (Component)Array.Find(UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None), script => script.GetType().Name == "MenuAudio");
        var music = (AudioSource)menuAudio.GetType().GetField("music").GetValue(menuAudio);
        float drop = (float)menuAudio.GetType().GetField("drop").GetValue(menuAudio);
        var film = new GameObject("Video").AddComponent(Gameplay("FlowStateStartupVideo"));
        yield return new WaitForSecondsRealtime(.5f);
        Assert.IsFalse(input.enabled);
        film.GetType().GetMethod("BeginFinish", Private).Invoke(film, null);
        yield return new WaitForSecondsRealtime(3);
        Assert.IsNotNull(Notice());
        Assert.IsFalse(input.enabled, "El menú sigue cerrado");
        Assert.IsTrue(film, "El negro del video se queda debajo");
        var said = string.Join(" ", Array.ConvertAll(Notice().GetComponentsInChildren<MaskableGraphic>(), text => text.GetType().GetProperty("text")?.GetValue(text)));
        foreach (string part in new[] { "DEMO", "mecánicas", "calidad final", "Gracias", "Flow State" }) StringAssert.Contains(part, said);
        StringAssert.DoesNotContain("[ENTER]", said, "Se va solo: no pide la tecla");
        Assert.IsTrue(music.isPlaying, "La canción ya suena desde el logo");
        Assert.Less(music.time, drop);
        if (enter) type.GetField("left", Private).SetValue(Notice(), 0f);
        for (float end = Time.realtimeSinceStartup + (enter ? 1 : drop); film && Time.realtimeSinceStartup < end;) yield return null;
        Assert.IsFalse(film);
        Assert.IsNull(Notice());
        Assert.IsTrue(input.enabled, "Se llega al menú");
        Assert.That(music.time, Is.EqualTo(drop).Within(.1f), "El menú aparece en el golpe");
    }

    // Al abrir el juego la carga congela varios segundos: el logo igual se anima desde el principio y no salta al último cuadro.
    [UnityTest]
    public IEnumerator TheStartupFilmPlaysWholeAfterALoadingFreeze()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/MainMenu_FlowState.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var film = new GameObject("Video").AddComponent(Gameplay("FlowStateStartupVideo"));
        yield return null;
        var video = film.GetComponent<UnityEngine.Video.VideoPlayer>();
        for (float end = Time.realtimeSinceStartup + 8; !video.isPlaying && Time.realtimeSinceStartup < end;) yield return null;
        System.Threading.Thread.Sleep(4000);
        yield return new WaitForSecondsRealtime(.5f);
        Assert.IsTrue(film, "La película sigue en pantalla");
        Assert.That(video.frame, Is.InRange(5, 60), "Medio segundo después va recién empezando");
        UnityEngine.Object.Destroy(film.gameObject);
    }

    // Las salidas que todavía no llevan a ninguna parte están tapadas por una nube, que lo dice al acercarse y lo repite si se vuelve.
    [UnityTest]
    public IEnumerator PaintCloudsCoverTheExitsAndSaySo()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var type = Gameplay("NieblaGraffiti");
        var clouds = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None);
        Assert.AreEqual(6, clouds.Length, "Una por salida");
        foreach (Component cloud in clouds) Assert.IsTrue(cloud.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported);
        const string card = "Teclas · Aún no puedes ir a este destino...";
        var exit = (Component)Array.Find(clouds, cloud => cloud.name.EndsWith("Bellavista"));
        Vector3 front = exit.transform.position - exit.transform.forward * exit.transform.lossyScale.z * .5f, near = new Vector3(front.x, 37, front.z + 6), far = near + Vector3.forward * 30;
        Assert.That((float)type.GetMethod("Distance").Invoke(exit, new object[] { near }), Is.EqualTo(6).Within(.2f));
        IEnumerator Stand(Vector3 at, bool said)
        {
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;)
            {
                fps.GetType().GetField("canMove").SetValue(fps, true);
                fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.LookRotation(Vector3.back) });
                yield return null;
            }
            Assert.AreEqual(said, Get(card) != null, "A " + type.GetMethod("Distance").Invoke(exit, new object[] { at }) + " m");
        }
        yield return Stand(far, false);
        yield return Stand(near, true);
        yield return Stand(far, false);
        yield return Stand(near, true);
        // Una copia puesta en otra parte avisa igual.
        yield return Stand(far, false);
        UnityEngine.Object.Instantiate(exit.gameObject, far + Vector3.forward * 14, Quaternion.identity);
        yield return Stand(far, true);
    }

    // Deslizándose por una cornisa los pies se juntan y se separan, pero no se tocan ni se cruzan.
    [UnityTest]
    public IEnumerator LegsNeverCrossAlongALedge()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        Transform Bone(string id) => Array.Find(fps.GetComponentsInChildren<Transform>(true), b => b.name == "mixamorig:" + id);
        Transform left = Bone("LeftFoot"), right = Bone("RightFoot"), leftKnee = Bone("LeftLeg"), rightKnee = Bone("RightLeg");
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.layer = 3;
        wall.transform.position = new Vector3(0, 598, -1696.5f);
        wall.transform.localScale = new Vector3(20, 12, 1);
        var edge = new GameObject("Cornisa de prueba").AddComponent(Gameplay("Cornisa"));
        edge.transform.SetPositionAndRotation(new Vector3(0, 600, -1697.05f), Quaternion.LookRotation(Vector3.back));
        edge.GetType().GetField("largo", Private).SetValue(edge, 16f);
        type.GetField("canMove").SetValue(fps, true);
        foreach (int rate in new[] { 60, 20 })
        {
            Time.captureDeltaTime = 1f / rate;
            type.GetMethod("HangOn").Invoke(fps, new object[] { edge, 0f });
            foreach (float way in new[] { 0f, 1f, 0f, -1f, 1f, 0f })
                for (float end = Time.time + 1.3f; Time.time < end;)
                {
                    type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1);
                    type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { new Vector2(way, 0), false, false, false, Time.deltaTime });
                    yield return new WaitForEndOfFrame();
                    float Apart(Transform a, Transform b) => Vector3.Dot(b.position - a.position, fps.transform.right);
                    Assert.Greater(Apart(left, right), .2f, $"Chocan los pies, hacia {way} a {rate} cuadros");
                    Assert.Greater(Apart(leftKnee, rightKnee), .2f, $"Chocan las rodillas, hacia {way} a {rate} cuadros");
                }
        }
        Time.captureDeltaTime = 0;
    }

    // Subirse a una caja o a un muro: rápido, con las manos en el canto mientras empuja, sin pies dentro del bloque, y de pie al llegar.
    [UnityTest]
    public IEnumerator ClimbingOverAnEdgeIsQuickAndHoldsOn()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = (MonoBehaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        Transform Bone(string id) => Array.Find(fps.GetComponentsInChildren<Transform>(true), b => b.name == "mixamorig:" + id);
        var feet = new[] { Bone("LeftFoot"), Bone("RightFoot") };
        var hands = new[] { Bone("LeftHand"), Bone("RightHand") };
        var hips = Bone("Hips");
        GameObject Block(Vector3 centre, Vector3 size) { var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.layer = 3; box.transform.position = centre; box.transform.localScale = size; return box; }
        const float ground = 600, edge = -1697;
        Block(new Vector3(0, ground - .5f, -1700), new Vector3(20, 1, 20));
        Time.captureDeltaTime = 1 / 60f;
        foreach (float height in new[] { 1.4f, 2.4f })
        {
            var box = Block(new Vector3(0, ground + height / 2, edge + 1.5f), new Vector3(4, height, 3));
            Physics.SyncTransforms();
            Vector3 Root(float y, float z) => (Vector3)type.GetMethod("BuildGroundedRootPosition", Private).Invoke(fps, new object[] { new Vector3(0, y, z) });
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { Root(ground, edge - 1), Quaternion.identity });
            // Recién aparecido: el cuerpo todavía se está calzando al suelo, y subir en ese momento lo dejaba hundido.
            for (float end = Time.time + .6f; Time.time < end;) yield return null;
            float top = ground + height, began = Time.time;
            var held = new float[2];
            fps.StartCoroutine((IEnumerator)type.GetMethod("TopOutMove", Private).Invoke(fps, new object[] { Root(top, edge + .85f), Vector3.forward, box.GetComponent<Collider>(), Vector3.back }));
            while ((bool)type.GetMethod("IsParkouring").Invoke(fps, null))
            {
                // El cuerpo se dibuja en LateUpdate: antes de eso los huesos son los del cuadro anterior, ya corridos.
                yield return new WaitForEndOfFrame();
                float into = Time.time - began;
                foreach (var foot in feet)
                    if (foot.position.z > edge) Assert.That(foot.position.y - top, Is.GreaterThan(.05f), $"El pie atraviesa el canto a los {into:0.00} s ({height} m)");
                for (int i = 0; i < 2; i++)
                    if (new Vector2(hands[i].position.y - top, hands[i].position.z - edge).magnitude < .25f) held[i] += Time.deltaTime;
                Assert.That(into, Is.LessThan(.85f), "Se demora en subir");
            }
            Debug.Log($"SUBIDA {height} m: {Time.time - began:0.00} s, manos en el canto {held[0]:0.00} y {held[1]:0.00} s");
            Assert.That(Mathf.Min(held[0], held[1]), Is.GreaterThan((Time.time - began) * .25f), $"Las dos manos se apoyan en el canto ({height} m)");
            for (float end = Time.time + .5f; Time.time < end;) yield return null;
            Assert.That(hips.position.y - top, Is.InRange(1.15f, 1.45f), "Arriba termina de pie");
            foreach (var foot in feet) Assert.That(foot.position.y - top, Is.InRange(.1f, .35f), "Los pies quedan en el piso");
            UnityEngine.Object.Destroy(box);
            yield return null;
        }
        Time.captureDeltaTime = 0;
    }

    // Colgarse, deslizarse, saltar las dos cajas y llegar al balcón con las teclas del jugador.
    [UnityTest]
    public IEnumerator LedgesLeadFromTheDumpsterToTheBalcony()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var player = fps.transform;
        object Read(string name) => type.GetField(name, Private).GetValue(fps);
        // Sin el teclado de verdad, que frenaría cada cuadro lo que la prueba empuja.
        void Drive(Vector2 input, bool jump = false, bool drop = false) { type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1); type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { input, jump, drop, false, Time.deltaTime }); }
        bool Hanging() => (bool)type.GetProperty("IsOnLedge").GetValue(fps);
        string Hint() => (string)type.GetProperty("LedgeHint").GetValue(fps);
        Assert.IsFalse((bool)Read("permitirSkate"), "La tabla queda fuera de esta versión");
        type.GetField("canMove").SetValue(fps, true);
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(132.6f, 39.3f, -1851.6f), Quaternion.Euler(0, 180, 0) });
        yield return new WaitForSeconds(.6f);
        IEnumerator Leap()
        {
            type.GetField("verticalVelocity", Private).SetValue(fps, 8.5f);
            type.GetField("lastJumpStartedTime", Private).SetValue(fps, Time.time);
            float limit = Time.time + 1.2f;
            while (!Hanging() && Time.time < limit)
            {
                type.GetMethod("TryGrabLedge", Private).Invoke(fps, new object[] { Vector3.back });
                yield return null;
            }
            yield return new WaitForSeconds(.35f);
        }
        // En metros, para que el recorrido no dependa del ritmo.
        IEnumerator Slide(float side, float metres)
        {
            for (float end = Time.time + metres / (float)type.GetField("ledgeSpeed", Private).GetValue(fps) + .3f; Time.time < end && Hanging();) { Drive(new Vector2(side, 0)); yield return null; if (Hanging()) AssertHumanLegs(player); }
            yield return new WaitForSeconds(.1f);
        }
        IEnumerator Act(Vector2 input, bool jump)
        {
            Drive(input, jump);
            yield return new WaitForSeconds(1);
        }
        yield return Leap();
        Assert.IsTrue(Hanging(), "Se agarra al saltar hacia el borde");
        Assert.IsTrue((bool)type.GetMethod("IsClimbing").Invoke(fps, null));
        // Soltarse y volver a agarrarse.
        Drive(Vector2.zero, false, true);
        yield return new WaitForSeconds(1);
        Assert.IsFalse(Hanging());
        Assert.IsTrue(((CharacterController)player.GetComponent<CharacterController>()).isGrounded, "Cae de pie sobre el basurero");
        yield return Leap();
        float height = player.position.y;
        yield return Act(Vector2.up, false);
        Assert.That(player.position.y, Is.GreaterThan(height + 2), "Pasa a la moldura de arriba");
        yield return Slide(-1, 5.4f);
        Assert.That(player.position.x, Is.LessThan(133.8f), "La caja corta el paso");
        Assert.AreEqual("[A] + [ESPACIO]", Hint());
        yield return Act(Vector2.left, true);
        Assert.That(player.position.x, Is.GreaterThan(135.4f), "Se salta por encima");
        yield return Slide(-1, 1.9f);
        height = player.position.y;
        yield return Act(Vector2.up, false);
        yield return Act(Vector2.up, false);
        Assert.That(player.position.y, Is.GreaterThan(height + 4), "Dos bordes más arriba");
        yield return Slide(1, 9.2f);
        Assert.AreEqual("[D] + [ESPACIO]", Hint());
        yield return Act(Vector2.right, true);
        yield return Slide(1, 5.4f);
        yield return Act(Vector2.right, true);
        Assert.IsTrue(Hanging());
        Assert.That(player.position.x, Is.LessThan(126.8f), "Salto largo hasta el balcón");
        yield return Act(Vector2.up, false);
        yield return new WaitForSeconds(1.2f);
        Assert.IsFalse(Hanging());
        Assert.That(player.position.y, Is.GreaterThan(52), "De pie sobre el antepecho");
        Assert.That(player.position.y - 35, Is.GreaterThan(16), "Mucho más alto que la calle");
    }

    // Subir una escalera de corrido, caminando y corriendo: antes quedaba trabado en un peldaño.
    // Pararse en la luz de una cámara siempre cuenta, aunque sólo toque los pies; y el primer muro se marca llegando por cualquier lado.
    [UnityTest]
    public IEnumerator StandingInTheLightIsSeenAndTheFirstWallCountsFromAnySide()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var type = mission.GetType();
        type.GetField("recordProgress", Private).SetValue(mission, false);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        fps.GetType().GetField("canMove").SetValue(fps, true);
        void Go(string step) => type.GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(type.GetNestedType("Step"), step) });
        void Stand(Vector3 at)
        {
            Assert.IsTrue(Physics.Raycast(at + Vector3.up * 4, Vector3.down, out var floor, 9, 1 | 1 << 8, QueryTriggerInteraction.Ignore));
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { floor.point + Vector3.up * 1.7f, Quaternion.identity });
            type.GetField("fallPeak", Private).SetValue(mission, floor.point.y + 1.7f);
        }
        var district = type.GetField("barrio", Private).GetValue(mission);
        var wall = ((Collider[])district.GetType().GetField("muros").GetValue(district))[0].transform;
        foreach (float side in new[] { -4f, 0f, 4f })
        {
            Go("Escape");
            Stand(wall.position + wall.forward * 6 + wall.right * side);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(3, type.GetField("routeIndex", Private).GetValue(mission), "Frente al muro, lado " + side);
        }
        ((Behaviour)mission).enabled = false;
        var body = Get("Player").GetComponent<CharacterController>();
        foreach (string list in new[] { "cameras", "street" })
            foreach (var camera in (IEnumerable)type.GetField(list, Private).GetValue(mission))
            {
                var watch = camera.GetType();
                float radius = (float)watch.GetField("Radius", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();
                var head = ((Transform)watch.GetField("pivot", Private).GetValue(camera)).position;
                int seen = 0, tried = 0;
                for (int i = 0; i < 12; i++)
                {
                    watch.GetMethod("Reset").Invoke(camera, null);
                    var spot = (Vector3)watch.GetField("spot", Private).GetValue(camera);
                    var foot = spot + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * radius * .85f;
                    // Sólo cuentan los sitios donde cabe el jugador y que la cámara tiene a la vista.
                    if (Physics.CheckCapsule(foot + Vector3.up * .9f, foot + Vector3.up * 2.2f, .7f, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(head, foot + Vector3.up * .3f, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore)) continue;
                    tried++;
                    if ((float)watch.GetMethod("Tick").Invoke(camera, new object[] { fps, new Bounds(foot + Vector3.up * 1.55f, new Vector3(1.5f, 3, 1.5f)), .02f, false }) > 0) seen++;
                }
                Assert.AreEqual(tried, seen, "Parado en la luz de la cámara en " + head);
            }
    }

    // Agacharse lleva la imagen a medio cómic, escuchar suma su velo, y al amanecer no hay nadie pegado a la fachada.
    [UnityTest]
    public IEnumerator StealthKeepsTheNeutralLookAndNobodyFloatsAtDawn()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var type = mission.GetType();
        type.GetField("recordProgress", Private).SetValue(mission, false);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var focus = Get("Player").GetComponent(Gameplay("StealthListenFocus"));
        fps.GetType().GetField("canMove").SetValue(fps, true);
        foreach (var worker in (Array)type.GetField("workers", Private).GetValue(mission)) ((Behaviour)worker).enabled = false;
        var gate = ((Transform[])type.GetField("infiltration", Private).GetValue(mission))[0];
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { gate.position + Vector3.up * 1.7f, Quaternion.identity });
        type.GetField("fallPeak", Private).SetValue(mission, gate.position.y + 1.7f);
        void Go(string step) => type.GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(type.GetNestedType("Step"), step) });
        Go("Stealth");
        yield return new WaitForSeconds(.5f);
        var palette = type.GetField("palette", Private).GetValue(mission);
        float Weight() => (float)focus.GetType().GetField("weight", Private).GetValue(focus);
        float Look() => Shader.GetGlobalFloat("_FSSRS_EmotionIndex");
        float colour = Look();
        var held = fps.GetType().GetField("listeningHeld", Private);
        var crouch = fps.GetType().GetMethod("TrySetCrouched", Private);
        Assert.AreEqual(0, Weight());
        Assert.IsTrue((bool)crouch.Invoke(fps, new object[] { true }));
        yield return new WaitForSecondsRealtime(.5f);
        Assert.AreEqual("Neutral", palette.GetType().GetProperty("CurrentEmotion").GetValue(palette).ToString(), "Agachado no cambia de emoción");
        Assert.That(Look(), Is.EqualTo(.25f).Within(.01f), "Agachado, el mundo queda a medio cómic");
        Assert.AreEqual(0, Weight(), "Sin escuchar no hay velo");
        for (float end = Time.realtimeSinceStartup + .6f; Time.realtimeSinceStartup < end;) { yield return null; held.SetValue(fps, true); }
        Assert.AreEqual(1, Weight(), "Escuchando, el mundo se apaga");
        Assert.AreEqual("Neutral", palette.GetType().GetProperty("CurrentEmotion").GetValue(palette).ToString(), "Escuchando también");
        yield return new WaitForSecondsRealtime(.6f);
        Assert.AreEqual(0, Weight(), "El velo se va al soltar");
        Assert.AreEqual(0, (float)focus.GetType().GetField("splash", Private).GetValue(focus), "Y las manchas también");
        crouch.Invoke(fps, new object[] { false });
        yield return new WaitForSecondsRealtime(.5f);
        Assert.That(Look(), Is.EqualTo(colour).Within(.01f), "De pie vuelve el color de siempre");
        ((Behaviour)mission).enabled = false;
        type.GetField("dawn", Private).SetValue(mission, 1f);
        type.GetMethod("PaintMorning", Private).Invoke(mission, null);
        Assert.AreEqual(0, Get("Primera micro · 06 AM").GetComponentsInChildren<Animator>(true).Length);
    }

    // La pasarela del cartel mide casi 19 m: en cualquier punto la mochila se abre sola y señala la libreta.
    [UnityTest]
    public IEnumerator TheSignWalkwayOpensTheNotebookFromAnyPoint()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var type = mission.GetType();
        type.GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("maskExplained", Private).SetValue(mission, true);
        type.GetField("siteShown", Private).SetValue(mission, true);
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var bag = Get("Player").GetComponent(Gameplay("GraffitiBackpack"));
        ((Behaviour)bag).enabled = true;
        fps.GetType().GetField("canMove").SetValue(fps, true);
        foreach (var guide in UnityEngine.Object.FindObjectsByType(Gameplay("CiudadNuevaTutorialPresentation"), FindObjectsSortMode.None)) guide.GetType().GetMethod("Close").Invoke(guide, null);
        var phase = type.GetProperty("CurrentStep");
        var board = (Collider)type.GetField("billboard", Private).GetValue(mission);
        var spot = (Transform)type.GetField("billboardMarker", Private).GetValue(mission);
        foreach (float side in new[] { -5.5f, 0f, 5.5f })
        {
            type.GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(phase.PropertyType, "Climb") });
            type.GetField("notebookIn", Private).SetValue(mission, .2f);
            var at = spot.position + board.transform.right * side + board.transform.forward * 1.6f;
            Assert.IsTrue(Physics.Raycast(at, Vector3.down, out var floor, 8, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore));
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { floor.point + Vector3.up * 1.7f, Quaternion.LookRotation(-board.transform.forward) });
            type.GetField("fallPeak", Private).SetValue(mission, floor.point.y + 1.7f);
            // Una pausa la corta: tiene que volver.
            float deadline = Time.realtimeSinceStartup + 5;
            while (!(bool)bag.GetType().GetProperty("IsOpen").GetValue(bag) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual("Sign", phase.GetValue(mission).ToString(), "Lado " + side);
            bag.GetType().GetMethod("FinishClose", Private).Invoke(bag, new object[] { false });
            yield return ChooseGuided("Libreta");
            var quick = Get("Player").GetComponent(Gameplay("GraffitiQuickPainter"));
            var notebook = quick.GetType().GetField("book").GetValue(quick);
            notebook.GetType().GetMethod("Close").Invoke(notebook, null);
            yield return new WaitForSecondsRealtime(.6f);
        }
    }

    [UnityTest]
    public IEnumerator StairsAreClimbedWithoutGettingStuck()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        Type type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        Time.captureDeltaTime = 1f / 60;
        foreach (var (foot, goal, rise) in new[] {
            (new Vector3(234, 46.6f, -1630), new Vector3(218, 0, -1630), 5.8f),
            (new Vector3(218, 52, -1630), new Vector3(218, 0, -1645), 4.2f),
            (new Vector3(89.5f, 36.9f, -1784), new Vector3(75.5f, 0, -1784), 6.6f),
            (new Vector3(89.5f, 36.9f, -1732.9f), new Vector3(75.5f, 0, -1732.9f), 6.6f) })
            foreach (bool run in new[] { false, true })
            {
                var way = Vector3.ProjectOnPlane(goal - foot, Vector3.up);
                float yaw = Quaternion.LookRotation(way).eulerAngles.y;
                type.GetMethod("TeleportTo").Invoke(fps, new object[] { foot, Quaternion.Euler(0, yaw, 0) });
                foreach (string look in new[] { "orbitYaw", "cameraYaw" }) type.GetField(look, Private).SetValue(fps, yaw);
                yield return new WaitForSeconds(.4f);
                fps.enabled = false;
                var from = fps.transform.position;
                float limit = Time.time + way.magnitude / (run ? 8.5f : 5) + 1.2f;
                while (Time.time < limit && Vector3.Dot(fps.transform.position - from, way.normalized) < way.magnitude)
                {
                    type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, run, false, Time.deltaTime });
                    yield return null;
                }
                Assert.That(Time.time, Is.LessThan(limit), "Se traba subiendo desde " + foot + (run ? " corriendo" : " caminando") + " en " + fps.transform.position);
                Assert.That(fps.transform.position.y - from.y, Is.GreaterThan(rise));
                fps.enabled = true;
            }
        Time.captureDeltaTime = 0;
    }

    // La caseta verde se agarra desde el suelo por cualquiera de sus tres lados libres, y arriba cuenta como punto de la huida.
    [UnityTest]
    public IEnumerator KioskIsGrabbedFromEverySide()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        Type type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        bool State(string name) => (bool)type.GetMethod(name).Invoke(fps, null);
        Time.captureDeltaTime = 1f / 60;
        foreach (var (at, yaw) in new[] { (new Vector3(77, 36.9f, -1666.8f), -90f), (new Vector3(77.6f, 36.9f, -1663), -70f), (new Vector3(73.6f, 36.9f, -1669.4f), 0f), (new Vector3(74.4f, 36.9f, -1659.9f), 200f) })
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.Euler(0, yaw, 0) });
            foreach (string look in new[] { "orbitYaw", "cameraYaw" }) type.GetField(look, Private).SetValue(fps, yaw);
            yield return new WaitForSeconds(.4f);
            fps.enabled = false;
            type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, false, true, Time.deltaTime });
            Assert.IsTrue(State("IsClimbing"), "Un solo ESPACIO desde " + at);
            for (float end = Time.time + 3; Time.time < end && State("IsClimbing");)
            {
                type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { Vector2.up, false, false, false, Time.deltaTime });
                yield return null;
            }
            fps.enabled = true;
            yield return new WaitForSeconds(2);
            Assert.That(fps.transform.position.y, Is.GreaterThan(40.9f), "De pie en el techo desde " + at);
        }
        Time.captureDeltaTime = 0;
        // El graffiti principal quedó en la cara diagonal, a la vista y con sitio delante.
        var barrio = UnityEngine.Object.FindAnyObjectByType(Gameplay("ObraBarrio"));
        var wall = ((Collider[])barrio.GetType().GetField("muros").GetValue(barrio))[0];
        var stop = ((Transform[])barrio.GetType().GetField("recorrido").GetValue(barrio))[3];
        Assert.IsTrue(Physics.Raycast(stop.position - stop.forward * 3, stop.forward, out var hit, 5, ~0, QueryTriggerInteraction.Ignore));
        Assert.AreSame(wall, hit.collider);
    }

    // Cada papel lo hace su personaje definitivo, y en el arresto la boca se mueve sólo con la línea propia.
    [UnityTest]
    public IEnumerator FinalCharactersPlayTheirPartsWithTheirFaces()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        Type job = mission.GetType(), face = Gameplay("Rostro");
        object Field(string name) => job.GetField(name, Private).GetValue(mission);
        foreach (Component worker in (Array)Field("workers")) Assert.IsNotNull(worker.GetComponentInChildren(face), worker.name);
        var player = Get("Player").transform;
        foreach (var skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            Assert.IsTrue(skin.transform.IsChildOf(player) || !skin.name.StartsWith("PANTALON"), "sigue el modelo provisional en " + skin.transform.parent.name);
            // Ciudad Clara sólo existe dentro de la película del callejón.
            Assert.IsFalse(skin.name.StartsWith("Guardia_CiudadClara"), "guardia de Ciudad Clara en " + skin.transform.parent.parent);
        }
        // En las seis caras la primera parte son los ojos y la segunda la boca: cruzadas, al hablar se mueven las cejas.
        var cast = Field("reparto");
        Component Part0(string name) => (Component)cast.GetType().GetField(name).GetValue(cast);
        var crew = (Component[])cast.GetType().GetField("obreros").GetValue(cast);
        Assert.AreEqual(2, crew.Length);
        foreach (var actor in new[] { Part0("guardia"), Part0("grafitero"), crew[0], crew[1], Get("Feña · Radio Sur").transform, Get("Toño · La Calle").transform })
        {
            var mask = (SkinnedMeshRenderer)face.GetField("cara", Private).GetValue(actor.GetComponent(face));
            float Height(int part) => mask.sharedMesh.GetSubMesh(part).bounds.center.y;
            Assert.Greater(Height(0), Height(1), "ojos y boca cruzados en " + actor.name);
        }
        // La boca cambia a un ritmo que se alcanza a leer.
        var shape = face.GetMethod("Mouth", BindingFlags.NonPublic | BindingFlags.Static);
        const string line = "Hay una reunión. Va la gente que más sabe de graffiti en la ciudad.";
        int changes = 0;
        object last = null;
        for (float s = 0; s < line.Length / 15f; s += 1 / 60f)
        {
            var now = shape.Invoke(null, new object[] { Enum.Parse(face.GetNestedType("Gesto"), "Neutral"), line, s });
            if (last != null && !now.Equals(last)) changes++;
            last = now;
        }
        Assert.That(changes / (line.Length / 15f), Is.InRange(2f, 5f), "cambios de boca por segundo");

        var film = Field("sequence");
        Type cut = film.GetType();
        ((Behaviour)mission).enabled = false;
        var quick = Field("quick");
        cut.GetMethod("ShowArrest").Invoke(film, new[] { Field("detencion"), quick.GetType().GetField("artworkMaterial").GetValue(quick), quick.GetType().GetField("library").GetValue(quick) });
        var clock = cut.GetField("time", Private);
        object Face(string who) { var actor = cut.GetField(who, Private).GetValue(film); return actor.GetType().GetField("Face").GetValue(actor); }
        string Part(string who, string part) => face.GetProperty(part).GetValue(Face(who)).ToString();
        clock.SetValue(film, 9.8f);
        var mouths = new System.Collections.Generic.HashSet<string>();
        var others = new System.Collections.Generic.HashSet<string>();
        while ((float)clock.GetValue(film) < 11.2f)
        {
            cut.GetMethod("Advance").Invoke(film, null);
            Assert.AreEqual("Enojo", Part("writer", "Ojos"));
            mouths.Add(Part("writer", "Boca"));
            others.Add(Part("grabber", "Boca"));
            yield return null;
        }
        Assert.Greater(mouths.Count, 1, "la boca del que habla se mueve");
        Assert.AreEqual(1, others.Count, "el que escucha no mueve la boca");
        cut.GetMethod("Stop").Invoke(film, null);
    }

    // El que tapa la firma tiene las dos manos cerradas en el palo de principio a fin, sea la pieza baja, alta, chica o enorme.
    [UnityTest]
    public IEnumerator TheBrigadeKeepsBothHandsOnTheRoller()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        object Field(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        var film = Field("sequence");
        Type cut = film.GetType();
        object Inside(string name) => cut.GetField(name, Private).GetValue(film);
        var board = (Collider)Field("billboard");
        ((Behaviour)mission).enabled = false;
        Vector3 normal = board.transform.forward, right = Vector3.Cross(normal, Vector3.up);
        cut.GetField("normal", Private).SetValue(film, normal);
        cut.GetField("wall", Private).SetValue(film, board.bounds.center);
        var party = Field("invitacion");
        cut.GetMethod("PrepareBlock").Invoke(film, new[] { Field("barrio"), party.GetType().GetField("fena").GetValue(party), false });
        cut.GetMethod("BuildOverlay", Private).Invoke(film, null);
        cut.GetMethod("StartEnding").Invoke(film, new object[] { board });
        var worker = Inside("municipal");
        var body = (Transform)worker.GetType().GetField("Root").GetValue(worker);
        var roller = (Transform)Inside("roller");
        Transform Bone(string id) => System.Array.Find(body.GetComponentsInChildren<Transform>(), b => b.name.EndsWith(":" + id));
        var fists = new[] { Bone("LeftHandMiddle2"), Bone("RightHandMiddle2") };
        // Dónde está la pieza: corrida del centro, altura sobre la pasarela, ancho y alto.
        foreach (var piece in new[] { new Vector4(0, 2.9f, 3.2f, 1.8f), new Vector4(-2, 2.1f, 2, .9f), new Vector4(2, 3.9f, 1.2f, 1.4f), new Vector4(0, 3.6f, 7.5f, 3.2f) })
        {
            var span = right * piece.z;
            cut.GetField("pieza", Private).SetValue(film, new Bounds(board.bounds.center + right * piece.x + Vector3.up * (piece.y - 5.36f), new Vector3(Mathf.Abs(span.x), piece.w, Mathf.Abs(span.z))));
            cut.GetField("painted", Private).SetValue(film, 0);
            cut.GetMethod("MeasurePatch", Private).Invoke(film, null);
            float worst = 0;
            for (int i = 0; i <= 240; i++)
            {
                cut.GetMethod("Wash", Private).Invoke(film, new object[] { i / 240f });
                foreach (var fist in fists) worst = Mathf.Max(worst, Vector3.Cross(fist.position - roller.position, roller.forward).magnitude);
            }
            Debug.Log($"AGARRE {piece}: {worst * 100:0.0} cm");
            Assert.Less(worst, .09f, "suelta el palo con la pieza " + piece);
        }
        cut.GetMethod("Stop").Invoke(film, null);
    }

    // Los vecinos que pasean llegan a cada punto de su vuelta sin atravesar nada, y Maikol usa el modelo de un solo atlas.
    [UnityTest]
    public IEnumerator NeighboursWalkTheirRounds()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var skin = System.Linq.Enumerable.First(Get("MAIKOL_Visual").GetComponentsInChildren<SkinnedMeshRenderer>(), s => !s.name.Contains("Plate - "));
        Assert.AreEqual("Maikol_Cuerpo", skin.name);
        Assert.AreEqual("M_Maikol", skin.sharedMaterials.Length == 1 ? skin.sharedMaterial.name : "varios materiales");
        Type neighbour = Gameplay("Vecino");
        var everyone = UnityEngine.Object.FindObjectsByType(neighbour, FindObjectsSortMode.None);
        Assert.AreEqual(19, everyone.Length);
        var step = neighbour.GetMethod("Walk", Private);
        foreach (Component one in everyone)
        {
            var points = (Vector3[])neighbour.GetField("points", Private).GetValue(one);
            if (points == null) continue;
            ((Behaviour)one).enabled = false;
            var next = neighbour.GetField("next", Private);
            var reached = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 4000 && reached.Count < points.Length; i++)
            {
                int goal = (int)next.GetValue(one);
                step.Invoke(one, new object[] { .1f });
                if ((int)next.GetValue(one) != goal) reached.Add(goal);
                var p = one.transform.position;
                Assert.IsFalse(Physics.CheckCapsule(p + Vector3.up * .7f, p + Vector3.up * 2.4f, .25f, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore), one.name + " atraviesa algo en " + p);
            }
            Assert.AreEqual(points.Length, reached.Count, one.name + " no termina su vuelta");
        }
    }

    // El suelo de la charla queda parejo con la vereda, y quien se sienta en la calle no flota, no se hunde y no le quita el paso a nadie.
    [UnityTest]
    public IEnumerator PeopleSitOutOfTheWay()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        const int solid = 1 | 1 << 3 | 1 << 8;
        float Floor(float x, float z) => Physics.Raycast(new Vector3(x, 36.5f, z), Vector3.down, out var hit, 3, solid, QueryTriggerInteraction.Ignore) ? hit.point.y : 0;
        foreach (float z in new[] { -1670f, -1650f, -1641f, -1625f })
        {
            Assert.That(Floor(76.1f, z), Is.EqualTo(Floor(75.8f, z)).Within(.01f), "Escalón al oeste de la charla en z " + z);
            Assert.That(Floor(85.6f, z), Is.EqualTo(Floor(85.9f, z)).Within(.01f), "Escalón al este de la charla en z " + z);
        }

        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var route = new System.Collections.Generic.List<Vector3>();
        foreach (string leg in new[] { "approach", "infiltration", "returnRoute", "district", "callejon", "subida" })
            foreach (var point in (Transform[])mission.GetType().GetField(leg, Private).GetValue(mission)) route.Add(point.position);
        route.Add(((Transform)mission.GetType().GetField("pasarela", Private).GetValue(mission)).position);
        Type quiet = Gameplay("VecinoQuieto"), walker = Gameplay("Vecino");
        var people = UnityEngine.Object.FindObjectsByType(quiet, FindObjectsSortMode.None);
        Assert.AreEqual(11, people.Length);
        // Feña, Toño y Basti son personajes de la historia: no rellenan la calle.
        foreach (var skin in Get("Vecinos").GetComponentsInChildren<SkinnedMeshRenderer>()) StringAssert.StartsWith("M_NPC_", skin.sharedMaterial.name);
        var bake = new Mesh();
        foreach (Component one in people)
        {
            Vector3 at = one.transform.position;
            string pose = quiet.GetField("postura", Private).GetValue(one).ToString();
            float seat = at.y + (float)quiet.GetField("asiento", Private).GetValue(one);
            var hips = System.Linq.Enumerable.First(one.GetComponentsInChildren<Transform>(), b => b.name.EndsWith(":Hips"));
            if (pose != "Baranda") Assert.That(hips.position.y - seat, Is.InRange(.15f, .4f), one.name + ": la cadera no descansa en el asiento");
            float low = float.MaxValue;
            foreach (var skin in one.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(bake, true);
                foreach (var v in bake.vertices) low = Mathf.Min(low, skin.transform.TransformPoint(v).y);
            }
            Assert.That(low - at.y, pose == "Asiento" ? Is.InRange(.02f, .7f) : Is.InRange(-.08f, .08f), one.name + ": pies y suelo");
            foreach (var point in route) Assert.Greater(Vector3.Distance(point, at), 1.5f, one.name + " está sobre la ruta");
            foreach (Component other in UnityEngine.Object.FindObjectsByType(walker, FindObjectsSortMode.None))
            {
                var stops = (Vector3[])walker.GetField("points", Private).GetValue(other);
                for (int i = 0; stops != null && i < stops.Length; i++)
                {
                    Vector3 a = stops[i], way = stops[(i + 1) % stops.Length] - a;
                    var near = a + way * Mathf.Clamp01(Vector3.Dot(at - a, way) / Mathf.Max(.01f, way.sqrMagnitude));
                    Assert.Greater(Vector3.Distance(near, at), 1, one.name + " estorba a " + other.name);
                }
            }
            // En el paso nivel queda libre el medio.
            if (at.y > 41) Assert.Greater(Mathf.Abs(at.x - 75.75f), 1.5f, one.name + " tapa el paso nivel");
        }
    }

    // Al mirar a alguien giran el cuello y la cabeza enteros, sin ladearse, y ninguna cara se dobla ni se ve partida al medio.
    [UnityTest]
    public IEnumerator HeadsTurnWholeWithTheNeck()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        Type look = Gameplay("Mirada");
        var bake = new Mesh();
        foreach (string name in new[] { "Fena", "Tono", "Basti", "Nico", "Pato", "Guardia_CiudadClara", "NPC_Fem1", "NPC_Fem2", "NPC_Masc2" })
        {
            var actor = UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06_Modelos/Personajes/" + name + "/" + name + ".prefab"), new Vector3(0, -500, 0), Quaternion.Euler(0, 40, 0));
            foreach (var part in actor.GetComponents<MonoBehaviour>()) part.enabled = false;
            var bones = actor.GetComponentsInChildren<Transform>();
            Transform neck = System.Linq.Enumerable.First(bones, b => b.name.EndsWith(":Neck")), head = System.Linq.Enumerable.First(bones, b => b.name.EndsWith(":Head"));
            var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            // Los puntos de cada malla vistos desde el hueso de la cabeza.
            Vector3[][] FromHead() => Array.ConvertAll(skins, skin =>
            {
                skin.BakeMesh(bake, true);
                return Array.ConvertAll(bake.vertices, v => Quaternion.Inverse(head.rotation) * (skin.transform.TransformPoint(v) - head.position));
            });
            foreach (var bone in new[] { neck, head }) bone.localRotation = Quaternion.identity;
            var still = FromHead();
            foreach (var skin in skins)
            {
                if (!skin.name.EndsWith("_Cara")) continue;
                skin.BakeMesh(bake, true);
                foreach (var normal in bake.normals)
                {
                    var way = Quaternion.Inverse(head.rotation) * skin.transform.TransformDirection(normal);
                    if (way.z > .7f) Assert.Less(Mathf.Abs(way.x), .05f, name + ": las dos mitades de la cara reciben distinta luz");
                }
            }

            foreach (float side in new[] { -50f, 50f })
            {
                foreach (var bone in new[] { neck, head }) bone.localRotation = Quaternion.identity;
                Quaternion neckBefore = neck.rotation, headBefore = head.rotation;
                var eyes = (Vector3)look.GetProperty("Ojos").GetValue(actor.GetComponent(look));
                look.GetMethod("Mirar").Invoke(actor.GetComponent(look), new object[] { eyes + Quaternion.Euler(0, 40 + side, 0) * Vector3.forward * 3, 1f });
                Vector3 face = head.rotation * Vector3.forward, crown = head.rotation * Vector3.up;
                Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(face, Vector3.up), Quaternion.Euler(0, 40 + side, 0) * Vector3.forward), 3, name + ": no llega a mirar");
                Assert.Less(Vector3.Angle(crown, Vector3.up), 6, name + ": la cabeza se ladea");
                Assert.That(Quaternion.Angle(neckBefore, neck.rotation), Is.InRange(15f, 32f), name + ": el cuello no acompaña");
                Assert.Greater(Quaternion.Angle(headBefore, head.rotation), 40, name + ": la cabeza no gira");
                var turned = FromHead();
                for (int s = 0; s < skins.Length; s++)
                {
                    skins[s].BakeMesh(bake, true);
                    var corners = bake.triangles;
                    for (int i = 0; i < corners.Length; i += 3)
                    {
                        float least = float.MaxValue, most = 0, front = float.MaxValue;
                        for (int k = i; k < i + 3; k++)
                        {
                            float moved = Vector3.Distance(still[s][corners[k]], turned[s][corners[k]]);
                            least = Mathf.Min(least, moved);
                            most = Mathf.Max(most, moved);
                            front = Mathf.Min(front, still[s][corners[k]].z);
                        }
                        Assert.IsFalse(front > .19f && least < .002f && most > .01f, name + ": la cara se dobla " + most.ToString("F3") + " m");
                    }
                }
            }
            UnityEngine.Object.Destroy(actor);
        }
    }

    // En la calle hay una pausa entre un salto y el siguiente. En la fuga no.
    [UnityTest]
    public IEnumerator FreeJumpsRestInTheStreetOnly()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = (Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        Type type = fps.GetType(), job = mission.GetType();
        job.GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("canMove").SetValue(fps, true);
        var phase = job.GetField("<CurrentStep>k__BackingField", Private);
        var rest = type.GetProperty("JumpRest", Private);
        var rise = type.GetField("verticalVelocity", Private);
        var step = type.GetMethod("StepMovement", Private);
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168, 36.7f, -1700), Quaternion.identity });
        job.GetField("fallPeak", Private).SetValue(mission, 36.7f);
        Time.captureDeltaTime = 1 / 60f;
        yield return new WaitForSeconds(.5f);
        foreach (var (name, pause) in new[] { ("Explore", .35f), ("Evade", 0f) })
        {
            phase.SetValue(mission, Enum.Parse(job.GetNestedType("Step"), name));
            job.GetMethod("Update", Private).Invoke(mission, null);
            Assert.AreEqual(pause, (float)rest.GetValue(fps), .001f, name);
            // Sólo se mide el salto: ni la misión ni el teclado intervienen.
            mission.enabled = fps.enabled = false;
            float took = -1, shortest = 9, before = 0;
            int jumps = 0;
            for (int i = 0; i < 420; i++)
            {
                step.Invoke(fps, new object[] { Vector2.zero, false, i % 45 == 0, Time.deltaTime });
                float now = (float)rise.GetValue(fps);
                if (now > 5 && before <= 0)
                {
                    if (took >= 0) shortest = Mathf.Min(shortest, Time.time - took);
                    took = Time.time;
                    jumps++;
                }
                before = now;
                yield return null;
            }
            Assert.Greater(jumps, 2, "sigue saltando: " + name);
            if (pause > 0) Assert.Greater(shortest, 1.2f, "pausa entre saltos");
            fps.enabled = mission.enabled = true;
        }
        Time.captureDeltaTime = 0;
    }

    // En la huida las vallas y cajas del andamio se pasan de una, sin subirse ni perder la carrera. Fuera de ella, a la mesa se sube.
    [UnityTest]
    public IEnumerator TheEscapeVaultsKeepTheRun()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var body = fps.GetComponent<CharacterController>();
        var type = fps.GetType();
        bool Doing(string name) => (bool)type.GetMethod(name).Invoke(fps, null);
        type.GetField("canMove").SetValue(fps, true);
        Time.captureDeltaTime = 1f / 60;
        foreach (var (what, fleeing) in new[] { ("Valla · Tablón bajo", true), ("Caja_madera_v39_027", true), ("Barrera_v39_036", true), ("Caja_madera_v39_027", false) })
        {
            var box = Get(what).GetComponent<Collider>().bounds;
            // El piso 2 se corre hacia el este; el 1, hacia el oeste.
            float way = what == "Barrera_v39_036" ? 1 : -1, yaw = way > 0 ? 90 : -90;
            type.GetProperty("Fleeing", Private).SetValue(fps, fleeing);
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(box.center.x - way * 7.5f, box.min.y + 1.4f, box.center.z), Quaternion.Euler(0, yaw, 0) });
            foreach (string look in new[] { "orbitYaw", "cameraYaw" }) type.GetField(look, Private).SetValue(fps, yaw);
            yield return new WaitForSeconds(.4f);
            fps.enabled = false;
            bool asked = false, crossed = false;
            float stood = 0, slowest = 99;
            for (int i = 0; i < 240 && !crossed; i++)
            {
                float gap = Mathf.Abs(box.center.x - body.transform.position.x) - box.extents.x;
                if (!Doing("IsParkouring"))
                {
                    bool press = !asked && gap < (fleeing ? 3.4f : 1.7f);
                    asked |= press;
                    type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, true, press, Time.deltaTime });
                    if (asked) slowest = Mathf.Min(slowest, (float)type.GetField("currentPlanarSpeed", Private).GetValue(fps));
                    if (asked && body.isGrounded && body.bounds.min.y > box.max.y - .3f) stood += Time.deltaTime;
                }
                yield return null;
                crossed = (body.transform.position.x - box.center.x) * way > box.extents.x + .8f && !Doing("IsParkouring");
            }
            Assert.IsTrue(crossed, "Llega al otro lado: " + what);
            // La misión la voltea al pasarla; aquí sólo se aparta, para tomar vuelo hacia la mesa.
            if (what.StartsWith("Valla")) Get(what).GetComponent<Collider>().enabled = false;
            if (fleeing)
            {
                Assert.That(stood, Is.LessThan(.05f), "No se sube encima: " + what);
                Assert.That(slowest, Is.GreaterThan(6), "Conserva la carrera: " + what);
            }
            else Assert.That(stood, Is.GreaterThan(0), "Sin persecución, a la caja se sube");
        }
        type.GetProperty("Fleeing", Private).SetValue(fps, false);
        fps.enabled = true;
        Time.captureDeltaTime = 0;
        foreach (Transform piece in Get("Fuga · Pista").transform) Assert.IsFalse(piece.name.StartsWith("Flecha"), "El andamio se lee sin flechas");
    }

    // El tablón cruzado junto a los estanques: de pie frena, agachado se pasa por debajo y con ESPACIO por encima.
    [UnityTest]
    public IEnumerator TheCrossPlankIsPassedCrouchedOrOverTheTop()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var body = fps.GetComponent<CharacterController>();
        var type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        foreach (string zone in new[] { "Fleeing", "OnScaffold" }) type.GetProperty(zone, Private).SetValue(fps, true);
        var plank = Get("Mesa de albañil").GetComponent<Collider>().bounds;
        Time.captureDeltaTime = 1f / 60;
        foreach (string how in new[] { "de pie", "agachado", "saltando" })
        foreach (float way in new[] { -1f, 1f })
        {
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(plank.center.x - way * 4.2f, plank.min.y - .3f, plank.center.z), Quaternion.Euler(0, way * 90, 0) });
            foreach (string look in new[] { "orbitYaw", "cameraYaw" }) type.GetField(look, Private).SetValue(fps, way * 90);
            yield return new WaitForSeconds(.4f);
            if (how == "agachado") Assert.IsTrue((bool)type.GetMethod("TrySetCrouched", Private).Invoke(fps, new object[] { true }));
            fps.enabled = false;
            bool asked = false, crossed = false;
            for (int i = 0; i < 200 && !crossed; i++)
            {
                float gap = (plank.center.x - body.transform.position.x) * way;
                bool press = how == "saltando" && !asked && gap < 3.5f;
                asked |= press;
                if (!(bool)type.GetMethod("IsParkouring").Invoke(fps, null))
                    type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, true, press, Time.deltaTime });
                yield return null;
                crossed = gap < -2;
            }
            Assert.AreEqual(how != "de pie", crossed, how + (way < 0 ? " hacia el patio" : " de vuelta"));
            type.GetMethod("TrySetCrouched", Private).Invoke(fps, new object[] { false });
        }
        fps.enabled = true;
        Time.captureDeltaTime = 0;
    }

    // Reaparecer en el aire no hunde al personaje, por muchas veces que pase.
    [UnityTest]
    public IEnumerator ReappearingInTheAirNeverSinksTheBody()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var player = Get("Player");
        var fps = player.GetComponent(Gameplay("FPSController"));
        var body = player.GetComponent<CharacterController>();
        for (int turn = 0; turn < 3; turn++)
        {
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168 + turn, 38, -1700), Quaternion.identity });
            yield return new WaitForSeconds(2.5f);
            float sole = float.MaxValue;
            foreach (var bone in player.GetComponentsInChildren<Transform>()) if (bone.name.Contains("ToeBase")) sole = Mathf.Min(sole, bone.position.y);
            Assert.That(sole - body.bounds.min.y, Is.InRange(-.12f, .3f), "Pies en el suelo, vuelta " + turn);
        }
    }

    // El quiosco cuenta subido por cualquiera de sus lados, sin pasar antes por su frente.
    [UnityTest]
    public IEnumerator TheKioskCountsFromEverySide()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        Type job = mission.GetType(), type = fps.GetType();
        job.GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("canMove").SetValue(fps, true);
        bool Is(string name) => (bool)type.GetMethod(name).Invoke(fps, null);
        var stop = job.GetField("routeIndex", Private);
        Time.captureDeltaTime = 1f / 60;
        foreach (var (side, at, yaw) in new[] { ("norte", new Vector3(73.75f, 37, -1656.5f), 180f), ("sur", new Vector3(73.75f, 37, -1673), 0f), ("frente", new Vector3(80.5f, 37, -1664.6f), -90f), ("esquina", new Vector3(79.5f, 37, -1671.5f), -40f) })
        {
            job.GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(job.GetNestedType("Step"), "Escape") });
            stop.SetValue(mission, 4);
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.Euler(0, yaw, 0) });
            foreach (string look in new[] { "orbitYaw", "cameraYaw" }) type.GetField(look, Private).SetValue(fps, yaw);
            job.GetField("fallPeak", Private).SetValue(mission, at.y);
            yield return new WaitForSeconds(.3f);
            fps.enabled = false;
            // Corre y salta; si queda corto, vuelve a saltar pegado al muro.
            for (int i = 0; i < 300 && (int)stop.GetValue(mission) < 7; i++)
            {
                if (!Is("IsParkouring"))
                {
                    if (Is("IsClimbing")) type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { Vector2.up, false, false, false, Time.deltaTime });
                    else type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { fps.transform.position.y > 41 ? Vector2.zero : Vector2.up, true, i == 12 || i == 60, Time.deltaTime });
                }
                yield return null;
            }
            Assert.AreEqual(7, stop.GetValue(mission), "El quiosco cuenta subiendo por el lado " + side);
        }
        fps.enabled = true;
        Time.captureDeltaTime = 0;
    }

    // Colgado, el salto hacia el lado se estira si hay espacio: va al mismo borde de siempre y nunca deja de haber salto.
    [UnityTest]
    public IEnumerator SideHopsStretchWhenThereIsRoom()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        fps.enabled = false;
        var type = fps.GetType();
        var hang = type.GetMethod("HangPosition", BindingFlags.NonPublic | BindingFlags.Static);
        Vector3 At(object edge, object spot) => (Vector3)hang.Invoke(null, new[] { edge, spot });
        int hops = 0;
        float near = 0, far = 0;
        foreach (var edge in UnityEngine.Object.FindObjectsByType(Gameplay("Cornisa"), FindObjectsSortMode.None))
        {
            float half = (float)edge.GetType().GetProperty("Half", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(edge);
            type.GetField("ledge", Private).SetValue(fps, edge);
            for (float at = .5f - half; at <= half - .45f; at += 1.2f)
                foreach (float side in new[] { -1f, 1f })
                {
                    type.GetField("ledgeAt", Private).SetValue(fps, at);
                    var before = new object[] { side, null, 0f };
                    var now = new object[] { side, null, 0f };
                    bool could = (bool)type.GetMethod("FindNearHop", Private).Invoke(fps, before);
                    Assert.AreEqual(could, (bool)type.GetMethod("FindHop", Private).Invoke(fps, now));
                    if (!could) continue;
                    Assert.AreSame(before[1], now[1], "Mismo borde de destino");
                    float was = Vector3.Distance(At(edge, at), At(before[1], before[2])), is_ = Vector3.Distance(At(edge, at), At(now[1], now[2]));
                    Assert.That(is_, Is.GreaterThanOrEqualTo(was - .15f));
                    near += was;
                    far += is_;
                    hops++;
                }
        }
        type.GetField("ledge", Private).SetValue(fps, null);
        Assert.Greater(hops, 100);
        Assert.Greater(far / hops, near / hops + .5f, "Más largos en promedio");
        fps.enabled = true;
    }

    // Cada herramienta trae su tarjeta de teclas; cómo guardarla lo dice sólo la esquina.
    [UnityTest]
    public IEnumerator PaintingCardsNeverRepeatTheCorner()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var player = Get("Player");
        var fps = player.GetComponent(Gameplay("FPSController"));
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var bag = player.GetComponent(Gameplay("GraffitiBackpack"));
        var quick = player.GetComponent(Gameplay("GraffitiQuickPainter"));
        var item = Gameplay("BackpackItem");
        mission.GetType().GetField("recordProgress", Private).SetValue(mission, false);
        foreach (string film in new[] { "maskExplained", "siteShown" }) mission.GetType().GetField(film, Private).SetValue(mission, true);
        mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(mission.GetType().GetNestedType("Step"), "FreePractice") });
        fps.GetType().GetField("canMove").SetValue(fps, true);
        fps.GetType().GetProperty("GraffitiAvailable").SetValue(fps, true);
        // Frente al muro de la cornisa.
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(69.5f, 49.9f, -1624.5f), Quaternion.Euler(0, -90, 0) });
        mission.GetType().GetField("fallPeak", Private).SetValue(mission, 49.9f);
        yield return new WaitForSeconds(.5f);
        var sticker = mission.GetType().GetField("sticker", Private).GetValue(mission);
        string Corner() => (string)sticker.GetType().GetProperty("Hint").GetValue(sticker);
        foreach (var (tool, card) in new[] { ("Aerosol", "GRAFFITI"), ("Plumon", "LÁPICES"), ("Rodillo", "RODILLO"), ("Aerosol", "TU PIEZA") })
        {
            bag.GetType().GetMethod("Equip", Private).Invoke(bag, new[] { Enum.Parse(item, tool), true });
            fps.GetType().GetMethod("EnterGraffitiMode").Invoke(fps, null);
            yield return null;
            if (card == "TU PIEZA") quick.GetType().GetMethod("SetQuickMode", Private, null, new[] { typeof(bool), typeof(bool) }, null).Invoke(quick, new object[] { true, false });
            yield return new WaitForSecondsRealtime(1);
            var sheet = Get("Teclas · " + card);
            Assert.IsNotNull(sheet, card);
            var can = GameObject.Find("Spray Resources HUD");
            Assert.AreEqual(tool == "Aerosol", can != null && can.GetComponent<CanvasGroup>().alpha > .9f, "Pintura y mezcla de la lata: " + card);
            var painter = player.GetComponent(Gameplay("GraffitiPainter"));
            Assert.IsFalse(((Behaviour)painter.GetType().GetField("paintText").GetValue(painter)).isActiveAndEnabled, "El aviso antiguo no vuelve: " + card);
            foreach (var word in sheet.GetComponentsInChildren<UnityEngine.UI.MaskableGraphic>())
            {
                string said = word.GetType().GetProperty("text")?.GetValue(word) as string ?? "";
                StringAssert.DoesNotContain("ESC", said);
                Assert.AreEqual(said.ToUpperInvariant(), said, "En la lata todo va en mayúsculas");
            }
            if (tool != "Rodillo") StringAssert.Contains("[ESC]", Corner(), card);
            fps.GetType().GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsNull(Get("Teclas · " + card), "Al guardar, la tarjeta se va: " + card);
        }
        // El cartel de ayuda se guarda después de leído y vuelve cuando lo llaman.
        float Resting() => (float)sticker.GetType().GetProperty("Resting").GetValue(sticker);
        yield return new WaitForSecondsRealtime(9);
        Assert.Greater(Resting(), 0, "El cartel no se queda pegado arriba.");
        sticker.GetType().GetMethod("Wake").Invoke(sticker, null);
        yield return new WaitForSecondsRealtime(1);
        Assert.AreEqual(0, Resting(), "El cartel vuelve.");

        // Las láminas de fotos van intercaladas: cada pieza sigue abriendo la libreta en su página.
        var book = UnityEngine.Object.FindFirstObjectByType(Gameplay("QuickGraffitiBook"), FindObjectsInactive.Include);
        var pages = (GameObject[])book.GetType().GetField("pages").GetValue(book);
        var pieces = (UnityEngine.UI.Button[])book.GetType().GetField("artworkButtons").GetValue(book);
        Assert.Greater(pages.Length, 3);
        for (int i = 0; i < pieces.Length; i++)
        {
            int page = (int)book.GetType().GetMethod("PageOf").Invoke(book, new object[] { i });
            Assert.IsTrue(pieces[i].transform.IsChildOf(pages[page].transform), "Página de la pieza " + (i + 1));
        }
        book.GetType().GetMethod("OpenForExploration").Invoke(book, new object[] { 0, false });
        // Ningún texto se sale de su papel: ni el título de la tapa ni los nombres largos.
        void TextsFit(Transform sheet)
        {
            foreach (var text in sheet.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                if (text.GetType().Name == "TextMeshProUGUI")
                    Assert.LessOrEqual(((Bounds)text.GetType().GetProperty("textBounds").GetValue(text)).size.x, text.rectTransform.rect.width + 1, "No cabe: " + text.GetType().GetProperty("text").GetValue(text));
        }
        yield return null;
        TextsFit(Array.Find(((GameObject)book.GetType().GetField("canvasRoot").GetValue(book)).GetComponentsInChildren<Transform>(true), part => part.name == "Tapa negra"));
        for (int i = 0; i < pages.Length; i++)
        {
            yield return new WaitForSecondsRealtime(.8f);
            TextsFit(pages[i].transform);
            Assert.IsTrue(pages[i].activeInHierarchy, "Página " + (i + 1));
            foreach (var picture in pages[i].GetComponentsInChildren<UnityEngine.UI.RawImage>())
                if (picture.name.StartsWith("Sticker ")) Assert.IsNotNull(picture.texture, picture.name);
            book.GetType().GetMethod("ChangePage").Invoke(book, new object[] { 1 });
        }
        book.GetType().GetMethod("Close").Invoke(book, null);
    }

    // Para pegar en CiudadNuevaScenePlayTests: los autos en circulación.
    sealed class CarOnTest
    {
        public Transform root;
        public float length, width, height, speed, stopped, gone;
        public Vector3 last;
        public bool[] inside;
    }

    static bool CarsOverlap(CarOnTest a, CarOnTest b)
    {
        var gap = b.root.position-a.root.position;
        if (gap.magnitude > a.length+b.length+3) return false;
        foreach (var axis in new[] { a.root.right, a.root.forward, b.root.right, b.root.forward })
        {
            float Reach(CarOnTest c) => c.width*Mathf.Abs(Vector3.Dot(c.root.right,axis))+c.length*Mathf.Abs(Vector3.Dot(c.root.forward,axis));
            if (Mathf.Abs(Vector3.Dot(gap,axis)) > Reach(a)+Reach(b)) return false;
        }
        return true;
    }

    [UnityTest, Timeout(900000)]
    public IEnumerator TrafficKeepsItsLaneAndWaitsForThePlayer()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var traffic = Get("Tránsito").transform;
        var lights = UnityEngine.Object.FindFirstObjectByType(Gameplay("Semaforos"));
        var green = lights.GetType().GetMethod("Verde", Private);
        var cars = new System.Collections.Generic.List<CarOnTest>();
        var crossings = traffic.Find("Cruces");
        foreach (Transform route in traffic.Find("Rutas"))
            foreach (Transform root in route.Find("Autos"))
            {
                var mesh = root.GetComponentInChildren<MeshFilter>();
                var size = mesh.sharedMesh.bounds.size*mesh.transform.localScale.x*.5f;
                cars.Add(new CarOnTest { root = root, length = size.x, width = size.y, height = size.z*2, last = root.position, inside = new bool[crossings.childCount] });
            }
        Assert.That(cars.Count, Is.InRange(20, 26));
        // El eje de cada calle: el auto entero tiene que ir a la derecha.
        float[] northSouth = { -408, -279.7f, -122.4f, 12.8f, 167.7f, 301.4f }, eastWest = { -1587.6f, -1759, -1941, -2112.5f };
        var greenAt = new float[2];
        float worst = 0;
        // Con el jugador de por medio, el que ya pasó la línea puede quedar detenido y salir con otra luz.
        bool alone = true;

        void Check(bool everything)
        {
            for (int i = 0; i < 2; i++) if ((bool)green.Invoke(lights, new object[] { i == 1 })) greenAt[i] = Time.time;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i];
                string where = $"{car.root.name} en {car.root.position} a los {Time.time:0} s";
                for (int j = 0; j < i; j++) Assert.IsFalse(CarsOverlap(car, cars[j]), where+" atraviesa a "+cars[j].root.name);
                float moved = Vector3.Distance(car.root.position, car.last);
                car.gone += moved;
                car.speed = moved/Time.deltaTime;
                car.stopped = moved < .001f ? car.stopped+Time.deltaTime : 0;
                car.last = car.root.position;
                bool free = true, alongX = Mathf.Abs(car.root.forward.x) > .7f;
                var nose = car.root.position+car.root.forward*car.length;
                for (int k = 0; k < crossings.childCount; k++)
                {
                    var box = crossings.GetChild(k);
                    bool Within(Vector3 p, float more) => Mathf.Abs(p.x-box.position.x) < box.localScale.x*.5f+more && Mathf.Abs(p.z-box.position.z) < box.localScale.z*.5f+more;
                    bool now = Within(nose, -1.2f);
                    if (alone && now && !car.inside[k] && car.gone > 40) Assert.Less(Time.time-greenAt[alongX ? 1 : 0], 2.8f, where+" pasó con roja en "+box.name);
                    car.inside[k] = now;
                    free &= !Within(car.root.position, 14);
                }
                if (!everything) continue;
                if (free && Mathf.Abs(Vector3.Dot(car.root.forward, alongX ? Vector3.right : Vector3.forward)) > .995f)
                {
                    float axis = float.MaxValue, at = alongX ? car.root.position.z : car.root.position.x;
                    foreach (float street in alongX ? eastWest : northSouth) if (Mathf.Abs(street-at) < Mathf.Abs(axis-at)) axis = street;
                    // El puente de la avenida norte va corrido seis metros.
                    if (alongX && axis > -1600 && car.root.position.x > -115 && car.root.position.x < 5) axis += 6;
                    float side = alongX ? (axis-at)*Mathf.Sign(car.root.forward.x) : (at-axis)*Mathf.Sign(car.root.forward.z);
                    Assert.Greater(side, car.width, where+" no va por su derecha");
                }
                foreach (float x in new[] { -.8f, .8f })
                    foreach (float z in new[] { -.6f, .6f })
                    {
                        var wheel = car.root.TransformPoint(x*car.width, 0, z*car.length);
                        float floor = float.MinValue;
                        // Con grosor, para no colarse por la junta entre el anillo y las calles.
                        foreach (var hit in Physics.SphereCastAll(wheel+Vector3.up, .15f, Vector3.down, 3, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore))
                            if (!hit.transform.IsChildOf(traffic)) floor = Mathf.Max(floor, hit.point.y);
                        worst = Mathf.Max(worst, Mathf.Abs(floor-wheel.y));
                        Assert.AreEqual(wheel.y, floor, .2f+.5f*Mathf.Abs(car.root.forward.y), where+" no va apoyado en la calzada");
                    }
                // Desde un metro: al empezar la subida del puente el parachoques roza la calzada.
                foreach (var other in Physics.OverlapBox(car.root.TransformPoint(0, .5f+car.height*.5f, 0), new Vector3(car.width, car.height*.5f-.5f, car.length), car.root.rotation, ~0, QueryTriggerInteraction.Ignore))
                    Assert.IsTrue(other.transform.IsChildOf(traffic) || other is CharacterController, where+" toca "+other.name);
            }
        }

        var player = Get("Player");
        var fps = player.GetComponent(Gameplay("FPSController"));
        var body = player.GetComponent<CharacterController>();
        void Put(Vector3 at) => fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.identity });
        // Sólo importan los autos: sin misión que mueva al jugador y sin dibujar.
        foreach (var name in new[] { "ObraMission", "CiudadNuevaIntro" })
            foreach (Behaviour script in UnityEngine.Object.FindObjectsByType(Gameplay(name), FindObjectsSortMode.None)) script.enabled = false;
        foreach (var camera in Camera.allCameras) camera.enabled = false;
        try
        {
            Time.captureDeltaTime = 1/20f;
            for (int frame = 0; frame < 20*240; frame++)
            {
                yield return null;
                Check(frame%8 == 0);
                foreach (var car in cars) Assert.Less(car.stopped, 60, car.root.name+" quedó pegado en "+car.root.position);
            }
            foreach (var car in cars) Assert.Greater(car.gone, 700, car.root.name+" casi no anduvo");

            // Se cruza un jugador: lejos, a último momento y encima.
            alone = false;
            var home = player.transform.position;
            foreach (float ahead in new[] { 14f, 3.5f })
            {
                CarOnTest car = null;
                bool Straight(CarOnTest c) => c.root.position.x is > 40 and < 100 or > -260 and < -160 && c.speed > 9 && Mathf.Abs(c.root.forward.x) > .999f;
                for (int frame = 0; frame < 3000 && car == null; frame++) { car = cars.Find(Straight); if (car == null) { yield return null; Check(false); } }
                Assert.IsNotNull(car, "Ningún auto a buena velocidad");
                Put(car.root.position+car.root.forward*(car.length+ahead)+Vector3.up*1.7f);
                var stood = player.transform.position;
                for (int frame = 0; frame < 160; frame++) { yield return null; Check(frame%8 == 0); }
                var gap = car.root.InverseTransformPoint(player.transform.position);
                Assert.Less(Vector3.ProjectOnPlane(player.transform.position-stood, Vector3.up).magnitude, .3f, "El auto empujó al jugador");
                Assert.Greater(gap.z-car.length, ahead > 10 ? 3.5f : 1, "Frenó encima del jugador");
                Assert.Less(gap.z-car.length, 7, "Frenó demasiado lejos");
                Assert.Greater(car.stopped, 1, "No esperó al jugador");
                Put(home);
                var from = car.root.position;
                for (int frame = 0; frame < 700 && Vector3.Distance(from, car.root.position) < 8; frame++) { yield return null; Check(false); }
                Assert.Greater(Vector3.Distance(from, car.root.position), 8, "No siguió cuando el jugador se corrió");
            }
            {
                CarOnTest car = null;
                for (int frame = 0; frame < 3000 && car == null; frame++) { car = cars.Find(c => c.height < 4 && c.stopped > .5f); if (car == null) { yield return null; Check(false); } }
                Put(car.root.position+Vector3.up*(car.height+1.6f));
                for (int frame = 0; frame < 500; frame++) { yield return null; Check(false); }
                Assert.Greater(car.stopped, 20, "Partió con el jugador encima");
                Assert.IsTrue(body.isGrounded, "El jugador no quedó apoyado");
                float feet = body.bounds.min.y-car.root.position.y;
                Assert.That(feet, Is.InRange(1, car.height+.2f), "El jugador flota sobre el auto");
            }
            // En el paso a la obra esperan antes de la línea aunque el jugador esté en la vereda.
            var zone = traffic.Find("Pasos").GetChild(0);
            bool Crossing(CarOnTest c) => Mathf.Abs(c.root.position.x-zone.position.x) < zone.localScale.x*.5f+c.length && Mathf.Abs(c.root.position.z-zone.position.z) < 20;
            // El que ya venía encima no alcanza a frenar, como con la amarilla: pasa, y los que siguen esperan. En varios momentos del reloj.
            bool Committed(CarOnTest c) => Crossing(c) || Mathf.Abs(c.root.position.z-zone.position.z) < 20 && c.speed > .1f && Vector3.Dot(zone.position-c.root.position, c.root.forward) is var ahead && ahead > 0 && ahead < zone.localScale.x*.5f+c.length+18;
            bool waited = false;
            for (int turn = 0; turn < 5; turn++)
            {
                Put(home);
                for (int frame = 0; frame < 140+turn*46; frame++) { yield return null; Check(false); }
                for (int frame = 0; frame < 3000 && cars.Exists(Committed); frame++) { yield return null; Check(false); }
                Put(new Vector3(224, 37, -1784));
                for (int frame = 0; frame < 500; frame++)
                {
                    yield return null;
                    Check(false);
                    var intruder = cars.Find(Crossing);
                    Assert.IsNull(intruder, $"{intruder?.root.name} entró al paso con el jugador cruzando, vuelta {turn}, cuadro {frame}, en {intruder?.root.position}");
                    waited |= cars.Exists(c => c.stopped > 2 && c.root.position.x > zone.position.x && c.root.position.x < 262 && Mathf.Abs(c.root.position.z+1751) < 4);
                }
            }
            Assert.IsTrue(waited, "Nadie esperó en el paso");
            Debug.Log($"TRANSITO {cars.Count} autos, rueda peor apoyada {worst:0.00} m");
        }
        finally { Time.captureDeltaTime = 0; }
    }

    // La pirueta es para pasar por encima de algo: en la calle vacía o contra una muralla, apretar dos veces sólo salta.
    [UnityTest]
    public IEnumerator TheFlipNeedsSomethingToJumpOver()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = (Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        mission.GetType().GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("canMove").SetValue(fps, true);
        var step = type.GetMethod("StepMovement", Private);
        var rolling = type.GetField("isAirRolling", Private);
        Time.captureDeltaTime = 1 / 60f;
        mission.enabled = false;
        foreach (var (what, height, flips) in new[] { ("calle vacía", 0f, false), ("caja", 1.2f, true), ("muralla", 6f, false), ("peldaño", .3f, false) })
        {
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168, 36.7f, -1700), Quaternion.identity });
            yield return new WaitForSeconds(.6f);
            var feet = Get("Player").GetComponent<CharacterController>().bounds;
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.layer = 8;
            block.SetActive(height > 0);
            block.transform.localScale = new Vector3(3, height, .8f);
            block.transform.position = new Vector3(feet.center.x, feet.min.y + height * .5f, feet.center.z + 3);
            Physics.SyncTransforms();
            fps.enabled = false;
            bool flipped = false;
            for (int i = 0; i < 50; i++)
            {
                step.Invoke(fps, new object[] { Vector2.zero, false, i == 0 || i == 12, Time.deltaTime });
                flipped |= (bool)rolling.GetValue(fps);
                yield return null;
            }
            UnityEngine.Object.Destroy(block);
            Assert.AreEqual(flips, flipped, what);
        }
        Time.captureDeltaTime = 0;
        fps.enabled = mission.enabled = true;
    }

    // Los palés con calamina del piso 2: caminando o corriendo, el doble ESPACIO los pasa sin chocar ni caer encima.
    [UnityTest]
    public IEnumerator TheFlipClearsThePallets()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = (Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        mission.GetType().GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("canMove").SetValue(fps, true);
        var step = type.GetMethod("StepMovement", Private);
        var body = Get("Player").GetComponent<CharacterController>();
        mission.enabled = false;
        Time.captureDeltaTime = 1 / 60f;
        // La calamina y lo que la sostiene, sean cuales sean los palés.
        var pallets = Get("Obra_pieza_017").GetComponent<Renderer>().bounds;
        foreach (var part in Physics.OverlapBox(pallets.center, pallets.extents, Quaternion.identity, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore))
            if (part.bounds.size.x < 5) pallets.Encapsulate(part.bounds);
        Assert.IsTrue(Physics.Raycast(new Vector3(pallets.min.x - 3, pallets.max.y, pallets.center.z), Vector3.down, out var ground, 5, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore));
        float floor = ground.point.y;
        var over = type.GetField("flipping", Private);
        foreach (bool run in new[] { true, false })
        foreach (float start in new[] { .8f, 1.6f, 2.4f, 3.2f })
        {
            float highest = 0;
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(pallets.min.x - 6, floor + 1.7f, pallets.center.z), Quaternion.Euler(0, 90, 0) });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 90f);
            fps.enabled = false;
            int roll = Animator.StringToHash("AirRoll");
            float turned = 0;
            var animator = (Animator)type.GetField("animator").GetValue(fps);
            string label = (run ? "corriendo" : "caminando") + " a " + start + " m";
            int pressed = -1;
            bool flipped = false;
            for (int i = 0; i < 200 && !(body.isGrounded && fps.transform.position.x > pallets.max.x + 1); i++)
            {
                bool first = i > 15 && pressed < 0 && fps.transform.position.x > pallets.min.x - .5f - start;
                if (first) pressed = i;
                bool again = pressed >= 0 && i == pressed + 12;
                if (!(bool)type.GetField("isParkouring", Private).GetValue(fps))
                    step.Invoke(fps, new object[] { i > 15 ? Vector2.up : Vector2.zero, run, first || again, Time.deltaTime });
                else if (again) type.GetMethod("FlipInsteadOfClimbing", Private).Invoke(fps, new object[] { Vector3.right });
                if ((bool)over.GetValue(fps)) highest = Mathf.Max(highest, (float)type.GetMethod("GetControllerBottomY", Private).Invoke(fps, null));
                type.GetMethod("UpdateAnimator", Private).Invoke(fps, null);
                yield return null;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash == roll && !animator.IsInTransition(0)) turned = state.normalizedTime;
                flipped |= (bool)type.GetField("isAirRolling", Private).GetValue(fps);
                if (body.enabled && body.isGrounded && !(bool)type.GetField("isParkouring", Private).GetValue(fps)) Assert.Less(body.bounds.min.y - floor, .4f, label + ": cae encima");
            }
            Assert.IsTrue(flipped, label + ": no sale la pirueta");
            Assert.Greater(turned, .8f, label + ": el giro se corta");
            Assert.That(highest, Is.InRange(pallets.max.y - .1f, pallets.max.y + .8f), label + ": no pasa rasante");
            Assert.IsTrue(body.enabled, label + ": sigue sin chocar con nada");
            Assert.Greater(fps.transform.position.x, pallets.max.x + 1, label + ": no llega al otro lado");
        }
        // En el andamio no hay pirueta: con uno o dos ESPACIO, cerca o lejos, corriendo o al paso, sale el salto de valla.
        foreach (var (name, side) in new[] { ("Valla · Primer tablón", 1f), ("Mesa de albañil", -1f), ("Barrera_v39_036", 1f) })
        foreach (bool run in new[] { true, false })
        foreach (float near in new[] { 1.5f, 3.5f, 5f })
        {
            if (!run && near > 3) continue;
            string label = name + (run ? " corriendo a " : " al paso a ") + near;
            var fence = Get(name).GetComponent<Collider>().bounds;
            float face = side > 0 ? fence.min.x : fence.max.x, look = side * 90;
            fps.enabled = true;
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(face - side * (near + 1.7f), fence.min.y + 1.7f, fence.center.z), Quaternion.Euler(0, look, 0) });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, look);
            mission.GetType().GetField("fallPeak", Private).SetValue(mission, fps.transform.position.y);
            mission.enabled = true;
            yield return null;
            yield return null;
            Assert.IsTrue((bool)type.GetProperty("OnScaffold", Private).GetValue(fps), "La misión reconoce el andamio");
            mission.enabled = fps.enabled = false;
            type.GetProperty("OnScaffold", Private).SetValue(fps, true);
            int asked = -1;
            bool vaulted = false;
            for (int i = 0; i < 130; i++)
            {
                if (asked < 0 && body.isGrounded && (face - body.transform.position.x) * side < near) asked = i;
                if (!(bool)type.GetField("isParkouring", Private).GetValue(fps))
                    step.Invoke(fps, new object[] { Vector2.up, run, i == asked || asked >= 0 && i == asked + 12, Time.deltaTime });
                else vaulted |= type.GetField("bodyFlowTraversal", Private).GetValue(fps) is var move && move.GetType().GetField("Action", Private | BindingFlags.Public).GetValue(move).ToString() == "Vault";
                yield return null;
                Assert.IsFalse((bool)type.GetField("isAirRolling", Private).GetValue(fps), label + ": sale la pirueta");
            }
            Assert.IsTrue(vaulted, label + ": no sale el salto de valla");
            type.GetProperty("OnScaffold", Private).SetValue(fps, false);
        }

        // Una pila más alta que el salto no se pasa: ahí la pirueta no lo levanta.
        var stack = Get("Material_obra_v39_149").GetComponent<Renderer>().bounds;
        fps.enabled = true;
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(stack.max.x + 4.5f, floor + 1.7f, stack.center.z), Quaternion.Euler(0, 270, 0) });
        foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 270f);
        fps.enabled = false;
        for (int i = 0; i < 90; i++)
        {
            if (!(bool)type.GetField("isParkouring", Private).GetValue(fps))
                step.Invoke(fps, new object[] { i > 15 ? Vector2.up : Vector2.zero, false, i == 40 || i == 52, Time.deltaTime });
            yield return null;
            Assert.IsFalse((bool)over.GetValue(fps), "Se lanza contra una pila alta");
        }
        Time.captureDeltaTime = 0;
        fps.enabled = mission.enabled = true;
    }

    // Los muros de la historia piden dos veces y media la pintura de una pieza suelta, y los secundarios el doble.
    [UnityTest]
    public IEnumerator MissionWallsAskForMorePaint()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = (Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var type = mission.GetType();
        type.GetField("recordProgress", Private).SetValue(mission, false);
        mission.enabled = false;
        var phase = type.GetField("<CurrentStep>k__BackingField", Private);
        void Go(string step) => phase.SetValue(mission, Enum.Parse(type.GetNestedType("Step"), step));
        float Needed(RaycastHit hit) => (float)type.GetMethod("PaintNeeded", Private).Invoke(mission, new object[] { hit });
        RaycastHit Look(Collider wall, Vector3 point, Vector3 way)
        {
            Assert.IsTrue(wall.Raycast(new Ray(point - way * 2, way), out var hit, 5), wall.name);
            return hit;
        }
        var board = (Collider)type.GetField("billboard", Private).GetValue(mission);
        var sign = Look(board, board.bounds.center, -board.transform.forward);
        Go("Sign");
        Assert.AreEqual(2.5f, Needed(sign));
        Go("Approach");
        Assert.AreEqual(1f, Needed(sign), "Fuera de su momento es un muro cualquiera");
        var wall = ((Collider[])type.GetField("murosLibres", Private).GetValue(mission))[0];
        var mark = ((Renderer[])type.GetField("mascarasMuros", Private).GetValue(mission))[0].transform;
        Assert.AreEqual(2f, Needed(Look(wall, mark.position, mark.forward)));

        // A mano: catorce manchas en un muro secundario.
        var ink = ((System.Collections.Generic.HashSet<Vector3Int>[])type.GetField("freeInk", Private).GetValue(mission))[0];
        var tagged = (bool[])type.GetField("tagged", Private).GetValue(mission);
        type.GetField("maskExplained", Private).SetValue(mission, true);
        for (int i = 0; i < 37; i++)
        {
            type.GetMethod("TagFreeWalls", Private).Invoke(mission, null);
            Assert.IsFalse(tagged[0], "Se completa con " + i);
            type.GetMethod("InkFreeWall", Private).Invoke(mission, new object[] { wall.transform, mark.position + (Vector3.up * (i / 2 * .2f - 1.8f) + Vector3.Cross(Vector3.up, mark.forward) * (i % 2 * .6f)) });
            Assert.AreEqual(i + 1, ink.Count);
        }
        type.GetMethod("TagFreeWalls", Private).Invoke(mission, null);
        Assert.IsTrue(tagged[0]);
        mission.enabled = true;
    }

    // El parkour completo: quiosco, toldo, fachada, balcón alto y último techo, donde está el graffiti que cierra la huida.
    [UnityTest]
    public IEnumerator FacadeLeadsFromTheKioskToTheGallery()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        Type type = fps.GetType(), job = mission.GetType();
        var player = fps.transform;
        var barrio = job.GetField("barrio", Private).GetValue(mission);
        var route = (Transform[])barrio.GetType().GetField("recorrido").GetValue(barrio);
        job.GetField("recordProgress", Private).SetValue(mission, false);
        var film = job.GetField("sequence", Private).GetValue(mission);
        film.GetType().GetMethod("ConfigureStory").Invoke(film, new object[] { false, false });
        job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "Escape"));
        var leg = job.GetField("routeIndex", Private);
        leg.SetValue(mission, 7);
        type.GetField("canMove").SetValue(fps, true);
        bool Hanging() => (bool)type.GetProperty("IsOnLedge").GetValue(fps);
        void Move(Vector2 input, bool sprint, bool jump) => type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { input, sprint, jump, Time.deltaTime });
        void Ledge(Vector2 input, bool jump) { type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1); type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { input, jump, false, false, Time.deltaTime }); }
        void Face(float y) { foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, y); }
        IEnumerator Slide(float metres) { for (float end = Time.time + metres / (float)type.GetField("ledgeSpeed", Private).GetValue(fps) + .3f; Time.time < end && Hanging();) { Ledge(Vector2.right, false); yield return null; } yield return new WaitForSeconds(.1f); }
        IEnumerator Act(Vector2 input, bool jump) { Assert.IsTrue(Hanging()); Ledge(input, jump); yield return new WaitForSeconds(1); }

        // Carrera y salto desde el techo del quiosco hasta la marquesina.
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { route[6].position + Vector3.up * .8f, Quaternion.identity });
        job.GetField("fallPeak", Private).SetValue(mission, route[6].position.y + 1);
        Face(0);
        yield return new WaitForSeconds(.5f);
        fps.enabled = false;
        bool jumped = false;
        for (float end = Time.time + 3; Time.time < end && player.position.z < -1656;)
        {
            bool leap = !jumped && player.position.z > -1662.6f;
            jumped |= leap;
            Move(Vector2.up, true, leap);
            yield return null;
        }
        fps.enabled = true;
        yield return new WaitForSeconds(.5f);
        Assert.AreEqual(8, leg.GetValue(mission), "La marquesina cuenta");
        float last = Get("Marquesina · Galería").transform.position.z;
        Assert.That(Mathf.Abs(route[9].position.z - last), Is.LessThan(3), "El graffiti queda sobre el último techo");
        Assert.That(route[9].position.y, Is.GreaterThan(route[8].position.y), "En la pared de arriba, a la altura de la cornisa");
        // Lejos del muro no se ofrece; mirándolo de cerca, sí.
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(74.9f, 42.1f, -1653), Quaternion.Euler(0, -90, 0) });
        yield return new WaitForSeconds(.4f);
        Assert.IsFalse((bool)type.GetProperty("LedgeInReach").GetValue(fps));
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(72.6f, 42.1f, -1653), Quaternion.Euler(0, -90, 0) });
        Face(-90);
        yield return new WaitForSeconds(.4f);
        Assert.IsTrue((bool)type.GetProperty("LedgeInReach").GetValue(fps));
        Move(Vector2.zero, false, true);
        yield return new WaitForSeconds(.9f);
        Assert.IsTrue(Hanging(), "Un solo ESPACIO, sin acertar el momento");
        yield return Slide(5.4f);
        yield return Act(Vector2.right, true);
        yield return Slide(3.2f);
        yield return Act(Vector2.up, false);
        yield return Act(Vector2.up, false);
        Assert.That(player.position.y, Is.GreaterThan(47), "En la cornisa alta");
        yield return Slide(4.3f);
        yield return Act(Vector2.right, true);
        yield return Slide(4.9f);
        yield return Act(Vector2.right, true);
        Assert.That(player.position.z, Is.GreaterThan(-1640), "Colgado del puente");
        // Del puente sólo se cuelga: arriba no hay dónde pararse.
        yield return Act(Vector2.up, false);
        yield return Slide(13.5f);
        yield return Act(Vector2.right, true);
        yield return Slide(1.4f);
        yield return Act(Vector2.up, false);
        yield return new WaitForSeconds(1.2f);
        Assert.IsFalse(Hanging());
        Assert.That(player.position.y, Is.GreaterThan(48), "De pie en el balcón alto");
        Assert.AreEqual(9, leg.GetValue(mission), "El balcón alto es el punto seguro");
        Face(55);
        fps.enabled = false;
        Move(Vector2.up, false, true);
        for (float end = Time.time + .9f; Time.time < end;) { yield return null; Move(Vector2.up, false, false); }
        fps.enabled = true;
        // Caerse al techo sin pintar devuelve a la cornisa: el muro está arriba.
        for (float end = Time.time + 4; Time.time < end && player.position.y < 48;) yield return null;
        Assert.That(player.position.y, Is.GreaterThan(48), "Vuelve a la cornisa");
        Assert.AreEqual(9, leg.GetValue(mission), "Ahí espera el graffiti");
        var wall = ((Collider[])barrio.GetType().GetField("muros").GetValue(barrio))[1];
        var painter = fps.GetComponent(Gameplay("GraffitiPainter"));
        type.GetProperty("GraffitiAvailable").SetValue(fps, true);
        type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(69.6f, 49.9f, route[9].position.z), Quaternion.Euler(0, -90, 0) });
        Face(-90);
        yield return new WaitForSeconds(.5f);
        type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
        yield return new WaitForSeconds(1.5f);
        var ui = painter.GetType().GetField("raycastUI").GetValue(painter);
        Assert.AreEqual(wall, ((RaycastHit)ui.GetType().GetMethod("GetHit").Invoke(ui, null)).collider, "Entra mirando el muro");
        // El barrido de abajo parte a la altura de los ojos.
        type.GetField("pitch", Private).SetValue(fps, 0f);
        // La válvula necesita tiempo real por cuadro: a cientos de cuadros por segundo no alcanza a salir pintura.
        Time.captureDeltaTime = 1f / 60;
        for (int k = 0; k < 560; k++)
        {
            type.GetMethod("ApplyGraffitiLookDelta").Invoke(fps, new object[] { Mathf.Sin(k * .12f) * 3.4f, Mathf.Cos(k * .05f) * 1.2f });
            yield return null;
            if (k == 20) Assert.AreEqual(wall, ((RaycastHit)ui.GetType().GetMethod("GetHit").Invoke(ui, null)).collider, "La lata apunta al muro");
            painter.GetType().GetMethod("StartPainting", Private).Invoke(painter, null);
            painter.GetType().GetMethod("StopPainting", Private).Invoke(painter, null);
        }
        type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
        yield return new WaitForSeconds(.3f);
        Assert.AreEqual("Court", job.GetProperty("CurrentStep").GetValue(mission).ToString(), "Pintado el muro, a hablar con Feña y Toño");
    }

    // La página de botones se abre con B, pasa sus tres hojas y se cierra; los útiles de la mochila son mallas que se pueden apuntar.
    [UnityTest]
    public IEnumerator TheButtonsPageAndTheBackpackShowTheRealThings()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var pause = UnityEngine.Object.FindAnyObjectByType(Gameplay("PauseMenuController"));
        pause.GetType().GetMethod("ShowControlsMenu").Invoke(pause, null);
        yield return new WaitForSecondsRealtime(.6f);
        var menu = Get("Menú de botones");
        Assert.IsNotNull(menu);
        for (int i = 0; i < 3; i++)
        {
            pause.GetType().GetMethod("SetControlsPage").Invoke(pause, new object[] { i });
            yield return new WaitForSecondsRealtime(.7f);
            int shown = 0;
            foreach (Transform page in menu.transform) if (page.GetComponent<UnityEngine.UI.Graphic>() == null && page.gameObject.activeSelf) shown++;
            Assert.AreEqual(1, shown, "Una hoja a la vez");
            foreach (var text in menu.GetComponentsInChildren<UnityEngine.UI.MaskableGraphic>())
            {
                var words = text.GetType().GetProperty("text")?.GetValue(text) as string;
                if (words == null || !(bool)text.GetType().GetProperty("enableAutoSizing").GetValue(text)) continue;
                Assert.IsFalse((bool)text.GetType().GetProperty("isTextOverflowing").GetValue(text), words);
                StringAssert.DoesNotContain("F7", words);
            }
        }
        pause.GetType().GetMethod("ResumeGame").Invoke(pause, null);
        yield return new WaitForSecondsRealtime(.6f);
        Assert.IsFalse(menu.activeSelf);
        Assert.AreEqual(1f, Time.timeScale);
        var bag = Resources.Load<GameObject>("Graffiti/Mochila").transform.Find("Bolso/Objetos 2D");
        foreach (string item in new[] { "Lata", "Rodillo", "Plumón", "Libreta" })
        {
            var mesh = bag.Find(item + "/Malla");
            Assert.That(mesh.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(1), item);
            Assert.IsNotNull(mesh.GetComponentInChildren<MeshCollider>().sharedMesh, "Se puede apuntar: " + item);
        }
        foreach (var tool in UnityEngine.Object.FindObjectsByType(Gameplay("ObraHerramienta"), FindObjectsSortMode.None))
            foreach (var part in ((Component)tool).transform.Find("Modelo (reemplazable)").GetComponentsInChildren<MeshRenderer>())
                Assert.AreEqual("M_Inventario", part.sharedMaterial.name, "Es el objeto de Blender, no el cubo");
    }

    // El reproductor maneja la música de la escena y su onda sale de la canción, no de un dibujo fijo.
    [UnityTest]
    public IEnumerator ThePlayerDrivesTheSceneMusicAndDrawsItsWave()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var player = Get("Player").GetComponent(Gameplay("DiegeticMusicPlayer"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var music = Get("Audio Source").GetComponent<AudioSource>();
        void Do(string name, params object[] args) => player.GetType().GetMethod(name, Private | BindingFlags.Public).Invoke(player, args);
        Assert.IsNull(player.GetType().GetField("toggleKey"), "Ninguna tecla lo saca");
        var arrows = fps.GetType().GetField("arrowsBusy", Private);
        float usual = music.volume;
        Do("ShowDevice");
        yield return new WaitForSeconds(1.5f);
        var device = (Component)player.GetType().GetField("device", Private).GetValue(player);
        Assert.IsTrue(device.gameObject.activeInHierarchy);
        Assert.IsTrue((bool)arrows.GetValue(fps), "Las flechas son de la cruceta");
        var bars = (float[])device.GetType().GetField("bars", Private).GetValue(device);
        Assert.That(Mathf.Max(bars) - Mathf.Min(bars), Is.GreaterThan(.05f), "La onda sigue a la canción");

        var first = music.clip;
        for (int i = 0; i < 3; i++)
        {
            Do("Skip", 1);
            Assert.AreEqual(i == 2, music.clip == first, "Tres canciones y vuelta a empezar");
            for (float wait = Time.realtimeSinceStartup + 5; music.timeSamples == 0 && Time.realtimeSinceStartup < wait;) yield return null;
            Assert.IsTrue(music.isPlaying && music.timeSamples > 0, music.clip.name);
        }
        for (int i = 0; i < 12; i++) Do("Turn", -1);
        Assert.AreEqual(0, music.volume);
        for (int i = 0; i < 5; i++) Do("Turn", 1);
        Assert.AreEqual(usual, music.volume, .001f, "A la mitad queda como suena siempre");
        Do("TogglePlay");
        Assert.IsFalse(music.isPlaying);
        Do("TogglePlay");
        Assert.IsTrue(music.isPlaying);
        Do("HideDevice");
        yield return new WaitForSeconds(1);
        Assert.IsFalse(device.gameObject.activeSelf);
        Assert.IsFalse((bool)arrows.GetValue(fps));
    }

    // Del callejón a la azotea obedeciendo sólo lo que dice el cartel de objetivo.
    // Son dos minutos de juego a 60 cuadros: con el Editor cargado pasan de los tres minutos de límite normal.
    [UnityTest, Timeout(420000)]
    public IEnumerator TheObjectiveCardLeadsAllTheWayToTheRoof()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        Time.captureDeltaTime = 1f / 60;
        try
        {
            yield return new WaitForSeconds(1);
            var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
            var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
            Type type = fps.GetType(), job = mission.GetType();
            job.GetField("recordProgress", Private).SetValue(mission, false);
            job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "Ledge"));
            var points = (Transform[])job.GetField("subida", Private).GetValue(mission);
            var index = job.GetField("routeIndex", Private);
            var hint = type.GetMethod("LedgeHintTo");
            string Step() => job.GetProperty("CurrentStep").GetValue(mission).ToString();
            bool Hanging() => (Component)type.GetProperty("Ledge").GetValue(fps);
            type.GetField("canMove").SetValue(fps, true);
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(132.6f, 39.3f, -1851.6f), Quaternion.Euler(0, 180, 0) });
            job.GetField("fallPeak", Private).SetValue(mission, 39f);
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 180f);
            yield return new WaitForSeconds(.5f);
            type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, false, true, Time.deltaTime });
            float begun = Time.time, commit = 0, moved = Time.time;
            int last = -1;
            bool fell = false;
            Vector2 way = default;
            while (Step() == "Ledge" && Time.time < begun + 240)
            {
                int at = (int)index.GetValue(mission);
                if (at != last) { last = at; moved = Time.time; }
                var goal = points[Mathf.Min(at, points.Length - 1)];
                Assert.That(Time.time - moved, Is.LessThan(14), $"Atascado camino a {goal.name} {goal.position}, en {fps.transform.position}");
                if (Hanging())
                {
                    bool jump = false;
                    if (Time.time >= commit)
                    {
                        string say = (string)hint.Invoke(fps, new object[] { goal.position });
                        var turn = new Vector2(say.StartsWith("[D]") ? 1 : say.StartsWith("[A]") ? -1 : 0, say.StartsWith("[W]") ? 1 : 0);
                        jump = say.Contains("ESPACIO");
                        if (turn.x != 0 && turn.x != way.x) commit = Time.time + .35f;
                        way = turn;
                    }
                    // A media subida se suelta: vuelve al último borde guardado, no a la calle.
                    if (!fell && at > 35)
                    {
                        fell = true;
                        float height = fps.transform.position.y;
                        type.GetMethod("ExitClimb", Private).Invoke(fps, new object[] { true });
                        type.GetField("ledgeReleasedAt", Private).SetValue(fps, Time.time + 30);
                        while (!(bool)type.GetProperty("IsOnLedge").GetValue(fps)) yield return null;
                        yield return new WaitForSeconds(.2f);
                        Assert.That(fps.transform.position.y, Is.GreaterThan(height - 8), "La caída no cuesta la subida entera");
                        type.GetField("ledgeReleasedAt", Private).SetValue(fps, -999f);
                        moved = Time.time;
                        continue;
                    }
                    type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1); type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { way, jump, false, false, Time.deltaTime });
                }
                else if (!(bool)type.GetMethod("IsClimbing").Invoke(fps, null) && !(bool)type.GetMethod("IsParkouring").Invoke(fps, null))
                    type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, false, false, Time.deltaTime });
                yield return null;
            }
            Debug.Log($"AZOTEA en {Time.time - begun:0} s, {points.Length} puntos");
            Assert.IsTrue(fell);
            Assert.AreEqual("Roof", Step(), "En la azotea siguen los tres carteles");
            Assert.That(fps.transform.position.y, Is.GreaterThan(159));
        }
        finally { Time.captureDeltaTime = 0; }
    }

    // El auto rojo: un ESPACIO por cualquier lado, o caminando por el capó, y el techo sin tropiezos.
    [UnityTest]
    public IEnumerator RedVanIsEasyToClimbFromEverySide()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        Time.captureDeltaTime = 1f / 60;
        try
        {
            yield return new WaitForSeconds(1);
            var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
            var body = fps.GetComponent<CharacterController>();
            var type = fps.GetType();
            type.GetField("canMove").SetValue(fps, true);
            bool On(string name) => (bool)type.GetMethod(name).Invoke(fps, null);
            void Move(bool jump) => type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, false, jump, Time.deltaTime });
            void Face(float y) { foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, y); }
            foreach (var (side, from, yaw) in new[] { ("este", new Vector3(86.4f, 37, -1839.4f), -90f), ("oeste", new Vector3(79.1f, 37, -1839.4f), 90f), ("capó", new Vector3(82.8f, 37, -1830.6f), 180f) })
            {
                type.GetMethod("TeleportTo").Invoke(fps, new object[] { from, Quaternion.Euler(0, yaw, 0) });
                Face(yaw);
                yield return new WaitForSeconds(.5f);
                fps.enabled = false;
                float begun = Time.time;
                bool pressed = false;
                while (Time.time < begun + 6 && !(body.isGrounded && body.bounds.min.y > 38.8f && !On("IsParkouring")))
                {
                    if (On("IsClimbing")) type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { Vector2.up, false, false, false, Time.deltaTime });
                    else if (!On("IsParkouring"))
                    {
                        bool leap = !pressed && (side != "capó" || fps.transform.position.z < -1831.9f);
                        pressed |= leap;
                        Move(leap);
                    }
                    yield return null;
                }
                fps.enabled = true;
                Debug.Log($"AUTO por {side}: {Time.time - begun:0.00} s, {fps.transform.position}");
                Assert.That(body.bounds.min.y, Is.GreaterThan(38.8f), "Llega al techo por " + side);
                Assert.That(Time.time - begun, Is.LessThan(3.6f), "Sin forcejeo por " + side);
            }
            // De punta a punta por el techo: ni saltitos ni frenazos.
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(82.8f, 40.6f, -1840.6f), Quaternion.identity });
            Face(0);
            yield return new WaitForSeconds(.4f);
            fps.enabled = false;
            float low = 99, high = -99, slowest = 99;
            for (float begun = Time.time; Time.time < begun + .5f;)
            {
                var was = fps.transform.position;
                Move(false);
                yield return null;
                if (Time.time < begun + .25f) continue;
                low = Mathf.Min(low, body.bounds.min.y);
                high = Mathf.Max(high, body.bounds.min.y);
                slowest = Mathf.Min(slowest, (fps.transform.position - was).z / Time.deltaTime);
            }
            fps.enabled = true;
            Debug.Log($"AUTO techo: sube y baja {high - low:0.000} m, velocidad mínima {slowest:0.0}");
            Assert.That(high - low, Is.LessThan(.06f));
            Assert.That(slowest, Is.GreaterThan(3));
        }
        finally { Time.captureDeltaTime = 0; }
    }

    // Los cuatro carteles se pintan sin soltarse, y el cartel de objetivo tiene todas sus letras.
    // Pararse, avanzar pegado al muro, doblar la esquina, volver a colgarse. Y pintar desde cualquier borde sin caer.
    [UnityTest]
    public IEnumerator StandingOnCornicesNeverDropsThePlayer()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 60;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        Type type = fps.GetType(), job = mission.GetType();
        job.GetField("recordProgress", Private).SetValue(mission, false);
        job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "FreePractice"));
        type.GetField("canMove").SetValue(fps, true);
        type.GetProperty("GraffitiAvailable").SetValue(fps, true);
        bool On(string name) => (bool)type.GetProperty(name).GetValue(fps);
        void Step(Vector2 input, bool jump = false, bool drop = false) { type.GetField("resumeInputBlockFrames", Private).SetValue(fps, 1); type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { input, jump, drop, false, Time.deltaTime }); }
        var ledges = Array.ConvertAll(UnityEngine.Object.FindObjectsByType(Gameplay("Cornisa"), FindObjectsSortMode.None), found => (Component)found);
        Component Named(string part) => Array.Find(ledges, ledge => ledge.name.Contains(part));
        IEnumerator Hang(Component ledge, float at)
        {
            type.GetMethod("HangOn").Invoke(fps, new object[] { ledge, at });
            job.GetField("fallPeak", Private).SetValue(mission, fps.transform.position.y);
            yield return new WaitForSeconds(.3f);
        }
        foreach (string prop in new[] { "Tubería", "Rejilla", "Aire", "Ducto", "Agarre", "Baca" })
            foreach (var ledge in ledges)
                if (ledge.name.Contains(prop) && !ledge.name.Contains("Puente")) Assert.IsNull(ledge.transform.Find("Canto amarillo"), "Sin amarillo en " + ledge.name);

        var cornice = Array.Find(ledges, ledge => ledge.name.StartsWith("28 ·"));
        yield return Hang(cornice, 2.6f);
        float hanging = fps.transform.position.y;
        Step(Vector2.zero, true);
        yield return new WaitForSeconds(1.6f);
        Assert.IsTrue(On("IsStandingOnLedge"), "ESPACIO lo para");
        Assert.That(fps.transform.position.y - hanging, Is.InRange(2.5f, 3.2f));
        float from = fps.transform.position.z;
        for (float end = Time.time + 1; Time.time < end;) { Step(Vector2.right); yield return null; }
        Assert.That(Mathf.Abs(fps.transform.position.z - from), Is.InRange(.7f, 1.3f), "Avanza de lado, a paso de hombre");
        // Hasta la punta y más allá: dobla la esquina del edificio o se queda, pero no se cae.
        for (float end = Time.time + 14; Time.time < end && On("IsOnLedge");) { Step(Vector2.right); yield return null; }
        Assert.IsTrue(On("IsStandingOnLedge"), "En la punta no se cae");
        Step(Vector2.zero, false, true);
        yield return new WaitForSeconds(.9f);
        Assert.IsTrue(On("IsOnLedge") && !On("IsStandingOnLedge"), "Con S vuelve a colgarse");

        foreach (string where in new[] { "Tubería", "Rejilla", "Aire acondicionado", "Costado", "Cornisa este", "Ducto" })
        {
            yield return Hang(Named(where), 0);
            type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
            type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(1.8f);
            Assert.IsTrue(On("IsOnLedge") && On("PaintingOnLedge"), "Q no lo suelta de " + where);
            type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(On("IsOnLedge"), "ESC tampoco: " + where);
        }
        float model = ((Animator)type.GetField("animator").GetValue(fps)).transform.localPosition.y;
        for (int i = 0; i < 3; i++) yield return Hang(cornice, 2.6f);
        Assert.That(((Animator)type.GetField("animator").GetValue(fps)).transform.localPosition.y, Is.EqualTo(model).Within(.001f), "Volver a un borde no hunde el cuerpo");
        // Y si se suelta a propósito, en práctica libre también vuelve a su borde.
        type.GetMethod("ExitClimb", Private).Invoke(fps, new object[] { true });
        type.GetField("ledgeReleasedAt", Private).SetValue(fps, Time.time + 30);
        for (float end = Time.time + 6; Time.time < end && !On("IsOnLedge");) yield return null;
        Assert.IsTrue(On("IsOnLedge"), "Vuelve al borde");
    }

    // Trepar por los aires acondicionados, mirando a donde sea, no le mete la cámara en la cabeza.
    [UnityTest]
    public IEnumerator TheCameraKeepsItsDistanceWhileClimbing()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 30;
        ((Behaviour)Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"))).enabled = false;
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        void Put(string name, object value) => type.GetField(name, Private).SetValue(fps, value);
        int frames = 0, close = 0;
        foreach (var found in UnityEngine.Object.FindObjectsByType(Gameplay("Cornisa"), FindObjectsSortMode.None))
        {
            var ledge = (Component)found;
            if (!ledge.name.Contains("· Aire acondicionado")) continue;
            float wall = Quaternion.LookRotation(-ledge.transform.forward).eulerAngles.y;
            foreach (float aside in new[] { 0f, 120f, 180f })
            {
                type.GetMethod("HangOn").Invoke(fps, new object[] { ledge, 0f });
                Put("orbitYaw", wall + aside);
                for (int i = 0; i < 70; i++)
                {
                    // Sin el teclado de verdad, la prueba lleva la vista y la tecla W.
                    Put("resumeInputBlockFrames", 1);
                    Put("lastLookTime", Time.time);
                    type.GetMethod("UpdateCameraOrbit", Private).Invoke(fps, new object[] { Time.deltaTime });
                    if ((bool)type.GetProperty("IsOnLedge").GetValue(fps)) type.GetMethod("StepLedge", Private).Invoke(fps, new object[] { i < 45 ? Vector2.up : Vector2.zero, false, false, false, Time.deltaTime });
                    yield return null;
                    if (i < 12) continue;
                    frames++;
                    if (Vector3.Distance(Camera.main.transform.position, fps.transform.position + Vector3.up * 1.1f) < 1.9f) close++;
                }
            }
        }
        Assert.That(frames, Is.GreaterThan(500));
        Assert.That(close, Is.LessThan(frames * .05f), $"Cámara encima en {close} de {frames} cuadros");
    }

    [UnityTearDown]
    public IEnumerator RealTimeAgain() { Time.captureDeltaTime = 0; yield break; }

    [UnityTest]
    public IEnumerator BillboardsArePaintedWhileHanging()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var painter = Get("Player").GetComponent(Gameplay("GraffitiPainter"));
        Type type = fps.GetType(), job = mission.GetType();
        foreach (string font in new[] { "letraTitulos", "letraContenido" })
        {
            var asset = job.GetField(font, Private).GetValue(mission);
            var has = Array.Find(asset.GetType().GetMethods(), m => m.Name == "HasCharacter" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(char));
            foreach (char letter in "ÁÉÍÓÚÑáéíóúñABCXYZabcxyz0123456789") Assert.IsTrue((bool)has.Invoke(asset, new object[] { letter, false, false }), font + " sin " + letter);
            foreach (char sign in "[]+·%¡!:,.") Assert.IsTrue((bool)has.Invoke(asset, new object[] { sign, true, false }), font + " sin respaldo para " + sign);
        }
        job.GetField("recordProgress", Private).SetValue(mission, false);
        job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "Ledge"));
        type.GetField("canMove").SetValue(fps, true);
        type.GetProperty("GraffitiAvailable").SetValue(fps, true);
        var tagged = (bool[])job.GetField("tagged", Private).GetValue(mission);
        var boards = new System.Collections.Generic.List<(Component ledge, Collider board)>();
        foreach (var ledge in UnityEngine.Object.FindObjectsByType(Gameplay("Cornisa"), FindObjectsSortMode.None))
        {
            var board = (Collider)Gameplay("Cornisa").GetProperty("Board", Private).GetValue(ledge);
            if (board) boards.Add(((Component)ledge, board));
        }
        Assert.AreEqual(4, boards.Count);
        var ui = painter.GetType().GetField("raycastUI").GetValue(painter);
        Time.captureDeltaTime = 1f / 60;
        foreach (var (ledge, board) in boards)
        {
            type.GetMethod("HangOn").Invoke(fps, new object[] { ledge, 0f });
            job.GetField("fallPeak", Private).SetValue(mission, fps.transform.position.y);
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue((bool)type.GetProperty("CanPaintFromLedge").GetValue(fps), ledge.name);
            Assert.IsTrue((bool)type.GetProperty("CanUseBackpack").GetValue(fps), "La mochila se abre colgado de " + ledge.name);
            // La misma Q la escuchan dos componentes: la segunda llamada tampoco puede soltarlo.
            type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
            type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(1.8f);
            Assert.IsTrue((bool)type.GetProperty("IsStandingOnLedge").GetValue(fps), "Pinta de pie en la pasarela");
            Assert.IsTrue((bool)type.GetProperty("PaintingOnLedge").GetValue(fps), ledge.name);
            for (int i = 0; i < 560; i++)
            {
                type.GetMethod("ApplyGraffitiLookDelta").Invoke(fps, new object[] { Mathf.Sin(i * .12f) * 3.4f, Mathf.Cos(i * .05f) * 1.2f });
                yield return null;
                if (i == 20) Assert.AreEqual(board, ((RaycastHit)ui.GetType().GetMethod("GetHit").Invoke(ui, null)).collider, "La lata apunta al cartel");
                painter.GetType().GetMethod("StartPainting", Private).Invoke(painter, null);
                painter.GetType().GetMethod("StopPainting", Private).Invoke(painter, null);
            }
            var bag = type.GetProperty("Backpack").GetValue(fps);
            var brush = painter.GetType().GetProperty("ContactPainter").GetValue(painter);
            foreach (string tool in new[] { "Rodillo", "Plumon", "Aerosol" })
            {
                bag.GetType().GetMethod("Equip", Private).Invoke(bag, new object[] { Enum.Parse(Gameplay("BackpackItem"), tool), true });
                yield return null;
                yield return null;
                if (tool == "Aerosol") continue;
                var hit = ui.GetType().GetMethod("GetHit").Invoke(ui, null);
                Assert.AreEqual(board, ((RaycastHit)hit).collider, tool + " apunta al cartel");
                Assert.IsTrue((bool)brush.GetType().GetMethod("ApplyStroke", Private).Invoke(brush, new[] { hit }), tool + " pinta " + ledge.name);
            }
            yield return null;
            Assert.IsTrue((bool)type.GetProperty("IsOnLedge").GetValue(fps), "Pintar no lo suelta");
            type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue((bool)type.GetProperty("IsOnLedge").GetValue(fps), "Al guardar la lata sigue colgado");
        }
        Time.captureDeltaTime = 0;
        for (int i = tagged.Length - 4; i < tagged.Length; i++) Assert.IsTrue(tagged[i], "Cartel " + i);
    }

    // La azotea completa: escala, pasarela y pintura de cada cartel, en orden, y la película que cierra el tutorial.
    [UnityTest]
    public IEnumerator RoofBoardsInOrderEndTheTutorial()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 60;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var painter = fps.GetComponent(Gameplay("GraffitiPainter"));
        var body = fps.GetComponent<CharacterController>();
        Type type = fps.GetType(), job = mission.GetType();
        var ui = painter.GetType().GetField("raycastUI").GetValue(painter);
        job.GetField("recordProgress", Private).SetValue(mission, false);
        type.GetField("canMove").SetValue(fps, true);
        type.GetProperty("GraffitiAvailable").SetValue(fps, true);
        var boards = (Collider[])job.GetField("cartelesAzotea", Private).GetValue(mission);
        var ladders = (Transform[])job.GetField("escalasAzotea", Private).GetValue(mission);
        var index = job.GetField("routeIndex", Private);
        string Step() => job.GetProperty("CurrentStep").GetValue(mission).ToString();
        bool Now(string name) => (bool)type.GetMethod(name).Invoke(fps, null);
        void Put(Vector3 at, float yaw)
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { at, Quaternion.Euler(0, yaw, 0) });
            foreach (string turn in new[] { "orbitYaw", "cameraYaw" }) type.GetField(turn, Private).SetValue(fps, yaw);
            // La mira no arrastra la inclinación de la pieza anterior.
            type.GetField("pitch", Private).SetValue(fps, 0f);
            job.GetField("fallPeak", Private).SetValue(mission, at.y);
        }
        IEnumerator Climb(int i)
        {
            Put(ladders[i].position - ladders[i].forward * 1.6f + Vector3.up * 1.7f, ladders[i].eulerAngles.y);
            yield return new WaitForSeconds(.5f);
            bool jump = true;
            fps.enabled = false;
            for (float end = Time.time + 8; Time.time < end && body.bounds.min.y < boards[i].bounds.min.y - .6f;)
            {
                if (Now("IsClimbing")) type.GetMethod("StepClimbing", Private).Invoke(fps, new object[] { Vector2.up, false, Time.deltaTime });
                else if (!Now("IsParkouring")) type.GetMethod("StepMovement", Private).Invoke(fps, new object[] { Vector2.up, false, jump && Time.frameCount % 20 == 0, Time.deltaTime });
                yield return null;
            }
            fps.enabled = true;
            yield return new WaitForSeconds(1);
            Assert.That(body.bounds.min.y, Is.EqualTo(boards[i].bounds.min.y - .36f).Within(.25f), "La escala llega a la pasarela " + i);
        }
        IEnumerator Paint(int i)
        {
            var out1 = boards[i].transform.forward;
            float yaw = Quaternion.LookRotation(-out1).eulerAngles.y;
            // Con la pasarela ancha hay sitio para retroceder dos metros y medio del panel.
            Put(boards[i].transform.position + out1 * 2.5f - Vector3.up * 1.1f, yaw);
            yield return new WaitForSeconds(.5f);
            Assert.That(body.bounds.min.y, Is.EqualTo(boards[i].bounds.min.y - .36f).Within(.25f), "De pie en la pasarela");
            type.GetMethod("EnterGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(1.5f);
            for (int k = 0; k < 560; k++)
            {
                type.GetMethod("ApplyGraffitiLookDelta").Invoke(fps, new object[] { Mathf.Sin(k * .12f) * 2.4f, Mathf.Cos(k * .07f) * 1.1f });
                yield return null;
                if (k == 20) Assert.AreEqual(boards[i], ((RaycastHit)ui.GetType().GetMethod("GetHit").Invoke(ui, null)).collider, "La lata apunta al cartel");
                painter.GetType().GetMethod("StartPainting", Private).Invoke(painter, null);
                painter.GetType().GetMethod("StopPainting", Private).Invoke(painter, null);
            }
        }

        Assert.AreEqual(3, boards.Length);
        // Entrando a la azotea de cara al fondo: derecha, izquierda y el segundo de la derecha.
        Assert.That(boards[0].transform.position.z, Is.GreaterThan(-1870));
        Assert.That(boards[1].transform.position.z, Is.LessThan(-1880));
        Assert.That(boards[2].transform.position.z, Is.GreaterThan(-1870));
        Assert.That(boards[2].transform.position.x, Is.LessThan(boards[0].transform.position.x - 20));
        Put(new Vector3(136, 160.6f, -1873), 270);
        job.GetMethod("ReachRoof", Private).Invoke(mission, null);
        yield return new WaitForSeconds(.5f);
        Assert.AreEqual("Roof", Step());

        // Fuera de orden no cuenta.
        yield return Paint(1);
        type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
        yield return new WaitForSeconds(.3f);
        Assert.AreEqual(0, (int)index.GetValue(mission), "Primero va el de la derecha");

        // Tirarse a la calle devuelve a la azotea.
        Put(new Vector3(145, 150, -1873), 90);
        for (float end = Time.time + 6; Time.time < end && fps.transform.position.y < 158;) yield return null;
        Assert.That(fps.transform.position.y, Is.GreaterThan(158), "Caerse no cuesta la subida");

        var sequence = job.GetField("sequence", Private).GetValue(mission);
        var film = sequence.GetType();
        bool Playing() => (bool)film.GetProperty("Playing").GetValue(sequence);
        for (int i = 0; i < 3; i++)
        {
            Assert.AreEqual(i, (int)index.GetValue(mission));
            yield return Climb(i);
            yield return Paint(i);
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(Playing());
            Assert.AreEqual(i, (int)index.GetValue(mission), "El cartel se entrega al guardar la lata");
            type.GetMethod("ExitGraffitiMode").Invoke(fps, null);
            yield return new WaitForSeconds(.2f);
        }
        Assert.IsTrue(Playing(), "Con el tercero empieza la película");
        var stage = Get("Invitación en la azotea").transform;
        foreach (string who in new[] { "Maikol", "Feña", "Toño" }) Assert.IsNotNull(stage.Find(who), who);
        var clock = film.GetField("time", Private);
        clock.SetValue(sequence, 26f);
        yield return new WaitForSeconds(.2f);
        Assert.IsFalse(stage.Find("Feña").gameObject.activeSelf, "Se queda solo en el borde");
        Transform hips = Array.Find(stage.Find("Maikol").GetComponentsInChildren<Transform>(), bone => bone.name.EndsWith(":Hips"));
        var seat = Get("Final · Asiento").transform;
        Assert.That(hips.position.y - seat.position.y, Is.InRange(.1f, .26f), "Sentado sobre el borde de ladrillo");
        foreach (string foot in new[] { ":LeftFoot", ":RightFoot", ":LeftLeg", ":RightLeg" })
        {
            var joint = Array.Find(stage.Find("Maikol").GetComponentsInChildren<Transform>(), bone => bone.name.EndsWith(foot));
            Assert.IsTrue(Physics.Raycast(joint.position + Vector3.up * .3f, Vector3.down, out var brick, 1.6f, 1 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore), "Con ladrillo debajo: " + foot);
            Assert.That(brick.point.y, Is.EqualTo(seat.position.y).Within(.1f), foot);
        }
        clock.SetValue(sequence, 28.7f);
        yield return new WaitForSeconds(.6f);
        clock.SetValue(sequence, 34f);
        yield return new WaitForSeconds(.1f);
        Assert.That(Camera.main.transform.position.x, Is.LessThan(-60), "En cinco segundos ya cruzó el Mapocho");
        clock.SetValue(sequence, 41.6f);
        yield return new WaitForSeconds(.2f);
        int marks = Get("Final · Orbes").transform.childCount, drawn = 0;
        foreach (var line in Get("Rastro de la ciudad").GetComponentsInChildren<MeshRenderer>()) if (line.name == "Trazo" && line.enabled) drawn++;
        Assert.That(marks, Is.GreaterThan(40));
        Assert.AreEqual(marks, drawn, "Todas las marcas llegan antes del fundido");
        // Sobre la ciudad marcada cae la frase en Neutro y, abajo, se pinta el logo del menú.
        Assert.IsNull(Get("Deja tu huella"));
        clock.SetValue(sequence, 45.7f);
        yield return new WaitForSeconds(3.2f);
        float Veil() => ((UnityEngine.UI.Image)film.GetField("shutter", Private).GetValue(sequence)).color.a;
        Assert.That(Veil(), Is.InRange(.5f, .95f), "La ciudad se oscurece pero no se va");
        Assert.IsNotNull(Get("Rastro de la ciudad"), "Las marcas quedan de fondo");
        var card = Get("Deja tu huella").transform;
        var logo = card.Find("Logo").GetComponent<RawImage>();
        Assert.IsTrue(logo.material.shader.isSupported);
        Assert.That(logo.rectTransform.sizeDelta.x, Is.GreaterThan(1500), "El logo grande");
        foreach (string word in new[] { "DEJA TU", "HUELLA" })
        {
            var line = (RectTransform)card.Find(word);
            var face = line.Find("Cara").GetComponent("TextMeshProUGUI");
            object Read(string name) => face.GetType().GetProperty(name).GetValue(face);
            Assert.That(((UnityEngine.Object)Read("font")).name, Does.StartWith("Neutro"));
            Assert.AreEqual(word, Read("text"));
            var inks = ((Mesh)Read("mesh")).colors32;
            Assert.That(inks.Length, Is.GreaterThan(0));
            Assert.AreEqual(255, inks[0].a, "La primera letra está puesta");
            Assert.That(line.anchoredPosition.y, Is.GreaterThan(logo.rectTransform.anchoredPosition.y + 250), "La frase va arriba del logo");
        }
        yield return new WaitForSeconds(3);
        var print = (RenderTexture)logo.texture;
        var copy = new Texture2D(print.width, print.height, TextureFormat.RGBA32, false);
        RenderTexture.active = print;
        copy.ReadPixels(new Rect(0, 0, print.width, print.height), 0, 0);
        RenderTexture.active = null;
        int lit = 0;
        foreach (var pixel in copy.GetPixels32()) if (pixel.r + pixel.g + pixel.b > 90) lit++;
        Assert.That(lit / (float)(print.width * print.height), Is.GreaterThan(.1f), "El logo se pintó");
        Assert.AreEqual(0, copy.GetPixel(2, 2).a, "Alrededor del logo se ve la ciudad");
        clock.SetValue(sequence, 55.7f);
        for (float end = Time.time + 2; Time.time < end && !(bool)job.GetProperty("Finished").GetValue(mission);) yield return null;
        Assert.IsTrue((bool)job.GetProperty("Finished").GetValue(mission), "Termina en negro");
        Assert.That(((UnityEngine.UI.Image)film.GetField("shutter", Private).GetValue(sequence)).color, Is.EqualTo(Color.black));
        yield return null;
        Assert.IsNull(Get("Rastro de la ciudad"), "Los orbes se limpian");
        Assert.IsNull(Get("Deja tu huella"));
        for (float end = Time.realtimeSinceStartup + 20; Time.realtimeSinceStartup < end && SceneManager.GetActiveScene().name != "MainMenu_FlowState";) yield return null;
        Assert.AreEqual("MainMenu_FlowState", SceneManager.GetActiveScene().name, "Del negro se vuelve al menú");
    }

    // Caer al callejón es que te vean: quieto te agarran, corriendo se llega, y trepado al basurero ya no te alcanzan.
    [UnityTest]
    public IEnumerator TheAgentsChaseHimToTheLedges()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var body = fps.GetComponent<CharacterController>();
        var job = mission.GetType();
        T Field<T>(string name) => (T)job.GetField(name, Private).GetValue(mission);
        string Phase() => job.GetProperty("CurrentStep").GetValue(mission).ToString();
        job.GetField("recordProgress", Private).SetValue(mission, false);
        fps.GetType().GetField("canMove").SetValue(fps, true);
        job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "Alley"));
        var alley = Field<Transform[]>("callejon");
        fps.GetType().GetMethod("TryTeleportToGround", new[] { typeof(Transform) }).Invoke(fps, new object[] { alley[1] });
        var film = Field<object>("sequence");
        bool Filming() => (bool)film.GetType().GetProperty("Playing").GetValue(film);
        for (float end = Time.time + 2; !Filming() && Time.time < end;) yield return null;
        Assert.IsTrue(Filming(), "Al pisar el callejón empieza la película");
        while (Filming()) yield return null;

        var guards = Field<IList>("guards");
        Assert.AreEqual(2, guards.Count);
        Vector3 Agent(object agent) => ((Transform)agent.GetType().GetField("Root").GetValue(agent)).position;
        float Caught() => Field<float>("caughtAt");
        Assert.AreEqual("Alley", Phase());
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        foreach (var agent in guards) Assert.That(body.transform.position.x - Agent(agent).x, Is.InRange(5f, 15f), "Vienen detrás, no encima");

        for (float end = Time.time + 12; float.IsNegativeInfinity(Caught()) && Time.time < end;) yield return null;
        float first = Caught();
        Assert.IsFalse(float.IsNegativeInfinity(first), "Quieto lo agarran");
        Assert.That(Vector3.ProjectOnPlane(body.transform.position - alley[1].position, Vector3.up).magnitude, Is.LessThan(1.5f));
        foreach (var agent in guards) Assert.That(Vector3.Distance(Agent(agent), body.transform.position), Is.GreaterThan(12), "Con ventaja para volver a correr");

        yield return new WaitForSeconds(2);
        yield return Run(fps, body, alley[2].position, 7);
        yield return null;
        yield return null;
        Assert.AreEqual("Ledge", Phase());
        yield return Run(fps, body, Field<Transform[]>("subida")[0].position, 7);
        Assert.That(body.bounds.min.y, Is.GreaterThan(alley[2].position.y + 1.2f), "Sobre el basurero");
        yield return new WaitForSeconds(5);
        Assert.AreEqual(first, Caught(), "Corriendo no lo agarran, y arriba del basurero tampoco");
        foreach (var agent in guards)
        {
            Assert.That(Agent(agent).y, Is.EqualTo(alley[2].position.y).Within(.5f), "Se quedan abajo");
            Assert.That(Vector3.ProjectOnPlane(Agent(agent) - body.transform.position, Vector3.up).magnitude, Is.LessThan(9), "Esperándolo al pie");
        }
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { alley[2].position + Vector3.up * 40, Quaternion.identity });
        yield return null;
        yield return null;
        Assert.AreEqual(0, guards.Count, "De ahí para arriba se rinden");
    }

    // Con una escena que no trae cornisas la misión termina igual.
    [UnityTest]
    public IEnumerator MissingLedgesDoNotBreakTheMission()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(.5f);
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        var job = mission.GetType();
        job.GetField("recordProgress", Private).SetValue(mission, false);
        job.GetField("subida", Private).SetValue(mission, Array.Empty<Transform>());
        job.GetField("<CurrentStep>k__BackingField", Private).SetValue(mission, Enum.Parse(job.GetNestedType("Step"), "Alley"));
        job.GetField("routeIndex", Private).SetValue(mission, 2);
        var alley = (Transform[])job.GetField("callejon", Private).GetValue(mission);
        fps.GetType().GetMethod("TryTeleportToGround", new[] { typeof(Transform) }).Invoke(fps, new object[] { alley[2] });
        yield return new WaitForSeconds(.6f);
        Assert.AreEqual("FreePractice", job.GetProperty("CurrentStep").GetValue(mission).ToString());
    }

    // Pies y velocidad: se mide el juego, no los ajustes.
    [UnityTest]
    public IEnumerator FeetKeepUpWithTheBody()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var player = fps.transform;
        type.GetField("canMove").SetValue(fps, true);
        var bones = ((Animator)type.GetField("animator").GetValue(fps)).GetComponentsInChildren<Transform>();
        Transform left = Array.Find(bones, b => b.name.EndsWith(":LeftToeBase")), right = Array.Find(bones, b => b.name.EndsWith(":RightToeBase"));
        var stride = type.GetField("velocidadDeLosClips", Private);
        var measured = stride.GetValue(fps);
        var step = type.GetMethod("StepMovement", Private);
        var pose = type.GetMethod("UpdateAnimator", Private);
        // Fracción de la velocidad del cuerpo con que se mueve el pie apoyado: cero es un pie quieto.
        IEnumerator Slip(bool sprint, Action<float> done)
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168, 36.7f, -1700), Quaternion.identity });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 0f);
            yield return null;
            fps.enabled = false;
            var samples = new System.Collections.Generic.List<(float height, float slip)>();
            Vector3 l = default, r = default;
            float begun = Time.time;
            while (Time.time < begun + 2.6f)
            {
                // La pose ya evaluada del cuadro anterior, con el tiempo de ese mismo cuadro.
                bool low = left.position.y < right.position.y;
                float speed = ((Vector3)type.GetField("currentPlanarVelocity", Private).GetValue(fps)).magnitude;
                if (Time.time > begun + 1.1f && speed > 1 && Time.deltaTime > 0)
                    samples.Add(((low ? left : right).position.y, (low ? left.position - l : right.position - r).z / Time.deltaTime / speed));
                l = left.position; r = right.position;
                step.Invoke(fps, new object[] { Vector2.up, sprint, false, Time.deltaTime });
                pose.Invoke(fps, null);
                yield return null;
            }
            fps.enabled = true;
            // Sólo el pie de verdad apoyado: corriendo hay momentos con los dos en el aire.
            samples.Sort((a, b) => a.height.CompareTo(b.height));
            var planted = samples.GetRange(0, samples.Count / 3);
            planted.Sort((a, b) => a.slip.CompareTo(b.slip));
            done(planted[planted.Count / 2].slip);
        }
        foreach (bool sprint in new[] { false, true })
        {
            float now = 0, before = 0;
            stride.SetValue(fps, Vector2.zero);
            yield return Slip(sprint, value => before = value);
            stride.SetValue(fps, measured);
            yield return Slip(sprint, value => now = value);
            Debug.Log($"PATINAZO {(sprint ? "corriendo" : "caminando")}: antes {before:P0}, ahora {now:P0}");
            Assert.That(Mathf.Abs(now), Is.LessThan(Mathf.Max(.12f, Mathf.Abs(before) * .75f)), "El pie apoyado se queda en su sitio");
        }
    }

    // Las poses por código: la cadera pasa por encima de la valla, y ningún cambio de acción da un tirón.
    [UnityTest]
    public IEnumerator TheBodyClearsTheHurdleWithoutSnapping()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 60;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var player = fps.transform;
        type.GetField("canMove").SetValue(fps, true);
        var bones = ((Animator)type.GetField("animator").GetValue(fps)).GetComponentsInChildren<Transform>();
        Transform Bone(string id) => Array.Find(bones, b => b.name.EndsWith(":" + id));
        Transform hips = Bone("Hips"), chest = Bone("Spine2"), left = Bone("LeftHand"), right = Bone("RightHand");
        Transform[] toes = { Bone("LeftToeBase"), Bone("RightToeBase") };
        var step = type.GetMethod("StepMovement", Private);
        var skip = type.GetField("resumeInputBlockFrames", Private);
        var start = new Vector3(168, 36.7f, -1700);
        float ground = start.y - 1.5f;
        // De lejos y ya pegado al obstáculo.
        foreach (var (height, reach) in new[] { (.85f, 2.1f), (1.1f, 2.1f), (1.1f, 1.4f) })
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { start, Quaternion.identity });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 0f);
            var hurdle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hurdle.layer = 8;
            hurdle.transform.position = new Vector3(start.x, ground + height * .5f, start.z + 12);
            hurdle.transform.localScale = new Vector3(5, height, .6f);
            Physics.SyncTransforms();
            float lowest = 99, palm = 99, other = 99, worst = 0, inside = 0;
            var last = Quaternion.identity;
            bool vaulted = false;
            for (float end = Time.time + 4; Time.time < end && player.position.z < start.z + 17;)
            {
                // El controlador sigue vivo, con su cuerpo; sólo se le da la entrada desde aquí.
                skip.SetValue(fps, 1);
                bool busy = (bool)type.GetMethod("IsParkouring").Invoke(fps, null);
                vaulted |= busy;
                if (busy && Mathf.Abs(hips.position.z - hurdle.transform.position.z) < .3f) lowest = Mathf.Min(lowest, hips.position.y - ground - height);
                if (busy) palm = Mathf.Min(palm, Vector3.Distance(left.position, new Vector3(left.position.x, ground + height + .12f, hurdle.transform.position.z)));
                if (busy) other = Mathf.Min(other, Vector3.Distance(right.position, new Vector3(right.position.x, ground + height + .12f, hurdle.transform.position.z)));
                foreach (var toe in toes)
                    if (busy && Mathf.Abs(toe.position.z - hurdle.transform.position.z) < .25f) inside = Mathf.Max(inside, ground + height - toe.position.y);
                var torso = Quaternion.Inverse(player.rotation) * chest.rotation;
                if (vaulted) worst = Mathf.Max(worst, Quaternion.Angle(torso, last));
                last = torso;
                if (!busy) step.Invoke(fps, new object[] { Vector2.up, true, hurdle.transform.position.z - player.position.z < reach && !vaulted, Time.deltaTime });
                type.GetMethod("UpdateAnimator", Private).Invoke(fps, null);
                yield return null;
            }
            Debug.Log($"VALLA {height}: cadera {lowest:0.00} m sobre el canto, palmas a {palm:0.00} y {other:0.00} m, pie {inside:0.00} m adentro, torso {worst:0} grados por cuadro");
            Assert.IsTrue(vaulted);
            Assert.That(lowest, Is.InRange(.2f, 1.2f), "La cadera pasa por encima del canto");
            Assert.That(palm, Is.LessThan(.2f), "La mano se apoya en el canto");
            Assert.That(other, Is.LessThan(.2f), "Y la otra también");
            Assert.That(inside, Is.LessThan(.05f), "Ningún pie atraviesa el obstáculo");
            Assert.That(worst, Is.LessThan(30), "Sin tirones");
            UnityEngine.Object.Destroy(hurdle);
            yield return null;
        }
    }

    // Los brazos saltan con el cuerpo: parado, los dos suben por sobre la cabeza y bajan; corriendo, se cruzan en el aire.
    [UnityTest]
    public IEnumerator TheArmsSwingThroughTheJump()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 60;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var player = fps.transform;
        type.GetField("canMove").SetValue(fps, true);
        var bones = ((Animator)type.GetField("animator").GetValue(fps)).GetComponentsInChildren<Transform>();
        Transform Bone(string id) => Array.Find(bones, b => b.name.EndsWith(":" + id));
        Transform left = Bone("LeftHand"), right = Bone("RightHand"), neck = Bone("Neck");
        Transform leftArm = Bone("LeftArm"), rightArm = Bone("RightArm"), leftElbow = Bone("LeftForeArm"), rightElbow = Bone("RightForeArm");
        var step = type.GetMethod("StepMovement", Private);
        var skip = type.GetField("resumeInputBlockFrames", Private);
        var grounded = type.GetField("stableGrounded", Private);
        foreach (bool run in new[] { false, true })
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168, 36.7f, -1700), Quaternion.identity });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 0f);
            float elbows = -9, open = 0, top = -9, after = 9, ahead = -9, behind = 9;
            bool flying = false;
            for (int frame = 0, jump = run ? 70 : 30; frame < jump + 90; frame++)
            {
                skip.SetValue(fps, 1);
                step.Invoke(fps, new object[] { run ? Vector2.up : Vector2.zero, run, frame == jump, Time.deltaTime });
                type.GetMethod("UpdateAnimator", Private).Invoke(fps, null);
                yield return null;
                bool air = !(bool)grounded.GetValue(fps);
                if (frame > jump + 2 && flying && !air) break;
                flying |= frame > jump && air;
                if (!flying) continue;
                // La mano más baja de las dos: tienen que subir ambas.
                float low = Mathf.Min(left.position.y, right.position.y) - neck.position.y, lead = left.position.z - right.position.z;
                if (low > top) { top = low; after = low; }
                after = Mathf.Min(after, low);
                ahead = Mathf.Max(ahead, lead);
                // El brazo entero, no el antebrazo: el codo llega a la altura del hombro.
                elbows = Mathf.Max(elbows, Mathf.Min(leftElbow.position.y - leftArm.position.y, rightElbow.position.y - rightArm.position.y));
                open = Mathf.Max(open, right.position.x - left.position.x);
                behind = Mathf.Min(behind, lead);
            }
            Debug.Log($"SALTO {(run ? "en carrera" : "parado")}: manos hasta {top:0.00} m sobre el cuello y luego {after:0.00}; izquierda por delante {ahead:0.00}, por detrás {behind:0.00}; codos {elbows:0.00} m sobre el hombro, abiertos {open:0.00} m");
            Assert.IsTrue(flying);
            Assert.That(open, Is.GreaterThan(1.5f), "Los brazos se abren en el aire");
            if (run) Assert.That(Mathf.Min(ahead, -behind), Is.GreaterThan(.15f), "Los brazos se cruzan en el aire");
            else
            {
                Assert.That(top, Is.GreaterThan(.1f), "Los dos brazos suben con el impulso");
                Assert.That(elbows, Is.GreaterThan(0), "El impulso sale del hombro");
                Assert.That(top - after, Is.GreaterThan(.6f), "Y bajan a buscar el equilibrio");
            }
        }
    }

    // Con los pies en el suelo nunca se ve el clip viejo del salto: ni pendiente de antes, ni a medias porque la caída llegó antes de tiempo.
    [UnityTest]
    public IEnumerator LandingNeverReplaysTheOldJump()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        Time.captureDeltaTime = 1f / 60;
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        type.GetField("canMove").SetValue(fps, true);
        var animator = (Animator)type.GetField("animator").GetValue(fps);
        var step = type.GetMethod("StepMovement", Private);
        var skip = type.GetField("resumeInputBlockFrames", Private);
        var grounded = type.GetField("stableGrounded", Private);
        var rising = type.GetField("verticalVelocity", Private);
        var body = fps.GetComponent<CharacterController>();
        string report = "";
        foreach (var (what, run, height, jumpsWanted) in new[] { ("dos seguidos", true, 0f, 2), ("techo bajo", false, 2.1f, 1), ("sobre un cajón", false, .7f, 1), ("sobre un cajón andando", true, .5f, 1) })
        {
            type.GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(168, 36.7f, -1700), Quaternion.identity });
            foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 0f);
            GameObject block = null;
            float floor = 0;
            int jumps = 0, standing = 0, stale = 0;
            for (int frame = 0, after = 0; frame < 260 && after < 70; frame++)
            {
                bool ground = (bool)grounded.GetValue(fps);
                if (!ground && standing > 20) { jumps++; floor = body.bounds.min.y; }
                standing = ground ? standing + 1 : 0;
                // El techo ya está cuando salta; el cajón aparece bajo los pies cuando viene cayendo.
                if (height > 0 && !block && (height > 2 ? standing == 25 : jumps == 1 && (float)rising.GetValue(fps) < 0 && body.bounds.min.y > floor + height + .02f))
                {
                    block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    block.layer = 8;
                    block.transform.localScale = new Vector3(4, .3f, 40);
                    block.transform.position = new Vector3(body.bounds.center.x, height > 2 ? body.bounds.min.y + height + .15f : floor + height - .15f, body.bounds.center.z);
                    Physics.SyncTransforms();
                }
                bool jump = jumps < jumpsWanted && standing > 29;
                skip.SetValue(fps, 1);
                step.Invoke(fps, new object[] { run ? Vector2.up : Vector2.zero, run, jump, Time.deltaTime });
                type.GetMethod("UpdateAnimator", Private).Invoke(fps, null);
                yield return null;
                if (jumps == jumpsWanted && ground) after++;
                // Un mezclado corto al tocar el suelo se perdona; que siga o que empiece de nuevo, no.
                if (standing > 10 && !jump && (animator.GetCurrentAnimatorStateInfo(0).IsName("Jump") || animator.GetNextAnimatorStateInfo(0).IsName("Jump"))) stale++;
            }
            UnityEngine.Object.Destroy(block);
            Assert.AreEqual(jumpsWanted, jumps, what);
            Assert.AreEqual(height > 0, block != null, what);
            report += $"{what}: {stale}. ";
            Debug.Log("SALTO VIEJO EN EL SUELO " + report);
        }
        Time.captureDeltaTime = 0;
        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(report, ": [1-9]"), report);
    }

    // Trepando, el rastro va de agarre en agarre por fuera del edificio.
    [UnityTest]
    public IEnumerator TheTrailFollowsTheClimbOutsideTheWalls()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var climb = Gameplay("RastroRuta").GetMethod("Climb");
        var grips = (Transform[])mission.GetType().GetField("subida", Private).GetValue(mission);
        var line = new System.Collections.Generic.List<Vector3>();
        int inside = 0, all = 0;
        for (int i = 2; i < grips.Length; i++)
        {
            Assert.IsTrue((bool)climb.Invoke(null, new object[] { grips[i - 1].position, grips, i, grips.Length - 1, 14f, line }));
            float near = 99;
            foreach (var point in line)
            {
                near = Mathf.Min(near, Vector3.Distance(point, grips[i].position));
                all++;
                if (Physics.CheckSphere(point, .05f, 1 | 1 << 3, QueryTriggerInteraction.Ignore)) inside++;
            }
            Assert.That(near, Is.LessThan(1.2f), "Pasa por " + grips[i].name);
            float ahead = Vector3.Distance(line[line.Count - 1], grips[i - 1].position);
            if (i < grips.Length - 6) Assert.That(ahead, Is.GreaterThan(3), "Muestra más que el agarre siguiente");
        }
        Debug.Log($"RASTRO TREPANDO: {inside} de {all} puntos tapados");
        Assert.That(inside, Is.LessThan(all * .06f), "Por fuera de los muros");
    }

    [UnityTest]
    public IEnumerator VaultsAndWallsKeepTheFlow()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return new WaitForSeconds(1);
        var fps = (Behaviour)Get("Player").GetComponent(Gameplay("FPSController"));
        var type = fps.GetType();
        var player = fps.transform;
        type.GetField("canMove").SetValue(fps, true);
        var velocity = type.GetField("currentPlanarVelocity", Private);
        var step = type.GetMethod("StepMovement", Private);
        var start = new Vector3(168, 36.7f, -1700);
        void Place() { type.GetMethod("TeleportTo").Invoke(fps, new object[] { start, Quaternion.identity }); foreach (string yaw in new[] { "orbitYaw", "cameraYaw" }) type.GetField(yaw, Private).SetValue(fps, 0f); }
        GameObject Block(Vector3 centre, Vector3 size) { var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.layer = 8; box.transform.position = centre; box.transform.localScale = size; return box; }
        Place();
        yield return null;
        float ground = start.y - 1.5f;
        var hurdle = Block(new Vector3(start.x, ground + .35f, start.z + 12), new Vector3(5, .8f, .5f));
        Physics.SyncTransforms();
        fps.enabled = false;
        bool vaulted = false;
        for (float end = Time.time + 4; Time.time < end;)
        {
            bool busy = (bool)type.GetMethod("IsParkouring").Invoke(fps, null);
            vaulted |= busy;
            if (vaulted && !busy) break;
            bool near = hurdle.transform.position.z - player.position.z < 1.9f;
            if (!busy) step.Invoke(fps, new object[] { Vector2.up, true, near, Time.deltaTime });
            yield return null;
        }
        Assert.IsTrue(vaulted, "Salta la valla");
        Assert.That(player.position.z, Is.GreaterThan(hurdle.transform.position.z), "Queda al otro lado");
        float after = ((Vector3)velocity.GetValue(fps)).magnitude;
        Debug.Log($"IMPULSO tras la valla {after:0.0} m/s");
        Assert.That(after, Is.GreaterThan(5), "Sale corriendo, no parado");
        UnityEngine.Object.Destroy(hurdle);

        // Empujar una pared de lado: se resbala por ella y no se acumula velocidad contra el muro.
        Place();
        yield return null;
        var wall = Block(new Vector3(start.x, ground + 3, start.z + 6), new Vector3(8, 6, .5f));
        wall.layer = 0;
        Physics.SyncTransforms();
        for (float end = Time.time + 1.6f; Time.time < end;) { step.Invoke(fps, new object[] { Vector2.up, true, false, Time.deltaTime }); yield return null; }
        Assert.That(((Vector3)velocity.GetValue(fps)).z, Is.LessThan(1.5f), "Contra el muro no guarda carrera");
        fps.enabled = true;
    }

    [UnityTest]
    public IEnumerator StayingInSightOfTheWorkersSendsYouBackToTheGate()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        object Read(string name) => mission.GetType().GetField(name, Private).GetValue(mission);
        foreach (var stop in (Array)Read("interior"))
            Assert.That(((string)stop.GetType().GetField("instruction").GetValue(stop)).Length, Is.InRange(1, 20), "El cartel se lee de reojo");
        var gate = ((Transform[])Read("approach"))[^1];
        fps.GetType().GetField("canMove").SetValue(fps, true);
        mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(mission.GetType().GetNestedType("Step"), "Stealth") });
        mission.GetType().GetField("recovery", Private).SetValue(mission, gate);
        var player = Get("Player").transform;
        // Desde la vereda no te ven, aunque tengan al jugador justo al otro lado del portón.
        var worker = (Component)((Array)Read("workers")).GetValue(0);
        var post = worker.transform.position;
        var alerted = worker.GetType().GetProperty("IsAlerted");
        IEnumerator Face(float z, bool expected, string why)
        {
            worker.transform.SetPositionAndRotation(new Vector3(216.5f, 35, -1722), Quaternion.Euler(0, 180, 0));
            fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(216.5f, 36.7f, z), Quaternion.identity });
            mission.GetType().GetField("fallPeak", Private).SetValue(mission, 36.7f);
            yield return null;
            worker.GetType().GetMethod("CheckAwareness", Private).Invoke(worker, new object[] { Time.time });
            Assert.AreEqual(expected, (bool)alerted.GetValue(worker), why);
        }
        yield return Face(-1728f, false, "En la vereda no hay sigilo");
        yield return Face(-1725f, true, "Pasado el portón, sí");
        yield return Face(-1728f, false, "Al salir te olvidan");
        worker.transform.position = post;
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(222, 36.7f, -1722.8f), Quaternion.identity });
        mission.GetType().GetField("fallPeak", Private).SetValue(mission, 36.7f);
        float started = Time.time;
        while (player.position.z > gate.position.z + 2 && Time.time < started + 25) yield return null;
        Assert.That(Vector3.ProjectOnPlane(player.position - gate.position, Vector3.up).magnitude, Is.LessThan(2.5f), "Quien se queda a la vista vuelve al portón");
        Assert.That(Time.time - started, Is.GreaterThan(2.4f), "Una mirada suelta se perdona");
        Assert.That((float)Read("sneakGrace"), Is.GreaterThan(1));
    }

    // Los obreros caminan sin ruido, pero cada paso sigue alimentando la escucha y dejando su huella de pintura.
    [UnityTest]
    public IEnumerator TheWorkersStepInSilenceAndTheirStepsStillFeedTheStealth()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var mission = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        fps.GetType().GetField("canMove").SetValue(fps, true);
        mission.GetType().GetMethod("ChangeStep", Private).Invoke(mission, new[] { Enum.Parse(mission.GetType().GetNestedType("Step"), "Stealth") });
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { new Vector3(222, 36.7f, -1722.8f), Quaternion.identity });
        mission.GetType().GetField("fallPeak", Private).SetValue(mission, 36.7f);
        var worker = (Component)((Array)mission.GetType().GetField("workers", Private).GetValue(mission)).GetValue(0);
        var type = worker.GetType();
        worker.transform.position = new Vector3(216.5f, 35, -1722);
        // Que siga su ronda sin fijarse en el jugador, y callado: así lo que se escucha son sólo los pasos.
        type.GetProperty("Watch", Private).SetValue(worker, new Bounds(Vector3.one * 9999, Vector3.one));
        type.GetField("nextVoiceTime", Private).SetValue(worker, float.PositiveInfinity);
        yield return new WaitForSeconds(.5f);
        Assert.IsTrue((bool)fps.GetType().GetMethod("TrySetCrouched", Private).Invoke(fps, new object[] { true }));
        var held = fps.GetType().GetField("listeningHeld", Private);
        var echo = type.GetProperty("HasListeningEcho");
        bool heard = false;
        for (float end = Time.time + 3; Time.time < end;)
        {
            held.SetValue(fps, true);
            yield return null;
            heard |= (bool)echo.GetValue(worker);
            foreach (var source in worker.GetComponentsInChildren<AudioSource>()) Assert.IsFalse(source.isPlaying, source.name + " suena al caminar");
        }
        Assert.IsTrue(heard, "Escuchando con X, sus pasos se siguen percibiendo");
        int prints = 0;
        foreach (var print in (Array)type.GetField("prints", Private).GetValue(worker))
            if ((float)print.GetType().GetField("side").GetValue(print) != 0) prints++;
        Assert.Greater(prints, 1, "Y siguen dejando huellas");
    }

    [UnityTest]
    public IEnumerator TrailIsBriefAndReturnsOnRequest()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        GameObject guide = null;
        float limit = Time.time + 5;
        while (!(guide = Get("Guía · Aerosol en el aire")) && Time.time < limit) yield return null;
        Assert.IsNotNull(guide);
        var ink = guide.GetComponent<MeshRenderer>();
        float begun = Time.time;
        Assert.IsTrue(ink.enabled, "Primer pulso inmediato");
        Time.captureDeltaTime = 1f / 60;
        while (ink.enabled && Time.time < begun + 28) yield return null;
        Assert.That(Time.time - begun, Is.InRange(1.9f, 2.1f), "Dos segundos en pantalla y se borra solo");
        Time.timeScale = 5;
        while (!ink.enabled && Time.time < begun + 33) yield return null;
        Assert.That(Time.time - begun, Is.InRange(29.5f, 31), "Vuelve a los treinta");
        while (ink.enabled && Time.time < begun + 56) yield return null;
        Time.timeScale = 1;
        Time.captureDeltaTime = 0;
        Assert.IsFalse(ink.enabled);
        // La tecla V llega como el último argumento de Draw.
        var cue = guide.GetComponentInParent(Gameplay("CiudadNuevaWorldCue"));
        var trail = cue.GetType().GetField("trail", Private).GetValue(cue);
        var target = (Transform)trail.GetType().GetField("target", Private).GetValue(trail);
        var body = Get("Player").GetComponent<CharacterController>();
        trail.GetType().GetMethod("Draw").Invoke(trail, new object[] { Camera.main, body.bounds, target, target.position, 1f, .75f, true, null, 0, 0, false });
        Assert.IsTrue(ink.enabled, "V dispara el pulso");
        yield return new WaitForSeconds(.5f);
        Assert.IsTrue(ink.enabled);
    }

    [UnityTest]
    public IEnumerator TrailRunsStraightBesideTheSkateparkAndNeverCutsThroughWalls()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var trace = Array.Find(Gameplay("RastroRuta").GetMethods(), m => m.Name == "Trace" && m.GetParameters().Length == 5);
        var stops = Get("Ruta peatonal hasta la mochila").transform;
        Vector3 from = Get("Player").transform.position;
        // La mochila y, al final, el primer tablón del andamio.
        for (int i = 0; i <= stops.childCount; i++)
        {
            bool climb = i == stops.childCount;
            if (climb) from = new Vector3(214.5f, 36.6f, -1656);
            Vector3 to = climb ? new Vector3(218.8f, 39.1f, -1657.8f) : stops.GetChild(i).position;
            Physics.Raycast(from, Vector3.down, out var floor, 6, 1 | 1 << 8, QueryTriggerInteraction.Ignore);
            var route = new System.Collections.Generic.List<Vector3>();
            var call = new object[] { floor.point, to, 200f, route, false };
            Assert.That(trace.Invoke(null, call), Is.True, "Sin camino al hito " + i);
            Assert.That(call[4], Is.True, "El rastro no llega al hito " + i);
            if (!climb)
            {
                Assert.That(route.Exists(p => p.x > 228.5f && p.x < 244.7f && p.z > -2076 && p.z < -2033), Is.False, "La ruta inicial no debe entrar al skatepark");
                // Recta hasta la esquina y una sola curva, siempre hacia el mismo lado.
                float turned = 0, back = 0;
                for (int k = 8; k < route.Count-8; k += 4)
                {
                    float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(route[k]-route[k-4], Vector3.up), Vector3.ProjectOnPlane(route[k+4]-route[k], Vector3.up), Vector3.up);
                    turned += turn; back += Mathf.Max(0, turn);
                }
                Assert.That(turned, Is.InRange(-60f, -10f), "Giro total hacia la mochila");
                Assert.That(back, Is.LessThan(6), "El rastro inicial serpentea");
            }
            float length = 0;
            for (int k = 1; k < route.Count; k++)
            {
                length += Vector3.Distance(route[k-1], route[k]);
                if (k < route.Count-1)
                    Assert.That(Physics.Linecast(route[k-1] + Vector3.up*.6f, route[k] + Vector3.up*.6f, out var wall,
                        1 | 1 << 2 | 1 << 3 | 1 << 8, QueryTriggerInteraction.Ignore) && !wall.collider.CompareTag("Player"), Is.False, "El rastro atraviesa " + (wall.collider ? wall.collider.name : ""));
            }
            Assert.That(length, Is.LessThan(Vector3.Distance(floor.point, to)*1.4f + 4), "Rodeo hasta el hito " + i);
            from = to;
        }
    }

    [UnityTest]
    public IEnumerator CameraOverTheGroundFloorWallCatchesWhoeverStaysPainting()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/02_Escenas/Obra_L01.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var run = Get("Misión 01 · Primera marca").GetComponent(Gameplay("ObraMission"));
        var fps = Get("Player").GetComponent(Gameplay("FPSController"));
        object Read(string name) => run.GetType().GetField(name, Private).GetValue(run);
        var wall = ((Transform[])Read("primerMarkers"))[1];
        run.GetType().GetField("recovery", Private).SetValue(run, ((Transform[])Read("infiltration"))[^1]);
        run.GetType().GetMethod("ChangeStep", Private).Invoke(run, new[] { Enum.Parse(run.GetType().GetNestedType("Step"), "Prime") });
        fps.GetType().GetField("canMove").SetValue(fps, true);
        var desk = new Vector3(wall.position.x, 37.05f, wall.position.z - 1.7f);
        fps.GetType().GetMethod("TeleportTo").Invoke(fps, new object[] { desk, Quaternion.identity });
        float start = Time.time;
        while ((float)Read("reprieve") <= 0 && Time.time < start + 14) yield return null;
        Assert.That((float)Read("reprieve"), Is.GreaterThan(0), "Quieto frente al muro, la cámara debe pillarte.");
        Assert.That(Time.time - start, Is.GreaterThan(1.5f), "Tiene que dar tiempo a reaccionar.");
        Assert.That((fps.transform.position - desk).magnitude, Is.GreaterThan(10), "Vuelve al punto de control");
        Assert.AreEqual("Prime", run.GetType().GetProperty("CurrentStep").GetValue(run).ToString());
    }

    // The way down is the climbed one until floor 4. There the guards cut it, and only the side scaffold is left.
    IEnumerator GoBackDownAndEscape(Component mission, Component fps, CharacterController body, Array interior, PropertyInfo phase, Func<string> emotion)
    {
        T Field<T>(string name) => (T)mission.GetType().GetField(name, Private).GetValue(mission);
        Transform Stop(int i) => (Transform)interior.GetValue(i).GetType().GetField("target").GetValue(interior.GetValue(i));
        string Phase() => phase.GetValue(mission).ToString();
        int watched = Field<int>("pisoVigilado");
        // Off the walkway: he ducks by himself under the high rail and drops to the roof. No key and no jump needed.
        var rail = Field<Transform>("bajadaCartel");
        yield return Run(fps, body, rail.position, 7);
        yield return null;
        var corner = Field<object>("sticker");
        Assert.IsFalse(corner.GetType().GetProperty("Hint", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(corner).ToString().Contains("CTRL"), "Se agacha solo");
        fps.transform.rotation = rail.rotation;
        for (float limit = Time.time + 6; Time.time < limit && !(body.isGrounded && body.bounds.min.y < rail.position.y - 2);)
        {
            if (Vector3.Dot(body.transform.position - rail.position, rail.forward) < 2.7f) body.Move(rail.forward * (3 * Time.deltaTime));
            yield return null;
        }
        Assert.That(body.bounds.min.y, Is.LessThan(rail.position.y - 2), "Se pasa bajo la baranda");
        yield return null;
        yield return null;
        Assert.IsFalse((bool)fps.GetType().GetProperty("IsCrouched").GetValue(fps), "Del otro lado se endereza solo");
        yield return Run(fps, body, Stop(interior.Length - 2).position, 7);
        Assert.That(body.bounds.min.y, Is.EqualTo(Stop(interior.Length - 2).position.y).Within(.4f), "Del cartel se baja a la azotea");
        for (int i = interior.Length - 2; i > watched && Phase() == "Leave"; i--)
        {
            Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
            // Same floor: around the props on foot. Floor change: over the edge.
            if (Mathf.Abs(Stop(i).position.y - body.bounds.min.y) < .9f) yield return WalkTrail(body, Stop(i).position);
            else yield return Run(fps, body, Stop(i).position, 7);
        }
        // El pasillo está libre: los obreros del turno de noche esperan a la vuelta de la esquina, antes del hueco al piso 3.
        var film = Field<object>("sequence");
        bool Filming() => (bool)film.GetType().GetProperty("Playing").GetValue(film);
        yield return WalkTrail(body, Stop(watched).position);
        yield return null;
        yield return null;
        Assert.AreEqual("Leave", Phase(), "En el pasillo todavía no lo ven");
        Assert.IsFalse(Filming());
        Assert.AreEqual(Stop(watched - 1), mission.GetType().GetMethod("CurrentMarker", Private).Invoke(mission, null), "La meta es el hueco que baja al piso 3");
        var meeting = Field<Transform>("encuentro").position;
        var trail = Trail(body, meeting);
        for (int i = 4; i < trail.Count && !Filming(); i += 4) yield return Run(fps, body, trail[i], 7, Filming);
        float soon = Time.time + 2;
        while (!Filming() && Time.time < soon) yield return null;
        Assert.IsTrue(Filming(), "Al doblar la esquina se topan");
        Assert.That(Vector3.ProjectOnPlane(body.transform.position - meeting, Vector3.up).magnitude, Is.LessThan(6), "Junto a la esquina, no antes");
        while (Filming()) yield return null;
        Assert.IsTrue((bool)fps.GetType().GetField("canMove").GetValue(fps));
        Assert.IsFalse((bool)fps.GetType().GetProperty("IsCrouched").GetValue(fps), "Sale corriendo aunque haya llegado agachado");
        Assert.That(Vector3.ProjectOnPlane(body.transform.position - Field<Transform>("arranque").position, Vector3.up).magnitude, Is.LessThan(2.5f), "Retoma el control ya en carrera");
        Assert.AreEqual("Evade", Phase());
        Assert.That(body.bounds.min.y, Is.EqualTo(Stop(watched).position.y).Within(2f), "La alarma salta en el piso 4");
        yield return null;
        yield return null;
        Assert.AreEqual("Anger", emotion());

        // Standing still is being caught. The checkpoint must give time to react.
        var guards = Field<IList>("guards");
        Assert.AreEqual(2, guards.Count);
        float Caught() => Field<float>("caughtAt");
        float deadline = Time.time + 20;
        while (float.IsNegativeInfinity(Caught()) && Time.time < deadline) yield return null;
        Assert.IsFalse(float.IsNegativeInfinity(Caught()), "Quieto, los obreros deben alcanzarte.");
        float first = Caught();
        Assert.That(Vector3.ProjectOnPlane(body.transform.position - Field<Transform>("reaparece").position, Vector3.up).magnitude, Is.LessThan(1f));
        // Mira hacia el andamio, no hacia la obra, y los obreros vuelven con distancia.
        var jump = Field<Transform[]>("fugaAndamio")[0].position;
        Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(jump - body.transform.position, Vector3.up), body.transform.forward), Is.LessThan(20));
        Assert.That(Vector3.ProjectOnPlane(jump - body.transform.position, Vector3.up).magnitude, Is.LessThan(9), "Reaparece junto al andamio");
        foreach (var guard in guards)
            Assert.That(Vector3.Distance(((Transform)guard.GetType().GetField("Root").GetValue(guard)).position, body.transform.position), Is.GreaterThan(12));
        while (Time.time < first + 3)
        {
            foreach (var guard in guards)
            {
                var feet = ((Transform)guard.GetType().GetField("Root").GetValue(guard)).position;
                Assert.IsTrue(Physics.Raycast(feet + Vector3.up, Vector3.down, out var floor, 1.6f, 1 | 1 << 3 | 1 << 8), "Obrero sin piso en " + feet);
                Assert.That(floor.distance, Is.EqualTo(1f).Within(.35f), "Obrero despegado del piso en " + feet);
            }
            yield return null;
        }
        Assert.AreEqual(first, Caught(), "No puede volver a caer apenas reaparece.");

        // At a real running pace, over the gap and through every prop on the planks.
        foreach (var stop in Field<Transform[]>("fugaAndamio"))
        {
            Assert.AreEqual("Evade", Phase());
            yield return Run(fps, body, stop.position, 7);
            Assert.AreEqual(first, Caught(), "Corriendo no deben alcanzarte: " + stop.name + stop.position);
        }
        deadline = Time.time + 2;
        while (!Field<bool>("atGroundAfterSign") && Time.time < deadline) yield return null;
        Assert.IsTrue(Field<bool>("atGroundAfterSign"), "Llegar al patio termina la persecución.");
        int fallen = 0;
        foreach (var fence in Field<Collider[]>("vallas")) if (!fence.enabled && Vector3.Angle(fence.transform.up, Vector3.up) > 60) fallen++;
        Debug.Log("VALLAS CAÍDAS " + fallen);
        Assert.That(fallen, Is.GreaterThan(0), "La valla que se salta cae detrás");
    }

    // Player speed, player keys: runs, vaults what blocks the way and jumps the gaps.
    static IEnumerator Run(Component fps, CharacterController body, Vector3 target, float pace, Func<bool> until = null)
    {
        var type = fps.GetType();
        bool Is(string state) => (bool)type.GetMethod(state).Invoke(fps, null);
        var rise = type.GetField("verticalVelocity", Private);
        float best = float.MaxValue, progress = Time.time, limit = Time.time + 40;
        while (Time.time < limit)
        {
            if (until != null && until()) yield break;
            var way = Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up);
            if (way.magnitude < .5f && body.isGrounded && !Is("IsParkouring") && Mathf.Abs(body.bounds.min.y - target.y) < 1.7f) yield break;
            if (way.magnitude < best - .15f) { best = way.magnitude; progress = Time.time; }
            if (Is("IsClimbing")) type.GetMethod("StepClimbing", Private).Invoke(fps, new object[] { Vector2.up, false, Time.deltaTime });
            else if (!Is("IsParkouring") && body.enabled)
            {
                var forward = way.normalized;
                bool blocked = Time.time - progress > .12f;
                float feet = body.bounds.min.y;
                bool edge = body.isGrounded && !Physics.SphereCast(body.bounds.center + forward * 1.1f, .3f, Vector3.down, out _, body.bounds.extents.y + 1.6f, 1 | 1 << 3 | 1 << 8);
                if (body.isGrounded && blocked && (bool)type.GetMethod("TryStartParkour", Private).Invoke(fps, new object[] { forward })) { progress = Time.time; best = float.MaxValue; }
                else
                {
                    if (body.isGrounded && (blocked || edge && target.y > feet - 2)) { rise.SetValue(fps, 8.5f); progress = Time.time; best = float.MaxValue; }
                    body.Move(Vector3.ClampMagnitude(way, pace * Time.deltaTime));
                }
            }
            yield return null;
        }
        Assert.Fail("Tramo bloqueado hacia " + target + " desde " + body.transform.position);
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
            // Recién cargada la escena puede tardar unos cuadros en apoyarse.
            for(float limit=Time.time+1;!body.isGrounded&&Time.time<limit;)yield return null;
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
