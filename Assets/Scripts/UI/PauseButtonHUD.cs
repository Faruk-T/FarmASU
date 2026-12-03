using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Circular rustic wood & parchment Pause Button HUD ("[II]").
    /// Opens PauseMenuUI when clicked and automatically hides while modal menus are open.
    /// </summary>
    public class PauseButtonHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Button _button;
        [SerializeField] private CanvasGroup _canvasGroup;

        private void Awake()
        {
            if (_button == null)
            {
                _button = GetComponent<Button>();
            }

            if (_canvasGroup == null)
            {
                _canvasGroup = GetComponent<CanvasGroup>();
            }
        }

        private void Start()
        {
            if (_button != null)
            {
                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(OnPauseClicked);
            }
        }

        private void Update()
        {
            if (_canvasGroup == null) return;

            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            _canvasGroup.alpha = modalOpen ? 0f : 1f;
            _canvasGroup.interactable = !modalOpen;
            _canvasGroup.blocksRaycasts = !modalOpen;
        }

        public void OnPauseClicked()
        {
            PauseMenuUI pauseMenu = PauseMenuUI.Instance != null
                ? PauseMenuUI.Instance
                : FindAnyObjectByType<PauseMenuUI>(FindObjectsInactive.Include);

            if (pauseMenu == null) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(pauseMenu);
            }
            else
            {
                pauseMenu.Open();
            }
        }
    }
}
