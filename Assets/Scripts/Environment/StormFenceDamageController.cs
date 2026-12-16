using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Rare Storm-Night Fence Damage ("Nadir Fırtına Gecesi — Çit Kırılması"):
    /// - On rainy nights (WeatherKind.Rainy, 21:00-04:00), rolls a rare ~35% storm squall chance once per night.
    /// - Plays a dramatic thunderclap + wood-snap sound (NO spammy screen toast!) and breaks 1-3 placed wooden fences.
    /// - Broken fences visibly tilt crookedly, drop splintered planks, stop slowing night wolves, and can be repaired
    ///   in place with [E] (15g + 1 Kalas).
    /// </summary>
    public class StormFenceDamageController : MonoBehaviour
    {
        public const float StormSquallChanceOnRainyNight = 0.35f;
        public const int FenceRepairGoldCost = 15;
        public const int FenceRepairPlankCost = 1;

        public static StormFenceDamageController Instance { get; private set; }

        private int _lastEvaluatedNightDay = -1;
        private int _squallMinuteOfDay = -1;
        private bool _squallTriggeredTonight;

        private AudioSource _stormAudioSource;
        private static AudioClip s_thunderCrackClip;

        public static StormFenceDamageController EnsureInstance()
        {
            if (Instance != null) return Instance;

            StormFenceDamageController existing = FindAnyObjectByType<StormFenceDamageController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[StormFenceDamageController]");
            Instance = go.AddComponent<StormFenceDamageController>();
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
            _stormAudioSource = gameObject.AddComponent<AudioSource>();
            _stormAudioSource.playOnAwake = false;
            _stormAudioSource.spatialBlend = 0f;
            _stormAudioSource.volume = 0.72f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            TimeManager tm = TimeManager.Instance;
            WeatherManager wm = WeatherManager.Instance;
            if (tm == null || wm == null) return;

            int day = tm.Day;
            int hour = tm.Hour;
            int minuteOfDay = hour * 60 + tm.Minute;

            if (hour >= 21 && _lastEvaluatedNightDay != day)
            {
                _lastEvaluatedNightDay = day;
                _squallTriggeredTonight = false;

                if (wm.IsRaining && UnityEngine.Random.value <= StormSquallChanceOnRainyNight)
                {
                    _squallMinuteOfDay = UnityEngine.Random.Range(21 * 60 + 45, 23 * 60 + 50);
                }
                else
                {
                    _squallMinuteOfDay = -1;
                }
            }

            if (!_squallTriggeredTonight && _squallMinuteOfDay > 0 && hour >= 21 && minuteOfDay >= _squallMinuteOfDay)
            {
                _squallTriggeredTonight = true;
                if (wm.IsRaining)
                {
                    TriggerStormFenceSquall(minCount: 1, maxCount: 3);
                }
            }
        }

        /// <summary>
        /// Breaks 1-3 intact placed wooden fences with thunderclap audio and tilted splintered visuals.
        /// </summary>
        public int TriggerStormFenceSquall(int minCount = 1, int maxCount = 3)
        {
            List<RemovableStructure> candidates = GatherIntactWoodenFences();
            if (candidates.Count == 0) return 0;

            PlayThunderCrack();

            int targetCount = Mathf.Min(candidates.Count, UnityEngine.Random.Range(minCount, maxCount + 1));
            int broken = 0;

            for (int i = 0; i < targetCount && candidates.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                RemovableStructure fence = candidates[pick];
                candidates.RemoveAt(pick);

                if (fence == null) continue;
                BrokenFenceInteractable bf = BrokenFenceInteractable.EnsureOn(fence.gameObject);
                bf.SetBroken(true, playFx: true);
                broken++;
            }

            return broken;
        }

        public static Vector3[] ExportBrokenFencePositionsForSave()
        {
            BrokenFenceInteractable[] all = FindObjectsByType<BrokenFenceInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            List<Vector3> positions = new List<Vector3>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].IsBroken)
                {
                    positions.Add(all[i].transform.position);
                }
            }
            return positions.ToArray();
        }

        public static void RestoreBrokenFencesFromSave(Vector3[] savedPositions)
        {
            if (savedPositions == null || savedPositions.Length == 0) return;

            RemovableStructure[] structures = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < savedPositions.Length; i++)
            {
                Vector3 pos = savedPositions[i];
                RemovableStructure best = null;
                float bestDistSq = 1.2f * 1.2f;

                for (int j = 0; j < structures.Length; j++)
                {
                    RemovableStructure rs = structures[j];
                    if (rs == null || !IsWoodenFenceId(rs.StructureId)) continue;
                    float dSq = (rs.transform.position - pos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = rs;
                    }
                }

                if (best != null)
                {
                    BrokenFenceInteractable.EnsureOn(best.gameObject).SetBroken(true, playFx: false);
                }
            }
        }

        private static List<RemovableStructure> GatherIntactWoodenFences()
        {
            List<RemovableStructure> result = new List<RemovableStructure>(32);
            RemovableStructure[] all = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                RemovableStructure rs = all[i];
                if (rs == null || !IsWoodenFenceId(rs.StructureId)) continue;
                BrokenFenceInteractable existing = rs.GetComponent<BrokenFenceInteractable>();
                if (existing != null && existing.IsBroken) continue;
                result.Add(rs);
            }
            return result;
        }

        public static bool IsWoodenFenceId(string structureId)
        {
            if (string.IsNullOrEmpty(structureId)) return false;
            string id = structureId.ToLowerInvariant();
            return id.Contains("fence");
        }

        private void PlayThunderCrack()
        {
            if (s_thunderCrackClip == null) s_thunderCrackClip = CreateThunderCrackClip();
            if (_stormAudioSource != null && s_thunderCrackClip != null)
            {
                _stormAudioSource.pitch = UnityEngine.Random.Range(0.88f, 1.08f);
                _stormAudioSource.PlayOneShot(s_thunderCrackClip, 0.85f);
            }
        }

        private static AudioClip CreateThunderCrackClip()
        {
            const int sr = 22050;
            const float dur = 2.4f;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(4049);
            float lowPass = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lowPass = lowPass * 0.92f + white * 0.08f;

                // Sharp initial thunder crack + rolling low rumble
                float crackEnv = t < 0.14f ? Mathf.Exp(-t * 22f) : 0f;
                float rumbleEnv = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.08f)) * Mathf.Exp(-u * 2.4f);
                float sub = Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.35f;

                float sample = white * crackEnv * 0.75f + (lowPass * 2.6f + sub) * rumbleEnv * 0.65f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralStormThunderCrack", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    public class BrokenFenceInteractable : MonoBehaviour, IInteractable
    {
        private bool _isBroken;
        private Quaternion _intactRotation;
        private bool _hasIntactRotation;
        private GameObject _splinterDebrisRoot;
        private BoxCollider _repairTrigger;

        public bool IsBroken => _isBroken;

        public static BrokenFenceInteractable EnsureOn(GameObject fenceGo)
        {
            if (fenceGo == null) return null;
            BrokenFenceInteractable bf = fenceGo.GetComponent<BrokenFenceInteractable>();
            if (bf == null) bf = fenceGo.AddComponent<BrokenFenceInteractable>();
            return bf;
        }

        public string InteractionPrompt => _isBroken
            ? $"Kırık Çit — Tamir Et ({StormFenceDamageController.FenceRepairGoldCost}g · {StormFenceDamageController.FenceRepairPlankCost} Kalas)"
            : string.Empty;

        public bool CanInteract(GameObject interactor) => _isBroken;

        public void SetBroken(bool broken, bool playFx)
        {
            if (_isBroken == broken) return;

            if (!_hasIntactRotation)
            {
                _intactRotation = transform.rotation;
                _hasIntactRotation = true;
            }

            _isBroken = broken;

            if (_isBroken)
            {
                // Tilt the fence crookedly so storm damage is unmistakably visible
                float dir = ((Mathf.Abs(transform.position.x * 13f + transform.position.z * 7f) % 2f) >= 1f) ? 1f : -1f;
                transform.rotation = _intactRotation * Quaternion.Euler(26f * dir, 0f, 14f * dir);
                EnsureSplinterDebris(true);
                EnsureRepairTrigger(true);
                if (playFx) FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 0.5f);
            }
            else
            {
                transform.rotation = _intactRotation;
                EnsureSplinterDebris(false);
                EnsureRepairTrigger(false);
            }
        }

        public void Interact(GameObject interactor)
        {
            if (!_isBroken) return;

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            if (!GameTestMode.FreeBuildAndCraftMaterials)
            {
                int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
                int planks = (inv != null ? inv.CountItem(FarmStorageManager.PlankItemId) : 0)
                           + (storage != null ? storage.GetItemCount(FarmStorageKind.Barn, FarmStorageManager.PlankItemId) : 0);

                if (gold < StormFenceDamageController.FenceRepairGoldCost || planks < StormFenceDamageController.FenceRepairPlankCost)
                {
                    ToastNotificationUI.Show(
                        $"Çit tamiri için {StormFenceDamageController.FenceRepairGoldCost}g ve {StormFenceDamageController.FenceRepairPlankCost} Kalas gerekli!",
                        ToastType.Warning);
                    return;
                }

                ClockAndGoldHUD.Instance?.AddGold(-StormFenceDamageController.FenceRepairGoldCost);
                int rem = StormFenceDamageController.FenceRepairPlankCost;
                if (inv != null && inv.CountItem(FarmStorageManager.PlankItemId) > 0)
                {
                    if (inv.RemoveItem(FarmStorageManager.PlankItemId, 1)) rem = 0;
                }
                if (rem > 0 && storage != null)
                {
                    storage.TryWithdraw(FarmStorageKind.Barn, FarmStorageManager.PlankItemId, rem);
                }
            }

            SetBroken(false, playFx: false);
            FarmProgressionManager.Instance?.AddXP(8);
            FarmASU.Player.PlayerActionAnimationController.Play(FarmASU.Player.PlayerActionKind.RepairWork);
            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 0.5f);
        }

        private void EnsureRepairTrigger(bool active)
        {
            if (active)
            {
                if (_repairTrigger == null)
                {
                    _repairTrigger = gameObject.AddComponent<BoxCollider>();
                    _repairTrigger.isTrigger = true;
                    _repairTrigger.center = new Vector3(0f, 0.55f, 0f);
                    _repairTrigger.size = new Vector3(1.5f, 1.4f, 1.5f);
                }
                _repairTrigger.enabled = true;
            }
            else if (_repairTrigger != null)
            {
                _repairTrigger.enabled = false;
            }
        }

        private void EnsureSplinterDebris(bool active)
        {
            if (active)
            {
                if (_splinterDebrisRoot == null)
                {
                    _splinterDebrisRoot = new GameObject("StormSplinters");
                    _splinterDebrisRoot.transform.SetParent(transform, false);

                    Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    Material woodMat = new Material(sh) { color = new Color(0.42f, 0.27f, 0.14f, 1f) };

                    SpawnSplinter(_splinterDebrisRoot.transform, new Vector3(0.32f, 0.06f, 0.24f), new Vector3(0.58f, 0.06f, 0.11f), Quaternion.Euler(4f, 34f, -6f), woodMat);
                    SpawnSplinter(_splinterDebrisRoot.transform, new Vector3(-0.28f, 0.05f, -0.22f), new Vector3(0.46f, 0.05f, 0.09f), Quaternion.Euler(-5f, -48f, 8f), woodMat);
                }
                _splinterDebrisRoot.SetActive(true);
            }
            else if (_splinterDebrisRoot != null)
            {
                _splinterDebrisRoot.SetActive(false);
            }
        }

        private static void SpawnSplinter(Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "SplinterPlank";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }
    }
}
