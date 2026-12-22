using UnityEngine;
using UnityEngine.UI;

// A press sheet shared by the cover and the loose leaves underneath it.
// Integrating the tangent along each column keeps the paper length fixed as it turns.
internal sealed class ObraNewsprint : RawImage
{
    const int Columns = 32, Rows = 40;
    float time, strength;
    int leaf;

    public void Pose(float t, float motion, int depth)
    {
        time = t;
        strength = motion;
        leaf = depth;
        SetVerticesDirty();
    }

    static float Ramp(float u) => Mathf.SmoothStep(0,1,u);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float t = time - .034f * leaf;
        float air = 1 - Ramp((t-.62f)/.86f) + Ramp((t-4.42f)/.84f);
        float entry = 1-Ramp((t-.05f)/1.25f);
        float exit = Ramp((t-4.45f)/1.15f);
        float flutter = Mathf.Sin(6.9f*t+leaf*.56f);
        float flap = Mathf.Exp(-4*Mathf.Max(t-1.02f,0))*Mathf.Sin(13*(t-1.02f))*Ramp((t-.92f)/.32f);
        float width = rectTransform.rect.width;
        float height = rectTransform.rect.height;
        float step = height / Rows;
        float yaw = strength*(.75f*entry-.33f*exit+.035f*flutter);
        float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);

        for (int i = 0; i <= Columns; i++)
        {
            float u = (float)i/Columns, x = u-.5f;
            float wave = Mathf.Sin(5*x-t*6.1f+leaf*.42f);
            float hinge = 1-Ramp((t-.46f-u*.22f)/.6f);
            float bend = strength*(2.88f*hinge - .29f*flap + exit*(.35f+.51f*u));
            float y = 0;
            float z = strength*(x*x*95 - 12 + wave*(7+air*46));
            float spine = z;
            // The top is printed first. When the lower half folds upwards its reverse occludes it.
            for (int j = 0; j <= Rows; j++)
            {
                int row = j <= Rows/2 ? Rows/2+j : Rows-j;
                float v = (float)row/Rows;
                bool bottom = j>Rows/2;
                if (j == Rows/2+1) { y=0; z=spine; }
                float tail = Mathf.Abs(2*v-1);
                float curl = (wave*.095f + .48f*air*Mathf.Sin(t*8.2f-4*v+2*x) + .08f)*strength;
                float angle = (bottom ? -bend : .09f*strength) + tail*curl;
                if (j != 0)
                {
                    float d = bottom ? -step : step;
                    y += d*Mathf.Cos(angle);
                    z += d*Mathf.Sin(angle);
                }
                float px = width*x*c + z*s;
                float depth = z*c - width*x*s;
                float focal = 1750/(1750-depth);
                float illumination = .96f-.11f*leaf + .055f*wave +
                    .07f*Mathf.Sin(angle) - .22f*(1-Mathf.Abs(Mathf.Cos(angle)));
                if (!bottom) illumination -= .28f*hinge*strength*tail;
                float shade=Mathf.Clamp01(illumination);
                vh.AddVert(new Vector3(px*focal,y*focal,0), new Color(shade,shade,shade,1),new Vector2(u,v));
            }
        }
        for (int j=0;j<Rows;j++)
        {
            for(int i=0;i<Columns;i++)
            {
                int a=i*(Rows+1)+j;
                if (j==Rows/2) a-=Rows/2;
                int b=(i+1)*(Rows+1)+(a-i*(Rows+1));
                int d=i*(Rows+1)+j+1, e=d+Rows+1;
                if (j<Rows/2) { vh.AddTriangle(a,d,e); vh.AddTriangle(a,e,b); }
                else { vh.AddTriangle(a,b,e); vh.AddTriangle(a,e,d); }
            }
        }
    }
}
