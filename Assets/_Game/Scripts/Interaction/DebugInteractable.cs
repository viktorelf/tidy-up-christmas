using UnityEngine;

namespace TidyUp.Interaction
{
    /// <summary>
    /// Test interactable: logs to the Console and briefly flashes its color.
    /// Used on greybox boxes to check that the raycast works.
    /// </summary>
    public class DebugInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Inspect";
        [SerializeField] private Color flashColor = new Color(1f, 0.85f, 0.3f);
        [SerializeField, Min(0f)] private float flashDuration = 0.25f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private float _flashUntil = -1f;

        public string InteractionPrompt => prompt;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
        }

        public bool CanInteract(GameObject interactor) => enabled;

        public void Interact(GameObject interactor)
        {
            Debug.Log($"[Interaction] {interactor.name} interacted with {name}", this);
            _flashUntil = Time.time + flashDuration;
            SetFlash(true);
        }

        private void Update()
        {
            if (_flashUntil > 0f && Time.time >= _flashUntil)
            {
                _flashUntil = -1f;
                SetFlash(false);
            }
        }

        private void SetFlash(bool on)
        {
            if (_renderer == null) return;
            if (on)
            {
                _block.Clear();
                _block.SetColor(BaseColorId, flashColor);
                _block.SetColor(ColorId, flashColor);
                _renderer.SetPropertyBlock(_block);
            }
            else
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
