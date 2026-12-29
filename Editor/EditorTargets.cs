using UnityEditor;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    public static class EditorTargets
    {
        public static GameObject GameObjectOf(Object target) =>
            target is Component component && component != null ? component.gameObject : target as GameObject;

        public static bool IsInLoadedScene(GameObject target)
        {
            if (target == null) return false;
            var scene = target.scene;
            return scene.IsValid() && scene.isLoaded;
        }

        // Display only. The root is included and sibling names need not be unique.
        public static string DisplayPath(Transform target, Transform root = null)
        {
            if (target == null) return string.Empty;
            var parent = root != null && target.IsChildOf(root) ? root.parent : null;
            return AnimationUtility.CalculateTransformPath(target, parent);
        }

        public static void Ping(Object target, bool select)
        {
            if (target == null) return;
            if (select) Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }

        public static int BeginUndoGroup(string name)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return group;
        }
    }
}
