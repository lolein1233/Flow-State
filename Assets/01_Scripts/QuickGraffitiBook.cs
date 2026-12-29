using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>References authored scene objects; never rebuilds or replaces the editable notebook.</summary>
public sealed class QuickGraffitiBook : MonoBehaviour
{
    public GraffitiQuickPainter owner;
    public GameObject canvasRoot;
    public GameObject[] pages;
    public UnityEngine.UI.Button[] artworkButtons;
    public GameObject[] selectionMarks;
    public UnityEngine.UI.Button previousButton;
    public UnityEngine.UI.Button nextButton;
    public UnityEngine.UI.Button closeButton;
    public TMP_Text pageLabel;
    public TMP_Text selectionLabel;
    // Las dos letras del cartel de misión, que las pone ObraMission. Sin ellas, la libreta usa las de la escena.
    internal TMP_FontAsset titles, letters;
    public bool IsOpen { get; private set; }
    public bool PreparesArtwork { get; private set; }
    public event System.Action<int> PageChanged;
    int page;
    PunkMenuMotion motion;
    bool previousCanMove;
    bool exploring;
    CursorLockMode previousLock;
    bool previousCursor;
    // Desde 0, las dobles páginas de piezas de la escena; las negativas son láminas del álbum, que arma BlackbookBinder.
    static readonly int[] Order = { 0, -1, 1, -2, 2, -3, 3, -4, -5 };
    static QuickGraffitiBook explorationBook;
    static int closedExplorationFrame = -1;
    public static bool ExplorationInputBlocked => explorationBook != null || closedExplorationFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetExploration()
    {
        explorationBook = null;
        closedExplorationFrame = -1;
    }

    void Awake()
    {
        motion = canvasRoot.GetComponent<PunkMenuMotion>();
        var pieces = pages;
        pages = System.Array.ConvertAll(Order, n => n >= 0 ? pieces[n] : Plate(-n, pieces[0].transform.parent));
        canvasRoot.SetActive(false);
        for (int i = 0; i < artworkButtons.Length; i++)
        {
            int index = i;
            artworkButtons[i].onClick.AddListener(() => owner.SelectArtwork(index));
        }
        previousButton.onClick.AddListener(() => ChangePage(-1));
        nextButton.onClick.AddListener(() => ChangePage(1));
        closeButton.onClick.AddListener(Close);
    }

    static GameObject Plate(int number, Transform paper)
    {
        var plate = new GameObject("Lámina del álbum " + number, typeof(RectTransform));
        plate.layer = paper.gameObject.layer;
        plate.transform.SetParent(paper, false);
        plate.transform.SetSiblingIndex(0);
        return plate;
    }

    public int Content(int index) => index < Order.Length ? Order[index] : int.MinValue;
    public int PageOf(int artwork) => Mathf.Max(0, System.Array.IndexOf(Order, artwork / 6));

    public void Open()
    {
        OpenAt(PageOf(owner.selectedIndex));
    }

    public void OpenForDrawing()
    {
        if (IsOpen) return;
        PreparesArtwork = true;
        Open();
    }

    public void OpenForExploration(int initialPage, bool preparesArtwork = false)
    {
        if (IsOpen) return;
        PreparesArtwork = preparesArtwork;
        exploring = true;
        explorationBook = this;
        previousLock = Cursor.lockState;
        previousCursor = Cursor.visible;
        owner.player.SetPauseInputSuspended(true);
        OpenAt(initialPage);
    }

    void OpenAt(int initialPage)
    {
        if (IsOpen) return;
        previousCanMove = owner.player.canMove;
        owner.player.canMove = false;
        owner.painter.menuOpen = true;
        IsOpen = true;
        canvasRoot.SetActive(true);
        page = Mathf.Clamp(initialPage, 0, pages.Length - 1);
        Refresh();
        if (motion) motion.OpenBook(page);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        PreparesArtwork = false;
        if (motion && motion.Bound && isActiveAndEnabled) motion.PlayClose();
        else canvasRoot.SetActive(false);
        owner.painter.menuOpen = false;
        owner.player.canMove = previousCanMove;
        owner.NotifyBookClosed();
        if (exploring)
        {
            exploring = false;
            explorationBook = null;
            closedExplorationFrame = Time.frameCount;
            owner.player.SetPauseInputSuspended(false);
            Cursor.lockState = previousLock;
            Cursor.visible = previousCursor;
        }
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void ChangePage(int direction)
    {
        int from = page;
        page = (page + direction % pages.Length + pages.Length) % pages.Length;
        Refresh();
        if (IsOpen && motion) motion.Turn(from, page, System.Math.Sign(direction));
    }

    public int AppendPage(GameObject spread)
    {
        int index = pages.Length;
        System.Array.Resize(ref pages, index + 1);
        pages[index] = spread;
        spread.SetActive(false);
        return index;
    }

    void Update()
    {
        if (!exploring) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.J)) Close();
        else if (Input.GetKeyDown(KeyCode.RightArrow)) ChangePage(1);
        else if (Input.GetKeyDown(KeyCode.LeftArrow)) ChangePage(-1);
    }

    void Refresh()
    {
        for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == page);
        for (int i = 0; i < selectionMarks.Length; i++) selectionMarks[i].SetActive(i == owner.selectedIndex);
        if (pageLabel != null)
            pageLabel.text = "BLACKBOOK  /  " + (page + 1).ToString("00") + " — " + pages.Length.ToString("00");
        if (selectionLabel != null && owner.Selected != null)
            selectionLabel.text = "EN LA LATA: " + owner.Selected.title.ToUpperInvariant();
        if (EventSystem.current != null && Content(page) >= 0)
            EventSystem.current.SetSelectedGameObject(artworkButtons[Content(page) * 6].gameObject);
        else if (EventSystem.current != null && nextButton != null)
            EventSystem.current.SetSelectedGameObject(nextButton.gameObject);
        PageChanged?.Invoke(page);
    }

    void OnDisable() { if (IsOpen) Close(); }
}
