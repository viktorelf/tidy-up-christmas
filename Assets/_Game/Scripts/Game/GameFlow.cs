using System;
using UnityEngine;

namespace TidyUp.Game
{
    public enum GamePhase
    {
        /// <summary>Player just arrived; only the letter can be used.</summary>
        Intro,
        /// <summary>Letter read: tidy up the shop.</summary>
        Playing,
        /// <summary>Every item is on its shelf.</summary>
        Completed
    }

    /// <summary>
    /// The game's current phase and objective text. One per scene.
    /// Intro -> (letter closed) -> Playing -> (all items placed) -> Completed.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public class GameFlow : MonoBehaviour
    {
        [Tooltip("Set to Playing to skip the letter while testing.")]
        [SerializeField] private GamePhase startPhase = GamePhase.Intro;

        [Header("Objective texts")]
        [SerializeField] private string introObjective = "Подойди к столику и прочитай письмо";
        [SerializeField] private string playingObjective = "Разложи товары по отделам";
        [SerializeField] private string completedObjective = "Всё на своих местах!";

        [Header("Messages")]
        [SerializeField] private string objectiveStartedMessage = "Новое задание: разложи товары по отделам";
        [SerializeField] private string completedMessage = "Магазин сияет! Бабушка с дедушкой будут счастливы.";

        public static GameFlow Instance { get; private set; }

        public GamePhase Phase { get; private set; }

        /// <summary>True once the letter is read: items can be picked up.</summary>
        public bool CanPlay => Phase != GamePhase.Intro;

        public string CurrentObjective
        {
            get
            {
                switch (Phase)
                {
                    case GamePhase.Intro: return introObjective;
                    case GamePhase.Playing: return playingObjective;
                    default: return completedObjective;
                }
            }
        }

        public event Action<GamePhase> PhaseChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning("[GameFlow] More than one GameFlow in the scene.", this);
            Instance = this;
            Phase = startPhase;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void StartPlaying()
        {
            if (Phase != GamePhase.Intro) return;
            SetPhase(GamePhase.Playing);
            GameMessages.Show(objectiveStartedMessage, 4f);
        }

        public void Complete()
        {
            if (Phase == GamePhase.Completed) return;
            SetPhase(GamePhase.Completed);
            GameMessages.Show(completedMessage, 6f);
        }

        private void SetPhase(GamePhase phase)
        {
            Phase = phase;
            Debug.Log($"[GameFlow] Phase: {phase}");
            PhaseChanged?.Invoke(phase);
        }
    }
}
