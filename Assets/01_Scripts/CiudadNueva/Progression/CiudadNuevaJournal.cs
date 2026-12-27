using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Two additional spreads share the existing blackbook's paper, fonts, controls and page order.
public sealed class CiudadNuevaJournal
{
    readonly CiudadNuevaMission mission;
    readonly QuickGraffitiBook book;
    readonly Transform paper;
    readonly GameObject[] collectionHeadings;
    readonly int firstPage;
    readonly TMP_Text current, jobs, findings, art;
    readonly RectTransform map;
    int displayed = -1;
    static readonly CnEvent[] Places = { CnEvent.Accept, CnEvent.Plaza, CnEvent.Rooftops, CnEvent.ServiceRoad, CnEvent.TowerPerimeter, CnEvent.UpperPlatform };
    static readonly string[] PlaceLetters = { "B", "P", "A", "V", "T", "C" };
    static readonly Color Ink = new Color32(44, 27, 56, 255);
    static readonly Color Ochre = new Color32(137, 63, 28, 255);

    public CiudadNuevaJournal(CiudadNuevaMission mission, QuickGraffitiBook book)
    {
        this.mission = mission;
        this.book = book;
        paper = book.pages[0].transform.parent;
        collectionHeadings = new[] { FindHeading("Título"), FindHeading("Instrucciones"), FindHeading("Edición") };
        RectTransform notes = Spread("Ciudad Nueva — Encargo");
        firstPage = book.AppendPage(notes.gameObject);
        Label(notes, "PISAR EL CIELO", new Vector2(-331, 265), new Vector2(530, 80), 43);
        Label(notes, "LA GENTE DEL BARRIO", new Vector2(341, 265), new Vector2(530, 80), 39);
        current = Label(notes, "", new Vector2(-331, -33), new Vector2(530, 480), 28);
        jobs = Label(notes, "", new Vector2(341, -33), new Vector2(530, 480), 25);

        RectTransform district = Spread("Ciudad Nueva — Croquis y pistas");
        book.AppendPage(district.gameObject);
        Label(district, "CROQUIS DEL BARRIO", new Vector2(-331, 265), new Vector2(530, 80), 39);
        Label(district, "RASTROS EN EL MURO", new Vector2(341, 265), new Vector2(530, 80), 39);
        map = Rect(district, "Mapa de puntos físicos", new Vector2(-331, 4), new Vector2(480, 362));
        Label(district, "B  Taller     P  Fuente     A  Azoteas\nV  Vía hundida     T  Torre     C  Cartel", new Vector2(-331,-228), new Vector2(530,95), 23);
        findings = Label(district, "", new Vector2(341,6), new Vector2(530,400), 23);
        art = Label(district, "", new Vector2(341,-253), new Vector2(530,100), 22);
        book.PageChanged += OnPage;
        mission.Changed += Refresh;
    }

    public void Open() => book.OpenForExploration(firstPage, true);
    public void Dispose()
    {
        if (book != null) book.PageChanged -= OnPage;
        if (mission != null) mission.Changed -= Refresh;
    }

    GameObject FindHeading(string name)
    {
        Transform heading = paper.Find(name);
        return heading != null ? heading.gameObject : null;
    }

    void OnPage(int index)
    {
        displayed = index;
        foreach (GameObject heading in collectionHeadings)
            if (heading != null) heading.SetActive(index < firstPage);
        if (book.selectionLabel != null) book.selectionLabel.gameObject.SetActive(index < firstPage);
        Refresh();
    }

    void Refresh()
    {
        if (!book.IsOpen || displayed < firstPage) return;
        if (displayed == firstPage)
        {
            current.text = CiudadNuevaNotes.Objective(mission.State);
            jobs.text = CiudadNuevaNotes.SideJobs(mission.State);
        }
        else
        {
            findings.text = CiudadNuevaNotes.Discoveries(mission.State);
            string inventory = mission.ArtworkSummary;
            art.text = string.IsNullOrEmpty(inventory) ? "" : "MIS OBRAS\n" + inventory;
            DrawMap();
        }
    }

    void DrawMap()
    {
        for (int i = map.childCount - 1; i >= 0; i--)
        {
            map.GetChild(i).gameObject.SetActive(false);
            Object.Destroy(map.GetChild(i).gameObject);
        }
        var positions = new Vector2[Places.Length];
        var visible = new bool[Places.Length];
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < Places.Length; i++)
        {
            foreach (CnMapPin pin in mission.mapPins)
            {
                if (pin.point != Places[i] || pin.anchor == null) continue;
                Vector3 world = pin.anchor.position;
                positions[i] = new Vector2(world.x, world.z);
                min = Vector2.Min(min, positions[i]);
                max = Vector2.Max(max, positions[i]);
                visible[i] = true;
                break;
            }
        }
        if (float.IsInfinity(min.x)) return;
        Vector2 center = (min + max) * 0.5f;
        float scale = Mathf.Min(420f / Mathf.Max(1f, max.x-min.x), 294f / Mathf.Max(1f, max.y-min.y));
        for (int i = 0; i < Places.Length; i++) positions[i] = (positions[i]-center) * scale;
        // The catwalk and sign often share an X/Z footprint. Fan their labels apart on paper.
        for (int i = 0; i < Places.Length; i++)
        {
            if (!visible[i]) continue;
            for (int j = 0; j < i; j++)
                if (visible[j] && (positions[i]-positions[j]).sqrMagnitude < 36f*36f)
                    positions[i] += new Vector2(28, 30);
        }
        // Hand-drawn connections indicate access between landmarks, not individual parkour jumps.
        for (int route = 1; route <= 3; route++)
        {
            if (!visible[route]) continue;
            if (visible[0]) Line(positions[0], positions[route]);
            if (visible[4]) Line(positions[route], positions[4]);
        }
        if (visible[4] && visible[5]) Line(positions[4], positions[5]);
        for (int i = 0; i < Places.Length; i++)
        {
            if (!visible[i]) continue;
            RectTransform marker = Rect(map, PlaceLetters[i], positions[i], new Vector2(35,35));
            Image fill = marker.gameObject.AddComponent<Image>();
            fill.color = mission.Has(Places[i]) ? Ochre : Ink;
            fill.raycastTarget = false;
            TMP_Text letter = Label(marker, PlaceLetters[i], Vector2.zero, marker.sizeDelta, 23);
            letter.color = Color.white;
            letter.alignment = TextAlignmentOptions.Center;
        }
    }

    void Line(Vector2 a, Vector2 b)
    {
        Vector2 direction = b-a;
        RectTransform line = Rect(map, "Trazo", (a+b)*0.5f, new Vector2(direction.magnitude, 3));
        line.localEulerAngles = new Vector3(0,0,Mathf.Atan2(direction.y, direction.x)*Mathf.Rad2Deg);
        Image image = line.gameObject.AddComponent<Image>();
        image.color = new Color32(100, 86, 90, 175);
        image.raycastTarget = false;
    }

    RectTransform Spread(string name)
    {
        var spread = Rect(paper, name, Vector2.zero, ((RectTransform)paper).sizeDelta);
        spread.SetSiblingIndex(0);
        return spread;
    }

    TMP_Text Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize)
    {
        RectTransform rect = Rect(parent, string.IsNullOrEmpty(text) ? "Apuntes" : text, position, size);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = book.pageLabel.font;
        label.fontSize = fontSize;
        label.color = Ink;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.text = text;
        return label;
    }

    static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f,0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
