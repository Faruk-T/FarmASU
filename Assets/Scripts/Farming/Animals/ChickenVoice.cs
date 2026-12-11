using FarmASU.Core;
using FarmASU.Farming;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Quiet 3D cluck for chickens and a rarer crow for roosters.
    /// A long recording plays through once, then waits, so a flock does not stack into noise.
    /// </summary>
    public class ChickenVoice : MonoBehaviour
    {
        private AudioSource _voice;
        private AudioClip _clip;
        private bool _isRooster;
        private float _nextPlay;
        private int _lastHour = -1;
        private bool _ready;

        private void Awake()
        {
            _isRooster = LooksLikeRooster();
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.loop = false;
            _voice.spatialBlend = 1f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = _isRooster ? 3f : 1.6f;
            _voice.maxDistance = _isRooster ? 22f : 12f;
            _voice.dopplerLevel = 0f;
            _voice.priority = _isRooster ? 72 : 96;
            _voice.pitch = Random.Range(_isRooster ? 0.94f : 0.92f, _isRooster ? 1.06f : 1.08f);
            _voice.volume = _isRooster ? 0.85f : 0.48f;
            _nextPlay = Time.time + Random.Range(2.5f, 8f);
        }

        private void Start()
        {
            FarmSoundBank bank = FarmSoundBank.Load();
            if (bank == null) return;
            _clip = _isRooster ? bank.roosterCrow : bank.chickenCluck;
            _voice.clip = _clip;
            _ready = _clip != null;
        }

        private void Update()
        {
            if (!_ready || _voice.isPlaying) return;

            int hour = TimeManager.Instance != null ? TimeManager.Instance.Hour : 10;
            bool dawn = _isRooster && _lastHour >= 0 && _lastHour < 6 && hour >= 6 && hour < 9;
            _lastHour = hour;
            if (dawn)
            {
                TryPlay();
                return;
            }

            if (Time.time < _nextPlay) return;
            if (!ListenerWithin(_voice.maxDistance)) return;

            bool night = hour < 5 || hour >= 20;
            if (night && Random.value < 0.65f)
            {
                _nextPlay = Time.time + Random.Range(12f, 24f);
                return;
            }

            TryPlay();
        }

        private void TryPlay()
        {
            if (_clip == null || !ListenerWithin(_voice.maxDistance)) return;
            _voice.Play();
            float wait = Mathf.Max(3f, _clip.length) + Random.Range(_isRooster ? 16f : 7f, _isRooster ? 34f : 16f);
            _nextPlay = Time.time + wait;
        }

        private bool ListenerWithin(float distance)
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return false;
            return Vector3.Distance(transform.position, listener.transform.position) <= distance;
        }

        private bool LooksLikeRooster()
        {
            RemovableStructure structure = GetComponent<RemovableStructure>();
            if (structure != null && structure.StructureId == "farm_rooster") return true;
            string name = gameObject.name.ToLowerInvariant();
            return name.Contains("rooster") || name.Contains("horoz");
        }
    }
}
