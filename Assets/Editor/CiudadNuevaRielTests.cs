#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class CiudadNuevaRielTests
{
    readonly List<GameObject> created = new List<GameObject>();
    readonly Vector3 origin = new Vector3(21000f, 650f, 0f);
    CiudadNuevaRielEncounter scene;
    FPSController player;
    bool? outcome;
    int resolutions, retries;

    GameObject Make(string name, Vector3 position)
    {
        var item = new GameObject(name);
        item.transform.position = origin + position;
        created.Add(item);
        return item;
    }

    BoxCollider Box(string name, Vector3 position, Vector3 size)
    {
        var box = Make(name, position).AddComponent<BoxCollider>();
        box.size = size;
        return box;
    }

    CiudadNuevaRielRival Rival(float x)
    {
        var obj = Make("RIEL", new Vector3(x, .04f, 1.7f));
        obj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var body = obj.AddComponent<CharacterController>();
        body.height = 1.85f;
        body.center = Vector3.up * .925f;
        body.radius = .34f;
        return obj.AddComponent<CiudadNuevaRielRival>();
    }

    [SetUp]
    public void SetUp()
    {
        Box("Pasarela", -Vector3.up * .5f, new Vector3(50f, 1f, 50f));
        var actor = Make("Maikol", Vector3.up * .04f);
        var cap = actor.AddComponent<CharacterController>();
        cap.height = 1.9f;
        cap.center = Vector3.up * .95f;
        player = actor.AddComponent<FPSController>();
        scene = Make("Encuentro", Vector3.zero).AddComponent<CiudadNuevaRielEncounter>();
        scene.player = player;
        scene.rivals = new[] { Rival(-.85f), Rival(.85f) };
        scene.searchDuration = 2.5f;
        scene.StopEncounter();
        scene.Resolved += defended => { outcome = defended; resolutions++; };
        scene.Defeated += () => retries++;
        outcome = null;
        resolutions = retries = 0;
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = created.Count - 1; i >= 0; i--)
            if (created[i] != null) Object.DestroyImmediate(created[i]);
        created.Clear();
    }

    void Advance(int frames)
    {
        Physics.SyncTransforms();
        for (int i = 0; i < frames; i++) scene.Advance(.05f);
    }

    [Test]
    public void WitnessNeedsLineOfSightAndCannotStartEncounter()
    {
        scene.witnesses = new[] { Make("Vecino", new Vector3(4f, 1.6f, -2f)).transform };
        Vector3 mark = origin + new Vector3(4f, 1.5f, 3f);
        var wall = Box("Muro", new Vector3(4f, 1.3f, 0f), new Vector3(2f, 3f, .3f));
        Physics.SyncTransforms();
        Assert.IsFalse(scene.ObserveMark(mark, 30f));
        Assert.AreEqual(0, scene.AttentionTier);
        wall.enabled = false;
        Assert.IsTrue(scene.ObserveMark(mark, 30f));
        Assert.AreEqual(1, scene.AttentionTier);
        Assert.IsFalse(scene.IsRunning);
        Assert.IsFalse(scene.rivals[0].gameObject.activeSelf);
        scene.Begin(0);
        Assert.IsFalse(scene.IsRunning);
    }

    [Test]
    public void TwoWithdrawalsResolveDefenseOnceWithoutRequiringLock()
    {
        scene.Begin(2);
        for (int i = 0; i < 4; i++)
        {
            Assert.IsTrue(scene.TryStrike(), "Contacto " + i);
            Advance(11);
        }
        Assert.AreEqual(true, outcome);
        Assert.AreEqual(1, resolutions);
        Assert.IsFalse(scene.IsRunning);
        Assert.IsFalse(scene.rivals[0].Target.canBeLocked);
        Advance(90);
        Assert.AreEqual(1, resolutions);
        Assert.IsFalse(scene.rivals[1].gameObject.activeSelf);
    }

    [Test]
    public void BreakingSightAfterContactSearchesLastSightingBeforeEscape()
    {
        scene.Begin(1);
        Advance(1);
        Assert.IsTrue(scene.rivals[0].SeesPlayer);
        Assert.IsTrue(scene.TryStrike());
        Vector3 lastSeen = scene.rivals[0].LastKnown;
        Box("Pantalla", new Vector3(0f, 1.5f, -2.4f), new Vector3(15f, 3f, .4f));
        player.transform.position -= Vector3.forward * 7f;
        Advance(14);
        Assert.IsNull(outcome);
        Assert.IsFalse(scene.rivals[0].SeesPlayer);
        Assert.AreEqual(lastSeen, scene.rivals[0].LastKnown);
        Assert.AreEqual(CiudadNuevaRielRival.Behaviour.Search, scene.rivals[0].State);
        player.transform.position += Vector3.forward * 7f;
        Advance(1);
        Assert.IsTrue(scene.rivals[0].SeesPlayer);
        player.transform.position -= Vector3.forward * 7f;
        Advance(40);
        Assert.IsNull(outcome);
        Advance(20);
        Assert.AreEqual(false, outcome);
        Assert.AreEqual(1, resolutions);
    }

    [Test]
    public void HiddenStationaryPlayerCannotFinishAndCannotStrikeThroughWall()
    {
        Box("Pantalla", new Vector3(0f, 1.5f, .8f), new Vector3(12f, 3f, .2f));
        scene.Begin(2);
        Advance(65);
        Assert.IsTrue(scene.IsRunning);
        Assert.IsNull(outcome);
        Assert.IsFalse(scene.TryStrike());
    }

    [Test]
    public void GuardConsumesStaminaAndDefeatAllowsFreshAttempt()
    {
        scene.Begin(1);
        scene.SetGuard(true);
        Advance(52);
        Assert.AreEqual(4, scene.PlayerResolve);
        Assert.Less(scene.Stamina, 100f);
        scene.SetGuard(false);
        Advance(300);
        Assert.AreEqual(1, retries);
        Assert.IsNull(outcome);
        Assert.IsFalse(scene.IsRunning);
        scene.Begin(1);
        Assert.IsTrue(scene.IsRunning);
        Assert.AreEqual(4, scene.PlayerResolve);
        Assert.AreEqual(100f, scene.Stamina);
        Assert.IsTrue(scene.rivals[0].Target.canBeLocked);
    }
}
#endif
