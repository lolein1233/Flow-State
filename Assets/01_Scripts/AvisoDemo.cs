using TMPro;
using UnityEngine;

// Pantalla en negro que avisa que esto es una demo y sólo se va con ENTER. Los textos del inicio se editan en Resources/UI/AvisoDemo.prefab.
[RequireComponent(typeof(CanvasGroup))]
public sealed class AvisoDemo : MonoBehaviour
{
    [SerializeField] TMP_Text titulo, cuerpo;
    [SerializeField] CanvasGroup textos, tecla;
    const float Dark = .35f, Read = .7f, Leave = .45f;
    CanvasGroup all;
    PauseMenuController paused;
    float age, left = -1;
    public bool Leaving => left >= 0;

    // Sin textos, dice lo del prefab.
    public static AvisoDemo Show(string title = null, string body = null)
    {
        var notice = Instantiate(Resources.Load<AvisoDemo>("UI/AvisoDemo"));
        if (title != null) notice.titulo.text = title;
        if (body != null) notice.cuerpo.text = body;
        return notice;
    }

    void Awake()
    {
        all = GetComponent<CanvasGroup>();
        all.alpha = textos.alpha = tecla.alpha = 0;
        paused = PauseMenuController.Instance;
        if (paused) paused.Hold(GetComponent<Canvas>());
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        textos.alpha = Mathf.SmoothStep(0,1,(age-Dark)/Read);
        bool ready = age > Dark+Read;
        // La tecla late despacio para que se note que espera.
        tecla.alpha = ready ? .72f+.28f*Mathf.Cos((age-Dark-Read)*3) : 0;
        if (left < 0 && ready && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) left = 0;
        if (left >= 0) left += Time.unscaledDeltaTime;
        all.alpha = left < 0 ? Mathf.Clamp01(age/Dark) : 1-Mathf.Clamp01(left/Leave);
        if (left >= Leave) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (paused) paused.Release();
    }
}
