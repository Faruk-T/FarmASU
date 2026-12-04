using System;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Centralized real-time simulation heartbeat for all Hay Day-style farm timers
    /// (crops, production machines, animal pens, order refresh cooldowns).
    /// Ticks at a lightweight cadence instead of running per-object Update loops.
    /// </summary>
    public class FarmTickManager : MonoBehaviour
    {
        private const float TickIntervalSeconds = 0.5f;

        private static FarmTickManager s_instance;
        private float _accumulator;

        public static FarmTickManager Instance
        {
            get
            {
                if (s_instance == null)
                {
                    s_instance = FindAnyObjectByType<FarmTickManager>();
                }
                return s_instance;
            }
        }

        /// <summary>
        /// Fired every tick with effective elapsed seconds (scaled by GameTestMode.GrowthSpeedMultiplier).
        /// </summary>
        public event Action<float> OnFarmTick;

        public static FarmTickManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("[FarmTickManager]");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FarmTickManager>();
            return s_instance;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            _accumulator += Time.deltaTime;
            if (_accumulator < TickIntervalSeconds) return;

            float rawDelta = _accumulator;
            _accumulator = 0f;

            float speed = Mathf.Max(0f, GameTestMode.GrowthSpeedMultiplier);
            float effectiveDelta = rawDelta * speed;
            if (effectiveDelta > 0f)
            {
                OnFarmTick?.Invoke(effectiveDelta);
            }
        }

        /// <summary>
        /// Advances all subscribed farm timers by a given number of real seconds
        /// (used for offline catch-up on Save/Load and automated tests).
        /// </summary>
        public void SimulateElapsedSeconds(float elapsedSeconds)
        {
            if (elapsedSeconds <= 0f) return;
            OnFarmTick?.Invoke(elapsedSeconds);
        }
    }
}
