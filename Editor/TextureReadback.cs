using System;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    public static class TextureReadback
    {
        /// <summary>Read a GPU texture as linear RGBA32. The caller owns and must destroy the copy.</summary>
        public static Texture2D CreateLinearCopy(Texture source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            int width = Mathf.Max(1, source.width);
            int height = Mathf.Max(1, source.height);
            var previous = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(source, buffer);
                RenderTexture.active = buffer;
                copy = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                copy.Apply(false, false);
                return copy;
            }
            catch
            {
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
    }
}
