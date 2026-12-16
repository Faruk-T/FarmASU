using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FarmASU.UI
{
    /// <summary>
    /// Central UI coordinator for FarmASU.
    /// Prevents overlapping modal windows, locks player movement/camera while modals are open,
    /// manages cursor visibility/lock state, and handles [Esc] top-window closing or Pause Menu fallback.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Player Reference")]
        [SerializeField] private PlayerController _playerController;

        private readonly List<IModalUI> _openModals = new List<IModalUI>();
        private IModalUI _pauseMenuModal;

        public bool IsAnyModalOpen => _openModals.Count > 0;

        /// <summary>
        /// Fired when [Esc] is pressed while no modal window is open (and no pause modal is registered).
        /// </summary>
        public event Action OnPauseRequested;

        /// <summary>
        /// Fired whenever the modal-open state changes (true = at least one modal open).
        /// </summary>
        public event Action<bool> OnModalStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[UIManager] Duplicate instance on {gameObject.name}. Destroying duplicate component.");
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            ResolvePlayer();
            ApplyGameplayOrModalState();
            GameplayClockCoordinator.SyncFromOpenModals(_openModals);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if ((SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) ||
                (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind))
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            Key pauseKey = SettingsUI.PauseKey;
            bool pausePressed = (pauseKey != Key.None && keyboard[pauseKey].wasPressedThisFrame) ||
                                (pauseKey != Key.Escape && keyboard.escapeKey.wasPressedThisFrame);

            if (pausePressed)
            {
                HandleEscapePressed();
                return;
            }

            // PC gameplay cursor enforcement: keep cursor hidden & locked during active gameplay
            if (!IsAnyModalOpen && _playerController != null && Cursor.lockState != CursorLockMode.Locked)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                {
                    if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                    {
                        ApplyGameplayOrModalState();
                    }
                }
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ApplyGameplayOrModalState();
            }
        }

        /// <summary>
        /// Registers the PauseMenuUI modal so [Esc] opens it when no other modal is active.
        /// </summary>
        public void RegisterPauseMenu(IModalUI pauseMenu)
        {
            _pauseMenuModal = pauseMenu;
        }

        /// <summary>
        /// Opens a modal window and pushes it onto the active modal stack.
        /// </summary>
        public void OpenModal(IModalUI modal)
        {
            if (modal == null) return;

            if (!_openModals.Contains(modal))
            {
                _openModals.Add(modal);
            }

            if (!modal.IsOpen)
            {
                modal.Open();
            }

            ApplyGameplayOrModalState();
            GameplayClockCoordinator.SyncFromOpenModals(_openModals);
            OnModalStateChanged?.Invoke(IsAnyModalOpen);
        }

        /// <summary>
        /// Closes a specific modal window and removes it from the active modal stack.
        /// </summary>
        public void CloseModal(IModalUI modal)
        {
            if (modal == null) return;

            _openModals.Remove(modal);

            if (modal.IsOpen)
            {
                modal.Close();
            }

            ApplyGameplayOrModalState();
            GameplayClockCoordinator.SyncFromOpenModals(_openModals);
            OnModalStateChanged?.Invoke(IsAnyModalOpen);
        }

        /// <summary>
        /// Toggles a modal window open or closed.
        /// </summary>
        public void ToggleModal(IModalUI modal)
        {
            if (modal == null) return;

            if (modal.IsOpen || _openModals.Contains(modal))
            {
                CloseModal(modal);
            }
            else
            {
                OpenModal(modal);
            }
        }

        /// <summary>
        /// Closes the top-most open modal window. Returns true if one was closed.
        /// </summary>
        public bool CloseTopModal()
        {
            if (_openModals.Count == 0)
            {
                return false;
            }

            IModalUI top = _openModals[_openModals.Count - 1];
            CloseModal(top);
            return true;
        }

        /// <summary>
        /// Closes all currently open modal windows and restores gameplay input.
        /// </summary>
        public void CloseAllModals()
        {
            // Snapshot and clear first so a modal's Close() cannot leave a re-opened modal untracked
            List<IModalUI> snapshot = new List<IModalUI>(_openModals);
            _openModals.Clear();

            for (int i = snapshot.Count - 1; i >= 0; i--)
            {
                IModalUI modal = snapshot[i];
                if (modal != null && modal.IsOpen)
                {
                    modal.Close();
                }
            }

            _openModals.Clear();
            ApplyGameplayOrModalState();
            GameplayClockCoordinator.SyncFromOpenModals(_openModals);
            OnModalStateChanged?.Invoke(false);
        }

        private void HandleEscapePressed()
        {
            // If the Unsaved Exit confirmation dialog is open (or just closed on this same frame via Esc),
            // consume Esc so PauseMenuUI underneath does not simultaneously close.
            if (UnsavedExitGuardUI.IsBlockingEscape)
            {
                if (UnsavedExitGuardUI.Instance != null && UnsavedExitGuardUI.Instance.IsOpen)
                {
                    UnsavedExitGuardUI.Instance.CancelDialog();
                }
                return;
            }

            // Only route Esc to BuildMenuUI when BuildMenuUI is the actual top-most modal (or no other modal is above it),
            // so Milestone Cinematics & Level-Up popups triggered while building always receive Esc first!
            bool buildIsTop = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsOpen &&
                (_openModals.Count == 0 || ReferenceEquals(_openModals[_openModals.Count - 1], BuildMenuUI.Instance));

            if (buildIsTop &&
                (BuildMenuUI.Instance.IsCatalogOpen || BuildMenuUI.Instance.IsPlacing || BuildMenuUI.Instance.IsRemoving))
            {
                BuildMenuUI.Instance.HandleEscape();
                return;
            }

            if (CloseTopModal())
            {
                return;
            }

            if (BuildMenuUI.Instance != null && BuildMenuUI.Instance.HandleEscape())
            {
                return;
            }

            if (MainMenuUI.TryCloseActiveOverlay())
            {
                return;
            }

            if (_pauseMenuModal != null)
            {
                OpenModal(_pauseMenuModal);
            }
            else if (SettingsUI.Instance != null)
            {
                OpenModal(SettingsUI.Instance);
            }
            else
            {
                OnPauseRequested?.Invoke();
            }
        }

        private void ResolvePlayer()
        {
            if (_playerController == null)
            {
                _playerController = FindAnyObjectByType<PlayerController>();
            }
        }

        public void RefreshInputLockState()
        {
            ApplyGameplayOrModalState();
        }

        private void ApplyGameplayOrModalState()
        {
            ResolvePlayer();
            bool modalOpen = IsAnyModalOpen;
            bool isBuildPlacingOnly = modalOpen
                && _openModals.Count == 1
                && BuildMenuUI.Instance != null
                && ReferenceEquals(_openModals[0], BuildMenuUI.Instance)
                && (BuildMenuUI.Instance.IsPlacing || BuildMenuUI.Instance.IsRemoving);

            bool lockGameplay = modalOpen && !isBuildPlacingOnly;

            if (_playerController != null)
            {
                _playerController.SetInputLocked(lockGameplay);
                Cursor.lockState = lockGameplay ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = lockGameplay;
            }
            else
            {
                // In UI-only test scenes without a PlayerController, keep cursor free
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
