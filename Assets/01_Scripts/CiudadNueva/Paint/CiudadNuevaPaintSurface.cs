using System.Collections.Generic;
using UnityEngine;

public enum CiudadNuevaPaintRole { Practice, Rooftop, Free, RielMain, SidePanel, WhiteStrip }

[DisallowMultipleComponent, RequireComponent(typeof(Collider))]
public sealed class CiudadNuevaPaintSurface : MonoBehaviour
{
    [Tooltip("Identificador estable, único dentro del capítulo, usado al guardar la obra.")]
    public string surfaceId;
    public CiudadNuevaPaintRole role;
    [Tooltip("Nombre del muro libre en la libreta.")]
    public string label;

    internal readonly HashSet<Vector3Int> cells = new HashSet<Vector3Int>();
    internal long lastExpansion;
    public int CoveredCells => cells.Count;

    public CnDecision Decision
    {
        get
        {
            switch (role)
            {
                case CiudadNuevaPaintRole.RielMain: return CnDecision.Overpaint;
                case CiudadNuevaPaintRole.SidePanel: return CnDecision.Respect;
                case CiudadNuevaPaintRole.WhiteStrip: return CnDecision.Expose;
                default: return CnDecision.None;
            }
        }
    }

    internal bool MarkHit(Vector3 worldPoint, float cellSize)
    {
        // Metres, even for surfaces built from scaled unit cubes.
        Vector3 localMetres = Quaternion.Inverse(transform.rotation) * (worldPoint - transform.position);
        return cells.Add(Vector3Int.RoundToInt(localMetres / Mathf.Max(0.01f, cellSize)));
    }
}
