using TMPro;
using UnityEngine;

public sealed class CiudadNuevaWorldCue : MonoBehaviour
{
    static readonly Color32 WaypointMint = new Color32(109, 255, 205, 255);
    static readonly Color32 WaypointLilac = new Color32(216, 162, 255, 255);

    [SerializeField] CanvasGroup panel;
    [SerializeField] TMP_Text caption;
    [SerializeField, TextArea] string message;

    [Header("Burbuja de interacción · Misión 01")]
    [Tooltip("Selecciona el objeto 03 y usa Edit Collider para ajustar dónde se puede tomar la mochila.")]
    [SerializeField] BoxCollider pickupZone;
    [Tooltip("Selecciona el objeto 05 para ajustar la salida del pasaje después de pintar.")]
    [SerializeField] BoxCollider exitZone;

    internal bool InPickupZone(Vector3 point) => Contains(pickupZone, point);
    internal bool InExitZone(Vector3 point) => Contains(exitZone, point);

    static bool Contains(BoxCollider zone, Vector3 point) =>
        zone != null && zone.enabled && zone.gameObject.activeInHierarchy &&
        (zone.ClosestPoint(point) - point).sqrMagnitude < 0.000001f;

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        DrawZone(pickupZone, WaypointMint, "E · Tomar mochila");
        DrawZone(exitZone, WaypointLilac, "E · Ir a la obra");
    }

    static void DrawZone(BoxCollider zone, Color color, string label)
    {
        if (zone == null || (Application.isPlaying && !zone.gameObject.activeInHierarchy)) return;
        var matrix = Gizmos.matrix;
        var previous = Gizmos.color;
        Gizmos.matrix = zone.transform.localToWorldMatrix;
        Gizmos.color = color;
        Gizmos.DrawWireCube(zone.center, zone.size);
        Gizmos.DrawLine(zone.center, Vector3.zero);
        Gizmos.matrix = matrix;
        Gizmos.color = previous;
        UnityEditor.Handles.Label(zone.transform.TransformPoint(zone.center + Vector3.up * zone.size.y * 0.5f), label);
    }
#endif

    Vector3 panelScale;
    Vector3 panelOrigin;
    float alpha;
    RastroPintura trail;

    public bool IsVisible => (trail != null && trail.Visible) || (panel.gameObject.activeSelf && alpha > 0.01f);

    void Awake()
    {
        panelScale = panel.transform.localScale;
        panelOrigin = panel.transform.localPosition;
        panel.alpha = 0f;
        panel.gameObject.SetActive(false);
    }

    public void ShowNearby(Camera view, Vector3 playerPosition, float range)
    {
        if ((playerPosition - transform.position).sqrMagnitude <= range * range)
            Show(view, transform.position, message);
        else
            Hide();
    }

    public void Show(Camera view, Vector3 point, string text)
    {
        if (!TryFaceCamera(view, point, out float depth)) return;
        if (caption.text != text) caption.text = text;
        float distanceScale = Mathf.Clamp(depth / 6.5f, 0.66f, 4.4f);
        panel.transform.localScale = panelScale * distanceScale * Mathf.Lerp(0.88f, 1f, alpha);
        panel.transform.localPosition = panelOrigin + Vector3.up * Mathf.Lerp(-0.12f, 0f, alpha);
    }

    public void ShowWaypoint(Camera view, CharacterController body, Transform waypoint, Vector3? position = null, float size = 1f)
    {
        if (!view || !body || !body.enabled || !waypoint) { Hide(true); return; }
        if (alpha > 0f) SetOpacity(0f);
        trail ??= new RastroPintura(transform);
        trail.Draw(view, body.bounds, waypoint, position ?? waypoint.position, size);
    }

    void OnDisable() => trail?.Hide();
    void OnDestroy() => trail?.Dispose();

    bool TryFaceCamera(Camera view, Vector3 point, out float depth)
    {
        Vector3 screen = view.WorldToViewportPoint(point);
        depth = screen.z;
        if (depth <= 0f || screen.x < -0.06f || screen.x > 1.06f || screen.y < -0.06f || screen.y > 1.06f)
        {
            Hide();
            return false;
        }

        transform.SetPositionAndRotation(point, view.transform.rotation);
        SetOpacity(Mathf.MoveTowards(alpha, 1f, Time.unscaledDeltaTime * 5f));
        return true;
    }

    public void Hide(bool immediate = false)
    {
        trail?.Hide();
        SetOpacity(immediate ? 0f : Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 7f));
    }

    void SetOpacity(float value)
    {
        alpha = value;
        if (panel.alpha != value) panel.alpha = value;
        bool visible = value > 0f;
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
    }
}
