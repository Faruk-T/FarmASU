using UnityEngine;
using FarmASU.UI;

namespace FarmASU.Core
{
    /// <summary>
    /// One farm song for the whole in-game day. The next day picks a different track
    /// from the music folder, then loops it quietly under the valley.
    /// </summary>
    public class FarmDayMusic : MonoBehaviour
    {
        public static FarmDayMusic Instance { get; private set; }

        private const float DayVolume = 0.2f;
        private const float NightVolume = 0.11f;

        private AudioSource _source;
        private int _day = -1;
        private int _lastIndex = -1;
        private float _volume;

        public static FarmDayMusic EnsureInstance()
        {
            if (Instance != null) return Instance;
            FarmDayMusic existing = FindAnyObjectByType<FarmDayMusic>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FarmDayMusic]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FarmDayMusic>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.priority = 200;
            _source.volume = 0f;
            _source.dopplerLevel = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_source == null) return;

            // Only play farm music inside active gameplay scenes (mute smoothly in MainMenu so menu music doesn't overlap)
            if (TimeManager.Instance == null)
            {
                _volume = Mathf.MoveTowards(_volume, 0f, Time.unscaledDeltaTime * 1.2f);
                _source.volume = _volume;
                return;
            }

            int day = TimeManager.Instance.Day;
            if (day != _day)
            {
                _day = day;
                StartDayTrack(day);
            }

            int hour = TimeManager.Instance.Hour;
            bool night = hour < 6 || hour >= 20;
            bool intro = OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen;
            float target = intro ? 0f : (night ? NightVolume : DayVolume) * SettingsUI.MusicVolume;
            _volume = Mathf.MoveTowards(_volume, target, Time.deltaTime * 0.25f);
            _source.volume = _volume;
        }

        private void StartDayTrack(int day)
        {
            FarmSoundBank bank = FarmSoundBank.Load();
            if (bank == null || bank.farmMusic == null || bank.farmMusic.Length == 0) return;

            int count = 0;
            for (int i = 0; i < bank.farmMusic.Length; i++)
            {
                if (bank.farmMusic[i] != null) count++;
            }
            if (count == 0) return;

            int pick = Mathf.Abs(day * 7919 + 13) % bank.farmMusic.Length;
            if (count > 1 && pick == _lastIndex)
            {
                pick = (pick + 1 + (day % Mathf.Max(1, count - 1))) % bank.farmMusic.Length;
            }

            AudioClip clip = bank.farmMusic[pick];
            if (clip == null)
            {
                for (int i = 0; i < bank.farmMusic.Length; i++)
                {
                    int index = (pick + i) % bank.farmMusic.Length;
                    if (bank.farmMusic[index] != null)
                    {
                        pick = index;
                        clip = bank.farmMusic[index];
                        break;
                    }
                }
            }

            if (clip == null) return;
            _lastIndex = pick;
            _source.clip = clip;
            _source.time = 0f;
            _source.Play();
            _volume = 0f;
        }
    }
}
