using Flowstate.Skating;
using NUnit.Framework;
using UnityEngine;

public sealed class SkatePresentationTests
{
    [Test]
    public void ReapplyingAndDismountRestoresTheGenericRigAndCameraOutputs()
    {
        var player = new GameObject("Skating test rig");
        try
        {
            var rig = Bone(player.transform, "Rig");
            var animator = rig.gameObject.AddComponent<Animator>();
            var hips = Bone(rig, "mixamorig:Hips");
            var chest = Bone(hips, "mixamorig:Spine2");
            Bone(hips, "mixamorig:LeftFoot");
            Bone(hips, "mixamorig:RightFoot");
            var presentation = player.AddComponent<SkatePresentation>();
            presentation.Configure(animator);
            Quaternion initialHips = hips.localRotation, initialChest = chest.localRotation;
            presentation.SetActive(true);
            var telemetry = new SkateTelemetryFrame
            {
                YawRate = 100f, SourceSpeed = 1f, Forward = Vector3.forward, GroundNormal = Vector3.up
            };
            presentation.Step(telemetry, 1f);
            Quaternion first = hips.localRotation;
            Assert.That(Quaternion.Angle(initialHips, first), Is.GreaterThan(1f));
            presentation.Step(telemetry, 1f);
            Assert.That(Quaternion.Angle(first, hips.localRotation), Is.LessThan(0.05f));
            presentation.SetActive(false);
            Assert.That(Quaternion.Angle(initialHips, hips.localRotation), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(initialChest, chest.localRotation), Is.LessThan(0.01f));
            Assert.That(presentation.Roll, Is.Zero);
            Assert.That(presentation.FovOffset, Is.Zero);
        }
        finally { Object.DestroyImmediate(player); }
    }

    static Transform Bone(Transform parent, string name)
    {
        var bone = new GameObject(name).transform;
        bone.SetParent(parent, false);
        return bone;
    }
}
