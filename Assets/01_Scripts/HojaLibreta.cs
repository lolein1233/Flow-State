using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Una hoja arrancada de la libreta, suelta en el viento. El papel y sus letras se doblan juntos.
internal sealed class HojaLibreta : RawImage
{
    public const float Width = 590, Height = 764;
    const int Columns = 24, Rows = 32;

    internal struct Vuelo
    {
        public Vector2 at;
        public Quaternion turn;
        // air: cuánto la sacude el viento, de 0 a 1. bend: 0 si va plana, con el movimiento reducido.
        public float size, air, bend, clock;

        Vector3 Bent(Vector2 point)
        {
            float u = point.x/Width, v = point.y/Height, corner = Mathf.Max(0,u-v-.4f), low = Mathf.Max(0,-u-v-.62f);
            float depth = bend*(-(150*air+330)*corner*corner-260*low*low+88*u*u-26*Mathf.Sin(3.4f*u-2.2f*v-clock*1.6f)-84*air*Mathf.Sin(5.2f*u+3.4f*v-clock*6.4f)+170*air*u*u);
            return turn*new Vector3(point.x,point.y,depth);
        }

        public Vector3 Place(Vector2 point)
        {
            var spot = Bent(point)*size;
            float near = 1700/(1700+spot.z);
            return new Vector3(at.x+spot.x*near,at.y+spot.y*near,0);
        }

        Vector3 Normal(Vector2 point)
        {
            var from = Bent(point);
            return Vector3.Cross(Bent(point+Vector2.up*8)-from,Bent(point+Vector2.right*8)-from).normalized;
        }

        // Por el reverso no se lee nada.
        public bool Shows(Vector2 point) => Normal(point).z < -.02f;

        // La luz entra por arriba a la izquierda.
        public float Light(Vector2 point)
        {
            var normal = Normal(point);
            return normal.z < 0 ? Mathf.Clamp01(.42f+.62f*Vector3.Dot(normal,new Vector3(-.42f,.36f,-.83f))) : .46f;
        }
    }

    Vuelo pose;

    public static HojaLibreta Make(Transform parent, Material stock, Color tone, int wear)
    {
        var sheet = new GameObject("Hoja",typeof(RectTransform)).AddComponent<HojaLibreta>();
        sheet.transform.SetParent(parent,false);
        sheet.raycastTarget = false;
        sheet.material = stock;
        sheet.color = tone;
        // BlackbookStock lee en la parte entera de las UV qué papel es (1, hoja derecha) y cuál de sus desgastes lleva.
        sheet.uvRect = new Rect(1.0001f,wear+.0001f,.9998f,.9998f);
        return sheet;
    }

    public void Pose(Vuelo next)
    {
        pose = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        for (int i = 0; i <= Columns; i++)
            for (int j = 0; j <= Rows; j++)
            {
                var uv = new Vector2((float)i/Columns,(float)j/Rows);
                var point = new Vector2((uv.x-.5f)*Width,(uv.y-.5f)*Height);
                float light = pose.Light(point);
                // El lado por donde la arrancaron.
                if (i == 0) point.x += 11*Mathf.Repeat(Mathf.Sin(j*12.9898f)*43758.547f,1);
                vh.AddVert(pose.Place(point),new Color(color.r*light,color.g*light,color.b*light,color.a),uvRect.min+Vector2.Scale(uv,uvRect.size));
                if (i == Columns || j == Rows) continue;
                int a = i*(Rows+1)+j, b = a+Rows+1;
                vh.AddTriangle(a,a+1,b+1);
                vh.AddTriangle(a,b+1,b);
            }
    }

    // Las letras siguen el doblez.
    public static void Warp(TMP_Text words, Vuelo pose)
    {
        var info = words.textInfo;
        foreach (var letter in info.characterInfo)
        {
            if (!letter.isVisible) continue;
            var corners = info.meshInfo[letter.materialReferenceIndex].vertices;
            int first = letter.vertexIndex;
            if (first+3 >= corners.Length) continue;
            bool front = pose.Shows((corners[first]+corners[first+2])*.5f);
            for (int j = first; j < first+4; j++) corners[j] = front ? pose.Place(corners[j]) : Vector3.zero;
        }
        words.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
}
