using System.Collections.Generic;
using TidyUp.Game;
using UnityEngine;

namespace TidyUp.UI
{
    /// <summary>
    /// Greybox HUD (IMGUI): current objective (top-left), progress per department
    /// (top-right, after the letter is read) and short toast messages.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShopHUD : MonoBehaviour
    {
        [SerializeField] private GameFlow flow;
        [SerializeField] private ShopProgress progress;
        [SerializeField] private string objectiveLabel = "Задание";
        [SerializeField] private string progressTitle = "Порядок в магазине";
        [SerializeField] private bool showProgress = true;

        private struct Toast
        {
            public string Text;
            public float Until;
        }

        private readonly List<Toast> _toasts = new List<Toast>();
        private Texture2D _white;
        private GUIStyle _text, _bold, _toast, _right;
        private int _styleSize = -1;

        private void Awake()
        {
            if (flow == null) flow = FindAnyObjectByType<GameFlow>();
            if (progress == null) progress = FindAnyObjectByType<ShopProgress>();
            _white = Texture2D.whiteTexture;
        }

        private void OnEnable() => GameMessages.Shown += OnMessage;
        private void OnDisable() => GameMessages.Shown -= OnMessage;

        private void OnMessage(string text, float seconds)
        {
            // Same text again: just extend it instead of stacking duplicates.
            _toasts.RemoveAll(t => t.Text == text);
            _toasts.Add(new Toast { Text = text, Until = Time.unscaledTime + seconds });
            if (_toasts.Count > 3) _toasts.RemoveAt(0);
        }

        private void BuildStyles(int size)
        {
            if (_styleSize == size && _text != null) return;
            _styleSize = size;
            _text = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = false };
            _text.normal.textColor = Color.white;
            _bold = new GUIStyle(_text) { fontStyle = FontStyle.Bold };
            _right = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight };
            _toast = new GUIStyle(_bold)
            {
                fontSize = Mathf.RoundToInt(size * 1.15f),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
        }

        private void OnGUI()
        {
            if (LetterUI.IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2.5f);
            BuildStyles(Mathf.RoundToInt(17 * s));
            Color old = GUI.color;

            DrawObjective(s);
            if (showProgress && progress != null && (flow == null || flow.CanPlay)) DrawProgress(s);
            DrawToasts(s);

            GUI.color = old;
        }

        private void DrawObjective(float s)
        {
            if (flow == null) return;
            string text = $"{objectiveLabel}: {flow.CurrentObjective}";
            Vector2 size = _bold.CalcSize(new GUIContent(text));
            var rect = new Rect(14 * s, 14 * s, size.x + 24 * s, size.y + 12 * s);
            Panel(rect, new Color(0.12f, 0.08f, 0.06f, 0.55f));
            GUI.Label(new Rect(rect.x + 12 * s, rect.y + 6 * s, size.x, size.y), text, _bold);
        }

        private void DrawProgress(float s)
        {
            var stats = progress.Stats;
            float row = 26f * s;
            float w = 330f * s;
            int visible = 0;
            foreach (var st in stats)
                if (st.Total > 0) visible++;

            float h = 14 * s + row * (visible + 1) + 14 * s;
            var rect = new Rect(Screen.width - w - 14 * s, 14 * s, w, h);
            Panel(rect, new Color(0.12f, 0.08f, 0.06f, 0.55f));

            float x = rect.x + 12 * s, y = rect.y + 10 * s, iw = w - 24 * s;
            GUI.Label(new Rect(x, y, iw, row), progressTitle, _bold);
            GUI.Label(new Rect(x, y, iw, row), $"{progress.PlacedTotal}/{progress.ItemsTotal}", _right);
            y += row;

            foreach (var st in stats)
            {
                if (st.Total <= 0) continue;
                float sw = 12f * s;
                GUI.color = st.Department.Color;
                GUI.DrawTexture(new Rect(x, y + (row - sw) * 0.5f, sw, sw), _white);

                // Thin progress bar under the name.
                float barY = y + row - 5 * s, barW = iw - sw - 10 * s;
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(x + sw + 10 * s, barY, barW, 3 * s), _white);
                GUI.color = st.IsDone ? new Color(0.55f, 0.9f, 0.55f) : st.Department.Color;
                GUI.DrawTexture(new Rect(x + sw + 10 * s, barY, barW * st.Placed / Mathf.Max(1, st.Total), 3 * s), _white);
                GUI.color = st.IsDone ? new Color(0.7f, 1f, 0.7f) : Color.white;

                GUI.Label(new Rect(x + sw + 10 * s, y - 2 * s, iw, row), st.Department.DisplayName, _text);
                GUI.Label(new Rect(x, y - 2 * s, iw, row), $"{st.Placed}/{st.Total}", _right);
                GUI.color = Color.white;
                y += row;
            }
        }

        private void DrawToasts(float s)
        {
            float now = Time.unscaledTime;
            _toasts.RemoveAll(t => t.Until <= now);
            if (_toasts.Count == 0) return;

            float w = Mathf.Min(760f * s, Screen.width * 0.9f);
            float y = Screen.height * 0.70f;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                Toast t = _toasts[i];
                float alpha = Mathf.Clamp01((t.Until - now) / 0.4f);
                float h = _toast.CalcHeight(new GUIContent(t.Text), w - 30 * s) + 14 * s;
                var rect = new Rect((Screen.width - w) * 0.5f, y, w, h);
                Panel(rect, new Color(0.25f, 0.08f, 0.07f, 0.7f * alpha));
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(rect.x + 15 * s, rect.y + 7 * s, w - 30 * s, h - 14 * s), t.Text, _toast);
                GUI.color = Color.white;
                y -= h + 8 * s;
            }
        }

        private void Panel(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = Color.white;
        }
    }
}
