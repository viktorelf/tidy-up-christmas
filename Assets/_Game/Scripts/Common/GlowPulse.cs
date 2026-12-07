using UnityEngine;

namespace TidyUp.Common
{
    /// <summary>
    /// Soft pulsing glow to draw the player's eye (e.g. grandma's letters).
    /// Pulses the emission color of the given renderers (their material must have
    /// Emission enabled) and, optionally, a point light.
    /// </summary>
    public class GlowPulse : MonoBehaviour
    {
        [SerializeField] private Renderer[] renderers;
        [ColorUsage(false, true)]
        [SerializeField] private Color glowColor = new Color(1f, 0.75f, 0.4f);
        [SerializeField, Min(0f)] private float minIntensity = 0.15f;
        [SerializeField, Min(0f)] private float maxIntensity = 1.2f;
        [Tooltip("Pulses per second.")]
        [SerializeField, Min(0.01f)] private float speed = 0.6f;
        [SerializeField] private Light glowLight;
        [SerializeField, Min(0f)] private float lightMaxIntensity = 1.2f;
        [SerializeField] private bool playOnStart = true;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _block;
        private bool _active;

        public bool IsPlaying => _active;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>();
        }

        private void Start()
        {
            if (playOnStart) Play();
            else Stop();
        }

        public void Play()
        {
            _active = true;
            if (glowLight != null) glowLight.enabled = true;
        }

        public void Stop()
        {
            _active = false;
            Apply(Color.black);
            if (glowLight != null) glowLight.enabled = false;
        }

        private void Update()
        {
            if (!_active) return;
            float t = 0.5f + 0.5f * Mathf.Sin(Time.time * speed * Mathf.PI * 2f);
            Apply(glowColor * Mathf.Lerp(minIntensity, maxIntensity, t));
            if (glowLight != null) glowLight.intensity = Mathf.Lerp(lightMaxIntensity * 0.35f, lightMaxIntensity, t);
        }

        private void Apply(Color emission)
        {
            if (renderers == null) return;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
