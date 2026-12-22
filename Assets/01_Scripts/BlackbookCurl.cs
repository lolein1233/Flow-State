using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Bend all printed layers in the same page coordinates, including rotated decals.
// Leave UI transforms and hit rectangles untouched once the sheet is down.
[DisallowMultipleComponent]
public sealed class BlackbookCurl : BaseMeshEffect
{
    Transform page;
    TMP_Text label;
    float projection, lift, side;
    Matrix4x4 toPage, fromPage;

    public void Bind(Transform sheet)
    {
        page = sheet;
        label = GetComponent<TMP_Text>();
        if (label) label.OnPreRenderText += WarpLetters;
    }

    protected override void OnDestroy()
    {
        if (label) label.OnPreRenderText -= WarpLetters;
        base.OnDestroy();
    }

    public void Pose(float angle)
    {
        side = Mathf.Sign(angle);
        projection = Mathf.Cos(angle * Mathf.Deg2Rad);
        lift = Mathf.Abs(Mathf.Sin(angle * Mathf.Deg2Rad));
        if (label) label.havePropertiesChanged = true;
        graphic.SetVerticesDirty();
    }

    void Prepare()
    {
        toPage = page.worldToLocalMatrix * transform.localToWorldMatrix;
        fromPage = toPage.inverse;
    }

    Vector3 Project(Vector3 local)
    {
        var v = toPage.MultiplyPoint3x4(local);
        float x = side * v.x;
        float t = x / 709f;
        // The strip around the six punches wraps around the wire while the
        // fore-edge rises towards the viewer. Keep the holes open edge-on.
        float radius = x - 30f;
        float curl = .92f * lift * lift * radius * Mathf.Exp(-Mathf.Abs(radius) / 103f);
        float bow = 88f * lift * t * (1f - t);
        v.x = side * ((x + bow) * projection + curl);
        v.y += lift * (.185f * t * v.y + 7f * lift * (1f - t));
        return fromPage.MultiplyPoint3x4(v);
    }

    void WarpLetters(TMP_TextInfo info)
    {
        if (lift <= 0 || !page) return;
        Prepare();
        for (int m = 0; m < info.materialCount; ++m)
        {
            var mesh = info.meshInfo[m];
            for (int i = 0; i < mesh.vertexCount; ++i)
                mesh.vertices[i] = Project(mesh.vertices[i]);
        }
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (lift <= 0 || !page || label || vh.currentVertCount == 0) return;
        Prepare();
        var v = UIVertex.simpleVert;
        // Stock and the large photographs are quads. Subdivide across the
        // spine so the page curves even when the art has only four corners.
        if (vh.currentVertCount == 4 && graphic is RawImage)
        {
            UIVertex a = v, b = v, c = v, d = v;
            vh.PopulateUIVertex(ref a, 0);
            vh.PopulateUIVertex(ref b, 1);
            vh.PopulateUIVertex(ref c, 2);
            vh.PopulateUIVertex(ref d, 3);
            float width = Mathf.Abs(toPage.MultiplyVector(d.position - a.position).x);
            int strips = Mathf.Clamp(Mathf.CeilToInt(width / 12), 1, 72);
            vh.Clear();
            for (int i = 0; i <= strips; i++)
            {
                float t = i / (float)strips;
                v = a;
                v.position = Project(Vector3.Lerp(a.position, d.position, t));
                v.uv0 = Vector4.Lerp(a.uv0, d.uv0, t);
                vh.AddVert(v);
                v = b;
                v.position = Project(Vector3.Lerp(b.position, c.position, t));
                v.uv0 = Vector4.Lerp(b.uv0, c.uv0, t);
                vh.AddVert(v);
                if (i == 0) continue;
                int k = 2 * i;
                vh.AddTriangle(k - 2, k - 1, k + 1);
                vh.AddTriangle(k - 2, k + 1, k);
            }
            return;
        }
        for (int i = 0; i < vh.currentVertCount; ++i)
        {
            vh.PopulateUIVertex(ref v, i);
            v.position = Project(v.position);
            vh.SetUIVertex(v, i);
        }
    }
}
