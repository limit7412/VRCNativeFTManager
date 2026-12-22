using System.Collections.Generic;
using System.Linq;

namespace NativeFTManager.Domain
{
    /// <summary>
    /// Blendshapes Set 1件を本製品がどう扱うか
    /// </summary>
    internal enum SetTreatment
    {
        /// <summary>顔のSet。グループに分割し、トグル・感度の倍率・表情補正の対象にする</summary>
        Face,

        /// <summary>
        /// 連動のみのSet。グループに分割してトグルには従わせるが、感度の倍率と表情補正は掛けない。
        /// 耳やしっぽのように、顔以外のシェイプをトラッキングキーで動かすSetに使う
        /// </summary>
        LinkedOnly,

        /// <summary>分割しないSet。そのまま残し、トグルでも切り替えない</summary>
        Kept,
    }

    /// <summary>
    /// Set 1件の扱いと、その決まり方。インスペクタの一覧に出す
    /// </summary>
    internal sealed class SetTreatmentDecision
    {
        public SetTreatmentDecision(string name, SetTreatment automatic, SetTreatment? specified)
        {
            Name = name;
            Automatic = automatic;
            Specified = specified;
        }

        public string Name { get; }

        /// <summary>利用者が指定しないときの扱い</summary>
        public SetTreatment Automatic { get; }

        /// <summary>利用者が名前で指定した扱い。指定が無ければnull</summary>
        public SetTreatment? Specified { get; }

        public SetTreatment Effective => Specified ?? Automatic;
    }

    /// <summary>
    /// Setの扱いを決める
    ///
    /// Modular AvatarのMA Native Facial Trackingなどで、顔以外のメッシュ（耳など）を動かすSetがDescriptorに入ることがある。
    /// そのSetを顔のSetと同じに扱うと、まばたきの補正や感度の倍率が耳のシェイプへ掛かる。
    /// 割り当てたシェイプがどれも顔のメッシュに無く、ほかのFace Tracking Meshにあるものを、連動のみのSetと見なす。
    ///
    /// 判定はSetの中身とメッシュのシェイプ名だけで行い、Setの出どころは見ない。
    /// 利用者がDescriptorへ直接書いた耳のSetも同じに扱うためである。
    /// 顔のメッシュが分からないとき、またはシェイプがどのメッシュにも見つからないときは、従来どおり顔のSetとする。
    /// シェイプがビルド中に足される場合に、インスペクタの時点で連動のみと誤らないためである
    /// </summary>
    internal static class SetTreatmentPlanner
    {
        /// <summary>
        /// Setが、指定したシェイプのどれかをキーかビゼームに割り当てているか
        /// </summary>
        public static bool AssignsAnyShape(FaceTrackingSetData set, ICollection<string> shapes)
        {
            if (set == null || shapes == null || shapes.Count == 0)
            {
                return false;
            }

            return GetAssignedShapes(set).Any(shapes.Contains);
        }

        /// <summary>
        /// 顔を動かすSetがあるか。「シェイプキーを自動でセット」がSetを作るかの判定に使う。
        /// 顔のメッシュのシェイプを1つでも割り当てたSetがあれば、利用者かほかのツールが顔のSetを用意したものと見なす
        /// </summary>
        public static bool HasFaceSet(IEnumerable<FaceTrackingSetData> sets, ICollection<string> faceShapes)
        {
            return sets != null && sets.Any(set => AssignsAnyShape(set, faceShapes));
        }

        /// <summary>
        /// 利用者が指定しないときの扱い
        /// </summary>
        /// <param name="set">判定するSet</param>
        /// <param name="faceShapes">顔のメッシュにあるシェイプ名。顔のメッシュが分からなければnull</param>
        /// <param name="otherShapes">顔以外のFace Tracking Meshにあるシェイプ名</param>
        public static SetTreatment GetAutomatic(
            FaceTrackingSetData set,
            ICollection<string> faceShapes,
            ICollection<string> otherShapes)
        {
            if (faceShapes == null || faceShapes.Count == 0)
            {
                return SetTreatment.Face;
            }

            if (AssignsAnyShape(set, faceShapes))
            {
                return SetTreatment.Face;
            }

            return AssignsAnyShape(set, otherShapes) ? SetTreatment.LinkedOnly : SetTreatment.Face;
        }

        /// <summary>
        /// 利用者が名前で指定した扱い。指定が無ければnull。
        /// 複数の一覧に同じ名前があるときは、分割しない、顔のSet、連動のみの順に優先する。
        /// 分割しないの一覧は以前の版からあり、そこへ入れた名前の挙動を変えないためである
        /// </summary>
        public static SetTreatment? GetSpecified(
            string name,
            ICollection<string> keptNames,
            ICollection<string> faceNames,
            ICollection<string> linkedOnlyNames)
        {
            if (name == null)
            {
                return null;
            }

            if (keptNames != null && keptNames.Contains(name))
            {
                return SetTreatment.Kept;
            }

            if (faceNames != null && faceNames.Contains(name))
            {
                return SetTreatment.Face;
            }

            if (linkedOnlyNames != null && linkedOnlyNames.Contains(name))
            {
                return SetTreatment.LinkedOnly;
            }

            return null;
        }

        /// <summary>
        /// Setごとの扱いを決める。並びは渡したSetの順
        /// </summary>
        public static IReadOnlyList<SetTreatmentDecision> Decide(
            IEnumerable<FaceTrackingSetData> sets,
            ICollection<string> faceShapes,
            ICollection<string> otherShapes,
            ICollection<string> keptNames,
            ICollection<string> faceNames,
            ICollection<string> linkedOnlyNames)
        {
            var decisions = new List<SetTreatmentDecision>();
            foreach (var set in sets ?? Enumerable.Empty<FaceTrackingSetData>())
            {
                if (set == null)
                {
                    continue;
                }

                decisions.Add(new SetTreatmentDecision(
                    set.Name,
                    GetAutomatic(set, faceShapes, otherShapes),
                    GetSpecified(set.Name, keptNames, faceNames, linkedOnlyNames)));
            }

            return decisions;
        }

        /// <summary>
        /// 連動のみとして扱うSetの名前
        /// </summary>
        public static HashSet<string> GetLinkedOnlyNames(IEnumerable<SetTreatmentDecision> decisions)
        {
            return new HashSet<string>(
                (decisions ?? Enumerable.Empty<SetTreatmentDecision>())
                .Where(decision => decision.Name != null && decision.Effective == SetTreatment.LinkedOnly)
                .Select(decision => decision.Name));
        }

        private static IEnumerable<string> GetAssignedShapes(FaceTrackingSetData set)
        {
            for (int key = 0; key < FaceTrackingGroupTable.KeyCount; key++)
            {
                var shape = set.GetBlendShapeName(key);
                if (shape != null)
                {
                    yield return shape;
                }
            }

            for (int viseme = 0; viseme < FaceTrackingGroupTable.VisemeCount; viseme++)
            {
                var shape = set.GetVisemeBlendShapeName(viseme);
                if (shape != null)
                {
                    yield return shape;
                }
            }
        }
    }
}
