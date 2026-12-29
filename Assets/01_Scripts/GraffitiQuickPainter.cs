using TMPro;
using UnityEngine;

[DefaultExecutionOrder(-75)]
[DisallowMultipleComponent]
public sealed class GraffitiQuickPainter : MonoBehaviour
{
    public FPSController player;
    public GraffitiPainter painter;
    public QuickGraffitiBook book;
    public Material artworkMaterial;
    public QuickGraffitiEntry[] library;
    [Header("Tamaño con rueda - Antes de pintar")]
    public Vector2 sizeMultiplierRange = new Vector2(0.4f, 2.5f);
    [Range(0.01f, 0.5f)] public float sizeChangePerStep = 0.12f;
    [SerializeField] float selectedSizeMultiplier = 1f;
    [Min(1)] public int maximumPieces = 128;
    [Tooltip("Metros que recorre la lata sobre la pared por cada paso del mouse mientras se pinta.")]
    [SerializeField, Min(0f)] float handTravel = .1f;
    public int selectedIndex;
    // Cuánta más pintura pide ese muro para darse por listo. Lo dice la misión; sin ella, una pieza pide lo justo.
    internal System.Func<RaycastHit,float> PaintNeeded;
    GraffitiMenuDrawer drawer;
    QuickGraffitiPiece preview;
    QuickGraffitiEntry previewEntry;
    QuickGraffitiPiece currentPiece;
    GraffitiRemate remate;
    int pieceCount;
    int menuClosedFrame = -1;
    int selectedFrame = -1;
    bool pendingNotebookArtwork;
    // Lo que hace la mano mientras se pinta, en la misma tarjeta del inicio. La misión presta sus letras.
    internal TMP_FontAsset cardTitle, cardText;
    FichaTeclas card;
    string cardKeys;
    int cardFrame;
    float cardSince;

    public bool IsQuickMode { get; private set; }
    public bool StrokeActive { get; private set; }
    // Ya eligió un diseño y falta entrar a pintar.
    public bool HasPreparedArtwork => pendingNotebookArtwork;
    public bool MenuClosedThisFrame => menuClosedFrame == Time.frameCount;
    public bool BookOpen => book != null && book.IsOpen;
    public QuickGraffitiPiece CurrentPiece => currentPiece;
    public float SelectedSizeMultiplier => selectedSizeMultiplier;
    public QuickGraffitiEntry Selected => library != null && library.Length > 0
        ? library[Mathf.Clamp(selectedIndex, 0, library.Length - 1)] : null;

    void Awake()
    {
        if (player == null) player = GetComponent<FPSController>();
        if (painter == null) painter = GetComponent<GraffitiPainter>();
        drawer = GetComponentInChildren<GraffitiMenuDrawer>(true);
    }

    void Update()
    {
        if (PauseMenuController.GameplayInputBlocked) return;
        if (player == null || !player.IsGraffitiMode())
        {
            if (IsQuickMode) SetQuickMode(false);
            return;
        }

        if (pendingNotebookArtwork)
        {
            pendingNotebookArtwork = false;
            SetQuickMode(true, false);
        }

        if (BookOpen)
        {
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Escape)) book.Close();
            else if (Input.GetKeyDown(KeyCode.RightArrow)) book.ChangePage(1);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) book.ChangePage(-1);
        }
        if (Input.mouseScrollDelta.y != 0f) AdjustSize(Input.mouseScrollDelta.y);
    }

    public bool AdjustSize(float wheelSteps)
    {
        if (wheelSteps == 0f || !IsQuickMode || BookOpen || StrokeActive || player == null || !player.IsGraffitiMode() ||
            (painter != null && (painter.menuOpen || painter.IsPainting))) return false;
        float minimum = Mathf.Max(0.05f, Mathf.Min(sizeMultiplierRange.x, sizeMultiplierRange.y));
        float maximum = Mathf.Max(minimum, Mathf.Max(sizeMultiplierRange.x, sizeMultiplierRange.y));
        selectedSizeMultiplier = Mathf.Clamp(selectedSizeMultiplier * Mathf.Pow(1f + sizeChangePerStep, wheelSteps), minimum, maximum);
        if (preview != null) preview.SetPreviewSize(selectedSizeMultiplier);
        return true;
    }

    public void SetQuickMode(bool quick)
    {
        pendingNotebookArtwork = false;
        SetQuickMode(quick, true);
    }

    void SetQuickMode(bool quick, bool openBook)
    {
        if (quick && (player == null || !player.IsGraffitiMode() || Selected == null || book == null)) return;
        if (painter != null) painter.CancelPaintingForMenu();
        if (drawer != null && drawer.IsMenuOpen) drawer.CloseMenu();
        if (BookOpen) book.Close();
        IsQuickMode = quick;
        StrokeActive = false;
        if (quick && openBook) OpenBook();
        else HidePreview();
    }

    public void OpenFromBackpack()
    {
        if (book == null || player == null) return;
        if (player.IsGraffitiMode())
        {
            painter?.CancelPaintingForMenu();
            book.OpenForDrawing();
            HidePreview();
        }
        else book.OpenForExploration(book.PageOf(selectedIndex), true);
    }

    public void OpenBook()
    {
        if (!IsQuickMode || book == null) return;
        if (painter != null) painter.CancelPaintingForMenu();
        book.Open();
        HidePreview();
    }

    public void NotifyBookClosed()
    {
        menuClosedFrame = Time.frameCount;
        selectedFrame = Time.frameCount;
    }

    public void SelectArtwork(int index)
    {
        if (library == null || index < 0 || index >= library.Length) return;
        selectedIndex = index;
        selectedFrame = Time.frameCount;
        bool fromBackpack = book != null && book.PreparesArtwork;
        if (BookOpen) book.Close();
        if (!fromBackpack || player == null) return;
        if (player.IsGraffitiMode()) SetQuickMode(true, false);
        else pendingNotebookArtwork = true;
    }

    public bool CanStartThisFrame => selectedFrame != Time.frameCount && !BookOpen;

    public static bool CanPlace(RaycastHit hit, QuickGraffitiEntry entry, float sizeMultiplier = 1f)
    {
        if (hit.collider == null || entry == null || entry.sprite == null || Mathf.Abs(hit.normal.y) > 0.65f) return false;
        Quaternion orientation = Quaternion.LookRotation(hit.normal, QuickGraffitiPiece.SurfaceUp(hit.normal));
        Vector2 half = entry.Size * (Mathf.Max(0.01f, sizeMultiplier) * 0.48f);
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                Vector3 point = hit.point + orientation * new Vector3(half.x * x, half.y * y, 0f);
                if (!hit.collider.Raycast(new Ray(point + hit.normal * 0.12f, -hit.normal), out RaycastHit support, 0.24f) ||
                    Vector3.Dot(support.normal, hit.normal) < 0.9f) return false;
            }
        return true;
    }

    // Apuntando a una pieza a medias se sigue con ella.
    bool Resumes(RaycastHit hit) => currentPiece != null && !currentPiece.IsComplete && currentPiece.Entry == Selected &&
        Mathf.Approximately(currentPiece.SizeMultiplier, selectedSizeMultiplier) && currentPiece.Surface == hit.collider &&
        Vector3.Distance(currentPiece.transform.position, hit.point) < currentPiece.Size.x * 0.6f;

    public bool TryBegin(RaycastHit hit)
    {
        if (!IsQuickMode || !CanStartThisFrame || artworkMaterial == null || !CanPlace(hit, Selected, selectedSizeMultiplier)) return false;
        if (!Resumes(hit))
        {
            if (pieceCount >= maximumPieces) return false;
            var obj = new GameObject("Graffiti rápido - " + Selected.title);
            currentPiece = obj.AddComponent<QuickGraffitiPiece>();
            currentPiece.Initialize(Selected, artworkMaterial, hit, sizeMultiplier: selectedSizeMultiplier, coats: PaintNeeded?.Invoke(hit) ?? 1f);
            pieceCount++;
        }
        StrokeActive = true;
        HidePreview();
        return true;
    }

    public bool Advance(float seconds)
    {
        if (!StrokeActive || currentPiece == null) return false;
        // La mano guía la lata; si se queda quieta, la lata sigue sola por lo que falta.
        currentPiece.Advance(seconds, new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * (handTravel * Mathf.Max(1f, currentPiece.SizeMultiplier)));
        if (painter != null && painter.sprayCan != null)
            painter.sprayCan.SetQuickPaintGesture(new Vector2(1f - 2f * currentPiece.Nozzle.x, 2f * currentPiece.Nozzle.y - 1f), true);
        if (!currentPiece.IsComplete) return false;
        StrokeActive = false;
        remate = GraffitiRemate.Play(currentPiece);
        ReputationSystem.AddCityImpact(5f);
        return true;
    }

    public void StopStroke()
    {
        StrokeActive = false;
        if (painter != null && painter.sprayCan != null) painter.sprayCan.SetQuickPaintGesture(Vector2.zero, false);
    }

    // Hasta dónde llega el chorro y qué tan ancho pega.
    internal (float distance, float width) StrokeReach(Vector3 from) => (Vector3.Distance(from, currentPiece.SweepWorldPoint()), currentPiece.Brush * 1.5f);

    public Ray StrokeRay()
    {
        Vector3 origin = painter.sprayCan != null ? painter.sprayCan.GetNozzleRay().origin : painter.cam.transform.position;
        return new Ray(origin, (currentPiece.SweepWorldPoint() - origin).normalized);
    }

    public void RefreshPreview()
    {
        if (!IsQuickMode && player != null && player.IsGraffitiMode() && painter != null && !painter.menuOpen && painter.raycastUI != null)
            ShowCard("GRAFFITI", "[CLIC]  Pinta     [Q]  Color     [TAB]  Boquilla     " + BagKey, painter.SurfaceCapacityReached ? "Muro lleno" :
                painter.raycastUI.CanPaint() ? "Libre" : painter.raycastUI.CanDetectGraffitiSurface() ? "Acércate" : "Apunta al muro");
        bool active = IsQuickMode && player != null && player.IsGraffitiMode() && !PauseMenuController.GameplayInputBlocked;
        if (!active || BookOpen || painter == null || painter.raycastUI == null || Selected == null || artworkMaterial == null)
        { HidePreview(); return; }
        if (StrokeActive)
        {
            HidePreview();
            ShowFill();
            return;
        }
        if (remate)
        {
            // Recién terminada se mira sola, sin la próxima encima.
            HidePreview();
            return;
        }
        Ray ray = painter.GetSprayRay();
        bool hitWall = Physics.Raycast(ray, out RaycastHit hit, painter.MaximumPaintDistance,
            painter.raycastUI.wallLayer, QueryTriggerInteraction.Ignore);
        bool resumes = hitWall && Resumes(hit);
        bool valid = hitWall && CanPlace(hit, Selected, selectedSizeMultiplier) && pieceCount < maximumPieces;
        if (resumes) ShowFill();
        else ShowCard("TU PIEZA", "[CLIC]  Pinta     [RUEDA]  Tamaño     " + BagKey,
            valid ? "Al " + Mathf.RoundToInt(selectedSizeMultiplier * 100f) + " %" : "Busca más muro");
        if (!hitWall || resumes || currentPiece != null && currentPiece.Settling) { HidePreview(); return; }
        if (preview == null || previewEntry != Selected)
        {
            if (preview != null) Destroy(preview.gameObject);
            previewEntry = Selected;
            preview = new GameObject("Vista previa - Graffiti rápido").AddComponent<QuickGraffitiPiece>();
            preview.Initialize(Selected, artworkMaterial, hit, true, selectedSizeMultiplier);
        }
        preview.gameObject.SetActive(true);
        preview.SetPreviewPose(hit, valid);
    }

    internal string BagKey => "[" + (player.Backpack != null ? player.Backpack.OpenKey.ToString() : "I") + "]  Mochila";

    // La plantilla a medias: se mantiene el clic y el mouse la va rellenando.
    void ShowFill() => ShowCard("TU PIEZA", "[CLIC]  Mantén     [MOUSE]  Mueve", "Rellénala");

    // La pide en cada cuadro quien tiene la herramienta en la mano; si nadie la pide, se va.
    // Qué falta, cuánto va y cómo se guarda lo dice el cartel de objetivo: aquí no se repite.
    internal void ShowCard(string title, string keys, string line)
    {
        cardFrame = Time.frameCount;
        if (keys == cardKeys) cardSince = Time.unscaledTime;
        // Rozar el borde de una pieza a medias no la cambia de ida y vuelta.
        else if (card != null && Time.unscaledTime - cardSince < .3f) return;
        else
        {
            DropCard();
            cardKeys = keys;
            cardSince = Time.unscaledTime;
            var lettering = GraffitiBackpack.Lettering;
            card = new FichaTeclas(title, keys, float.PositiveInfinity,
                cardTitle ? cardTitle : lettering.TitleFont, cardText ? cardText : lettering.TextFont);
        }
        card.Say(line);
    }

    void DropCard()
    {
        card?.Dispose();
        card = null;
        cardKeys = null;
    }

    void LateUpdate()
    {
        if (card == null) return;
        bool hidden = PauseMenuController.GameplayInputBlocked || GraffitiBackpack.InputBlocked || BookOpen;
        if (hidden) cardFrame = Time.frameCount;
        if (Time.frameCount - cardFrame > 1) DropCard();
        else card.Tick(hidden);
    }

    void HidePreview() { if (preview != null) preview.gameObject.SetActive(false); }
    void OnDisable()
    {
        if (BookOpen) book.Close();
        StopStroke();
        HidePreview();
        DropCard();
    }
    void OnDestroy() { if (preview != null) Destroy(preview.gameObject); }
}
