using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tarjeta de teclas al pie de la pantalla: un brochazo cruza, deja el papel y se difumina en el borde salpicado; encima se escribe el título y se timbran las teclas.
// Todo se lee antes de medio segundo. No detiene el juego.
internal sealed class FichaTeclas
{
    static readonly int Beat = Shader.PropertyToID("_Beat"), Size = Shader.PropertyToID("_Size"), Leave = Shader.PropertyToID("_Leave");
    // Medidas del dibujo; en pantalla va a la mitad, para que no tape al jugador. Splash: aire alrededor del papel para la pintura.
    const float Margin = 62, Title = 330, Gap = 44, Height = 214, Splash = 90, Scale = .56f;
    const float LetterAt = .1f, LetterStep = .02f, KeyAt = .15f, KeyStep = .05f, StampSeconds = .14f, LeaveSeconds = .3f;
    readonly GameObject sheet;
    readonly CanvasGroup group;
    readonly RectTransform card;
    readonly Material paper;
    readonly TMP_Text name;
    readonly RectTransform[] stamps;
    readonly CanvasGroup[] faces;
    readonly TMP_Text[] words;
    readonly float seconds, motion;
    float time;

    // teclas: "[SHIFT]  Corre     [ESPACIO]  Salta".
    public FichaTeclas(string titulo, string teclas, Color32 tono, float segundos, TMP_FontAsset rotulo, TMP_FontAsset texto)
    {
        seconds = segundos;
        motion = PlayerPrefs.GetFloat("FS.Menu.Motion",1) < .8f ? 0 : 1;
        sheet = new GameObject("Teclas · "+titulo,typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
        var canvas = sheet.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = sheet.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920,1080);
        group = sheet.GetComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;

        // Cada tecla con su acción debajo, todas en una fila. La columna es tan ancha como lo más largo de las dos.
        var keys = Regex.Matches(teclas,@"\[(.+?)\]\s*([^\[]+)");
        var columns = new float[keys.Count];
        float row = 0;
        for (int i = 0; i < keys.Count; i++)
        {
            columns[i] = Mathf.Max(68,20*keys[i].Groups[1].Length+36,21*keys[i].Groups[2].Value.Trim().Length);
            row += columns[i]+Gap;
        }
        var size = new Vector2(Margin+Title+row+Margin-Gap*.5f,Height);
        var sheetPaper = new GameObject("Papel",typeof(RectTransform)).AddComponent<RawImage>();
        card = sheetPaper.rectTransform;
        card.SetParent(sheet.transform,false);
        card.anchorMin = card.anchorMax = new Vector2(.5f,0);
        card.sizeDelta = size+Vector2.one*Splash*2;
        card.anchoredPosition = new Vector2(0,Height*.5f*Scale+30);
        card.localRotation = Quaternion.Euler(0,0,-1);
        sheetPaper.raycastTarget = false;
        sheetPaper.color = tono;
        paper = new Material(Resources.Load<Shader>("Graffiti/FichaPapel"));
        paper.SetVector(Size,new Vector4(size.x,size.y,Splash));
        paper.SetFloat("_Seed",titulo.Length);
        paper.SetFloat("_Reduced",1-motion);
        sheetPaper.material = paper;

        float x = -size.x*.5f+Margin;
        name = ObraFicha.Words(card,titulo,rotulo,new(x+Title*.5f-Gap*.5f,0),new(Title-Gap,130),88,TextAlignmentOptions.Center);
        name.enableAutoSizing = true;
        name.fontSizeMin = 50;
        name.fontSizeMax = 88;
        name.rectTransform.localRotation = Quaternion.Euler(0,0,3);
        x += Title;
        stamps = new RectTransform[keys.Count];
        faces = new CanvasGroup[keys.Count];
        words = new TMP_Text[keys.Count];
        for (int i = 0; i < keys.Count; i++)
        {
            float middle = x+columns[i]*.5f, wide = Mathf.Max(68,20*keys[i].Groups[1].Length+36);
            stamps[i] = (RectTransform)new GameObject("Tecla",typeof(RectTransform),typeof(CanvasGroup)).transform;
            stamps[i].SetParent(card,false);
            stamps[i].anchoredPosition = new(middle,26);
            faces[i] = stamps[i].GetComponent<CanvasGroup>();
            ObraFicha.Key(stamps[i],texto,keys[i].Groups[1].Value,"",new(-wide*.5f,0),null);
            words[i] = ObraFicha.Words(card,keys[i].Groups[2].Value.Trim(),texto,new(middle,-44),new(columns[i]+Gap,52),42,TextAlignmentOptions.Center);
            words[i].fontStyle = FontStyles.Bold;
            words[i].textWrappingMode = TextWrappingModes.NoWrap;
            x += columns[i]+Gap;
        }
        Tick(false);
    }

    // Falso cuando ya se fue.
    public bool Tick(bool hidden)
    {
        if (!sheet) return false;
        // Sin movimiento, la tarjeta completa sólo se funde.
        group.alpha = hidden ? 0 : motion > 0 ? 1 : Mathf.Clamp01(time/.12f)*Mathf.Clamp01((seconds-time)/.15f);
        float clock = motion > 0 ? time : 9, leave = motion > 0 ? Mathf.Clamp01((time-seconds+LeaveSeconds)/LeaveSeconds) : 0;
        float settle = Mathf.SmoothStep(0,1,(clock-.3f)/.16f), gone = 1-Mathf.Clamp01(leave*3);
        card.localScale = Vector3.one*Scale*Mathf.Lerp(1.02f,1,settle);
        paper.SetFloat(Beat,clock);
        paper.SetFloat(Leave,leave*leave*(3-2*leave));
        name.maxVisibleCharacters = Mathf.Max(0,(int)((clock-LetterAt)/LetterStep));
        name.alpha = gone;
        for (int i = 0; i < stamps.Length; i++)
        {
            // Cada tecla cae grande, se aplasta un poco y queda; su palabra sube justo después.
            float hit = Mathf.Clamp01((clock-KeyAt-KeyStep*i)/StampSeconds), word = Mathf.SmoothStep(0,1,(clock-KeyAt-KeyStep*i-.04f)/.1f);
            stamps[i].localScale = Vector3.one*(hit < .6f ? Mathf.Lerp(1.22f,.96f,hit/.6f) : Mathf.Lerp(.96f,1,(hit-.6f)/.4f));
            faces[i].alpha = hit > 0 ? gone : 0;
            words[i].alpha = word*gone;
            words[i].rectTransform.anchoredPosition = new Vector2(stamps[i].anchoredPosition.x,-44-7*(1-word));
        }
        if (!hidden) time += Time.unscaledDeltaTime;
        if (time < seconds) return true;
        Dispose();
        return false;
    }

    public void Dispose()
    {
        if (paper) Object.Destroy(paper);
        if (sheet) Object.Destroy(sheet);
    }
}
