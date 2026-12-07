using System;
using TidyUp.Player;
using UnityEngine;

namespace TidyUp.UI
{
    /// <summary>
    /// Full-screen "paper letter" reader (greybox version, drawn with IMGUI).
    /// Open() freezes the player; E / Esc / Space / left click closes it.
    /// Later this can be replaced by a uGUI/TMP panel with Daniel's paper texture
    /// without touching LetterInteractable.
    /// </summary>
    [DefaultExecutionOrder(20)]
    [DisallowMultipleComponent]
    public class LetterUI : MonoBehaviour
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInputReader input;

        [Header("Look")]
        [Tooltip("Optional paper texture. Empty = plain warm paper color.")]
        [SerializeField] private Texture2D paperTexture;
        [SerializeField] private Color paperColor = new Color(0.98f, 0.94f, 0.84f);
        [SerializeField] private Color borderColor = new Color(0.55f, 0.18f, 0.16f);
        [SerializeField] private Color inkColor = new Color(0.27f, 0.17f, 0.11f);
        [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.6f);
        [SerializeField] private string closeHint = "[E] Закрыть";
        [SerializeField, Min(0.01f)] private float fadeTime = 0.25f;

        /// <summary>True while any letter is on screen. HUDs hide themselves.</summary>
        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsOpen = false;

        private string _greeting, _body, _signature;
        private Action _onClosed;
        private int _openedFrame = -1;
        private float _openedTime;
        private Texture2D _white;
        private GUIStyle _greetingStyle, _bodyStyle, _signatureStyle, _hintStyle;
        private int _styleFontBase = -1;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<FirstPersonController>();
            if (input == null && player != null) input = player.GetComponent<PlayerInputReader>();
            _white = Texture2D.whiteTexture;
        }

        private void OnDisable()
        {
            if (IsOpen) Close();
        }

        public void Open(string greeting, string body, string signature, Action onClosed)
        {
            _greeting = greeting;
            _body = body;
            _signature = signature;
            _onClosed = onClosed;
            _openedFrame = Time.frameCount;
            _openedTime = Time.unscaledTime;
            IsOpen = true;
            if (player != null) player.InputEnabled = false;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (player != null) player.InputEnabled = true;
            Action callback = _onClosed;
            _onClosed = null;
            callback?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen || input == null || Time.frameCount == _openedFrame) return;
            if (input.InteractPressed || input.UnlockCursorPressed || input.JumpPressed || input.LockCursorPressed)
                Close();
        }

        private void BuildStyles(int baseSize)
        {
            if (_styleFontBase == baseSize && _bodyStyle != null) return;
            _styleFontBase = baseSize;

            _greetingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(baseSize * 1.35f),
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize,
                wordWrap = true,
                richText = true
            };
            _signatureStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(baseSize * 1.1f),
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleRight
            };
            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(baseSize * 0.8f),
                alignment = TextAnchor.MiddleCenter
            };
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = -100; // on top of other IMGUI

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2.5f);
            BuildStyles(Mathf.RoundToInt(22 * scale));
            float alpha = Mathf.Clamp01((Time.unscaledTime - _openedTime) / fadeTime);

            Color oldColor = GUI.color;

            // Dim the game behind the letter.
            GUI.color = new Color(dimColor.r, dimColor.g, dimColor.b, dimColor.a * alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _white);

            float w = Mathf.Min(720f * scale, Screen.width * 0.9f);
            float h = Mathf.Min(620f * scale, Screen.height * 0.9f);
            float slide = (1f - alpha) * 30f * scale;
            var paper = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + slide, w, h);

            // Border + paper.
            float b = 6f * scale;
            GUI.color = new Color(borderColor.r, borderColor.g, borderColor.b, alpha);
            GUI.DrawTexture(new Rect(paper.x - b, paper.y - b, paper.width + 2 * b, paper.height + 2 * b), _white);
            GUI.color = new Color(paperColor.r, paperColor.g, paperColor.b, alpha);
            GUI.DrawTexture(paper, paperTexture != null ? paperTexture : _white, ScaleMode.StretchToFill);

            // Text.
            Color ink = new Color(inkColor.r, inkColor.g, inkColor.b, alpha);
            GUI.color = Color.white;
            _greetingStyle.normal.textColor = ink;
            _bodyStyle.normal.textColor = ink;
            _signatureStyle.normal.textColor = ink;
            _hintStyle.normal.textColor = new Color(ink.r, ink.g, ink.b, alpha * 0.65f);

            float pad = 48f * scale;
            float x = paper.x + pad, y = paper.y + pad * 0.8f, tw = paper.width - 2 * pad;

            float gh = _greetingStyle.CalcHeight(new GUIContent(_greeting), tw);
            GUI.Label(new Rect(x, y, tw, gh), _greeting, _greetingStyle);
            y += gh + 16f * scale;

            float hintH = 30f * scale, sigH = 36f * scale;
            float bodyMax = paper.yMax - pad * 0.6f - hintH - sigH - y;
            float bh = Mathf.Min(_bodyStyle.CalcHeight(new GUIContent(_body), tw), bodyMax);
            GUI.Label(new Rect(x, y, tw, bh), _body, _bodyStyle);

            GUI.Label(new Rect(x, paper.yMax - pad * 0.6f - hintH - sigH, tw, sigH), _signature, _signatureStyle);
            GUI.Label(new Rect(x, paper.yMax - pad * 0.5f - hintH, tw, hintH), closeHint, _hintStyle);

            GUI.color = oldColor;
        }
    }
}
