using UnityEngine;

// El cierre de un graffiti rápido al 100 %: la pintura líquida de las fichas da la vuelta a la pieza, salpica y se recoge.
// Queda por delante del muro y se borra sola: no pinta nada.
internal sealed class GraffitiRemate : MonoBehaviour
{
    const float Seconds = 2.7f, LeaveAt = 1.95f;
    static readonly int Beat = Shader.PropertyToID("_Beat"), Leave = Shader.PropertyToID("_Leave");
    Material paint;
    Mesh plane;
    float time;

    public static GraffitiRemate Play(QuickGraffitiPiece piece)
    {
        var shader = Resources.Load<Shader>("Graffiti/Cerco");
        if (!shader || !shader.isSupported) return null;
        var remate = new GameObject("Remate · "+piece.Entry.title,typeof(MeshFilter),typeof(MeshRenderer)).AddComponent<GraffitiRemate>();
        remate.Build(piece,shader);
        return remate;
    }

    void Build(QuickGraffitiPiece piece, Shader shader)
    {
        transform.SetPositionAndRotation(piece.transform.position+piece.transform.forward*.04f,piece.transform.rotation);
        Vector2 hug = piece.Size*.5f+Vector2.one*(.13f*piece.Size.y), half = hug*1.28f+Vector2.one*(.3f*piece.Size.y);
        plane = new Mesh
        {
            name = "Remate",
            vertices = new[] { new Vector3(-half.x,-half.y), new Vector3(half.x,-half.y), new Vector3(half.x,half.y), new Vector3(-half.x,half.y) },
            // El plano mira hacia afuera del muro: visto de frente, su derecha queda a la izquierda.
            uv = new[] { Vector2.right, Vector2.zero, Vector2.up, Vector2.one },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        GetComponent<MeshFilter>().sharedMesh = plane;
        paint = new Material(shader);
        paint.SetVector("_Size",new Vector4(half.x,half.y,hug.x,hug.y));
        paint.SetFloat("_Width",.045f*piece.Size.y);
        paint.SetFloat("_Second",1);
        paint.SetFloat("_Reduced",PlayerPrefs.GetFloat("FS.Menu.Motion",1) < .8f ? 1 : 0);
        var body = GetComponent<MeshRenderer>();
        body.sharedMaterial = paint;
        body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        body.receiveShadows = false;
        body.sortingOrder = short.MaxValue;
        Present();
    }

    void Update()
    {
        time += Time.deltaTime;
        if (time < Seconds) Present();
        else Destroy(gameObject);
    }

    void Present()
    {
        paint.SetFloat(Beat,time);
        paint.SetFloat(Leave,Mathf.SmoothStep(0,1,(time-LeaveAt)/(Seconds-LeaveAt)));
    }

    void OnDestroy()
    {
        Destroy(paint);
        Destroy(plane);
    }
}
