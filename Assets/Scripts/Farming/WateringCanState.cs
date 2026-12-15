using System;
using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Tracks water charges inside the player's Watering Can ("Sulama Matarası").
    /// Consumed when watering dry tilled soil; refilled at the Farmstead Water Well.
    /// </summary>
    public class WateringCanState : MonoBehaviour
    {
        [SerializeField] private int _maxWater = 10;
        [SerializeField] private int _currentWater = 10;

        public int MaxWater => Mathf.Max(1, _maxWater);
        public int CurrentWater => Mathf.Clamp(_currentWater, 0, MaxWater);
        public bool IsFull => CurrentWater >= MaxWater;

        public event Action<int, int> OnWaterChanged;

        public bool TryConsumeWater(int amount = 1)
        {
            if (GameTestMode.UnlimitedResources)
            {
                _currentWater = MaxWater;
                OnWaterChanged?.Invoke(_currentWater, MaxWater);
                return true;
            }

            int req = Mathf.Max(1, amount);
            if (_currentWater < req)
            {
                return false;
            }

            _currentWater -= req;
            OnWaterChanged?.Invoke(_currentWater, MaxWater);
            return true;
        }

        public void RefillToMax()
        {
            _currentWater = MaxWater;
            OnWaterChanged?.Invoke(_currentWater, MaxWater);
        }

        public void SetWater(int amount)
        {
            _currentWater = Mathf.Clamp(amount, 0, MaxWater);
            OnWaterChanged?.Invoke(_currentWater, MaxWater);
        }
    }
}
