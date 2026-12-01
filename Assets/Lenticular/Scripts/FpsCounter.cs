using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Gameplay Settings > Show FPS: the frame rate in the bottom-right corner (just above where the
    /// home screen shows the version), white on a semi-transparent black box like the map details
    /// panel. Shown everywhere (menus and matches) while the setting is on; averaged over half a
    /// second so it's readable.
    /// </summary>
    public class FpsCounter : MonoBehaviour
    {
        const float Window = 0.5f;   // seconds averaged per reading
        static FpsCounter _instance;

        int _frames;
        float _since, _fps = -1f;
        GUIStyle _style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateAtStartup()
        {
            if (_instance != null) return;
            var go = new GameObject("FPS Counter");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FpsCounter>();
        }

        void Update()
        {
            if (!GameSettings.ShowFps) { _frames = 0; _since = 0f; _fps = -1f; return; }
            _frames++;
            _since += Time.unscaledDeltaTime;
            if (_since >= Window)
            {
                _fps = _frames / _since;
                _frames = 0;
                _since = 0f;
            }
        }

        void OnGUI()
        {
            GUI.depth = -100; // over everything (set every event: Unity orders scripts by it during Layout)
            if (!GameSettings.ShowFps || Event.current.type != EventType.Repaint) return;
            UiScale.Begin();
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            string text = _fps < 0f ? Loc.T("-- FPS") : Loc.F($"{Mathf.RoundToInt(_fps)} FPS");
            float w = Mathf.Max(112f, _style.CalcSize(new GUIContent(text)).x + 24f), h = 38f;
            // Bottom-right, its bottom just above the version label's line.
            var box = new Rect(UiScale.W - 16f - w, UiScale.H - 52f - h, w, h);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.6f));
            TextFit.Label(box, text, _style);
        }
    }
}
