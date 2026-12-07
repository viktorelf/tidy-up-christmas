using TidyUp.Interaction;
using TidyUp.Items;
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
        [SerializeField] private ItemCarrier carrier;
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.75f);
        [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField, Min(1f)] private float idleSize = 6f;
        [SerializeField, Min(1f)] private float targetSize = 12f;
        [SerializeField] private string interactKeyLabel = "E";
        [SerializeField] private string dropKeyLabel = "Q";
        [SerializeField] private bool showControlsHint = true;
        [SerializeField] private string controlsHint =
            "WASD ходьба · Мышь обзор · Shift бег · Ctrl присесть · Space прыжок · E действие · Q бросить · Esc курсор";

        [Header("Carry texts")]
        [SerializeField] private string carryingLabel = "В руках";
        [SerializeField] private string placePrompt = "Поставить";
        [SerializeField] private string wrongDepartmentPrompt = "Не тот отдел: здесь «{0}»";
        [SerializeField] private string occupiedPrompt = "Место занято";
        [SerializeField] private string dropPrompt = "Бросить";
        [SerializeField] private string departmentLabel = "Отдел";
        [SerializeField] private Color badColor = new Color(1f, 0.55f, 0.5f, 1f);

        private Texture2D _dot;
        private GUIStyle _promptStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            if (raycaster == null) raycaster = GetComponentInParent<InteractionRaycaster>();
            if (carrier == null) carrier = GetComponentInParent<ItemCarrier>();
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

            if (LetterUI.IsOpen) return;

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                _promptStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(0, Screen.height * 0.5f - 12, Screen.width, 30),
                    "Кликни, чтобы играть", _promptStyle);
                return;
            }

            bool carrying = carrier != null && carrier.IsCarrying;
            bool hasTarget = carrying ? carrier.Target != PlacementTarget.None
                : raycaster != null && raycaster.HasTarget;
            float size = hasTarget ? targetSize : idleSize;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Color old = GUI.color;
            GUI.color = hasTarget ? targetColor : idleColor;
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), _dot);
            GUI.color = old;

            if (carrying)
            {
                PickupItem item = carrier.Carried;
                string dept = item.Department != null ? $" ({item.Department.DisplayName})" : string.Empty;
                ShadowLabel(new Rect(0, Screen.height - 70f, Screen.width, 30f),
                    $"{carryingLabel}: {item.DisplayName}{dept}   ·   [{dropKeyLabel}] {dropPrompt}", Color.white);

                switch (carrier.Target)
                {
                    case PlacementTarget.FreeSlot:
                        ShadowLabel(new Rect(0, center.y + 18f, Screen.width, 30f),
                            $"[{interactKeyLabel}] {placePrompt}", Color.white);
                        break;
                    case PlacementTarget.WrongDepartment:
                        var slotDept = carrier.TargetSlot != null ? carrier.TargetSlot.Department : null;
                        ShadowLabel(new Rect(0, center.y + 18f, Screen.width, 30f),
                            string.Format(wrongDepartmentPrompt, slotDept != null ? slotDept.DisplayName : "?"),
                            badColor);
                        break;
                    case PlacementTarget.Occupied:
                        ShadowLabel(new Rect(0, center.y + 18f, Screen.width, 30f), occupiedPrompt, badColor);
                        break;
                }
            }
            else if (hasTarget)
            {
                ShadowLabel(new Rect(0, center.y + 18f, Screen.width, 30f),
                    $"[{interactKeyLabel}] {raycaster.CurrentPrompt}", Color.white);
            }
            else if (carrier != null && carrier.LookedAtSlot != null && carrier.LookedAtSlot.Department != null)
            {
                DepartmentDefinition d = carrier.LookedAtSlot.Department;
                ShadowLabel(new Rect(0, center.y + 18f, Screen.width, 30f), $"{departmentLabel}: {d.DisplayName}",
                    Color.Lerp(d.Color, Color.white, 0.5f));
            }

            if (showControlsHint)
                GUI.Label(new Rect(12, Screen.height - 28, Screen.width - 24, 22), controlsHint, _hintStyle);
        }

        private void ShadowLabel(Rect rect, string text, Color color)
        {
            // Simple shadow for readability on light walls.
            var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
            _promptStyle.normal.textColor = new Color(0, 0, 0, 0.6f);
            GUI.Label(shadow, text, _promptStyle);
            _promptStyle.normal.textColor = color;
            GUI.Label(rect, text, _promptStyle);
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
