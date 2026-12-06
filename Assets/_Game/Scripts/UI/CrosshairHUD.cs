using TidyUp.Interaction;
using UnityEngine;

namespace TidyUp.UI
{
    /// <summary>
    /// Minimal immediate-mode HUD for the greybox: a dot in the screen center that
    /// grows when an interactable is targeted, plus the interaction prompt.
    /// Will be replaced by a proper UI (UI Toolkit / uGUI) later.
    /// </summary>
    public class CrosshairHUD : MonoBehaviour
    {
        [SerializeField] private InteractionRaycaster raycaster;
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.75f);
        [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField, Min(1f)] private float idleSize = 6f;
        [SerializeField, Min(1f)] private float targetSize = 12f;
        [SerializeField] private string interactKeyLabel = "E";
        [SerializeField] private bool showControlsHint = true;

        private Texture2D _dot;
        private GUIStyle _promptStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            if (raycaster == null) raycaster = GetComponentInParent<InteractionRaycaster>();
            _dot = CreateCircleTexture(32);
        }

        private void OnDestroy()
        {
            if (_dot != null) Destroy(_dot);
        }

        private void OnGUI()
        {
            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold
                };
                _promptStyle.normal.textColor = Color.white;
                _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
                _hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                GUI.Label(new Rect(0, Screen.height * 0.5f - 12, Screen.width, 30),
                    "Click to play", _promptStyle);
                return;
            }

            bool hasTarget = raycaster != null && raycaster.HasTarget;
            float size = hasTarget ? targetSize : idleSize;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Color old = GUI.color;
            GUI.color = hasTarget ? targetColor : idleColor;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), _dot);
            GUI.color = old;

            if (hasTarget)
            {
                string text = $"[{interactKeyLabel}] {raycaster.CurrentPrompt}";
                var rect = new Rect(0, center.y + 18f, Screen.width, 30f);
                // Simple shadow for readability on light walls.
                var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
                Color c = _promptStyle.normal.textColor;
                _promptStyle.normal.textColor = new Color(0, 0, 0, 0.6f);
                GUI.Label(shadow, text, _promptStyle);
                _promptStyle.normal.textColor = c;
                GUI.Label(rect, text, _promptStyle);
            }

            if (showControlsHint)
            {
                GUI.Label(new Rect(12, 10, 600, 22),
                    "WASD move · Mouse look · Shift sprint · Ctrl/C crouch · Space jump · E interact · Esc cursor",
                    _hintStyle);
            }
        }

        private static Texture2D CreateCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CrosshairDot",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float r = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
