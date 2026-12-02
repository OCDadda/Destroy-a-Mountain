// Compile-check stubs ONLY (never shipped, not under Assets/). Mirror the small API surface we use from packages.
namespace TMPro
{
    public enum FontStyles { Normal = 0, Bold = 1 }
    public enum TextAlignmentOptions { TopLeft, Top, TopRight, Center, Bottom }
    public class TextMeshProUGUI : UnityEngine.UI.Graphic
    {
        public string text { get; set; }
        public float fontSize { get; set; }
        public FontStyles fontStyle { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public float outlineWidth { get; set; }
        public UnityEngine.Color32 outlineColor { get; set; }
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
    public class VerticalLayoutGroup : UnityEngine.MonoBehaviour
    {
        public bool childControlHeight, childControlWidth, childForceExpandHeight, childForceExpandWidth;
        public float spacing;
    }
    public class LayoutElement : UnityEngine.MonoBehaviour { public float preferredHeight; }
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
