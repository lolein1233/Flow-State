using System;
using System.Collections.Generic;
using UnityEngine;

public enum CnAct { Any = -1, Offer, Workshop, Explore, Ascend, Paint, Conflict, Revelation, Homecoming, Complete }
public enum CnDecision { None, Overpaint, Respect, Expose }
public enum CnOutcome { None, Defended, Escaped }
public enum CnEvent
{
    Intro, Accept, LeaveBase, Nina, Supplies, Map, Plaza, Rooftops, ServiceRoad,
    FirstTagStart, FirstTagPainted, Kiosk, BoxPickup, BoxDelivery, Mural, Neighbor,
    SecretRoute, Latch, TowerPerimeter, Landing, WhiteTags, Evidence, UpperPlatform,
    FalseSignature, PlazaReturn, CleanupFinished, Debrief
}

[Serializable]
public sealed class CnMissionRule
{
    [Tooltip("Clave estable de la acción en la partida guardada.")] public string id;
    public CnAct from = CnAct.Any;
    public CnAct to = CnAct.Any;
    public string[] requires = Array.Empty<string>();
    public string checkpoint;
    [Tooltip("Reconocimiento / respeto de la crew / impacto en la ciudad.")] public Vector3 reputation;
    [Tooltip("Relación con RIEL / atención de Ciudad Clara / confianza interna.")] public Vector3Int relationships;
}

[CreateAssetMenu(menuName = "FLOWSTATE/Misiones/Definición de misión")]
public sealed class CnMissionDefinition : ScriptableObject
{
    public string missionId;
    public string title;
    public string startCheckpoint;
    public CnMissionRule[] events = Array.Empty<CnMissionRule>();
}

// The journal, scene objects and checkpoint adapter all read this same event history.
// Replaying the ordered history checks prerequisites again without invoking external effects.
public sealed class CnMissionState
{
    readonly Dictionary<string, CnMissionRule> rules = new Dictionary<string, CnMissionRule>(StringComparer.Ordinal);
    readonly HashSet<string> flags = new HashSet<string>(StringComparer.Ordinal);
    readonly List<string> history = new List<string>();
    public IReadOnlyList<string> History => history;
    public CnAct Act { get; private set; } = CnAct.Offer;
    public CnDecision Decision { get; private set; }
    public CnOutcome Outcome { get; private set; }
    public string CheckpointId { get; private set; }
    public Vector3Int Relationships { get; private set; }

    public CnMissionState(CnMissionDefinition content, IEnumerable<string> savedEvents = null)
    {
        CheckpointId = content.startCheckpoint;
        foreach (CnMissionRule rule in content.events)
            if (rule != null && !string.IsNullOrWhiteSpace(rule.id))
                rules.Add(rule.id, rule);
        if (savedEvents != null)
            foreach (string id in savedEvents)
                Record(id);
    }

    public bool Has(CnEvent e) => Has(e.ToString());
    public bool Has(string id) => id != null && flags.Contains(id);
    public bool Signal(CnEvent e) => Record(e.ToString());
    public bool ConfirmArtwork(CnDecision decision) =>
        decision != CnDecision.None && Record("work." + decision);
    public bool ResolveEncounter(CnOutcome outcome) =>
        outcome != CnOutcome.None && Record("encounter." + outcome);

    public bool CanRecord(string id)
    {
        if (id == null || Has(id) || !rules.TryGetValue(id, out CnMissionRule rule)) return false;
        if (rule.from != CnAct.Any && rule.from != Act) return false;
        if (rule.requires != null)
            foreach (string prerequisite in rule.requires)
                if (!Has(prerequisite)) return false;
        return true;
    }

    // String IDs also allow authoring new optional objectives in the Inspector.
    public bool Record(string id)
    {
        if (!CanRecord(id)) return false;
        CnMissionRule rule = rules[id];
        flags.Add(id);
        history.Add(id);
        if (rule.to != CnAct.Any) Act = rule.to;
        if (!string.IsNullOrEmpty(rule.checkpoint)) CheckpointId = rule.checkpoint;
        Relationships += rule.relationships;
        switch (id)
        {
            case "work.Overpaint": Decision = CnDecision.Overpaint; break;
            case "work.Respect": Decision = CnDecision.Respect; break;
            case "work.Expose": Decision = CnDecision.Expose; break;
            case "encounter.Defended": Outcome = CnOutcome.Defended; break;
            case "encounter.Escaped": Outcome = CnOutcome.Escaped; break;
        }
        return true;
    }

    public Vector3 RewardFor(string id) => rules[id].reputation;
}
