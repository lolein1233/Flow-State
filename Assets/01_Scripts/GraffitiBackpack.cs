using System;
using UnityEngine;

public enum BackpackItem
{
    Aerosol,
    Rodillo,
    Plumon,
    Libreta
}

[DisallowMultipleComponent]
[DefaultExecutionOrder(-150)]
public sealed class GraffitiBackpack : MonoBehaviour
{
    const string PresentationPath = "Graffiti/Mochila";
    const float OpenSeconds = 0.46f;
    const float CloseSeconds = 0.26f;
    const float SelectableProgress = 0.60f;

    [SerializeField] KeyCode openKey = KeyCode.I;
    [SerializeField] KeyCode previousKey = KeyCode.A;
    [SerializeField] KeyCode nextKey = KeyCode.D;
    [SerializeField] KeyCode confirmKey = KeyCode.E;
    [SerializeField] KeyCode cancelKey = KeyCode.Escape;

    static GraffitiBackpack active;
    static int closedFrame = -1;
    public static bool InputBlocked => active != null || closedFrame == Time.frameCount;
    public KeyCode OpenKey => openKey;
    public BackpackItem Equipped { get; private set; }
    public bool IsOpen => active == this;
    public bool SprayEquipped => Equipped == BackpackItem.Aerosol;
    internal GameObject CreateContactTool(Transform parent) => !SprayEquipped && EnsureView()
        ? view.CreateContactTool(Equipped, parent) : null;

    // Útiles que todavía hay que encontrar en la escena. No se ven ni se eligen.
    readonly bool[] locked = new bool[4];
    internal void Lock(BackpackItem item) => locked[(int)item] = true;
    internal void Unlock(BackpackItem item) => locked[(int)item] = false;
    // Lo que la misión pide usar ahora: la mochila se abre sobre ese útil.
    internal BackpackItem? Suggested { get; set; }
    internal void Take(BackpackItem item) => Equip(item, true);
    // Se abre sola y rodea con pintura el útil que toca elegir. Falso si ahora no se puede abrir.
    internal bool Guide(BackpackItem item)
    {
        Guiding = true;
        GuideCut = false;
        return Guiding = TryOpen(item);
    }
    internal bool Guiding { get; private set; }
    // Se cerró sin que el jugador alcanzara a elegir: una pausa o un paso en falso.
    internal bool GuideCut { get; private set; }

    FPSController player;
    GraffitiPainter painter;
    GraffitiQuickPainter quick;
    GraffitiMenuDrawer colors;
    BackpackPresentation view;
    BackpackItem focus;
    BackpackItem? selection;
    Action openChapterNotebook;
    CursorLockMode previousLock;
    bool previousCursor;
    bool closing;
    bool keyboardFocus;
    float progress;
    Vector3 previousMousePosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        active = null;
        closedFrame = -1;
    }

    void Awake()
    {
        player = GetComponent<FPSController>();
        painter = GetComponent<GraffitiPainter>();
        quick = GetComponent<GraffitiQuickPainter>();
        colors = GetComponentInChildren<GraffitiMenuDrawer>(true);
    }

    void Update()
    {
        if (!IsOpen)
        {
            if (!Input.GetKeyDown(openKey)) return;
            if (Suggested is { } hint && IsAvailable(hint)) Guide(hint);
            else TryOpen(Equipped);
            return;
        }

        if (!player.CanUseBackpack || (PauseMenuController.Instance != null && PauseMenuController.Instance.IsPaused))
        {
            FinishClose(false);
            return;
        }

        if (!closing && (Input.GetKeyDown(cancelKey) || Input.GetKeyDown(openKey)))
            BeginClose(null);

        float target = closing ? 0f : 1f;
        // A slow first render of the pocket camera must not skip the opening animation.
        float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        progress = Mathf.MoveTowards(progress, target, deltaTime / (closing ? CloseSeconds : OpenSeconds));
        view.Present(progress, deltaTime);
        if (closing)
        {
            if (progress == 0f) FinishClose(true);
            return;
        }
        if (progress < SelectableProgress) return;

        float scroll = Input.mouseScrollDelta.y;
        if (Input.GetKeyDown(previousKey) || Input.GetKeyDown(KeyCode.LeftArrow) || scroll > 0f)
        {
            keyboardFocus = true;
            MoveFocus(-1);
        }
        else if (Input.GetKeyDown(nextKey) || Input.GetKeyDown(KeyCode.RightArrow) || scroll < 0f)
        {
            keyboardFocus = true;
            MoveFocus(1);
        }
        else if (Input.mousePosition != previousMousePosition)
            keyboardFocus = false;

        bool overObject = view.TryPick(Input.mousePosition, out var hovered) && IsAvailable(hovered);
        if (!keyboardFocus && overObject) Focus(hovered);
        previousMousePosition = Input.mousePosition;

        if (Input.GetMouseButtonDown(0))
        {
            if (overObject)
            {
                Focus(hovered);
                BeginClose(hovered);
            }
        }
        else if (Input.GetKeyDown(confirmKey) && IsAvailable(focus))
            BeginClose(focus);
    }

    public bool TryOpenChapterNotebook(Action openNotebook) => TryOpen(BackpackItem.Libreta, openNotebook);

    bool TryOpen(BackpackItem initial, Action chapterNotebook = null)
    {
        if (InputBlocked || PauseMenuController.GameplayInputBlocked || player == null || !player.CanUseBackpack ||
            !IsAvailable(initial) || (colors != null && colors.IsMenuOpen) ||
            (quick != null && quick.BookOpen) || (painter != null && painter.menuOpen) ||
            (painter != null && painter.sprayResources != null &&
                (painter.sprayResources.IsChangingCan || painter.sprayResources.IsShaking)))
            return false;

        if (!EnsureView()) return false;

        painter?.CancelPaintingForMenu();
        active = this;
        closing = false;
        keyboardFocus = chapterNotebook != null;
        progress = 0f;
        selection = null;
        focus = initial;
        openChapterNotebook = chapterNotebook;
        previousLock = Cursor.lockState;
        previousCursor = Cursor.visible;
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        previousMousePosition = Input.mousePosition;
        view.Show(initial, locked, Guiding);
        return true;
    }

    // Las letras de la mochila, para el resto de los menús.
    internal static BackpackPresentation Lettering => Resources.Load<BackpackPresentation>(PresentationPath);

    bool EnsureView()
    {
        if (view != null) return true;
        var prefab = Resources.Load<BackpackPresentation>(PresentationPath);
        if (prefab == null) return false;
        view = Instantiate(prefab, new Vector3(0f, -12000f, 0f), Quaternion.identity);
        return true;
    }

    bool IsAvailable(BackpackItem item) => !locked[(int)item] && (item != BackpackItem.Libreta || (quick != null && quick.book != null));

    void MoveFocus(int direction)
    {
        var next = focus;
        do next = (BackpackItem)(((int)next + direction + 4) % 4);
        while (next != focus && !IsAvailable(next));
        Focus(next);
    }

    void Focus(BackpackItem item)
    {
        if (focus == item) return;
        focus = item;
        view.SetFocus(item);
        view.PlayFocus();
    }

    void BeginClose(BackpackItem? item)
    {
        selection = item;
        closing = true;
        view.SetFocus(item);
        view.PlayClose();
    }

    void FinishClose(bool applySelection)
    {
        active = null;
        GuideCut = Guiding && !applySelection;
        Guiding = false;
        closedFrame = Time.frameCount;
        view.Hide();
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursor;
        Input.ResetInputAxes();

        if (applySelection && selection.HasValue)
        {
            if (selection.Value == BackpackItem.Libreta)
            {
                Equip(BackpackItem.Aerosol, false);
                if (openChapterNotebook != null) openChapterNotebook();
                else quick.OpenFromBackpack();
            }
            else Equip(selection.Value, true);
        }
        selection = null;
        openChapterNotebook = null;
    }

    void Equip(BackpackItem item, bool selectFreePaint)
    {
        if (selectFreePaint) quick?.SetQuickMode(false);
        // Sólo se ve al pintar: la crea y la guarda GraffitiContactPainter en modo graffiti.
        Equipped = item;
    }

    void OnDisable()
    {
        if (IsOpen) FinishClose(false);
    }

    void OnDestroy()
    {
        if (view != null) Destroy(view.gameObject);
    }
}
