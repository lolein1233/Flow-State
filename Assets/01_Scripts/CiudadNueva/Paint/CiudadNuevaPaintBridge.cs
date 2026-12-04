using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(350)]
public sealed class CiudadNuevaPaintBridge : MonoBehaviour
{
    public CiudadNuevaMission mission;
    public CiudadNuevaPaintSurface[] additionalSurfaces = Array.Empty<CiudadNuevaPaintSurface>();
    [Min(2)] public int minimumCells = 4;
    [Min(0.01f)] public float cellSizeMetres = 0.12f;

    readonly Dictionary<Transform, CiudadNuevaPaintSurface> surfaces = new Dictionary<Transform, CiudadNuevaPaintSurface>();
    readonly HashSet<CiudadNuevaPaintSurface> dirty = new HashSet<CiudadNuevaPaintSurface>();
    readonly List<CiudadNuevaPaintSurface> painted = new List<CiudadNuevaPaintSurface>();
    string folder;
    long sequence;
    float lastDeposit, nextFlush;
    string cachedPreview, archiveError;
    bool initialized, saveWarning;

    public CnDecision PreviewDecision
    {
        get
        {
            var winner = LeadingPanel();
            return winner != null && winner.CoveredCells >= Mathf.Max(2, minimumCells)
                ? winner.Decision : CnDecision.None;
        }
    }

    public string ArtworkSummary
    {
        get
        {
            if (painted.Count == 0) return "Todavía no hay obra libre en estos muros.";
            var names = new System.Text.StringBuilder();
            foreach (var surface in painted)
            {
                if (names.Length > 0) names.Append(" · ");
                switch (surface.role)
                {
                    case CiudadNuevaPaintRole.Practice: names.Append("Taller"); break;
                    case CiudadNuevaPaintRole.Rooftop: names.Append("Azotea"); break;
                    case CiudadNuevaPaintRole.RielMain: names.Append("Pieza RIEL"); break;
                    case CiudadNuevaPaintRole.SidePanel: names.Append("Panel lateral"); break;
                    case CiudadNuevaPaintRole.WhiteStrip: names.Append("Franja blanqueada"); break;
                    default: names.Append(string.IsNullOrWhiteSpace(surface.label) ? "Muro del barrio" : surface.label); break;
                }
            }
            return names.ToString();
        }
    }

    public string PreviewText
    {
        get
        {
            if (mission == null || mission.Act != CnAct.Paint) return "Cartel de la torre";
            if (archiveError != null) return archiveError;
            if (cachedPreview != null) return cachedPreview;
            var leader = LeadingPanel();
            if (PreviewDecision == CnDecision.None)
                return cachedPreview = $"Pinta un trazo libre en un panel · {leader?.CoveredCells ?? 0}/{Mathf.Max(2, minimumCells)} zonas.";

            string result;
            switch (leader.role)
            {
                case CiudadNuevaPaintRole.RielMain: result = "Pisar la pieza de RIEL · tu crew gana respeto y crece la rivalidad."; break;
                case CiudadNuevaPaintRole.SidePanel: result = "Respetar la pieza de RIEL · tu firma queda al lado y Lata cuestionará la decisión."; break;
                default: result = "Exponer a Ciudad Clara · la firma falsa queda denunciada ante el barrio."; break;
            }
            return cachedPreview = result + "\nCuenta el panel con más zonas pintadas. En empate, el último ampliado.";
        }
    }

    void Start()
    {
        if (mission == null) mission = FindFirstObjectByType<CiudadNuevaMission>();
        var painter = FindFirstObjectByType<Pintando>();
        string directory = mission != null ? mission.ArtworkFolder :
            Path.Combine(Application.persistentDataPath, CiudadNuevaMission.SaveSlot + ".art");
        OpenArchive(directory,
            painter != null ? painter.StampMaterial : null);
    }

    void OpenArchive(string directory, Material material)
    {
        folder = directory;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var sceneSurfaces = new List<CiudadNuevaPaintSurface>(GetComponentsInChildren<CiudadNuevaPaintSurface>(true));
        sceneSurfaces.AddRange(additionalSurfaces);
        foreach (var surface in sceneSurfaces)
        {
            if (surface == null) continue;
            if (string.IsNullOrWhiteSpace(surface.surfaceId) || !ids.Add(surface.surfaceId))
            {
                Debug.LogError("El muro de graffiti requiere un identificador único: " + surface.name, surface);
                continue;
            }
            surfaces.Add(surface.transform, surface);
            try
            {
                CiudadNuevaPaintArchive.Restore(ArchiveFile(surface), surface, material);
                sequence = Math.Max(sequence, surface.lastExpansion);
                var chunk = surface.GetComponentInChildren<GraffitiSurfaceCanvas>(true);
                if (chunk != null && chunk.GetStampCount() > 0) painted.Add(surface);
            }
            catch (Exception error) when (IsArchiveFailure(error))
            {
                Debug.LogWarning("No se pudo restaurar el graffiti " + surface.surfaceId + ": " + error.Message, surface);
            }
        }
        initialized = true;
        Subscribe();
        foreach (var surface in painted)
            if (surface.role == CiudadNuevaPaintRole.Rooftop) TryCompleteRooftop(surface);
    }

    void OnEnable()
    {
        if (initialized) Subscribe();
    }

    void Subscribe()
    {
        GraffitiSurfaceCanvas.StampApplied += OnPaintApplied;
        if (mission != null) mission.ChapterReset += ClearArchive;
    }

    void OnDisable()
    {
        GraffitiSurfaceCanvas.StampApplied -= OnPaintApplied;
        if (mission != null) mission.ChapterReset -= ClearArchive;
        Flush();
    }

    void OnApplicationPause(bool paused) { if (paused) Flush(); }
    void OnApplicationQuit() => Flush();

    void Update()
    {
        if (dirty.Count == 0) return;
        float now = Time.unscaledTime;
        if (now < nextFlush && (now - lastDeposit < 1.25f || saveWarning)) return;
        Flush();
    }

    void OnPaintApplied(GraffitiSurfaceCanvas canvas, Vector3? directHit)
    {
        if (!surfaces.TryGetValue(canvas.transform.parent, out var surface)) return;
        if (canvas.GetStampCount() == 1 && !painted.Contains(surface)) painted.Add(surface);
        lastDeposit = Time.unscaledTime;
        if (dirty.Count == 0) nextFlush = lastDeposit + 12f;
        dirty.Add(surface);
        if (!directHit.HasValue || mission == null) return;
        bool rooftop = surface.role == CiudadNuevaPaintRole.Rooftop &&
            mission.Has(CnEvent.FirstTagStart) && !mission.Has(CnEvent.FirstTagPainted);
        bool billboard = surface.Decision != CnDecision.None && mission.Act == CnAct.Paint;
        if ((!rooftop && !billboard) || !surface.MarkHit(directHit.Value, cellSizeMetres)) return;

        surface.lastExpansion = ++sequence;
        cachedPreview = null;
        if (rooftop) TryCompleteRooftop(surface);
    }

    void TryCompleteRooftop(CiudadNuevaPaintSurface surface)
    {
        if (mission != null && surface.CoveredCells >= Mathf.Max(2, minimumCells) &&
            mission.Has(CnEvent.FirstTagStart) && !mission.Has(CnEvent.FirstTagPainted) && Flush())
            mission.Signal(CnEvent.FirstTagPainted);
    }

    CiudadNuevaPaintSurface LeadingPanel()
    {
        CiudadNuevaPaintSurface winner = null;
        foreach (var surface in surfaces.Values)
        {
            if (surface.Decision == CnDecision.None || surface.CoveredCells == 0) continue;
            if (winner == null || surface.CoveredCells > winner.CoveredCells ||
                (surface.CoveredCells == winner.CoveredCells && surface.lastExpansion > winner.lastExpansion))
                winner = surface;
        }
        return winner;
    }

    // Called only by the explicit in-world completion interaction.
    public bool TryConfirm()
    {
        if (mission == null || mission.Act != CnAct.Paint) return false;
        CnDecision decision = PreviewDecision;
        return decision != CnDecision.None && Flush() && mission.ConfirmArtwork(decision);
    }

    string ArchiveFile(CiudadNuevaPaintSurface surface) =>
        CiudadNuevaPaintArchive.FileFor(folder, surface.surfaceId);

    static bool IsArchiveFailure(Exception error) =>
        error is IOException || error is UnauthorizedAccessException || error is InvalidDataException;

    public bool Flush()
    {
        if (!initialized || dirty.Count == 0) return true;
        try
        {
            foreach (var surface in dirty)
                if (surface != null) CiudadNuevaPaintArchive.Write(ArchiveFile(surface), surface);
            dirty.Clear();
            saveWarning = false;
            archiveError = null;
            return true;
        }
        catch (Exception error) when (IsArchiveFailure(error))
        {
            if (!saveWarning) Debug.LogWarning("No se pudo guardar la obra: " + error.Message, this);
            archiveError = "La obra sigue aquí. Reintenta guardar antes de confirmar.";
            saveWarning = true;
            nextFlush = Time.unscaledTime + 5f;
            return false;
        }
    }

    public void ClearArchive()
    {
        if (!initialized) return;
        dirty.Clear();
        painted.Clear();
        sequence = 0;
        archiveError = cachedPreview = null;
        saveWarning = false;
        foreach (var surface in surfaces.Values)
        {
            surface.cells.Clear();
            surface.lastExpansion = 0;
            foreach (var chunk in surface.GetComponentsInChildren<GraffitiSurfaceCanvas>(true))
                if (chunk.transform.parent == surface.transform) chunk.ClearStamps();
            // Write an empty archive through the same atomic path as any other save.
            dirty.Add(surface);
        }
        Flush();
    }
}
