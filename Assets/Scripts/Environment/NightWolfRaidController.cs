using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    [Serializable]
    public struct NightWolfIncidentRecord
    {
        public string AnimalName;
        public Vector3 WorldPosition;
        public bool WasLost;
        public int VariantIndex;
        public bool WitnessedLive;
    }

    /// <summary>
    /// Nighttime Wolf Raid System ("Gece Kurt Baskınları"):
    /// - On occasional nights (~40% chance, Sv.3+, 21:30-03:00), 1-2 stylized 3D wolves emerge from the forest.
    /// - Announces arrival purely via distant atmospheric wolf howling (NO amateurish screen warning toasts!).
    /// - Lantern light & fences slow wolves down visually (flinch/hesitate) without hard-blocking or toast spam.
    /// - Player can chase wolves away by running close (<4.8m) or interacting [E] (wolf yelps & flees).
    /// - Hybrid A+B penalty: 1st unprotected strike injures/frightens animal for 2 days (pauses production);
    ///   2nd strike on an already-injured unprotected animal loses the animal.
    /// - At dawn (06:00+ in normal gameplay time — no sleeping mechanic), plays a varied dramatic attack
    ///   cinematic + Morning Report showing what happened to unchecked animals overnight!
    /// </summary>
    public class NightWolfRaidController : MonoBehaviour
    {
        public const int WolfDefenseTutorialBit = 1 << 6;
        public const float NightRaidChance = 0.40f;
        public const int MinFarmLevelForWolves = 3;

        public static NightWolfRaidController Instance { get; private set; }

        private sealed class ActiveWolf
        {
            public GameObject Root;
            public Transform HeadPivot;
            public Transform TailPivot;
            public Transform[] Legs; // FL, FR, BL, BR
            public GameObject TargetAnimal;
            public Vector3 RetreatPoint;
            public float WalkPhase;
            public float AttackCooldown;
            public float HowlTimer;
            public bool IsFleeing;
            public bool HasAttackedOnce;
        }

        private readonly List<ActiveWolf> _wolves = new List<ActiveWolf>(4);
        private readonly List<Vector3> _lanternPositions = new List<Vector3>(32);
        private readonly List<Vector3> _fencePositions = new List<Vector3>(128);
        private readonly List<NightWolfIncidentRecord> _pendingMorningIncidents = new List<NightWolfIncidentRecord>(8);
        private readonly HashSet<GameObject> _attackedTonight = new HashSet<GameObject>();

        private int _lastEvaluatedNightDay = -1;
        private int _raidTriggerMinuteOfDay = -1;
        private bool _raidTriggeredTonight;
        private int _lastMorningReportDay = -1;
        private int _cinematicVariantCursor = 0;

        private float _nextDefenseCacheTime;
        private float _nextPlayerLookupTime;
        private Transform _playerTransform;

        private Shader _litShader;
        private Material _wolfFurDark;
        private Material _wolfFurSilver;
        private Material _wolfEyeGlow;
        private Material _wolfNoseMat;

        private AudioSource _ambientHowlSource;
        private static AudioClip s_howlClip;
        private static AudioClip s_yelpClip;
        private static AudioClip s_growlClip;

        public bool HasActiveWolves => _wolves.Count > 0;

        public static NightWolfRaidController EnsureInstance()
        {
            if (Instance != null) return Instance;

            NightWolfRaidController existing = FindAnyObjectByType<NightWolfRaidController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[NightWolfRaidController]");
            Instance = go.AddComponent<NightWolfRaidController>();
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
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _wolfFurDark = MakeMat(new Color(0.18f, 0.19f, 0.22f, 1f), 0.14f);
            _wolfFurSilver = MakeMat(new Color(0.46f, 0.48f, 0.52f, 1f), 0.16f);
            _wolfNoseMat = MakeMat(new Color(0.06f, 0.06f, 0.07f, 1f), 0.50f);
            _wolfEyeGlow = MakeMat(new Color(1.0f, 0.72f, 0.16f, 1f), 0.6f);
            if (_wolfEyeGlow.HasProperty("_EmissionColor"))
            {
                _wolfEyeGlow.EnableKeyword("_EMISSION");
                _wolfEyeGlow.SetColor("_EmissionColor", new Color(1.0f, 0.66f, 0.12f) * 2.4f);
            }

            _ambientHowlSource = gameObject.AddComponent<AudioSource>();
            _ambientHowlSource.playOnAwake = false;
            _ambientHowlSource.spatialBlend = 0f;
            _ambientHowlSource.volume = 0.55f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            TimeManager tm = TimeManager.Instance;
            if (tm == null) return;

            int day = tm.Day;
            int hour = tm.Hour;
            int minuteOfDay = hour * 60 + tm.Minute;
            bool isNightRaidWindow = (hour >= 21 || hour < 4);

            // 1. Evaluate once per evening whether wolves will visit tonight (~40% chance, Sv.3+)
            if (hour >= 21 && _lastEvaluatedNightDay != day)
            {
                _lastEvaluatedNightDay = day;
                _raidTriggeredTonight = false;
                _attackedTonight.Clear();

                int farmLevel = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
                if (farmLevel >= MinFarmLevelForWolves && HasAnyFarmAnimalInWorld() && UnityEngine.Random.value <= NightRaidChance)
                {
                    // Pick a natural night arrival time between 21:30 (1290) and 23:45 (1425)
                    _raidTriggerMinuteOfDay = UnityEngine.Random.Range(21 * 60 + 30, 23 * 60 + 45);
                }
                else
                {
                    _raidTriggerMinuteOfDay = -1;
                }
            }

            // 2. Trigger scheduled night wolf raid (audio howl ONLY, no toast spam!)
            if (!_raidTriggeredTonight && _raidTriggerMinuteOfDay > 0 && hour >= 21 && minuteOfDay >= _raidTriggerMinuteOfDay)
            {
                _raidTriggeredTonight = true;
                SpawnNightRaidPack(forceCount: 0);
            }

            // 3. Dawn dispersal (04:30+): any remaining wolves retreat back into the woods
            if (hour >= 4 && hour < 21 && _wolves.Count > 0)
            {
                for (int i = 0; i < _wolves.Count; i++)
                {
                    if (_wolves[i] != null && !_wolves[i].IsFleeing)
                    {
                        BeginWolfRetreat(_wolves[i], playYelp: false);
                    }
                }
            }

            // 4. Morning Arrival (06:00+ in normal gameplay time — NO sleeping mechanic!)
            //    If unchecked wolf attacks happened overnight, play the varied attack cinematic + Morning Report!
            if (hour >= 6 && hour < 12 && _pendingMorningIncidents.Count > 0 && _lastMorningReportDay != day)
            {
                bool blockingMenu = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
                bool storyPlaying = StoryMilestoneCinematicController.Instance != null && StoryMilestoneCinematicController.Instance.IsOpen;
                if (!blockingMenu && !storyPlaying)
                {
                    _lastMorningReportDay = day;
                    List<NightWolfIncidentRecord> batch = new List<NightWolfIncidentRecord>(_pendingMorningIncidents);
                    _pendingMorningIncidents.Clear();

                    int safeCount = CountShelteredAnimals();
                    WolfMorningCinematicAndReportUI.EnsureCreated()?.PlayMorningRaidSequence(batch, safeCount);
                }
            }

            // 5. Update live wolves
            if (_wolves.Count > 0)
            {
                if (Time.unscaledTime >= _nextDefenseCacheTime)
                {
                    _nextDefenseCacheTime = Time.unscaledTime + 2.5f;
                    RefreshDefensePositions();
                }

                UpdateWolves(Time.deltaTime, isNightRaidWindow);
            }
        }

        /// <summary>
        /// Editor / Test trigger: immediately spawns a live night wolf pack with howling audio.
        /// </summary>
        public void TriggerTestNightRaid()
        {
            _attackedTonight.Clear();
            RefreshDefensePositions();
            SpawnNightRaidPack(forceCount: 1);
        }

        /// <summary>
        /// Editor / Test trigger: previews the varied morning wolf attack cinematic + report card immediately.
        /// </summary>
        public void TriggerTestMorningReportPreview()
        {
            Vector3 spot = new Vector3(-3f, 0f, 6f);
            string name = "Holstein İneği";

            CowBarnAI cow = FindAnyObjectByType<CowBarnAI>(FindObjectsInactive.Exclude);
            if (cow != null)
            {
                spot = cow.transform.position;
                name = cow.AnimalNoun;
            }
            else
            {
                ChickenCoopAI chicken = FindAnyObjectByType<ChickenCoopAI>(FindObjectsInactive.Exclude);
                if (chicken != null)
                {
                    spot = chicken.transform.position;
                    name = "Tavuk";
                }
            }

            List<NightWolfIncidentRecord> preview = new List<NightWolfIncidentRecord>
            {
                new NightWolfIncidentRecord
                {
                    AnimalName = name,
                    WorldPosition = spot,
                    WasLost = false,
                    VariantIndex = (_cinematicVariantCursor++) % 3,
                    WitnessedLive = false
                }
            };

            WolfMorningCinematicAndReportUI.EnsureCreated()?.PlayMorningRaidSequence(preview, CountShelteredAnimals());
        }

        private void SpawnNightRaidPack(int forceCount)
        {
            RefreshDefensePositions();
            int count = forceCount > 0 ? forceCount : (UnityEngine.Random.value < 0.35f ? 2 : 1);

            // Play distant haunting wolf howl — pure audio storytelling, ZERO screen toast!
            PlayWolfHowl();

            for (int i = 0; i < count; i++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(40f, 52f);
                Vector3 spawnPos = SampleGround(-3f + Mathf.Cos(angle) * dist, 6f + Mathf.Sin(angle) * dist);
                Vector3 retreatPos = SampleGround(-3f + Mathf.Cos(angle) * 72f, 6f + Mathf.Sin(angle) * 72f);

                ActiveWolf wolf = CreateStylizedWolf(spawnPos, retreatPos, i);
                _wolves.Add(wolf);
            }

            // Trigger the ONE-TIME visual defense tutorial showcase if the player has never seen it yet
            TryPlayOneTimeDefenseAnimation();
        }

        private void TryPlayOneTimeDefenseAnimation()
        {
            int seenMask = StoryMilestoneCinematicController.ExportSeenMaskForSave();
            if ((seenMask & WolfDefenseTutorialBit) != 0) return;

            StoryMilestoneCinematicController.LoadSeenMaskFromSave(seenMask | WolfDefenseTutorialBit);

            Vector3 focusPos = _wolves.Count > 0 && _wolves[0].Root != null
                ? _wolves[0].Root.transform.position
                : SampleGround(12f, 12f);

            // Prefer focusing near an existing lantern or shelter so the one-time showcase feels grounded in their farm
            if (_lanternPositions.Count > 0)
            {
                focusPos = _lanternPositions[0];
            }
            else
            {
                AnimalShelterCapacity shelter = FindAnyObjectByType<AnimalShelterCapacity>(FindObjectsInactive.Exclude);
                if (shelter != null) focusPos = shelter.transform.position;
            }

            WolfMorningCinematicAndReportUI.EnsureCreated()?.PlayOneTimeDefenseShowcase(focusPos);
        }

        public void ScareWolfByPlayer(GameObject wolfRoot)
        {
            for (int i = 0; i < _wolves.Count; i++)
            {
                if (_wolves[i] != null && _wolves[i].Root == wolfRoot && !_wolves[i].IsFleeing)
                {
                    BeginWolfRetreat(_wolves[i], playYelp: true);
                    return;
                }
            }
        }

        private void BeginWolfRetreat(ActiveWolf wolf, bool playYelp)
        {
            if (wolf == null || wolf.IsFleeing) return;
            wolf.IsFleeing = true;
            wolf.TargetAnimal = null;
            if (playYelp && wolf.Root != null)
            {
                PlayWolfYelp(wolf.Root.transform.position);
            }
        }

        private void UpdateWolves(float dt, bool isNightRaidWindow)
        {
            Vector3 playerPos = GetPlayerOrTruckPosition(out bool hasPlayer);

            for (int i = _wolves.Count - 1; i >= 0; i--)
            {
                ActiveWolf w = _wolves[i];
                if (w == null || w.Root == null)
                {
                    _wolves.RemoveAt(i);
                    continue;
                }

                Vector3 pos = w.Root.transform.position;

                // 1. Player proximity chasing: running near a wolf scares it back into the forest!
                if (!w.IsFleeing && hasPlayer)
                {
                    Vector3 toPlayer = playerPos - pos;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude < 4.8f * 4.8f)
                    {
                        BeginWolfRetreat(w, playYelp: true);
                    }
                }

                // 2. Retreating wolf sprints to the dark treeline and despawns
                if (w.IsFleeing)
                {
                    Vector3 toRetreat = w.RetreatPoint - pos;
                    toRetreat.y = 0f;
                    float dist = toRetreat.magnitude;
                    if (dist < 2.2f)
                    {
                        Destroy(w.Root);
                        _wolves.RemoveAt(i);
                        continue;
                    }

                    Vector3 dir = toRetreat / dist;
                    float fleeSpeed = 7.4f;
                    w.Root.transform.position = SampleGround(pos.x + dir.x * fleeSpeed * dt, pos.z + dir.z * fleeSpeed * dt);
                    w.Root.transform.rotation = Quaternion.Slerp(w.Root.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 8f);
                    AnimateWolfStride(w, dt, 15f, 34f, headLow: true, tailTucked: true);
                    continue;
                }

                // 3. Stalking / Hunting an unprotected outdoor farm animal
                if (!isNightRaidWindow)
                {
                    BeginWolfRetreat(w, playYelp: false);
                    continue;
                }

                if (w.TargetAnimal == null || IsAnimalSheltered(w.TargetAnimal))
                {
                    w.TargetAnimal = FindNearestVulnerableOutdoorAnimal(pos);
                    if (w.TargetAnimal == null)
                    {
                        // All animals are safely sheltered inside Barn/Coop! Wolf prowls briefly then retreats.
                        BeginWolfRetreat(w, playYelp: false);
                        continue;
                    }
                }

                Vector3 targetPos = w.TargetAnimal.transform.position;
                Vector3 toTarget = targetPos - pos;
                toTarget.y = 0f;
                float targetDist = toTarget.magnitude;

                // Compute diegetic slowdown from nearby Lanterns & Fences (NO toast spam!)
                float speedMult = 1.0f;
                bool nearLantern = IsNearAnyPoint(pos, _lanternPositions, 6.8f);
                bool nearFence = IsNearAnyPoint(pos, _fencePositions, 2.2f);
                if (nearLantern) speedMult *= 0.50f;
                if (nearFence) speedMult *= 0.42f;

                if (targetDist <= 1.65f)
                {
                    ExecuteWolfAttackOnAnimal(w, w.TargetAnimal, hasPlayer ? playerPos : Vector3.zero, hasPlayer);
                    BeginWolfRetreat(w, playYelp: false);
                    continue;
                }

                Vector3 moveDir = toTarget / Mathf.Max(0.001f, targetDist);
                float baseSpeed = targetDist < 9f ? 4.4f : 3.2f;
                float finalSpeed = baseSpeed * speedMult;

                w.Root.transform.position = SampleGround(pos.x + moveDir.x * finalSpeed * dt, pos.z + moveDir.z * finalSpeed * dt);
                w.Root.transform.rotation = Quaternion.Slerp(w.Root.transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), dt * 6f);

                // Subtle recoil/head-lower animation when slowed by lantern light or fence (pure visual feedback!)
                float strideFreq = (nearLantern || nearFence) ? 6.5f : 11.5f;
                float strideAmp = (nearLantern || nearFence) ? 16f : 26f;
                AnimateWolfStride(w, dt, strideFreq, strideAmp, headLow: nearLantern || nearFence, tailTucked: nearLantern);
            }
        }

        private void ExecuteWolfAttackOnAnimal(ActiveWolf wolf, GameObject animalGo, Vector3 playerPos, bool hasPlayer)
        {
            if (animalGo == null || _attackedTonight.Contains(animalGo)) return;
            _attackedTonight.Add(animalGo);

            Vector3 attackPos = animalGo.transform.position;
            string animalName = ResolveAnimalDisplayName(animalGo);
            int today = TimeManager.Instance != null ? TimeManager.Instance.Day : 1;

            PlayWolfGrowl(attackPos);
            FarmAudioAndVfxFeedback.PlayBuildFeedback(attackPos + Vector3.up * 0.6f);

            AnimalWolfVulnerability vuln = AnimalWolfVulnerability.EnsureOn(animalGo);
            vuln.ApplyWolfAttack(today, out bool animalLost);

            bool witnessed = hasPlayer && Vector3.Distance(playerPos, attackPos) <= 16f;

            _pendingMorningIncidents.Add(new NightWolfIncidentRecord
            {
                AnimalName = animalName,
                WorldPosition = attackPos,
                WasLost = animalLost,
                VariantIndex = (_cinematicVariantCursor++) % 3,
                WitnessedLive = witnessed
            });

            if (animalLost)
            {
                Destroy(animalGo);
            }
        }

        private ActiveWolf CreateStylizedWolf(Vector3 spawnPos, Vector3 retreatPos, int idx)
        {
            GameObject root = new GameObject($"NightWolf_{idx}");
            root.transform.SetParent(transform, false);
            root.transform.position = spawnPos;

            // Muscular wolf torso & mane
            Transform torso = MakePart(root.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.58f, 0.46f), _wolfFurDark);
            torso.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakePart(root.transform, PrimitiveType.Sphere, "Mane", new Vector3(0f, 0.80f, 0.34f), new Vector3(0.52f, 0.48f, 0.44f), _wolfFurSilver);

            // 4 articulated running legs
            Transform[] legs = new Transform[4];
            Vector3[] legAnchors =
            {
                new Vector3(-0.16f, 0.64f, 0.34f),
                new Vector3(0.16f, 0.64f, 0.34f),
                new Vector3(-0.16f, 0.64f, -0.36f),
                new Vector3(0.16f, 0.64f, -0.36f)
            };
            for (int l = 0; l < 4; l++)
            {
                GameObject lp = new GameObject($"Leg_{l}");
                lp.transform.SetParent(root.transform, false);
                lp.transform.localPosition = legAnchors[l];
                MakePart(lp.transform, PrimitiveType.Cylinder, "Limb", new Vector3(0f, -0.32f, 0f), new Vector3(0.11f, 0.32f, 0.11f), _wolfFurDark);
                legs[l] = lp.transform;
            }

            // Head pivot with glowing amber night eyes & pointed ears
            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(root.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 0.88f, 0.54f);

            MakePart(headPivot.transform, PrimitiveType.Sphere, "Skull", Vector3.zero, new Vector3(0.32f, 0.28f, 0.38f), _wolfFurDark);
            MakePart(headPivot.transform, PrimitiveType.Cube, "Snout", new Vector3(0f, -0.04f, 0.24f), new Vector3(0.15f, 0.13f, 0.24f), _wolfFurSilver);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "Nose", new Vector3(0f, -0.02f, 0.36f), new Vector3(0.065f, 0.055f, 0.055f), _wolfNoseMat);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.095f, 0.05f, 0.14f), new Vector3(0.055f, 0.045f, 0.045f), _wolfEyeGlow);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.095f, 0.05f, 0.14f), new Vector3(0.055f, 0.045f, 0.045f), _wolfEyeGlow);

            Transform earL = MakePart(headPivot.transform, PrimitiveType.Cube, "EarL", new Vector3(-0.11f, 0.18f, -0.02f), new Vector3(0.07f, 0.16f, 0.05f), _wolfFurDark);
            earL.localRotation = Quaternion.Euler(-8f, 0f, 14f);
            Transform earR = MakePart(headPivot.transform, PrimitiveType.Cube, "EarR", new Vector3(0.11f, 0.18f, -0.02f), new Vector3(0.07f, 0.16f, 0.05f), _wolfFurDark);
            earR.localRotation = Quaternion.Euler(-8f, 0f, -14f);

            // Bushy wolf tail pivot
            GameObject tailPivot = new GameObject("TailPivot");
            tailPivot.transform.SetParent(root.transform, false);
            tailPivot.transform.localPosition = new Vector3(0f, 0.78f, -0.54f);
            Transform tailMesh = MakePart(tailPivot.transform, PrimitiveType.Capsule, "Tail", new Vector3(0f, -0.14f, -0.22f), new Vector3(0.15f, 0.28f, 0.15f), _wolfFurSilver);
            tailMesh.localRotation = Quaternion.Euler(58f, 0f, 0f);

            // Trigger collider so player can press [E] to actively scare/chase the wolf away
            BoxCollider trig = root.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.75f, 0f);
            trig.size = new Vector3(1.6f, 1.5f, 2.2f);
            root.AddComponent<WolfChaseInteractable>();

            return new ActiveWolf
            {
                Root = root,
                HeadPivot = headPivot.transform,
                TailPivot = tailPivot.transform,
                Legs = legs,
                RetreatPoint = retreatPos
            };
        }

        private static void AnimateWolfStride(ActiveWolf w, float dt, float freq, float amp, bool headLow, bool tailTucked)
        {
            w.WalkPhase += dt * freq;
            float swing = Mathf.Sin(w.WalkPhase) * amp;
            w.Legs[0].localRotation = Quaternion.Euler(swing, 0f, 0f);
            w.Legs[3].localRotation = Quaternion.Euler(swing, 0f, 0f);
            w.Legs[1].localRotation = Quaternion.Euler(-swing, 0f, 0f);
            w.Legs[2].localRotation = Quaternion.Euler(-swing, 0f, 0f);

            Quaternion targetHead = headLow ? Quaternion.Euler(24f, 0f, 0f) : Quaternion.identity;
            w.HeadPivot.localRotation = Quaternion.Slerp(w.HeadPivot.localRotation, targetHead, dt * 6f);

            Quaternion targetTail = tailTucked ? Quaternion.Euler(-38f, 0f, 0f) : Quaternion.Euler(0f, Mathf.Sin(w.WalkPhase * 0.6f) * 14f, 0f);
            w.TailPivot.localRotation = Quaternion.Slerp(w.TailPivot.localRotation, targetTail, dt * 6f);
        }

        private void RefreshDefensePositions()
        {
            _lanternPositions.Clear();
            _fencePositions.Clear();

            RemovableStructure[] structures = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < structures.Length; i++)
            {
                RemovableStructure s = structures[i];
                if (s == null || string.IsNullOrEmpty(s.StructureId)) continue;
                string id = s.StructureId.ToLowerInvariant();
                if (id.Contains("lantern"))
                {
                    _lanternPositions.Add(s.transform.position);
                }
                else if (id.Contains("fence") || id.Contains("stone_wall"))
                {
                    BrokenFenceInteractable bf = s.GetComponent<BrokenFenceInteractable>();
                    if (bf != null && bf.IsBroken) continue; // Storm-broken fences leave a gap in wolf defense!
                    _fencePositions.Add(s.transform.position);
                }
            }
        }

        private static bool IsNearAnyPoint(Vector3 pos, List<Vector3> points, float radius)
        {
            float rSq = radius * radius;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = pos - points[i];
                d.y = 0f;
                if (d.sqrMagnitude <= rSq) return true;
            }
            return false;
        }

        private static bool HasAnyFarmAnimalInWorld()
        {
            if (FindAnyObjectByType<CowBarnAI>(FindObjectsInactive.Exclude) != null) return true;
            if (FindAnyObjectByType<ChickenCoopAI>(FindObjectsInactive.Exclude) != null) return true;
            return false;
        }

        private static bool IsAnimalSheltered(GameObject animalGo)
        {
            if (animalGo == null) return true;
            CowBarnAI cow = animalGo.GetComponent<CowBarnAI>();
            if (cow != null) return cow.IsInsideBarn;
            ChickenCoopAI chicken = animalGo.GetComponent<ChickenCoopAI>();
            if (chicken != null) return chicken.IsShelteredInsideCoop;
            return false;
        }

        private static int CountShelteredAnimals()
        {
            int safe = 0;
            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++)
            {
                if (cows[i] != null && cows[i].IsInsideBarn) safe++;
            }
            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] != null && chickens[i].IsShelteredInsideCoop) safe++;
            }
            return safe;
        }

        private GameObject FindNearestVulnerableOutdoorAnimal(Vector3 fromPos)
        {
            GameObject best = null;
            float bestDistSq = float.MaxValue;

            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++)
            {
                if (cows[i] == null || cows[i].IsInsideBarn || _attackedTonight.Contains(cows[i].gameObject)) continue;
                float dSq = (cows[i].transform.position - fromPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = cows[i].gameObject;
                }
            }

            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] == null || chickens[i].IsShelteredInsideCoop || _attackedTonight.Contains(chickens[i].gameObject)) continue;
                float dSq = (chickens[i].transform.position - fromPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = chickens[i].gameObject;
                }
            }

            return best;
        }

        private static string ResolveAnimalDisplayName(GameObject animalGo)
        {
            if (animalGo == null) return "Çiftlik Hayvanı";
            CowBarnAI cow = animalGo.GetComponent<CowBarnAI>();
            if (cow != null) return cow.AnimalNoun;
            RemovableStructure rem = animalGo.GetComponent<RemovableStructure>();
            if (rem != null && !string.IsNullOrEmpty(rem.DisplayName)) return rem.DisplayName;
            return animalGo.GetComponent<ChickenCoopAI>() != null ? "Tavuk" : "Çiftlik Hayvanı";
        }

        private Vector3 GetPlayerOrTruckPosition(out bool valid)
        {
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                valid = true;
                return FarmTruckVehicleController.ActiveTruck.transform.position;
            }

            if (_playerTransform == null && Time.unscaledTime >= _nextPlayerLookupTime)
            {
                _nextPlayerLookupTime = Time.unscaledTime + 1.0f;
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _playerTransform = pc.transform;
            }

            if (_playerTransform != null)
            {
                valid = true;
                return _playerTransform.position;
            }

            valid = false;
            return Vector3.zero;
        }

        public void PlayWolfHowl()
        {
            if (s_howlClip == null) s_howlClip = CreateWolfHowlClip();
            if (_ambientHowlSource != null && s_howlClip != null)
            {
                _ambientHowlSource.pitch = UnityEngine.Random.Range(0.92f, 1.06f);
                _ambientHowlSource.PlayOneShot(s_howlClip, 0.72f);
            }
        }

        public static void PlayWolfYelp(Vector3 pos)
        {
            if (s_yelpClip == null) s_yelpClip = CreateWolfYelpClip();
            if (s_yelpClip != null) AudioSource.PlayClipAtPoint(s_yelpClip, pos, 0.8f);
        }

        public static void PlayWolfGrowl(Vector3 pos)
        {
            if (s_growlClip == null) s_growlClip = CreateWolfGrowlClip();
            if (s_growlClip != null) AudioSource.PlayClipAtPoint(s_growlClip, pos, 0.85f);
        }

        private static AudioClip CreateWolfHowlClip()
        {
            const int sr = 22050;
            const float dur = 2.8f;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;

                // Natural wolf howl pitch contour: low rise -> haunting peak -> slow melancholic fall
                float freq;
                if (u < 0.22f) freq = Mathf.Lerp(210f, 430f, u / 0.22f);
                else if (u < 0.65f) freq = 430f + Mathf.Sin(t * 5.2f) * 12f - (u - 0.22f) * 55f;
                else freq = Mathf.Lerp(406f, 235f, (u - 0.65f) / 0.35f);

                phase += (2f * Mathf.PI * freq) / sr;
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f))
                          * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.28f));

                float tone = Mathf.Sin(phase) * 0.62f
                           + Mathf.Sin(phase * 2.0f) * 0.24f
                           + Mathf.Sin(phase * 3.0f) * 0.08f;
                data[i] = Mathf.Clamp(tone * env * 0.65f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralWolfHowl", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWolfYelpClip()
        {
            const int sr = 22050;
            const float dur = 0.42f;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float freq = Mathf.Lerp(620f, 260f, u * u);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 2.2f);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.25f) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralWolfYelp", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWolfGrowlClip()
        {
            const int sr = 22050;
            const float dur = 0.65f;
            int samples = Mathf.RoundToInt(sr * dur);
            float[] data = new float[samples];
            System.Random rng = new System.Random(1337);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float env = Mathf.Sin(u * Mathf.PI);
                float rumble = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 145f * t) * 0.30f;
                float rasp = ((float)rng.NextDouble() * 2f - 1f) * 0.28f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 24f * t));
                data[i] = Mathf.Clamp((rumble + rasp) * env * 0.75f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ProceduralWolfGrowl", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static Vector3 SampleGround(float x, float z)
        {
            Vector3 probe = new Vector3(x, 20f, z);
            SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 grounded, out _);
            return grounded;
        }

        private Material MakeMat(Color color, float smoothness)
        {
            Material m = new Material(_litShader);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Transform MakePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go.transform;
        }
    }

    public class WolfChaseInteractable : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt => "Kurdu Kovala!";

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            PlayerActionAnimationController.Play(PlayerActionKind.ChaseWolfShoo);
            NightWolfRaidController.Instance?.ScareWolfByPlayer(gameObject);
        }
    }
}
