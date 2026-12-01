using UnityEditor;

namespace Lenticular.EditorTools
{
    /// <summary>Lenticular > Play As Demo: the next time Play starts, the game runs as the demo (this Editor session only; see Demo).</summary>
    static class DemoMenu
    {
        const string Path = "Lenticular/Play As Demo";

        [MenuItem(Path)]
        static void Toggle() => UnityEditor.SessionState.SetBool(Demo.EditorKey, !UnityEditor.SessionState.GetBool(Demo.EditorKey, false));

        [MenuItem(Path, true)]
        static bool Show()
        {
            Menu.SetChecked(Path, UnityEditor.SessionState.GetBool(Demo.EditorKey, false));
            return true;
        }
    }
}
