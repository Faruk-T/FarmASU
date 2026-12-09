using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// 3D cow voice. Bell only while the cow is actually walking.
    /// Moo is occasional and skipped often, and only if the listener is in range.
    /// </summary>
    public class CowVoice : MonoBehaviour
    {
        private const float HearDistance = 16f;

        private AudioSource _bell;
        private AudioSource _moo;
        private Vector3 _lastPos;
        private float _nextMooTime;
        private float _bellVolume;
        private bool _ready;

        private void Awake()
        {
            _bell = CreateSource(loop: true, pitch: Random.Range(0.96f, 1.05f), volume: 0f);
            _moo = CreateSource(loop: false, pitch: Random.Range(0.93f, 1.07f), volume: 1f);
            _lastPos = transform.position;
            _nextMooTime = Time.time + Random.Range(4f, 9f);
        }

        private AudioSource CreateSource(bool loop, float pitch, float volume)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.4f;
            source.maxDistance = HearDistance;
            source.dopplerLevel = 0.12f;
            source.spread = 25f;
            source.priority = 64;
            source.pitch = pitch;
            source.volume = volume;
            return source;
        }

        public void PlayMoo()
        {
            if (_moo == null || _moo.clip == null) return;
            if (!ListenerWithin(HearDistance)) return;
            _moo.volume = 1f;
            _moo.PlayOneShot(_moo.clip, 1f);
            _nextMooTime = Time.time + Random.Range(12f, 22f);
        }

        private void Start()
        {
            FarmSoundBank bank = FarmSoundBank.Load();
            if (bank == null) return;
            _bell.clip = bank.cowBell;
            _moo.clip = bank.cowMoo;
            _ready = _bell.clip != null || _moo.clip != null;
        }

        private void Update()
        {
            if (!_ready) return;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 now = transform.position;
            float speed = Vector3.Distance(now, _lastPos) / dt;
            _lastPos = now;
            bool walking = speed > 0.18f && speed < 6f;

            float target = walking && _bell.clip != null ? 0.55f : 0f;
            _bellVolume = Mathf.MoveTowards(_bellVolume, target, dt * (walking ? 1.8f : 3.2f));
            _bell.volume = _bellVolume;
            if (_bell.clip != null)
            {
                if (_bellVolume > 0.03f && !_bell.isPlaying) _bell.Play();
                else if (_bellVolume <= 0.03f && _bell.isPlaying) _bell.Stop();
            }

            if (_moo.clip == null || Time.time < _nextMooTime) return;
            if (!ListenerWithin(HearDistance)) return;

            _nextMooTime = Time.time + Random.Range(12f, 24f);
            _moo.volume = 1f;
            _moo.PlayOneShot(_moo.clip, 1f);
        }

        private bool ListenerWithin(float distance)
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return false;
            return Vector3.Distance(transform.position, listener.transform.position) <= distance;
        }
    }
}
