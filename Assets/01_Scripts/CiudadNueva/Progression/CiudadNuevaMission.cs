using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct CnMapPin
{
    public CnEvent point;
    public Transform anchor;
}

[Serializable]
public sealed class CnSaveData
{
    public int version = 1;
    public int artworkEdition;
    public List<string> events = new List<string>();
    public float localAttention;
    public bool hasResources;
    public float paint;
    public float mixture;
    public int spareCans;
}

[DefaultExecutionOrder(120), DisallowMultipleComponent]
public sealed class CiudadNuevaMission : MonoBehaviour
{
    public const string SaveSlot = "ciudad-nueva-l01";
    const string SaveKey = "FlowState.Chapter." + SaveSlot;
    public CnMissionDefinition definition;
    public QuickGraffitiBook book;
    public CnMapPin[] mapPins = Array.Empty<CnMapPin>();
    [SerializeField] KeyCode journalKey = KeyCode.J;

    CnMissionState state;
    CnSaveData save;
    SprayResourceSystem supplies;
    CiudadNuevaPaintBridge artwork;
    CiudadNuevaJournal journal;
    bool storageBlocked;
#if UNITY_EDITOR
    const string EditorArtworkFolder = "Temp/FLOWSTATE/CiudadNuevaPlay";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearEditorPlaySession()
    {
        UnityEditor.SessionState.EraseString(SaveKey);
        UnityEditor.FileUtil.DeleteFileOrDirectory(EditorArtworkFolder);
    }

    [UnityEditor.InitializeOnLoadMethod]
    static void WatchEditorPlayMode()
    {
        UnityEditor.EditorApplication.playModeStateChanged -= OnEditorPlayModeChanged;
        UnityEditor.EditorApplication.playModeStateChanged += OnEditorPlayModeChanged;
    }

    static void OnEditorPlayModeChanged(UnityEditor.PlayModeStateChange change)
    {
        if (change == UnityEditor.PlayModeStateChange.EnteredEditMode) ClearEditorPlaySession();
    }
#endif
    public string ArtworkFolder
    {
        get
        {
#if UNITY_EDITOR
            return System.IO.Path.GetFullPath(EditorArtworkFolder);
#else
            EnsureLoaded();
            string folder = save.artworkEdition > 0 ? SaveSlot + ".art-" + save.artworkEdition : SaveSlot + ".art";
            return System.IO.Path.Combine(Application.persistentDataPath, folder);
#endif
        }
    }
    public event Action Changed;
    public event Action ChapterReset;
    public CnMissionState State { get { EnsureLoaded(); return state; } }
    public CnAct Act => State.Act;
    public CnDecision Decision => State.Decision;
    public CnOutcome Outcome => State.Outcome;
    public string CheckpointId => State.CheckpointId;
    public int RielRelationship => State.Relationships.x;
    public int CiudadClaraAttention => State.Relationships.y;
    public int CrewTrust => State.Relationships.z;
    public float LocalAttention { get { EnsureLoaded(); return save.localAttention; } }
    public bool Has(CnEvent e) => State.Has(e);
    public string ArtworkSummary => artwork != null ? artwork.ArtworkSummary : "";
    public bool Signal(CnEvent e) => AfterTransition(State.Signal(e));
    public bool ConfirmArtwork(CnDecision decision) => AfterTransition(State.ConfirmArtwork(decision));
    public bool ResolveEncounter(CnOutcome outcome) => AfterTransition(State.ResolveEncounter(outcome));
    public bool SignalObjective(string id) => AfterTransition(State.Record(id));

    void Awake() => EnsureLoaded();

    void EnsureLoaded()
    {
        if (state != null) return;
        if (definition == null) definition = Resources.Load<CnMissionDefinition>("CiudadNueva/PisarElCielo");
        if (definition == null) throw new InvalidOperationException("Falta la definición de la misión Pisar el cielo.");
        save = new CnSaveData();
#if UNITY_EDITOR
        string json = UnityEditor.SessionState.GetString(SaveKey, "");
#else
        string json = PlayerPrefs.GetString(SaveKey, "");
#endif
        if (json.Length != 0)
        {
            try
            {
                CnSaveData snapshot = JsonUtility.FromJson<CnSaveData>(json);
                if (snapshot == null || snapshot.events == null || snapshot.version != 1)
                    throw new FormatException("Versión o historial desconocido.");
                save = snapshot;
            }
            catch (Exception exception)
            {
                storageBlocked = true;
                Debug.LogWarning("Ciudad Nueva: se preservó un guardado ilegible. " + exception.Message, this);
            }
        }
        state = new CnMissionState(definition, save.events);
    }

    void Start()
    {
        artwork = FindFirstObjectByType<CiudadNuevaPaintBridge>();
        if (book == null) book = FindFirstObjectByType<QuickGraffitiBook>(FindObjectsInactive.Include);
        if (book != null)
        {
            journal = new CiudadNuevaJournal(this, book);
            supplies = book.owner != null && book.owner.painter != null ? book.owner.painter.sprayResources : null;
        }
        if (supplies == null) supplies = FindFirstObjectByType<SprayResourceSystem>();
        if (supplies != null && save.hasResources)
            supplies.RestoreSupply(save.paint, save.mixture, save.spareCans);
        ApplyUnclaimedRewards();
    }

    void Update()
    {
        if (Input.GetKeyDown(journalKey) && book != null && !book.IsOpen) OpenJournal();
    }

    public void OpenJournal()
    {
        if (journal == null || book.IsOpen || PauseMenuController.GameplayInputBlocked ||
            Act == CnAct.Conflict || book.owner == null || book.owner.player == null) return;
        FPSController player = book.owner.player;
        if (!player.canMove || player.IsGraffitiMode() || player.IsClimbing() || player.IsParkouring()) return;
        if (player.Backpack != null)
            player.Backpack.TryOpenChapterNotebook(() =>
            {
                Signal(CnEvent.Map);
                journal.Open();
            });
    }

    public void RegisterMapPoint(CnEvent key, Transform anchor)
    {
        if (anchor == null) return;
        for (int i = 0; i < mapPins.Length; i++)
        {
            if (mapPins[i].point != key) continue;
            mapPins[i].anchor = anchor;
            return;
        }
        Array.Resize(ref mapPins, mapPins.Length + 1);
        mapPins[mapPins.Length - 1] = new CnMapPin { point = key, anchor = anchor };
    }

    public void RecordAttention(float value)
    {
        EnsureLoaded();
        if (!float.IsNaN(value)) save.localAttention = Mathf.Max(0f, value);
    }

    bool AfterTransition(bool recorded)
    {
        if (!recorded) return false;
        SaveProgress();
        ApplyUnclaimedRewards();
        Changed?.Invoke();
        return true;
    }

    void ApplyUnclaimedRewards()
    {
        if (storageBlocked) return;
        foreach (string id in state.History)
        {
            Vector3 delta = state.RewardFor(id);
            if (delta != Vector3.zero)
                ReputationSystem.GrantMissionReward(definition.missionId + "." + id, delta);
        }
    }

    public void SaveProgress()
    {
        if (state == null || storageBlocked) return;
        save.events.Clear();
        save.events.AddRange(state.History);
        if (supplies != null)
        {
            save.hasResources = true;
            save.paint = supplies.Paint;
            save.mixture = supplies.Mixture;
            save.spareCans = supplies.RemainingSpareCans;
        }
#if UNITY_EDITOR
        UnityEditor.SessionState.SetString(SaveKey, JsonUtility.ToJson(save));
#else
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
        PlayerPrefs.Save();
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [ContextMenu("Desarrollo/Reiniciar Pisar el cielo")]
    public void ResetChapterForDevelopment()
    {
        if (!Application.isPlaying) return;
        if (book != null && book.IsOpen) book.Close();
        EnsureLoaded();
        storageBlocked = false;
        save = new CnSaveData { artworkEdition = save.artworkEdition };
        state = new CnMissionState(definition);
        if (supplies != null) supplies.Restock();
#if UNITY_EDITOR
        UnityEditor.SessionState.EraseString(SaveKey);
#else
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
#endif
        ChapterReset?.Invoke();
        Changed?.Invoke();
    }

#endif
    void OnApplicationPause(bool paused) { if (paused) SaveProgress(); }
    void OnApplicationQuit() => SaveProgress();
    void OnDestroy()
    {
        if (Application.isPlaying) SaveProgress();
        journal?.Dispose();
    }
}
