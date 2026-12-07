using TidyUp.Common;
using TidyUp.Game;
using TidyUp.Interaction;
using TidyUp.UI;
using UnityEngine;

namespace TidyUp.Intro
{
    /// <summary>
    /// Grandma's letters on the little table. E opens the letter; closing it the first
    /// time starts the game (GameFlow.StartPlaying) and stops the glow.
    /// The text lives here, so it can be edited right in the Inspector.
    /// </summary>
    public class LetterInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private LetterUI letterUI;
        [SerializeField] private GlowPulse highlight;

        [Header("Prompts")]
        [SerializeField] private string readPrompt = "Прочитать письмо";
        [SerializeField] private string rereadPrompt = "Перечитать письмо";

        [Header("Letter")]
        [SerializeField] private string greeting = "Здравствуй, солнышко!";
        [SerializeField, TextArea(6, 20)] private string body =
            "Мы с дедушкой ненадолго уехали, а в нашем магазинчике после предпраздничной суеты " +
            "всё вверх дном: игрушки перепутались, коробки стоят где попало.\n\n" +
            "Пожалуйста, приведи всё в порядок до нашего возвращения. Разложи товары по своим " +
            "отделам, чтобы к Рождеству здесь снова стало уютно и светло.\n\n" +
            "Какао в шкафчике, печенье на верхней полке. Мы в тебя верим!";
        [SerializeField] private string signature = "С любовью, ба.";

        private bool _wasRead;

        public string InteractionPrompt => _wasRead ? rereadPrompt : readPrompt;

        private void Awake()
        {
            if (letterUI == null) letterUI = FindAnyObjectByType<LetterUI>();
            if (highlight == null) highlight = GetComponentInChildren<GlowPulse>();
        }

        public bool CanInteract(GameObject interactor) => enabled && letterUI != null && !LetterUI.IsOpen;

        public void Interact(GameObject interactor)
        {
            if (letterUI == null) return;
            letterUI.Open(greeting, body, signature, OnLetterClosed);
        }

        private void OnLetterClosed()
        {
            if (_wasRead) return;
            _wasRead = true;
            if (highlight != null) highlight.Stop();
            if (GameFlow.Instance != null) GameFlow.Instance.StartPlaying();
        }
    }
}
