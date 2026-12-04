#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class CiudadNuevaPaintTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly List<GameObject> roots = new List<GameObject>();
    readonly List<CiudadNuevaPaintBridge> bridges = new List<CiudadNuevaPaintBridge>();
    string directory;
    CnMissionDefinition definition;
    CiudadNuevaMission mission;
    CiudadNuevaPaintBridge bridge;
    CiudadNuevaPaintSurface riel, side, strip, roof;

    [SetUp]
    public void SetUp()
    {
        directory = Path.Combine(Application.temporaryCachePath, "CN-paint-test-" + Guid.NewGuid().ToString("N"));
        definition = ScriptableObject.CreateInstance<CnMissionDefinition>();
        definition.events = new[] {
            new CnMissionRule { id = "paint", to = CnAct.Paint },
            new CnMissionRule { id = "work.Overpaint", from = CnAct.Paint, to = CnAct.Conflict },
            new CnMissionRule { id = "work.Respect", from = CnAct.Paint, to = CnAct.Conflict },
            new CnMissionRule { id = "work.Expose", from = CnAct.Paint, to = CnAct.Conflict },
            new CnMissionRule { id = "FirstTagStart" },
            new CnMissionRule { id = "FirstTagPainted", requires = new[] { "FirstTagStart" } }
        };
        MakeScene();
    }

    void MakeScene()
    {
        var root = new GameObject("Ciudad Nueva - pintura");
        roots.Add(root);
        mission = root.AddComponent<CiudadNuevaMission>();
        mission.definition = definition;
        // Keep both the real campaign slot and earned reputation untouched.
        typeof(CiudadNuevaMission).GetField("state", Private).SetValue(mission, new CnMissionState(definition));
        typeof(CiudadNuevaMission).GetField("storageBlocked", Private).SetValue(mission, true);
        bridge = root.AddComponent<CiudadNuevaPaintBridge>();
        bridges.Add(bridge);
        bridge.mission = mission;
        riel = AddSurface(root, CiudadNuevaPaintRole.RielMain);
        side = AddSurface(root, CiudadNuevaPaintRole.SidePanel);
        strip = AddSurface(root, CiudadNuevaPaintRole.WhiteStrip);
        roof = AddSurface(root, CiudadNuevaPaintRole.Rooftop);
        typeof(CiudadNuevaPaintBridge).GetMethod("OpenArchive", Private).Invoke(bridge, new object[] { directory, null });
    }

    static CiudadNuevaPaintSurface AddSurface(GameObject root, CiudadNuevaPaintRole role)
    {
        var wall = new GameObject(role.ToString(), typeof(BoxCollider));
        wall.transform.SetParent(root.transform, false);
        wall.transform.localScale = new Vector3(4f, 2f, 0.1f);
        var surface = wall.AddComponent<CiudadNuevaPaintSurface>();
        surface.surfaceId = role.ToString();
        surface.role = role;
        return surface;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var item in bridges)
            if (item != null) typeof(CiudadNuevaPaintBridge).GetMethod("OnDisable", Private).Invoke(item, null);
        foreach (var root in roots) if (root != null) Object.DestroyImmediate(root);
        bridges.Clear();
        roots.Clear();
        Object.DestroyImmediate(definition);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }

    static GraffitiSurfaceCanvas Deposit(CiudadNuevaPaintSurface wall, int position, bool direct = true)
    {
        var canvas = GraffitiSurfaceCanvas.GetOrCreate(wall.transform, null);
        Vector3 point = wall.transform.position + Vector3.right * position * 0.2f;
        Assert.IsTrue(canvas.AddStamp(point, Vector3.forward, Vector3.right, 0.17f, 0.07f,
            new Color32(43, 164, 77, 152), new Vector4(1, 2, 3, 4), new Vector4(5, 6, 7, 8),
            direct ? point : (Vector3?)null));
        return canvas;
    }

    [TestCase(CiudadNuevaPaintRole.RielMain, CnDecision.Overpaint)]
    [TestCase(CiudadNuevaPaintRole.SidePanel, CnDecision.Respect)]
    [TestCase(CiudadNuevaPaintRole.WhiteStrip, CnDecision.Expose)]
    public void ReachingEffectiveCoverageStillRequiresConfirmation(CiudadNuevaPaintRole role, CnDecision decision)
    {
        mission.State.Record("paint");
        var panel = role == riel.role ? riel : role == side.role ? side : strip;
        for (int i = 0; i < 12; i++) Deposit(panel, 0);
        Deposit(panel, 7, false);
        Assert.AreEqual(1, panel.CoveredCells);
        Assert.IsFalse(bridge.TryConfirm());
        for (int i = 1; i < 4; i++) Deposit(panel, i);
        Assert.AreEqual(CnAct.Paint, mission.Act);
        Assert.AreEqual(decision, bridge.PreviewDecision);
        Assert.IsTrue(bridge.TryConfirm());
        Assert.AreEqual(decision, mission.Decision);
        Assert.AreEqual(CnAct.Conflict, mission.Act);
        Assert.IsFalse(bridge.TryConfirm());
    }

    [Test]
    public void MixedInterventionPreservesAllPanelsAndRestoresTheTieBreaker()
    {
        mission.State.Record("paint");
        for (int i = 0; i < 5; i++) Deposit(riel, i);
        for (int i = 0; i < 4; i++) Deposit(side, i);
        Assert.AreEqual(CnDecision.Overpaint, bridge.PreviewDecision);
        var firstCanvas = Deposit(side, 4);
        Assert.AreEqual(CnDecision.Respect, bridge.PreviewDecision);
        Deposit(riel, 0);
        Assert.AreEqual(CnDecision.Respect, bridge.PreviewDecision);
        Assert.IsTrue(bridge.Flush());

        var updateMesh = typeof(GraffitiSurfaceCanvas).GetMethod("LateUpdate", Private);
        updateMesh.Invoke(firstCanvas, null);
        var firstMesh = firstCanvas.GetComponent<MeshFilter>().sharedMesh;
        MakeScene();
        mission.State.Record("paint");
        Assert.AreEqual(CnDecision.Respect, bridge.PreviewDecision);
        Assert.AreEqual(6, riel.GetComponentInChildren<GraffitiSurfaceCanvas>().GetStampCount());
        var restored = side.GetComponentInChildren<GraffitiSurfaceCanvas>();
        updateMesh.Invoke(restored, null);
        var restoredMesh = restored.GetComponent<MeshFilter>().sharedMesh;
        CollectionAssert.AreEqual(firstMesh.vertices, restoredMesh.vertices);
        CollectionAssert.AreEqual(firstMesh.colors32, restoredMesh.colors32);
        var originalSettings = new List<Vector4>();
        var restoredSettings = new List<Vector4>();
        for (int channel = 1; channel <= 2; channel++)
        {
            firstMesh.GetUVs(channel, originalSettings);
            restoredMesh.GetUVs(channel, restoredSettings);
            CollectionAssert.AreEqual(originalSettings, restoredSettings);
        }
        Assert.AreEqual(5, side.CoveredCells);
        Assert.IsTrue(bridge.TryConfirm());
    }

    [Test]
    public void EmptyValveAndAnEmptyRaycastDoNotRegisterAPaintedCell()
    {
        mission.State.Record("paint");
        var player = new GameObject("Prueba de aerosol");
        roots.Add(player);
        var painter = player.AddComponent<GraffitiPainter>();
        painter.cam = player.AddComponent<Camera>();
        painter.sprayResources = player.AddComponent<SprayResourceSystem>();
        var free = player.AddComponent<Pintando>();
        free.mainPainter = painter;
        free.cam = painter.cam;
        typeof(GraffitiPainter).GetField("isPainting", Private).SetValue(painter, true);
        typeof(GraffitiPainter).GetField("emissionAllowed", Private).SetValue(painter, true);
        Physics.SyncTransforms();
        Collider panel = riel.GetComponent<Collider>();
        var ray = new Ray(riel.transform.position - Vector3.forward, Vector3.forward);
        Assert.IsTrue(panel.Raycast(ray, out RaycastHit hit, 2f));
        painter.sprayResources.RestoreSupply(0f, 100f, 0);
        free.BeginStrokeImmediately(hit);
        Assert.AreEqual(0, riel.CoveredCells);
        painter.sprayResources.Restock();
        free.BeginStrokeImmediately(default);
        Assert.AreEqual(0, riel.CoveredCells);
        free.BeginStrokeImmediately(hit);
        Assert.AreEqual(1, riel.CoveredCells);
        Assert.IsFalse(bridge.TryConfirm());
    }

    [Test]
    public void OutOfOrderPaintAndRunoffCannotFinishTheRooftopChallenge()
    {
        for (int i = 0; i < 4; i++) { Deposit(roof, i); Deposit(riel, i); }
        Assert.AreEqual(0, roof.CoveredCells);
        Assert.AreEqual(CnDecision.None, bridge.PreviewDecision);
        mission.State.Signal(CnEvent.FirstTagStart);
        for (int i = 0; i < 4; i++) Deposit(roof, i, false);
        Assert.IsFalse(mission.Has(CnEvent.FirstTagPainted));
        for (int i = 0; i < 4; i++) Deposit(roof, i);
        Assert.IsTrue(mission.Has(CnEvent.FirstTagPainted));
        Assert.IsFalse(bridge.TryConfirm());
    }
}
#endif
