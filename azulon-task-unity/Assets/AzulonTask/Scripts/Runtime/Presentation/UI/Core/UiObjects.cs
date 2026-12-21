using UnityEngine;

namespace AzulonTask.UI
{
    /// <summary>Object helpers that also work when editor tools drive the UI outside Play mode.</summary>
    public static class UiObjects
    {
        public static void Destroy(Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
