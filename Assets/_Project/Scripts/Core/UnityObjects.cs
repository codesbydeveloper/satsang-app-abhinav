namespace SatsangSpark.Core
{
    /// <summary>Destroying Unity objects the code made itself (textures, temporary copies), safe in play mode and edit mode.</summary>
    public static class UnityObjects
    {
        /// <summary>
        /// Destroys <paramref name="obj"/>: Object.Destroy while playing (end of the frame), Object.DestroyImmediate in edit
        /// mode (EditMode tests, editor windows), where Destroy is not allowed and logs an error. Null is ignored.
        /// </summary>
        public static void Release(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (UnityEngine.Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
