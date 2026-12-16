using FarmASU.Player;
using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Enforces Single Authoritative Tool State across First-Person and Third-Person camera modes.
    /// When the player switches [V] between FP and TP:
    /// - Never drops the equipped tool, duplicates visuals, or resets inventory.
    /// - Shows ONLY the FP 5-finger arms + FP tool in First-Person.
    /// - Shows ONLY the TP 5-finger character hand + TP tool in Third-Person.
    /// </summary>
    public class ToolCameraSynchronizer : MonoBehaviour
    {
        private PlayerCameraTarget _cameraTarget;
        private FirstPersonArmsController _fpArms;
        private ToolController _tpToolVisual;
        private ToolDefinition _authoritativeTool;
        private bool _lastIsFirstPerson;
        private bool _hasSyncedOnce;
        private bool _suppressedForVehicle;

        public bool IsFirstPerson => _cameraTarget != null && _cameraTarget.IsFirstPerson;

        public void Initialize(PlayerCameraTarget cameraTarget, FirstPersonArmsController fpArms)
        {
            _cameraTarget = cameraTarget;
            _fpArms = fpArms;
        }

        public void SetAuthoritativeState(ToolDefinition tool, ToolController tpToolVisual, bool suppressedForVehicle)
        {
            _authoritativeTool = tool;
            _tpToolVisual = tpToolVisual;
            _suppressedForVehicle = suppressedForVehicle;

            if (_fpArms != null)
            {
                if (tool != null && !suppressedForVehicle)
                {
                    _fpArms.EnsureInitialized(Camera.main);
                    _fpArms.SetEquippedTool(tool);
                }
                else
                {
                    _fpArms.ClearToolVisual();
                }
            }

            ApplyVisibility(force: true);
        }

        public void SyncEachFrame()
        {
            if (_cameraTarget == null)
            {
                _cameraTarget = FindAnyObjectByType<PlayerCameraTarget>();
            }

            bool fpNow = IsFirstPerson;
            if (!_hasSyncedOnce || fpNow != _lastIsFirstPerson)
            {
                _lastIsFirstPerson = fpNow;
                _hasSyncedOnce = true;
                ApplyVisibility(force: true);
            }
        }

        private void ApplyVisibility(bool force)
        {
            bool fp = IsFirstPerson;
            bool hasTool = _authoritativeTool != null && !_suppressedForVehicle;

            // First-Person representation: visible ONLY in FP while holding an authoritative tool
            if (_fpArms != null)
            {
                if (fp && hasTool)
                {
                    _fpArms.EnsureInitialized(Camera.main);
                }
                _fpArms.SetVisible(fp && hasTool);
            }

            // Third-Person representation: visible ONLY in TP while holding an authoritative tool
            if (_tpToolVisual != null)
            {
                _tpToolVisual.SetRenderVisible(!fp && hasTool, castShadows: true);
            }
        }
    }
}
