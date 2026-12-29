#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class QuickGraffitiTests
{
    readonly List<Object> objects = new List<Object>();
    GameObject Create(string name) { var g = new GameObject(name); objects.Add(g); return g; }
    [TearDown] public void Cleanup()
    {
        foreach (var obj in objects) if (obj != null) Object.DestroyImmediate(obj);
        objects.Clear();
    }

    Material Material => AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Graffiti/QuickGraffitiReveal.mat");
    RaycastHit Wall()
    {
        var wall = Create("Quick graffiti test wall");
        wall.transform.position = new Vector3(500f, 1200f, 1000f);
        var collider = wall.AddComponent<BoxCollider>();
        collider.size = new Vector3(8f, 8f, 0.1f);
        Physics.SyncTransforms();
        Assert.IsTrue(collider.Raycast(new Ray(wall.transform.position - Vector3.forward * 3f, Vector3.forward), out RaycastHit hit, 4f));
        return hit;
    }

    [Test] public void CatalogContainsTheNineteenPiecesAndTheTwoHolograms()
    {
        var catalog = QuickGraffitiBookBuilder.LoadCatalog();
        Assert.That(catalog.Length, Is.EqualTo(21));
        Assert.That(catalog.Select(e=>e.sprite).Distinct().Count(), Is.EqualTo(21));
        Assert.That(catalog.Any(e=>e.rotateArtwork), Is.False);
        foreach (var entry in catalog)
        {
            Assert.That(entry.sprite, Is.Not.Null);
            Assert.That(entry.sprite.name, Is.Not.EqualTo("Blackbook_StickersAtlas_0"));
            Assert.That(entry.Size.x, Is.GreaterThan(0.5f));
            Assert.That(entry.Size.y, Is.LessThan(entry.Size.x * 1.1f));
        }
    }

    [Test] public void PlacementRejectsEdgesAndHorizontalSurfaces()
    {
        RaycastHit hit = Wall();
        var entry = QuickGraffitiBookBuilder.LoadCatalog()[2];
        Assert.IsTrue(GraffitiQuickPainter.CanPlace(hit, entry));
        hit.point += Vector3.right * 3.7f;
        Assert.IsFalse(GraffitiQuickPainter.CanPlace(hit, entry));
        hit.normal = Vector3.up;
        Assert.IsFalse(GraffitiQuickPainter.CanPlace(hit, entry));
    }

    [Test] public void ReleasingPaintPausesAndClickingSamePieceResumesIt()
    {
        var go = Create("Quick graffiti test player");
        go.AddComponent<CharacterController>();
        var fps = go.AddComponent<FPSController>(); fps.enabled = false;
        var painter = go.AddComponent<GraffitiPainter>(); painter.enabled = false;
        var quick = go.AddComponent<GraffitiQuickPainter>(); quick.enabled = false;
        quick.player = fps; quick.painter = painter;
        quick.library = QuickGraffitiBookBuilder.LoadCatalog(); quick.artworkMaterial = Material;
        typeof(GraffitiQuickPainter).GetField("<IsQuickMode>k__BackingField", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(quick, true);
        RaycastHit hit = Wall();
        Assert.IsTrue(quick.TryBegin(hit));
        var piece = quick.CurrentPiece;
        Assert.That(piece.Progress, Is.Zero);
        quick.Advance(0.5f);
        float partial = piece.Progress;
        Assert.That(partial, Is.GreaterThan(0f).And.LessThan(1f));
        quick.StopStroke();
        quick.Advance(4f);
        Assert.That(piece.Progress, Is.EqualTo(partial));
        Assert.IsTrue(quick.TryBegin(hit));
        Assert.That(quick.CurrentPiece, Is.SameAs(piece));
        quick.Advance(0.5f);
        Assert.That(piece.Progress, Is.GreaterThan(partial).And.LessThan(1f));
    }

    // Repasar a mano todo lo que se ve basta: ni el borde vacío ni un roce flojo dejan la pieza en 90 y tantos.
    [Test]
    public void PaintingTheVisibleArtworkByHandReachesTheEnd()
    {
        var wall = Create("Wall for the hand");
        wall.AddComponent<BoxCollider>().size = new Vector3(8f, 8f, .2f);
        Physics.SyncTransforms();
        Assert.IsTrue(Physics.Raycast(new Vector3(0f, 0f, 2f), Vector3.back, out var hit, 5f));
        // Un dibujo redondo: las esquinas de la imagen son aire.
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            texture.SetPixel(x, y, new Vector2(x - 31.5f, y - 31.5f).magnitude < 27f ? Color.white : Color.clear);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one * .5f);
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Graffiti/QuickGraffitiReveal.mat");
        var piece = Create("Hand painted piece").AddComponent<QuickGraffitiPiece>();
        piece.Initialize(new QuickGraffitiEntry { sprite = sprite, width = 2f, paintSeconds = 4f / 2.72f }, material, hit);
        // La mano sólo pasa por el círculo, en seis pasadas separadas y sin quedarse quieta.
        float seconds = 0f;
        for (int turn = 0; turn < 2 && !piece.IsComplete; turn++)
            for (int row = 0; row < 6 && !piece.IsComplete; row++)
            {
                float height = Mathf.Lerp(.85f, .15f, row / 5f), half = Mathf.Sqrt(Mathf.Max(0f, .17f - (height - .5f) * (height - .5f)));
                for (int step = 0; step <= 20 && !piece.IsComplete; step++)
                {
                    float across = Mathf.Lerp(-half, half, (row & 1) == 0 ? step / 20f : 1f - step / 20f);
                    var move = Vector2.Scale(new Vector2(.5f + across, height) - piece.Nozzle, piece.Size);
                    piece.Advance(1f / 40f, new Vector2(-move.x, move.y) + Vector2.one * .002f);
                    seconds += 1f / 40f;
                }
            }
        Object.DestroyImmediate(sprite);
        Object.DestroyImmediate(texture);
        Assert.IsTrue(piece.IsComplete, "Quedó en " + piece.Progress);
        Assert.That(seconds, Is.GreaterThan(1f), "Tampoco se regala");
    }

    // La mano manda: se pinta donde se lleva la lata. Quieta, sigue sola y termina a tiempo.
    [Test] public void TheCanPaintsWhereTheHandGoesAndFinishesOnItsOwn()
    {
        var entry = QuickGraffitiBookBuilder.LoadCatalog()[2];
        var piece = Create("Guided spray test").AddComponent<QuickGraffitiPiece>();
        piece.Initialize(entry, Material, Wall());
        Vector2 before = piece.Nozzle;
        piece.Advance(0.1f, new Vector2(-0.5f, -0.3f));
        Assert.That(piece.Nozzle.x, Is.EqualTo(before.x + 0.5f / piece.Size.x).Within(0.001f), "La derecha del jugador es la izquierda de la pieza");
        Assert.That(piece.Nozzle.y, Is.LessThan(before.y));
        float seconds = 0.1f;
        while (!piece.IsComplete && seconds < 20f) { piece.Advance(1f / 60f); seconds += 1f / 60f; }
        Assert.That(seconds, Is.InRange(entry.Seconds * 0.6f, entry.Seconds * 1.2f));
    }

    // Una pieza de la misión gasta más pintura: sola, demora lo mismo de veces más.
    [Test] public void AMissionPieceTakesMorePaint()
    {
        var entry = QuickGraffitiBookBuilder.LoadCatalog()[2];
        float Seconds(float coats)
        {
            var piece = Create("Coats " + coats).AddComponent<QuickGraffitiPiece>();
            piece.Initialize(entry, Material, Wall(), coats: coats);
            float seconds = 0f;
            while (!piece.IsComplete && seconds < 40f) { piece.Advance(1f / 60f); seconds += 1f / 60f; }
            return seconds;
        }
        float loose = Seconds(1f);
        Assert.That(loose, Is.InRange(7f, 8.2f), "Un 70 % más que los 4,5 s de antes");
        Assert.That(Seconds(2f) / loose, Is.EqualTo(2f).Within(.15f));
        Assert.That(Seconds(2.5f) / loose, Is.EqualTo(2.5f).Within(.2f));
    }

    [Test] public void SprayPathAlternatesDirectionsAcrossTheArtwork()
    {
        Vector2 firstStart = QuickGraffitiPiece.SweepUV(0f);
        const float pass = 1f / QuickGraffitiPiece.Rows;
        Vector2 firstEnd = QuickGraffitiPiece.SweepUV(0.99f * pass);
        Vector2 secondStart = QuickGraffitiPiece.SweepUV(1.01f * pass);
        Vector2 secondEnd = QuickGraffitiPiece.SweepUV(1.99f * pass);
        Assert.That(firstEnd.x, Is.GreaterThan(firstStart.x));
        Assert.That(secondEnd.x, Is.LessThan(secondStart.x));
        Assert.That(secondStart.y, Is.LessThan(firstStart.y));
    }

    GraffitiQuickPainter SizeTestPlayer()
    {
        var go = Create("Resizable graffiti test player");
        go.AddComponent<CharacterController>();
        var fps = go.AddComponent<FPSController>(); fps.enabled = false; fps.EnterGraffitiMode();
        var painter = go.AddComponent<GraffitiPainter>(); painter.enabled = false; painter.fps = fps;
        var quick = go.AddComponent<GraffitiQuickPainter>(); quick.enabled = false;
        quick.player = fps; quick.painter = painter; quick.library = QuickGraffitiBookBuilder.LoadCatalog();
        quick.artworkMaterial = Material;
        typeof(GraffitiQuickPainter).GetField("<IsQuickMode>k__BackingField", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(quick,true);
        return quick;
    }

    [Test] public void WheelResizesWithinBoundsAndLeavesDepositedArtworkUnchanged()
    {
        var quick = SizeTestPlayer();
        var hit = Wall();
        Assert.IsTrue(quick.TryBegin(hit));
        var deposited = quick.CurrentPiece;
        quick.Advance(0.2f);
        Assert.IsFalse(quick.AdjustSize(1f), "Do not distort a piece while spraying it.");
        quick.StopStroke();
        Assert.IsTrue(quick.AdjustSize(1f));
        Assert.That(quick.SelectedSizeMultiplier, Is.GreaterThan(1f));
        Assert.That(deposited.SizeMultiplier, Is.EqualTo(1f));
        quick.AdjustSize(1000f);
        Assert.That(quick.SelectedSizeMultiplier, Is.EqualTo(quick.sizeMultiplierRange.y));
        quick.AdjustSize(-1000f);
        Assert.That(quick.SelectedSizeMultiplier, Is.EqualTo(quick.sizeMultiplierRange.x));
    }

    [Test] public void PreviewSizeAndSprayPathUseTheSameScaledDimensions()
    {
        var entry = QuickGraffitiBookBuilder.LoadCatalog()[2];
        Vector2 original = entry.Size;
        var piece = Create("Scalable preview test").AddComponent<QuickGraffitiPiece>();
        piece.Initialize(entry,Material,Wall(),true);
        piece.SetPreviewSize(1.75f);
        Vector3 bounds = piece.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        Assert.That(bounds.x,Is.EqualTo(original.x*1.75f).Within(0.001f));
        Assert.That(bounds.y,Is.EqualTo(original.y*1.75f).Within(0.001f));
        Vector3 localSweep = piece.transform.InverseTransformPoint(piece.SweepWorldPoint());
        Assert.That(localSweep.x,Is.EqualTo(-bounds.x*0.5f).Within(0.001f));
        Assert.That(entry.Size,Is.EqualTo(original),"Resizing must not change the shared catalog entry.");
    }

    [Test] public void ScaledPlacementStillRejectsWallEdges()
    {
        var hit = Wall(); hit.point += Vector3.right*2.2f;
        var entry = QuickGraffitiBookBuilder.LoadCatalog()[2];
        Assert.IsTrue(GraffitiQuickPainter.CanPlace(hit,entry,1f));
        Assert.IsFalse(GraffitiQuickPainter.CanPlace(hit,entry,2f));
    }

    [Test] public void GraffitiModeRestoresEachHintsPreviousVisibility()
    {
        var go = Create("Hint visibility test player"); go.AddComponent<CharacterController>();
        var fps = go.AddComponent<FPSController>(); fps.enabled = false;
        var visible = Create("Originally visible hint");
        var hidden = Create("Originally hidden hint"); hidden.SetActive(false);
        var visibility = go.AddComponent<GraffitiModeHudVisibility>(); visibility.enabled = false;
        visibility.player = fps; visibility.hideWhilePainting = new[] { visible, hidden };
        fps.EnterGraffitiMode(); visibility.Refresh();
        Assert.IsFalse(visible.activeSelf); Assert.IsFalse(hidden.activeSelf);
        fps.ExitGraffitiMode(); visibility.Refresh();
        Assert.IsTrue(visible.activeSelf); Assert.IsFalse(hidden.activeSelf);
    }

    [Test] public void NotebookAndFreePaintCompositeInDepositOrder()
    {
        RaycastHit hit = Wall();
        hit.collider.gameObject.layer = 31;
        var spray = new Material(Shader.Find("FLOWSTATE/Graffiti/LayeredSprayStamp"));
        objects.Add(spray);
        var texture = new Texture2D(2, 2); objects.Add(texture);
        texture.SetPixels(new[] { Color.green, Color.green, Color.green, Color.green });
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
        objects.Add(sprite);
        var piece = Create("Notebook artwork").AddComponent<QuickGraffitiPiece>();
        piece.gameObject.layer = 31;
        piece.Initialize(new QuickGraffitiEntry { sprite = sprite, width = 2f, paintSeconds = 4f / 2.72f }, Material, hit);
        var cam = Create("Layer test camera").AddComponent<Camera>();
        cam.enabled = false;
        cam.cullingMask = 1 << 31;
        cam.transform.position = hit.point + hit.normal * 3f;
        cam.transform.LookAt(hit.point, Vector3.up);
        cam.orthographic = true;
        cam.orthographicSize = 1.1f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        var target = new RenderTexture(64, 64, 16); objects.Add(target);
        var pixels = new Texture2D(64, 64); objects.Add(pixels);
        cam.targetTexture = target;

        void Spray(Color color)
        {
            var layer = GraffitiSurfaceCanvas.GetOrCreate(hit.collider.transform, spray);
            Assert.IsTrue(layer.AddStamp(hit.point + .012f * hit.normal, hit.normal, Vector3.right,
                2.8f, 2.8f, color, new Vector4(.85f, .98f, .1f, 0f), new Vector4(0f, 38f, 1f, 0f)));
            typeof(GraffitiSurfaceCanvas).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(layer, null);
        }

        void Capture()
        {
            cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
            pixels.Apply();
        }

        RenderTexture previous = RenderTexture.active;
        try
        {
            Spray(Color.red);
            piece.Advance(2f);
            Capture();
            Assert.That(pixels.GetPixel(32, 57).g, Is.GreaterThan(.9f));
            // La plantilla de lo que falta va encima, tenue.
            Assert.That(pixels.GetPixel(32, 9).r, Is.GreaterThan(.8f));
            Assert.That(pixels.GetPixel(32, 9).g, Is.LessThan(.7f));

            Spray(Color.blue);
            Capture();
            Assert.That(pixels.GetPixel(32, 57).b, Is.GreaterThan(.9f));
            piece.Advance(2f);
            Capture();
            Assert.That(pixels.GetPixel(32, 57).b, Is.GreaterThan(.9f));
            Assert.That(pixels.GetPixel(32, 9).g, Is.GreaterThan(.9f));
        }
        finally { RenderTexture.active = previous; cam.targetTexture = null; }
    }

    [Test] public void RevealPaintsPassesRatherThanFadingTheWholeImage()
    {
        var texture = new Texture2D(2,2); objects.Add(texture);
        texture.SetPixels(new[] { Color.white,Color.white,Color.white,Color.white }); texture.Apply();
        var sprite = Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*0.5f);objects.Add(sprite);
        var entry = new QuickGraffitiEntry { sprite=sprite,width=2f,paintSeconds=4f/2.72f };
        var hit = Wall();
        var piece = Create("Reveal test piece").AddComponent<QuickGraffitiPiece>();
        piece.Initialize(entry,Material,hit);
        piece.gameObject.layer=31;
        var cam = Create("Reveal test camera").AddComponent<Camera>(); cam.enabled=false;cam.cullingMask=1<<31;
        cam.transform.position=piece.transform.position+hit.normal*3f;
        cam.transform.LookAt(piece.transform.position,Vector3.up);
        cam.orthographic=true;cam.orthographicSize=1.1f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
        var target=new RenderTexture(64,64,16);objects.Add(target);cam.targetTexture=target;
        var readback=new Texture2D(64,64,TextureFormat.RGBA32,false);objects.Add(readback);
        RenderTexture previous=RenderTexture.active;
        try
        {
            piece.Advance(1f);cam.Render();RenderTexture.active=target;
            readback.ReadPixels(new Rect(0,0,64,64),0,0);readback.Apply();
            Assert.That(readback.GetPixel(32,57).a,Is.GreaterThan(0.5f));
            // Lo que falta sólo se ve calcado, como plantilla.
            Assert.That(readback.GetPixel(32,10).a,Is.InRange(0.02f,0.2f));
            piece.Advance(4f);cam.Render();RenderTexture.active=target;
            readback.ReadPixels(new Rect(0,0,64,64),0,0);readback.Apply();
            Assert.That(readback.GetPixel(32,10).a,Is.GreaterThan(0.95f));
            Assert.IsTrue(piece.IsComplete);
        }
        finally { RenderTexture.active=previous;cam.targetTexture=null; }
    }
}
#endif
