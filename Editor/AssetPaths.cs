using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    public static class AssetPaths
    {
        private static readonly char[] InvalidCharacters = Path.GetInvalidFileNameChars();

        private static readonly bool[] InvalidLookup = CreateLookup();

        private static bool[] CreateLookup()
        {
            int size = 0;
            foreach (char c in InvalidCharacters) size = Math.Max(size, c + 1);
            var lookup = new bool[size];
            foreach (char c in InvalidCharacters) lookup[c] = true;
            return lookup;
        }

        public static string ReplaceInvalidCharacters(string name)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            char[] chars = null;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c >= InvalidLookup.Length || !InvalidLookup[c]) continue;
                chars ??= name.ToCharArray();
                chars[i] = '_';
            }
            return chars == null ? name : new string(chars);
        }

        public static string Normalize(string path) =>
            string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/').TrimEnd('/');

        public static bool TryGetAssetPath(string path, out string assetPath)
        {
            assetPath = null;
            if (string.IsNullOrEmpty(path)) return false;
            string full = Normalize(Path.GetFullPath(path));
            string root = Normalize(Path.GetFullPath(Application.dataPath));
            var comparison = Application.platform == RuntimePlatform.LinuxEditor
                ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            if (!full.StartsWith(root + "/", comparison)) return false;
            assetPath = "Assets" + full.Substring(root.Length);
            return true;
        }

        public static bool IsValidSegment(string name) =>
            !string.IsNullOrWhiteSpace(name) && name != "." && name != ".." &&
            name.IndexOfAny(InvalidCharacters) < 0;

        public static void EnsureFolder(string path)
        {
            string[] parts = Normalize(path).Split('/');
            if (parts[0] != "Assets")
                throw new ArgumentException("Expected a folder under Assets.", nameof(path));
            // Check the entire path before creating any part of it.
            for (int i = 1; i < parts.Length; i++)
                if (!IsValidSegment(parts[i]))
                    throw new ArgumentException($"Invalid Assets folder '{path}'.", nameof(path));

            string parent = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = parent + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    // CreateFolder may silently choose another name on collision.
                    if (File.Exists(next) || Directory.Exists(next) ||
                        string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, parts[i])) ||
                        !AssetDatabase.IsValidFolder(next))
                        throw new IOException($"Could not create folder '{next}'.");
                }
                parent = next;
            }
        }
    }
}
