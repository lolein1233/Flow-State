using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CiudadNuevaWorldCue : MonoBehaviour
{
    static readonly Color32 WaypointMint = new Color32(109, 255, 205, 255);

    [SerializeField] CanvasGroup panel;
    [SerializeField] TMP_Text caption;
    [SerializeField, TextArea] string message;

    [Header("Burbuja de interacción · Misión 01")]
    [Tooltip("Selecciona el objeto 03 y usa Edit Collider para ajustar dónde se puede tomar el objeto.")]
    [SerializeField] BoxCollider pickupZone;

    [Tooltip("Tamaño de la burbuja en pantalla. 1 es el original.")]
    [SerializeField, Range(.3f, 1.5f)] float tamano = .8f;

    // Pide un pulso del rastro sin esperar al siguiente.
    const KeyCode PulseKey = KeyCode.V;

    [Header("Rastro de aerosol")]
    [Tooltip("Opacidad de la máscara que marca el final del rastro.")]
    [SerializeField, Range(.1f, 1)] float opacidadMascara = .9f;

    internal bool InPickupZone(Vector3 point) => Contains(pickupZone, point);

    static bool Contains(BoxCollider zone, Vector3 point) =>
        zone != null && zone.enabled && zone.gameObject.activeInHierarchy &&
        (zone.ClosestPoint(point) - point).sqrMagnitude < 0.000001f;

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (pickupZone) DrawZone(pickupZone, WaypointMint, "E · " + pickupZone.name);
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
    Material front;
    RastroPintura trail;

    internal float PulseAge => trail != null ? trail.PulseAge : -1;
    internal float PulseFade => trail != null ? trail.PulseFade : 1;

    public bool IsVisible => (trail != null && trail.Visible) || (panel.gameObject.activeSelf && alpha > 0.01f);

    void Awake()
    {
        panelScale = panel.transform.localScale;
        panelOrigin = panel.transform.localPosition;
        panel.alpha = 0f;
        if (pickupZone) DrawOverEverything();
        panel.gameObject.SetActive(false);
    }

    // Lo que se puede tomar se lee siempre, aunque el personaje quede delante.
    void DrawOverEverything()
    {
        const int always = (int)UnityEngine.Rendering.CompareFunction.Always;
        int test = Shader.PropertyToID("unity_GUIZTestMode");
        front = new Material(Graphic.defaultGraphicMaterial);
        front.SetInt(test,always);
        foreach (var shape in panel.GetComponentsInChildren<Image>(true)) shape.material = front;
        foreach (var word in panel.GetComponentsInChildren<TMP_Text>(true)) word.fontMaterial.SetInt(test,always);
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
        panel.transform.localScale = panelScale * tamano * distanceScale * Mathf.Lerp(0.88f, 1f, alpha);
        panel.transform.localPosition = panelOrigin + Vector3.up * Mathf.Lerp(-0.12f, 0f, alpha);
    }

    public void ShowWaypoint(Camera view, CharacterController body, Transform waypoint, Vector3? position = null, float size = 1f,
        Transform[] via = null, int from = 0, int to = 0, bool stampOnly = false, bool climb = false)
    {
        if (!view || !body || !body.enabled || !waypoint) { Hide(true); return; }
        if (alpha > 0f) SetOpacity(0f);
        trail ??= new RastroPintura(transform);
        trail.Draw(view, body.bounds, waypoint, position ?? waypoint.position, size, opacidadMascara, Input.GetKeyDown(PulseKey), via, from, to, climb);
        if (stampOnly) trail.HideStroke();
    }

    void OnDisable() => trail?.Hide();
    void OnDestroy()
    {
        trail?.Dispose();
        if (front) Destroy(front);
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
