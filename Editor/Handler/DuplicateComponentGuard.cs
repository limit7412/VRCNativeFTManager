using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using NativeFTManager.UseCase;
using static NativeFTManager.Localization;

namespace NativeFTManager.Handler
{
    /// <summary>
    /// 同一アバター内にNativeFTManagerComponentが複数配置された場合に警告するガード。
    /// ビルドは選定ポリシーが選ぶ1つだけを使い、残りを無視する。
    /// どれを残すかは利用者が決めるので、ここでは削除しない。
    /// RuntimeコンポーネントのOnValidateフック経由で呼び出される
    /// </summary>
    [InitializeOnLoad]
    internal static class DuplicateComponentGuard
    {
        // 警告を出したコンポーネント。OnValidateは値を変えるたびに届くので、同じ重複で繰り返し出さない
        private static readonly HashSet<int> Warned = new HashSet<int>();

        static DuplicateComponentGuard()
        {
            NativeFTManagerComponent.EditorOnValidateHook = WarnDuplicateComponents;
        }

        /// <summary>
        /// componentのアバターにManagerが複数あるとき、ビルドが使う1つを返す。重複が無ければnull
        /// </summary>
        internal static NativeFTManagerComponent FindPrimaryOfDuplicates(NativeFTManagerComponent component)
        {
            if (component == null)
            {
                return null;
            }

            var avatarRoot = FindAvatarRootForUniqueness(component);
            if (avatarRoot == null)
            {
                return null;
            }

            var components = CollectComponents(avatarRoot);
            return components.Length <= 1
                ? null
                : ComponentSelection.SelectPrimaryComponent(avatarRoot, components);
        }

        private static void WarnDuplicateComponents(NativeFTManagerComponent component)
        {
            if (component == null)
            {
                return;
            }

            var avatarRoot = FindAvatarRootForUniqueness(component);
            if (avatarRoot == null)
            {
                return;
            }

            var components = CollectComponents(avatarRoot);
            if (components.Length <= 1)
            {
                // 重複が解消されたら、次に重複したときにまた警告できるよう記録を消す
                Warned.Remove(component.GetInstanceID());
                return;
            }

            // OnValidateは編集されたコンポーネントにしか届かないため、
            // 触られた側が使われる側でも、無視される側すべてについて警告する
            var primary = ComponentSelection.SelectPrimaryComponent(avatarRoot, components);
            Warned.Remove(primary.GetInstanceID());
            foreach (var ignored in ComponentSelection.SelectDuplicateComponents(avatarRoot, components))
            {
                if (Warned.Add(ignored.GetInstanceID()))
                {
                    Debug.LogWarning("[NativeFTManager] " + S("guard.log.duplicate", primary.name), ignored);
                }
            }
        }

        private static NativeFTManagerComponent[] CollectComponents(Transform avatarRoot)
        {
            return avatarRoot.GetComponentsInChildren<NativeFTManagerComponent>(true)
                .Where(c => c != null)
                .ToArray();
        }

        private static Transform FindAvatarRootForUniqueness(NativeFTManagerComponent component)
        {
            Transform lastDescriptorRoot = null;
            var cursor = component.transform;

            while (cursor != null)
            {
                if (HasAvatarDescriptor(cursor.gameObject))
                {
                    lastDescriptorRoot = cursor;
                }

                cursor = cursor.parent;
            }

            if (lastDescriptorRoot != null)
            {
                return lastDescriptorRoot;
            }

            return component.transform.root;
        }

        private static bool HasAvatarDescriptor(GameObject go)
        {
            return go != null && go.GetComponent("VRCAvatarDescriptor") != null;
        }
    }
}
