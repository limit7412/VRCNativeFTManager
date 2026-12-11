using System.Linq;
using NUnit.Framework;
using NativeFTManager.Domain;

namespace NativeFTManager.Tests
{
    /// <summary>
    /// メッシュのシェイプ名からSetを作る対応表の検証
    /// </summary>
    public class ShapeMappingTableTests
    {
        private static readonly string[] ArkitNames = UnifiedExpressionsConversionTable.ArkitNames;

        [Test]
        public void AliasedKeyNames_AreAllUeKeys()
        {
            var keys = FaceTrackingGroupTable.GetKeyNames();

            Assert.That(ShapeMappingTable.GetAliasedKeyNames().Where(name => !keys.Contains(name)), Is.Empty);
        }

        [Test]
        public void GetCandidates_StartsWithTheKeyName()
        {
            Assert.That(
                ShapeMappingTable.GetCandidates("BrowPinchLeft"),
                Is.EqualTo(new[] { "BrowPinchLeft", "BrowDownLeft", "browDownLeft" }));
            Assert.That(ShapeMappingTable.GetCandidates("TongueRoll"), Is.EqualTo(new[] { "TongueRoll" }));
            Assert.That(ShapeMappingTable.GetCandidates("Unknown"), Is.Empty);
        }

        [Test]
        public void FindBlendShapeNames_AssignsArkitShapes()
        {
            var names = ShapeMappingTable.FindBlendShapeNames(ArkitNames);

            Assert.That(names.Length, Is.EqualTo(FaceTrackingGroupTable.KeyCount));
            Assert.That(NameFor(names, "EyeClosedLeft"), Is.EqualTo("eyeBlinkLeft"));
            Assert.That(NameFor(names, "MouthCornerPullRight"), Is.EqualTo("mouthSmileRight"));
            Assert.That(NameFor(names, "JawOpen"), Is.EqualTo("jawOpen"));
            Assert.That(NameFor(names, "LipFunnelUpperLeft"), Is.EqualTo("mouthFunnel"));
            Assert.That(NameFor(names, "TongueRoll"), Is.EqualTo(string.Empty));
        }

        [Test]
        public void FindBlendShapeNames_PrefersUeNames()
        {
            var names = ShapeMappingTable.FindBlendShapeNames(
                new[] { "mouthFunnel", "LipFunnelUpper", "browInnerUp", "BrowInnerUpLeft" });

            Assert.That(NameFor(names, "LipFunnelUpperLeft"), Is.EqualTo("LipFunnelUpper"));
            Assert.That(NameFor(names, "LipFunnelLowerLeft"), Is.EqualTo("mouthFunnel"));
            Assert.That(NameFor(names, "BrowInnerUpLeft"), Is.EqualTo("BrowInnerUpLeft"));
            Assert.That(NameFor(names, "BrowInnerUpRight"), Is.EqualTo("browInnerUp"));
        }

        [Test]
        public void FindBlendShapeNames_FindsCandidatesIgnoringCase_AndKeepsTheMeshSpelling()
        {
            var names = ShapeMappingTable.FindBlendShapeNames(new[] { "EyeBlinkLeft", "JAWOPEN", "jawopen" });

            Assert.That(NameFor(names, "EyeClosedLeft"), Is.EqualTo("EyeBlinkLeft"));
            // 大文字小文字だけが違う名前が複数あるときは、メッシュ上で先にあるもの
            Assert.That(NameFor(names, "JawOpen"), Is.EqualTo("JAWOPEN"));
        }

        [Test]
        public void FindBlendShapeNames_PrefersAnExactCandidate_OverAnEarlierCaseInsensitiveOne()
        {
            // キー名の完全一致（JawOpen）が無くても、別名の完全一致（jawOpen）を大文字小文字違いのキー名より優先する
            var names = ShapeMappingTable.FindBlendShapeNames(new[] { "JAWOPEN", "jawOpen" });

            Assert.That(NameFor(names, "JawOpen"), Is.EqualTo("jawOpen"));
        }

        [Test]
        public void FindBlendShapeNames_IgnoresNullAndEmptyNames()
        {
            var names = ShapeMappingTable.FindBlendShapeNames(new[] { null, string.Empty });

            Assert.That(names.All(name => name == string.Empty), Is.True);
            Assert.That(ShapeMappingTable.FindBlendShapeNames(null).Length, Is.EqualTo(FaceTrackingGroupTable.KeyCount));
        }

        [Test]
        public void FindBlendShapeNames_CanBeTurnedIntoASet()
        {
            var set = ShapeMappedSet.Create(ShapeMappingTable.FindBlendShapeNames(new[] { "jawOpen" }));

            Assert.That(set, Is.Not.Null);
            Assert.That(set.AssignedKeyCount, Is.EqualTo(1));
        }

        private static string NameFor(string[] names, string key)
        {
            int index = FaceTrackingGroupTable.GetKeyNames().ToList().IndexOf(key);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), key);
            return names[index];
        }
    }
}
