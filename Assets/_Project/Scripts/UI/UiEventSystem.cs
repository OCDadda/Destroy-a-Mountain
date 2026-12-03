using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DestroyAMountain.UI
{
    /// <summary>Creates the EventSystem that clickable UI (shop) needs, matching the active input backend.</summary>
    public static class UiEventSystem
    {
        public static void Ensure()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions(); // AddComponent at runtime does not run Reset(), so actions must be assigned
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public static bool IsPointerOverUi() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
