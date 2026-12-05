using System.Collections.Generic;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Keeps real-time calendar progression in sync with modal UI state.
    /// Only pause-oriented modals should freeze the world clock; inventory/settings stay live.
    /// </summary>
    public static class GameplayClockCoordinator
    {
        public static bool ShouldFreezeWorldClock(IReadOnlyList<IModalUI> openModals)
        {
            if (openModals == null || openModals.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < openModals.Count; i++)
            {
                IModalUI modal = openModals[i];
                if (modal == null || !modal.IsOpen)
                {
                    continue;
                }

                if (modal is PauseMenuUI || modal is SleepSummaryUI)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Resumes gameplay time when no freeze-worthy modal remains open.
        /// Fixes clocks stuck after pause/sleep flows if modal close paths miss a Resume call.
        /// </summary>
        public static void SyncFromOpenModals(IReadOnlyList<IModalUI> openModals)
        {
            if (ShouldFreezeWorldClock(openModals))
            {
                return;
            }

            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }

            if (TimeManager.Instance != null && TimeManager.Instance.IsPaused)
            {
                TimeManager.Instance.Resume();
            }
        }
    }
}