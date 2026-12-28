using FlowState.Menu;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Con la pantalla ya en negro: DEJA TU HUELLA pintado con aerosol y, abajo, el logo del menú pintándose igual que allá.
internal sealed partial class ObraSequence
{
    const float CardSeconds = 9, PhraseAt = .3f, PhraseEnds = 2.7f, LogoAt = 2.1f, CardFade = 8.2f;
    static readonly int Written = Shader.PropertyToID("_Written"), Age = Shader.PropertyToID("_Age");
    RectTransform card;
    CanvasGroup cardFade;
    Material spray;
    GameObject booth;
    MenuLogoMotion living;
    RenderTexture logoPrint;

    void CardShot(float t)
    {
        if (!card) BuildCard();
        spray.SetFloat(Written,1.1f*Mathf.Clamp01((t-PhraseAt)/(PhraseEnds-PhraseAt)));
        spray.SetFloat(Age,t-PhraseAt);
        living.Evaluate(t-LogoAt);
        // En una ventana angosta se achica para caber entera.
        card.localScale = Vector3.one*Mathf.Min(1,screen.rect.width/1700);
        cardFade.alpha = 1-Ease((t-CardFade)/(CardSeconds-CardFade));
    }

    void BuildCard()
    {
        // Queda encima del negro de la película.
        card = Panel("Deja tu huella",screen,0,0,1920,1080);
        cardFade = card.gameObject.AddComponent<CanvasGroup>();
        RawImage Print(string name, float y, Vector2 size)
        {
            var image = Panel(name,card,0,y,size.x,size.y).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }
        var phrase = Print("Frase",190,new(1640,547));
        phrase.texture = Resources.Load<Texture2D>("UI/DejaTuHuella");
        phrase.material = spray = new Material(Resources.Load<Shader>("UI/FraseAerosol"));

        // El logo del menú está hecho en el espacio, no en la interfaz: una cámara aparte, bajo la ciudad, lo filma sobre negro.
        booth = Object.Instantiate(invite.logo,Vector3.down*4000,Quaternion.identity);
        living = booth.GetComponent<MenuLogoMotion>();
        var lens = new GameObject("Cámara del logo").AddComponent<Camera>();
        lens.transform.SetParent(booth.transform,false);
        foreach (var layer in living.layers) layer.material.SetVector("_HeroPosition",lens.transform.position);
        var box = living.layers[0].bounds;
        lens.transform.rotation = Quaternion.LookRotation(box.center-lens.transform.position);
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = Color.black;
        lens.farClipPlane = 40;
        lens.fieldOfView = 2*Mathf.Atan(box.extents.y/Vector3.Distance(box.center,lens.transform.position))*Mathf.Rad2Deg;
        lens.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        lens.targetTexture = logoPrint = new RenderTexture(1536,Mathf.RoundToInt(1536*box.size.y/box.size.x),16);
        Print("Logo",-235,new(1000,1000*box.size.y/box.size.x)).texture = logoPrint;
    }

    void DisposeCard()
    {
        if (!card) return;
        Object.Destroy(card.gameObject);
        Object.Destroy(spray);
        foreach (var layer in living.layers) if (layer) Object.Destroy(layer.material);
        Object.Destroy(booth);
        logoPrint.Release();
        Object.Destroy(logoPrint);
        card = null;
    }
}
