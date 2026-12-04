#if UNITY_INCLUDE_TESTS
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class StealthTests
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void CrouchingKeepsBothCapsuleBasesFixedAndCoverBlocksStanding()
    {
        var root = new GameObject("Stealth test player");
        var cover = new GameObject("Low cover");
        try
        {
            root.transform.position = new Vector3(0, 2000, 0);
            root.transform.localScale = Vector3.one * 1.5f;
            var capsule = root.AddComponent<CharacterController>();
            var legacy = root.AddComponent<CapsuleCollider>();
            capsule.height = legacy.height = 2f;
            capsule.radius = legacy.radius = 0.5f;
            capsule.center = legacy.center = new Vector3(0f, 0.15f, 0f);
            var player = root.AddComponent<FPSController>();
            typeof(FPSController).GetMethod("Awake", Private).Invoke(player, null);
            typeof(FPSController).GetField("stableGrounded", Private).SetValue(player, true);
            var stance = typeof(FPSController).GetMethod("TrySetCrouched", Private);

            cover.transform.position = root.transform.position + Vector3.up * 1.03f;
            cover.AddComponent<BoxCollider>().size = new Vector3(4f, 0.14f, 4f);
            Physics.SyncTransforms();

            Assert.That(stance.Invoke(player, new object[] { true }), Is.EqualTo(true));
            Assert.That(capsule.height, Is.LessThan(2f));
            Assert.That(capsule.center.y - capsule.height * 0.5f, Is.EqualTo(-0.85f).Within(0.001f));
            Assert.That(legacy.center.y - legacy.height * 0.5f, Is.EqualTo(-0.85f).Within(0.001f));
            Assert.That(legacy.height, Is.EqualTo(capsule.height).Within(0.001f));
            Assert.That(stance.Invoke(player, new object[] { false }), Is.EqualTo(false));
            Assert.That(player.IsCrouched, Is.True);

            cover.SetActive(false);
            Physics.SyncTransforms();
            Assert.That(stance.Invoke(player, new object[] { false }), Is.EqualTo(true));
            Assert.That(capsule.height, Is.EqualTo(2f));
            Assert.That(legacy.height, Is.EqualTo(2f));
        }
        finally
        {
            Object.DestroyImmediate(cover);
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void CrouchClipsLoopAndBindToMaikol()
    {
        const string path = "Assets/06_Modelos/MAIKOL/";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path + "MAIKOL.controller");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path + "manolo@Happy Idle.fbx");
        var state = controller.layers[0].stateMachine.states.Single(node => node.state.name == "Crouch").state;
        var blend = (BlendTree)state.motion;
        Assert.That(blend.children.Length, Is.EqualTo(2));

        foreach (ChildMotion child in blend.children)
        {
            var clip = (AnimationClip)child.motion;
            Assert.That(clip.isLooping, Is.True, clip.name);
            var curves = AnimationUtility.GetCurveBindings(clip);
            Assert.That(curves.Length, Is.GreaterThan(0), clip.name);
            Assert.That(curves.All(curve => model.transform.Find(curve.path) != null), Is.True, clip.name);
        }
    }

    [TestCase("Idle", "idle")]
    [TestCase("Walk", "fwd")]
    public void CrouchPreservesExportedPoseWithInPlaceMotion(string motion, string exportedMotion)
    {
        const string path = "Assets/06_Modelos/MAIKOL/";
        var rig = AssetDatabase.LoadAssetAtPath<GameObject>(path + "manolo@Happy Idle.fbx");
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path + "Stealth/MAIKOL_Crouch_" + motion + ".anim");
        string exportPath = path + "crouch_" + exportedMotion + "_loop_unity_fit.fbx";
        var exportedRig = AssetDatabase.LoadAssetAtPath<GameObject>(exportPath);
        var exportedClip = AssetDatabase.LoadAllAssetsAtPath(exportPath).OfType<AnimationClip>()
            .Single(asset => !asset.name.StartsWith("__"));
        var preview = EditorSceneManager.NewPreviewScene();
        var baked = new Mesh();
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(rig, preview);
            var source = (GameObject)PrefabUtility.InstantiatePrefab(exportedRig, preview);
            var targetSkin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var sourceSkin = source.GetComponentInChildren<SkinnedMeshRenderer>();
            var pelvis = sourceSkin.bones.Single(bone => bone.name == "pelvis");
            exportedClip.SampleAnimation(source, 0f);
            Vector3 start = pelvis.position;
            exportedClip.SampleAnimation(source, exportedClip.length);
            Vector3 travel = Vector3.ProjectOnPlane(pelvis.position - start, Vector3.up);
            Assert.That(clip.length, Is.EqualTo(exportedClip.length).Within(0.001f));

            for (int i = 0; i < 20; i++)
            {
                float phase = i / 20f;
                clip.SampleAnimation(model, clip.length * phase);
                exportedClip.SampleAnimation(source, exportedClip.length * phase);
                Bounds targetBounds = GetPoseBounds(targetSkin, baked);
                Bounds sourceBounds = GetPoseBounds(sourceSkin, baked);
                Assert.That(Vector3.Distance(targetBounds.center, sourceBounds.center - travel * phase), Is.LessThan(0.06f), $"Phase {phase}");
                Assert.That(Vector3.Distance(targetBounds.size, sourceBounds.size), Is.LessThan(0.12f), $"Phase {phase}");
                Assert.That(Mathf.Abs(targetBounds.min.y), Is.LessThan(0.02f), $"Floor at phase {phase}");
            }
        }
        finally
        {
            Object.DestroyImmediate(baked);
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    static Bounds GetPoseBounds(SkinnedMeshRenderer skin, Mesh baked)
    {
        skin.BakeMesh(baked);
        Vector3 origin = skin.transform.position;
        Quaternion rotation = skin.transform.rotation;
        Vector3[] vertices = baked.vertices;
        var bounds = new Bounds(origin + rotation * vertices[0], Vector3.zero);
        foreach (Vector3 vertex in vertices)
            bounds.Encapsulate(origin + rotation * vertex);
        return bounds;
    }
}
#endif
