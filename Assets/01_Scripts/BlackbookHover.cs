using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The hit area never moves. The ink, print and drop shadow animate separately.
public sealed class BlackbookHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Button button;
    RectTransform sticker, shadow;
    RawImage burst, underline;
    Shadow cyan, magenta;
    Vector3 scale;
    Vector2 position;
    Quaternion rotation;
    float amount, motion, side;
    bool over;

    public void Bind(RectTransform art, RawImage drop, RawImage spray, RawImage stroke, float motionScale)
    {
        button = GetComponent<Button>();
        sticker = art;
        scale = art.localScale;
        position = art.anchoredPosition;
        rotation = art.localRotation;
        shadow = drop.rectTransform;
        burst = spray;
        underline = stroke;
        motion = motionScale;
        side = Mathf.Sign(((RectTransform)transform).anchoredPosition.x);

        // UI Shadow duplicates only opaque sprite pixels, preserving the cutout.
        cyan = art.gameObject.AddComponent<Shadow>();
        magenta = art.gameObject.AddComponent<Shadow>();
        cyan.effectColor = new Color32(0,242,208,255);
        magenta.effectColor = new Color32(255,30,97,255);
        float width = Mathf.Max(art.rect.width,art.rect.height)*scale.x;
        float height = Mathf.Min(art.rect.width,art.rect.height)*scale.y;
        burst.rectTransform.sizeDelta = new Vector2(width+182,height+10);
        // Keep the artwork that overhangs the mount responsive too.
        float overhang = Mathf.Abs(position.x) + width*.5f - button.image.rectTransform.rect.width*.5f;
        if (overhang>0)
            button.image.raycastPadding = side<0 ? new Vector4(-overhang,0,0,0) : new Vector4(0,0,-overhang,0);
        burst.rectTransform.localRotation = Quaternion.Euler(0,0,side*3);
        Paint(0);
    }

    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e) => over = false;

    void Update()
    {
        float target = over && button.IsInteractable() ? 1 : 0;
        if (amount == target) return;
        Paint(Mathf.MoveTowards(amount,target,Time.unscaledDeltaTime*(target>0?3.8f:8f)));
    }

    void OnDisable()
    {
        over = false;
        if (sticker && burst && underline && shadow && cyan && magenta) Paint(0);
    }

    void Paint(float value)
    {
        amount = value;
        bool visible = value>0;
        cyan.enabled = magenta.enabled = visible;
        float hit = Mathf.Sin(Mathf.PI*Mathf.Clamp01(value*1.65f))*motion;
        float rise = Mathf.SmoothStep(0,1,Mathf.Clamp01(value*2.9f));
        float pop = (.092f*rise + .077f*hit)*motion;
        sticker.localScale = scale * (1+pop);
        sticker.localRotation = rotation * Quaternion.Euler(0,0,-side*(1.7f*rise+3*hit)*motion);
        sticker.anchoredPosition = position + new Vector2(-side*7,11)*(rise+hit*.5f)*motion;
        shadow.anchoredPosition = new Vector2(6+6*pop,-8-73*pop);
        float offset = (4*rise+6*hit)/scale.x;
        cyan.effectDistance = new Vector2(-offset,offset*.64f);
        magenta.effectDistance = new Vector2(offset,-offset*.78f);

        // Vertex red drives the wipe and green drives the impact strokes.
        burst.rectTransform.anchoredPosition = sticker.anchoredPosition;
        burst.color = new Color(Mathf.Clamp01(value*2.1f),hit,0,rise);
        underline.color = new Color(value,0,0,rise);
    }
}
