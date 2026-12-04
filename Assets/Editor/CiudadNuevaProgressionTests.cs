#if UNITY_INCLUDE_TESTS
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class CiudadNuevaProgressionTests
{
    CnMissionDefinition definition;

    [SetUp] public void LoadAuthoredMission()
    {
        definition = Resources.Load<CnMissionDefinition>("CiudadNueva/PisarElCielo");
        Assert.That(definition, Is.Not.Null);
    }

    static IEnumerable ChapterBranches()
    {
        foreach (CnEvent route in new[] { CnEvent.Plaza, CnEvent.Rooftops, CnEvent.ServiceRoad })
            foreach (CnDecision decision in new[] { CnDecision.Overpaint, CnDecision.Respect, CnDecision.Expose })
                foreach (CnOutcome outcome in new[] { CnOutcome.Defended, CnOutcome.Escaped })
                    yield return new TestCaseData(route, decision, outcome).SetName("PisarElCielo_" + route + "_" + decision + "_" + outcome);
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator StoppingPlayAfterAcceptingRestartsAtTheUnarmedTutorial()
    {
        const string chapter = "Assets/02_Escenas/CiudadNueva_L01.unity";
        yield return new EnterPlayMode();
        Application.runInBackground = true;
        var load = EditorSceneManager.LoadSceneAsyncInPlayMode(chapter, new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        var world = Object.FindFirstObjectByType<CiudadNuevaWorld>();
        while (!world.didStart) yield return null;
        var lata = GameObject.Find("CN_A01_LataInteraction").GetComponent<CiudadNuevaPoint>();
        Assert.That(world.mission.Act, Is.EqualTo(CnAct.Offer));
        Assert.That(world.mission.SignalObjective(CiudadNuevaIntro.CanCollected), Is.True);
        Assert.That(world.mission.SignalObjective(CiudadNuevaIntro.WallPainted), Is.True);
        var exit = GameObject.Find("05 · Camino al taller").transform;
        Assert.That(world.player.TryTeleportToGround(exit), Is.True);
        Assert.That(world.intro.TryContinue(), Is.True);
        world.Use(lata);
        world.Use(lata);
        Assert.That(world.mission.Has(CnEvent.Accept), Is.True);
        Vector3 start = world.body.transform.position;
        world.body.Move(Vector3.forward * 1.5f);
        Assert.That(Vector3.Distance(world.body.transform.position, start), Is.GreaterThan(0.5f));
        yield return new ExitPlayMode();

        yield return new EnterPlayMode();
        Application.runInBackground = true;
        load = EditorSceneManager.LoadSceneAsyncInPlayMode(chapter, new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        world = Object.FindFirstObjectByType<CiudadNuevaWorld>();
        while (!world.didStart) yield return null;
        Assert.That(world.mission.Act, Is.EqualTo(CnAct.Offer));
        Assert.That(world.mission.Has(CnEvent.Accept), Is.False);
        Assert.That(world.mission.State.Has(CiudadNuevaIntro.CanCollected), Is.False);
        Assert.That(world.player.GraffitiAvailable, Is.False);
        var spawn = GameObject.Find("Inicio · Barrio").transform;
        Assert.That(Vector3.ProjectOnPlane(world.body.transform.position - spawn.position, Vector3.up).magnitude, Is.LessThan(0.5f));
        yield return new ExitPlayMode();
    }

    [TestCaseSource(nameof(ChapterBranches))]
    public void FullChapterCanReloadAtEveryCheckpoint(CnEvent route, CnDecision decision, CnOutcome outcome)
    {
        var state = new CnMissionState(definition);
        Assert.That(state.Signal(CnEvent.Intro), Is.True);
        Assert.That(state.Act, Is.EqualTo(CnAct.Offer));
        Assert.That(state.Signal(CnEvent.Accept), Is.True);
        state = Reload(state, "CN_A01_Checkpoint");
        Assert.That(state.Signal(CnEvent.LeaveBase), Is.True);
        Assert.That(state.Signal(route), Is.True);
        Assert.That(state.Signal(CnEvent.TowerPerimeter), Is.True);
        state = Reload(state, "CN_A03_TowerPerimeter");
        Assert.That(state.Signal(CnEvent.Landing), Is.True);
        state = Reload(state, "CN_A03_LandingCheckpoint");
        Assert.That(state.Signal(CnEvent.UpperPlatform), Is.True);
        state = Reload(state, "CN_A03_BillboardReached");
        Assert.That(state.ConfirmArtwork(decision), Is.True);
        state = Reload(state, "CN_A05_PreEncounterCheckpoint");
        Assert.That(state.Decision, Is.EqualTo(decision));
        Assert.That(state.ConfirmArtwork(CnDecision.Overpaint), Is.False);
        Assert.That(state.ResolveEncounter(outcome), Is.True);
        Assert.That(state.ResolveEncounter(CnOutcome.Defended), Is.False);
        Assert.That(state.Signal(CnEvent.PlazaReturn), Is.True);
        state = Reload(state, "CN_A06_PlazaReturn");
        Assert.That(state.Outcome, Is.EqualTo(outcome));
        Assert.That(state.Signal(CnEvent.CleanupFinished), Is.True);
        Assert.That(state.Signal(CnEvent.Debrief), Is.True);
        state = Reload(state, "CN_A06_MissionCompleted");
        Assert.That(state.Act, Is.EqualTo(CnAct.Complete));
        Assert.That(state.Has(route), Is.True);
        Assert.That(state.Has(CnEvent.FirstTagPainted), Is.False);
        Assert.That(state.Signal(CnEvent.Debrief), Is.False);
    }

    CnMissionState Reload(CnMissionState state, string checkpoint)
    {
        Assert.That(state.CheckpointId, Is.EqualTo(checkpoint));
        var resources = new CnSaveData { events = new List<string>(state.History), hasResources = true,
            paint = 61.5f, mixture = 29f, spareCans = 2, localAttention = 42f };
        CnSaveData loaded = JsonUtility.FromJson<CnSaveData>(JsonUtility.ToJson(resources));
        Assert.That(loaded.hasResources && loaded.paint == 61.5f && loaded.mixture == 29f && loaded.spareCans == 2 && loaded.localAttention == 42f);
        var restored = new CnMissionState(definition, loaded.events);
        Assert.That(restored.History, Is.EqualTo(state.History));
        Assert.That(restored.Relationships, Is.EqualTo(state.Relationships));
        Assert.That(restored.CheckpointId, Is.EqualTo(checkpoint));
        return restored;
    }

    [Test] public void OptionalJobsCanBeInterleavedPausedAndDeliveredOnce()
    {
        var state = new CnMissionState(definition);
        Assert.That(state.Signal(CnEvent.BoxPickup), Is.False);
        Assert.That(state.Signal(CnEvent.BoxDelivery), Is.False);
        Assert.That(state.Signal(CnEvent.Neighbor), Is.False);
        Assert.That(state.Signal(CnEvent.FirstTagPainted), Is.False);
        Assert.That(state.Signal(CnEvent.Kiosk), Is.True);
        Assert.That(state.Signal(CnEvent.FirstTagStart), Is.True);
        Assert.That(state.Signal(CnEvent.BoxPickup), Is.True);
        state = Reload(state, "CN_A01_Checkpoint");
        Assert.That(state.Signal(CnEvent.Mural), Is.True);
        Assert.That(state.Signal(CnEvent.Neighbor), Is.True);
        Assert.That(state.Signal(CnEvent.BoxDelivery), Is.True);
        Assert.That(state.Signal(CnEvent.BoxDelivery), Is.False);
        Assert.That(state.Signal(CnEvent.FirstTagPainted), Is.True);
        Assert.That(state.Act, Is.EqualTo(CnAct.Offer));
    }

    [Test] public void InvalidEventsDoNotStartConflictOrSkipTheRevelation()
    {
        var state = new CnMissionState(definition);
        Assert.That(state.ConfirmArtwork(CnDecision.Expose), Is.False);
        Assert.That(state.ResolveEncounter(CnOutcome.Escaped), Is.False);
        Assert.That(state.Signal(CnEvent.UpperPlatform), Is.False);
        Assert.That(state.Signal(CnEvent.LeaveBase), Is.False);
        Assert.That(state.Signal(CnEvent.CleanupFinished), Is.False);
        Assert.That(state.Signal(CnEvent.Debrief), Is.False);
        Assert.That(state.History, Is.Empty);
    }

    [Test] public void DuplicateRecordsCannotRepeatRewardsOrOverrideTheConfirmedBranch()
    {
        var state = new CnMissionState(definition, new[]
        {
            "Accept", "LeaveBase", "SecretRoute", "SecretRoute", "TowerPerimeter", "UpperPlatform",
            "work.Expose", "work.Respect", "work.Expose", "encounter.Defended", "encounter.Defended"
        });
        Vector3 total = Vector3.zero;
        foreach (string id in state.History) total += state.RewardFor(id);
        Assert.That(total, Is.EqualTo(new Vector3(25, 5, 25)));
        Assert.That(state.Decision, Is.EqualTo(CnDecision.Expose));
        Assert.That(state.Outcome, Is.EqualTo(CnOutcome.Defended));
        Assert.That(state.Has("work.Respect"), Is.False);
        Assert.That(state.Relationships.z, Is.EqualTo(0));
    }
}
#endif
