using System;
using UnityEngine;

namespace TidyUp.Game
{
    /// <summary>
    /// Tiny global "toast" channel: any script calls GameMessages.Show("text"),
    /// the HUD shows it for a few seconds.
    /// </summary>
    public static class GameMessages
    {
        public static event Action<string, float> Shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Shown = null;

        public static void Show(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Shown?.Invoke(text, seconds);
        }
    }
}
