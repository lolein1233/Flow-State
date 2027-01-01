#if UNITY_INCLUDE_TESTS
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class GraffitiContactTests
{
    const BindingFlags Internal = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    readonly Vector3 origin = new Vector3(53f, 740f, -230f);
    GameObject root;
    BoxCollider wall;
    GraffitiContactPainter contact;
    GraffitiBackpack backpack;
    GraffitiPainter painter;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Pintura de contacto");
        root.transform.position = origin;
        var player = root.AddComponent<FPSController>();
        painter = root.AddComponent<GraffitiPainter>();
        painter.fps = player;
        painter.cam = root.AddComponent<Camera>();
        painter.raycastUI = root.AddComponent<GraffitiRaycastUI>();
        painter.raycastUI.wallLayer = 1 << 3;
        var free = root.AddComponent<Pintando>();
        free.paintLayer = 1 << 3;
        backpack = root.AddComponent<GraffitiBackpack>();
        typeof(FPSController).GetProperty(nameof(FPSController.Backpack)).SetValue(player, backpack);
        contact = root.AddComponent<GraffitiContactPainter>();
        Invoke(typeof(GraffitiContactPainter), "Awake", contact);

        var wallObject = new GameObject("Pared autorizada");
        wallObject.transform.SetParent(root.transform, false);
        wallObject.transform.localPosition = new Vector3(0f, 0f, 1.10f);
        wallObject.layer = 3;
        wall = wallObject.AddComponent<BoxCollider>();
        wall.size = new Vector3(4f, 3f, 0.1f);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(root);

    void Equip(BackpackItem item) =>
        typeof(GraffitiBackpack).GetProperty(nameof(GraffitiBackpack.Equipped)).SetValue(backpack, item);

    Ray Aim(float x, float y = 0f) => new Ray(origin, new Vector3(x, y, 1.05f).normalized);

    static object Invoke(Type type, string method, object instance, params object[] arguments) =>
        type.GetMethod(method, Internal).Invoke(instance, arguments);

    bool Apply(RaycastHit hit) => (bool)Invoke(typeof(GraffitiContactPainter), "ApplyStroke", contact, hit);

    bool TryAim(Ray ray, out RaycastHit hit)
    {
        var arguments = new object[] { ray, 3f, null };
        bool valid = (bool)Invoke(typeof(GraffitiContactPainter), "TryAim", contact, arguments);
        hit = (RaycastHit)arguments[2];
        return valid;
    }

    static int BeginLayer(Transform surface) =>
        (int)Invoke(typeof(GraffitiSurfaceCanvas), "BeginArtworkLayer", null, surface);

    static GraffitiSurfaceCanvas.Stamp GetStamp(GraffitiSurfaceCanvas canvas, int index) =>
        (GraffitiSurfaceCanvas.Stamp)Invoke(typeof(GraffitiSurfaceCanvas), "GetLocalStamp", canvas, index);

    RaycastHit Target(float x)
    {
        // The fixture's parent represents the test player, so use the wall's
        // collider directly for tests of the deposit layer.
        Assert.That(wall.Raycast(Aim(x), out RaycastHit hit, 2f), Is.True);
        return hit;
    }

    [Test]
    public void RollerLeavesAnOpaqueLayerBetweenOlderArtAndTheNextArtwork()
    {
        Equip(BackpackItem.Rodillo);
        int original = BeginLayer(wall.transform);
        Assert.That(Apply(Target(0f)), Is.True);
        var canvas = wall.GetComponentInChildren<GraffitiSurfaceCanvas>();
        var primer = GetStamp(canvas, 0);
        Assert.That(primer.color, Is.EqualTo(new Color32(255, 255, 255, 255)));
        Assert.That(primer.spray.x, Is.EqualTo(-1f));
        Assert.That(canvas.GetComponent<MeshRenderer>().sortingOrder, Is.GreaterThan(original));

        int repaint = BeginLayer(wall.transform);
        Assert.That(repaint, Is.GreaterThan(canvas.GetComponent<MeshRenderer>().sortingOrder));
        Assert.That(canvas.GetStampCount(), Is.EqualTo(1));
    }

    [Test]
    public void RollerSwitchesBetweenWhiteAndBlackAndBothCountAsPrimer()
    {
        Equip(BackpackItem.Rodillo);
        foreach (byte tone in new byte[] { 255, 0, 255 })
        {
            Invoke(typeof(GraffitiContactPainter), "Suspend", contact);
            Assert.That(Apply(Target(0f)), Is.True);
            var canvas = wall.GetComponentInChildren<GraffitiSurfaceCanvas>();
            var stamp = GetStamp(canvas, canvas.GetStampCount() - 1);
            Assert.That(stamp.color, Is.EqualTo(new Color32(tone, tone, tone, 255)));
            Assert.That(stamp.spray.x, Is.EqualTo(-1f));
            Invoke(typeof(GraffitiContactPainter), "SwitchRoller", contact);
        }
    }

    [Test]
    public void FastMarkerStrokeHasContinuousCapsAndKeepsTheSelectedColor()
    {
        Equip(BackpackItem.Plumon);
        painter.currentSprayColor = new Color32(31, 102, 176, 255);
        // Put the collider under a scene root, independent of the player.
        wall.transform.SetParent(null, true);
        try
        {
            Physics.SyncTransforms();
            Assert.That(Apply(Target(-0.48f)), Is.True);
            Assert.That(Apply(Target(0.48f)), Is.True);
            var canvas = wall.GetComponentInChildren<GraffitiSurfaceCanvas>();
            Assert.That(canvas.GetStampCount(), Is.GreaterThan(5));

            var cursor = -0.48f;
            for (int i = 0; i < canvas.GetStampCount(); i++)
            {
                var stamp = GetStamp(canvas, i);
                Assert.That(stamp.spray.x, Is.EqualTo(-2f));
                Assert.That(stamp.color, Is.EqualTo((Color32)painter.currentSprayColor));
                float start = Mathf.Min(stamp.bottomLeft.x, stamp.bottomRight.x);
                float end = Mathf.Max(stamp.bottomLeft.x, stamp.bottomRight.x);
                Assert.That(start, Is.LessThanOrEqualTo(cursor + 0.001f));
                cursor = end;
            }
            Assert.That(cursor, Is.GreaterThan(0.48f));
        }
        finally
        {
            wall.transform.SetParent(root.transform, true);
        }
    }

    [Test]
    public void PhysicalOccluderAndDistanceBothPreventContactPaint()
    {
        Equip(BackpackItem.Plumon);
        wall.transform.SetParent(null, true);
        var barrier = new GameObject("Obstáculo");
        try
        {
            barrier.transform.position = origin + Vector3.forward * 0.60f;
            barrier.AddComponent<BoxCollider>().size = new Vector3(0.33f, 2f, 0.09f);
            Physics.SyncTransforms();
            Assert.That(TryAim(Aim(0f), out _), Is.False);
            Assert.That(TryAim(Aim(0.50f), out RaycastHit near), Is.True);
            Assert.That(near.collider, Is.SameAs(wall));
            Assert.That(TryAim(Aim(1.1f), out RaycastHit far), Is.True);
            Assert.That(Apply(far), Is.False);
            Assert.That(wall.GetComponentInChildren<GraffitiSurfaceCanvas>(), Is.Null);
        }
        finally
        {
            Object.DestroyImmediate(barrier);
            wall.transform.SetParent(root.transform, true);
        }
    }

    [Test]
    public void ContactPaintRetainsBrushTypeWhenTheWallIsRestored()
    {
        var surface = wall.gameObject.AddComponent<CiudadNuevaPaintSurface>();
        Equip(BackpackItem.Rodillo);
        Assert.That(Apply(Target(-0.12f)), Is.True);
        Equip(BackpackItem.Plumon);
        Invoke(typeof(GraffitiContactPainter), "Suspend", contact);
        Assert.That(Apply(Target(0.17f)), Is.True);
        string file = Path.Combine(Application.temporaryCachePath, "contact-" + Guid.NewGuid().ToString("N") + ".bin");
        try
        {
            var archive = typeof(CiudadNuevaPaintSurface).Assembly.GetType("CiudadNuevaPaintArchive", true);
            archive.GetMethod("Write", Internal, null, new[] { typeof(string), typeof(CiudadNuevaPaintSurface) }, null)
                .Invoke(null, new object[] { file, surface });
            var canvas = wall.GetComponentInChildren<GraffitiSurfaceCanvas>();
            Invoke(typeof(GraffitiSurfaceCanvas), "ClearStamps", canvas);
            Invoke(archive, "Restore", null, file, surface, root.GetComponent<Pintando>().StampMaterial);
            var brushTypes = Enumerable.Range(0, canvas.GetStampCount()).Select(i => GetStamp(canvas, i).spray.x);
            Assert.That(brushTypes.ToArray(), Is.EqualTo(new[] { -1f, -2f }));
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
#endif
