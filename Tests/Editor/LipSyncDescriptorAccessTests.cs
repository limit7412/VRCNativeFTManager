using System;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using NativeFTManager.Domain;
using NativeFTManager.Infra;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// Lip SyncをFace Tracking経由にする上書きの、Descriptorの読み書き
    /// </summary>
    public class LipSyncDescriptorAccessTests
    {
        private GameObject _root;
        private Mesh _mesh;
        private VRCAvatarDescriptor _descriptor;
        private SkinnedMeshRenderer _renderer;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Avatar");
            _descriptor = _root.AddComponent<VRCAvatarDescriptor>();

            _mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 },
            };
            var deltas = new[] { Vector3.up, Vector3.zero, Vector3.zero };
            _mesh.AddBlendShapeFrame("vrc.v_sil", 100f, deltas, null, null);
            _mesh.AddBlendShapeFrame("vrc.v_aa", 100f, deltas, null, null);

            var body = new GameObject("Body");
            body.transform.SetParent(_root.transform);
            _renderer = body.AddComponent<SkinnedMeshRenderer>();
            _renderer.sharedMesh = _mesh;

            _descriptor.lipSync = VRC_AvatarDescriptor.LipSyncStyle.VisemeBlendShape;
            _descriptor.VisemeSkinnedMesh = _renderer;
            _descriptor.VisemeBlendShapes = new string[FaceTrackingGroupTable.VisemeCount];
            _descriptor.VisemeBlendShapes[0] = "vrc.v_sil";
            _descriptor.VisemeBlendShapes[1] = "vrc.v_gone";
            _descriptor.VisemeBlendShapes[10] = "vrc.v_aa";
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_mesh);
        }

        [Test]
        public void VisemeCount_MatchesTheSdk()
        {
            Assert.That(FaceTrackingGroupTable.VisemeCount, Is.EqualTo((int)VRC_AvatarDescriptor.Viseme.Count));
        }

        [Test]
        public void ReadLipSyncState_ReadsTheModeAndTheVisemesOnTheMesh()
        {
            var state = FaceTrackingDescriptorAccess.ReadLipSyncState(_descriptor);

            Assert.That(state.ModeName, Is.EqualTo(LipSyncFaceTracking.SourceModeName));
            Assert.That(state.Visemes[0], Is.EqualTo("vrc.v_sil"));
            Assert.That(state.Visemes[1], Is.Empty, "メッシュに無いシェイプは写さない");
            Assert.That(state.Visemes[10], Is.EqualTo("vrc.v_aa"));
            Assert.That(state.CopyableVisemeCount, Is.EqualTo(2));
            Assert.That(state.MeshRegistered, Is.False);
            Assert.That(state.MeshNeedsRegistration, Is.True);
            Assert.That(state.FaceTrackingMeshCount, Is.EqualTo(0));
        }

        [Test]
        public void ReadLipSyncState_HasNoVisemes_WithoutALipSyncMesh()
        {
            _descriptor.VisemeSkinnedMesh = null;

            var state = FaceTrackingDescriptorAccess.ReadLipSyncState(_descriptor);

            Assert.That(state.CopyableVisemeCount, Is.EqualTo(0));
            Assert.That(state.MeshRegistered, Is.False);
            Assert.That(state.MeshNeedsRegistration, Is.False, "加えるメッシュが無い");
        }

        [Test]
        public void SwitchLipSyncToFaceTracking_ChangesTheModeAndRegistersTheMesh()
        {
            var state = FaceTrackingDescriptorAccess.ReadLipSyncState(_descriptor);
            Assume.That(state.TargetModeAvailable, "導入されているSDKにViseme Blend Shape Face Trackingが無い");

            FaceTrackingDescriptorAccess.SwitchLipSyncToFaceTracking(_descriptor);
            FaceTrackingDescriptorAccess.SwitchLipSyncToFaceTracking(_descriptor);

            Assert.That(_descriptor.lipSync.ToString(), Is.EqualTo(LipSyncFaceTracking.TargetModeName));
            Assert.That(_descriptor.faceTrackingMeshes, Is.EqualTo(new[] { _renderer }), "二重には加えない");
            // 切り替えた後も、Visemesのトグルが口パクを止める対象を読める
            Assert.That(
                FaceTrackingDescriptorAccess.ReadLipSyncVisemeShapes(_descriptor),
                Is.EquivalentTo(new[] { "vrc.v_sil", "vrc.v_gone", "vrc.v_aa" }));
            Assert.That(
                FaceTrackingDescriptorAccess.ReadLipSyncState(_descriptor).MeshRegistered,
                Is.True);
        }

        [Test]
        public void ModeNames_MatchTheSdkEnum()
        {
            Assert.That(
                Enum.IsDefined(typeof(VRC_AvatarDescriptor.LipSyncStyle), LipSyncFaceTracking.SourceModeName),
                Is.True);
        }
    }
}
