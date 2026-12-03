// Compile-check stubs ONLY (never shipped, not under Assets/). Mirror the small API surface we use from packages.
namespace TMPro
{
    public enum FontStyles { Normal = 0, Bold = 1 }
    public enum TextAlignmentOptions { TopLeft, Top, TopRight, Left, Center, Right, Bottom }
    public class TextMeshProUGUI : UnityEngine.UI.Graphic
    {
        public string text { get; set; }
        public float fontSize { get; set; }
        public FontStyles fontStyle { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public float outlineWidth { get; set; }
        public UnityEngine.Color32 outlineColor { get; set; }
        public bool richText { get; set; }
    }
}
namespace UnityEngine.UI
{
    public class Graphic : UnityEngine.MonoBehaviour
    {
        public UnityEngine.Color color { get; set; }
        public bool raycastTarget { get; set; }
        public UnityEngine.RectTransform rectTransform => null;
    }
    public class Image : Graphic { }
    public class CanvasScaler : UnityEngine.MonoBehaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize }
        public ScaleMode uiScaleMode;
        public UnityEngine.Vector2 referenceResolution;
        public float matchWidthOrHeight;
    }
    public abstract class LayoutGroup : UnityEngine.MonoBehaviour
    {
        public UnityEngine.RectOffset padding { get; set; }
        public UnityEngine.TextAnchor childAlignment { get; set; }
    }
    public abstract class HorizontalOrVerticalLayoutGroup : LayoutGroup
    {
        public bool childControlHeight { get; set; }
        public bool childControlWidth { get; set; }
        public bool childForceExpandHeight { get; set; }
        public bool childForceExpandWidth { get; set; }
        public float spacing { get; set; }
    }
    public class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class LayoutElement : UnityEngine.MonoBehaviour
    {
        public float minWidth { get; set; }
        public float minHeight { get; set; }
        public float preferredWidth { get; set; }
        public float preferredHeight { get; set; }
        public float flexibleWidth { get; set; }
        public float flexibleHeight { get; set; }
    }
    public class ContentSizeFitter : UnityEngine.MonoBehaviour
    {
        public enum FitMode { Unconstrained, MinSize, PreferredSize }
        public FitMode horizontalFit { get; set; }
        public FitMode verticalFit { get; set; }
    }
    public class RectMask2D : UnityEngine.MonoBehaviour { }
    public class GraphicRaycaster : UnityEngine.MonoBehaviour { }
    public class Selectable : UnityEngine.MonoBehaviour
    {
        public bool interactable { get; set; }
        public Graphic targetGraphic { get; set; }
    }
    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEngine.Events.UnityEvent { }
        public ButtonClickedEvent onClick { get; set; }
    }
    public class ScrollRect : UnityEngine.MonoBehaviour
    {
        public enum MovementType { Unrestricted, Elastic, Clamped }
        public UnityEngine.RectTransform content { get; set; }
        public UnityEngine.RectTransform viewport { get; set; }
        public bool horizontal { get; set; }
        public bool vertical { get; set; }
        public MovementType movementType { get; set; }
        public float scrollSensitivity { get; set; }
    }
}
namespace UnityEngine.EventSystems
{
    public class EventSystem : UnityEngine.MonoBehaviour
    {
        public static EventSystem current { get; set; }
        public bool IsPointerOverGameObject() => false;
    }
    public class StandaloneInputModule : UnityEngine.MonoBehaviour { }
}
namespace UnityEngine.InputSystem.UI
{
    public class InputSystemUIInputModule : UnityEngine.MonoBehaviour
    {
        public void AssignDefaultActions() { }
    }
}
namespace UnityEngine.InputSystem
{
    public enum InputActionType { Value, Button, PassThrough }
    public class InputAction : System.IDisposable
    {
        public InputAction(string name = null, InputActionType type = InputActionType.Value, string binding = null) { }
        public CompositeSyntax AddCompositeBinding(string composite) => default;
        public void AddBinding(string path) { }
        public void Enable() { }
        public void Disable() { }
        public void Dispose() { }
        public T ReadValue<T>() where T : struct => default;
        public bool WasPressedThisFrame() => false;
        public bool IsPressed() => false;
        public struct CompositeSyntax { public CompositeSyntax With(string part, string path) => this; }
    }
}
