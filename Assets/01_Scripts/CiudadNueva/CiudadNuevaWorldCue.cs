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
    CiudadNuevaWaypointGraphic waypointArrow;
    CiudadNuevaWaypointGraphic waypointEcho;
    Transform currentWaypoint;
    float waypointTime;

    public bool IsVisible => panel.gameObject.activeSelf && alpha > 0.01f;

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

    public void ShowWaypoint(Camera view, Transform waypoint)
    {
        bool wasHidden = !panel.gameObject.activeSelf;
        if (!TryFaceCamera(view, waypoint.position, out float depth)) return;

        if (waypointArrow == null)
        {
            // The route uses icon artwork inside the existing world-space canvas.
            foreach (Transform child in panel.transform)
                child.gameObject.SetActive(false);
            waypointEcho = CreateArrow("Eco de ruta", WaypointLilac);
            waypointArrow = CreateArrow("Flecha de ruta", WaypointMint);
        }

        if (wasHidden || currentWaypoint != waypoint)
        {
            currentWaypoint = waypoint;
            waypointTime = 0f;
        }
        waypointTime += Time.unscaledDeltaTime;

        float arrival = Mathf.Clamp01(waypointTime / 0.38f);
        float pop = Mathf.Lerp(0.75f, 1f, 1f - Mathf.Pow(1f - arrival, 3f))
            + 0.18f * Mathf.Sin(arrival * Mathf.PI) * arrival;
        float bob = 0.5f - 0.5f * Mathf.Cos(waypointTime * 4.4f);
        float beat = Mathf.Repeat(waypointTime, 1.4f) / 1.4f;

        panel.transform.localPosition = panelOrigin;
        panel.transform.localScale = panelScale * Mathf.Clamp(depth / 6.5f, 0.50f, 4.8f);
        waypointArrow.rectTransform.anchoredPosition = Vector2.up * (4f + 5f * bob + 11f * (1f - arrival));
        waypointArrow.rectTransform.localScale = Vector3.one * pop;
        waypointEcho.rectTransform.anchoredPosition = waypointArrow.rectTransform.anchoredPosition
            + Vector2.up * Mathf.Lerp(33f, 21f, beat);
        waypointEcho.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.64f, 0.84f, beat);
        waypointEcho.canvasRenderer.SetAlpha(0.72f * Mathf.Sin(beat * Mathf.PI));
    }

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

    CiudadNuevaWaypointGraphic CreateArrow(string objectName, Color color)
    {
        var arrow = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(CiudadNuevaWaypointGraphic))
            .GetComponent<CiudadNuevaWaypointGraphic>();
        arrow.rectTransform.SetParent(panel.transform, false);
        arrow.rectTransform.sizeDelta = new Vector2(64f, 56f);
        arrow.color = color;
        arrow.raycastTarget = false;
        return arrow;
    }

    public void Hide(bool immediate = false) =>
        SetOpacity(immediate ? 0f : Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 7f));

    void SetOpacity(float value)
    {
        alpha = value;
        if (panel.alpha != value) panel.alpha = value;
        bool visible = value > 0f;
        if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
    }
}
