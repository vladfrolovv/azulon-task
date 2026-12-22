using UnityEngine;

namespace AzulonTask.UI
{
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
