using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Quiet stereo birdsong everywhere. Beside a tree the same loop sits a little
    /// closer to that tree and comes up slightly, so the valley never shouts.
    /// </summary>
    public class ValleyBirdsong : MonoBehaviour
    {
        public static ValleyBirdsong Instance { get; private set; }

        private AudioSource _source;
        private Vector3[] _trees = System.Array.Empty<Vector3>();
        private float _nextScan;
        private Transform _listener;
        private float _volume;

        private Transform Listener()
        {
            if (_listener == null)
            {
                AudioListener listener = FindAnyObjectByType<AudioListener>();
                if (listener != null) _listener = listener.transform;
            }
            return _listener;
        }

        public static ValleyBirdsong EnsureInstance()
        {
            if (Instance != null) return Instance;
            ValleyBirdsong existing = FindAnyObjectByType<ValleyBirdsong>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ValleyBirdsong]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ValleyBirdsong>();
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
            _source.spatialBlend = 0.08f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 6f;
            _source.maxDistance = 36f;
            _source.dopplerLevel = 0f;
            _source.priority = 180;
            _source.volume = 0f;
        }

        private void Start()
        {
            FarmSoundBank bank = FarmSoundBank.Load();
            if (bank == null || bank.birdsong == null) return;
            _source.clip = bank.birdsong;
            _source.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_source == null || _source.clip == null) return;

            // Mute birdsong cleanly outside gameplay scenes (e.g. MainMenu)
            if (TimeManager.Instance == null)
            {
                _volume = Mathf.MoveTowards(_volume, 0f, Time.unscaledDeltaTime * 1.2f);
                _source.volume = _volume;
                return;
            }

            Transform listener = Listener();
            if (listener == null) return;

            RefreshTrees();
            float treeDistance = NearestTree(listener.position, out Vector3 treePoint);
            float besideTree = Mathf.InverseLerp(18f, 4f, treeDistance);

            Vector3 open = listener.position;
            Vector3 towardTree = Vector3.Lerp(open, treePoint, 0.7f);
            towardTree.y = open.y;
            transform.position = Vector3.Lerp(open, towardTree, besideTree);

            _source.spatialBlend = Mathf.Lerp(0.06f, 0.38f, besideTree);

            int hour = TimeManager.Instance.Hour;
            bool day = hour >= 6 && hour < 20;
            bool raining = WeatherManager.Instance != null && WeatherManager.Instance.IsRaining;
            float weather = (day ? 1f : 0.28f) * (raining ? 0.62f : 1f);
            float target = Mathf.Lerp(0.075f, 0.16f, besideTree) * weather * SettingsUI.AmbientVolume;
            _volume = Mathf.MoveTowards(_volume, target, Time.deltaTime * 0.35f);
            _source.volume = _volume;
        }

        private void RefreshTrees()
        {
            if (Time.time < _nextScan && _trees.Length > 0) return;
            _nextScan = Time.time + 1.6f;

            List<Vector3> points = new List<Vector3>(48);
            ClearableNatureNode[] nodes = FindObjectsByType<ClearableNatureNode>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].Kind == NatureNodeKind.Tree)
                {
                    points.Add(nodes[i].transform.position);
                }
            }

            FruitTreePlot[] fruit = FindObjectsByType<FruitTreePlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < fruit.Length; i++)
            {
                if (fruit[i] != null) points.Add(fruit[i].transform.position);
            }

            _trees = points.ToArray();
        }

        private float NearestTree(Vector3 from, out Vector3 point)
        {
            point = from;
            float best = 999f;
            for (int i = 0; i < _trees.Length; i++)
            {
                float d = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(_trees[i].x, _trees[i].z));
                if (d < best)
                {
                    best = d;
                    point = _trees[i];
                }
            }
            return best;
        }
    }
}
