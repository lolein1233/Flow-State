using UnityEngine;

// El cierre de un graffiti rápido al 100 %: la misma pintura líquida que rodea a los útiles da la vuelta a la pieza y se recoge.
// El anillo va casi tendido contra el muro: enmarca el dibujo por fuera, sin taparlo.
internal sealed class GraffitiRemate : MonoBehaviour
{
    const float Seconds = 3.4f, Tilt = 74;
    FichaTrazo liquid;
    Vector3 centre;
    Vector4 stretch;
    float size;
    Quaternion facing;
    float time;

    public static GraffitiRemate Play(QuickGraffitiPiece piece)
    {
        var remate = new GameObject("Remate · "+piece.Entry.title).AddComponent<GraffitiRemate>();
        remate.Build(piece);
        return remate;
    }

    void Build(QuickGraffitiPiece piece)
    {
        liquid = new FichaTrazo(BackpackItem.Aerosol);
        // Lo que mide el anillo por fuera de la pieza; el dibujo ocupa .82 de ancho y .68 de fondo.
        Vector2 hug = piece.Size*.5f+Vector2.one*(.04f*Mathf.Min(piece.Size.x,piece.Size.y));
        float lying = Mathf.Sin(Tilt*Mathf.Deg2Rad);
        size = Mathf.Min(hug.x,hug.y);
        stretch = new Vector4(hug.x/.82f/size,.35f,hug.y/(.68f*lying)/size,1);
        facing = piece.transform.rotation*Quaternion.Euler(-Tilt,0,0);
        // Afuera del muro lo justo para que no se entierre.
        centre = piece.transform.position+piece.transform.forward*(hug.y*Mathf.Cos(Tilt*Mathf.Deg2Rad)/lying+size*.12f);
        // Entra ya corriendo, pegado al último brochazo.
        liquid.Around(centre,size,facing,1.6f,true,.3f,stretch);
    }

    void Update()
    {
        liquid.Around(centre,size,facing,1.6f,time < Seconds-.45f,Time.deltaTime,stretch);
        time += Time.deltaTime;
        if (time > Seconds) Destroy(gameObject);
    }

    void OnDestroy() => liquid?.Dispose();
}
