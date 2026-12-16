using System;
using System.Collections;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Player;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    public enum StoryMilestoneId
    {
        TruckRepaired = 1 << 0,
        Chapter2Bakery = 1 << 1,
        Chapter3Chicken = 1 << 2,
        Chapter4Cow = 1 << 3,
        Chapter5Artisan = 1 << 4,
        Chapter6GrandFinale = 1 << 5
    }

    /// <summary>
    /// Plays short, skippable 3D real-time mini-cinematics (3.8-4.4s) for Valley of Legacy's story milestones:
    /// - Old Red Farm Truck Restoration (6 Kalas + 4 Civata)
    /// - Chapter 2: First Bakery built (chimney smoke + village bread reaction)
    /// - Chapter 3: First Chicken placed (coop comes alive)
    /// - Chapter 4: First Cow placed (Dede's postcard from town)
    /// - Chapter 5: First Dairy or Sugar Mill built (Muhtar Kazım's trade boom news)
    /// - Chapter 6: Grand Finale Sunset Valley Flyover ("Vadinin Ustası — Hasat Bayramı")
    /// Zero scene edits required; persists seen milestones cleanly per playthrough.
    /// </summary>
    public class StoryMilestoneCinematicController : MonoBehaviour, IModalUI
    {
        private const string MilestonesPrefsKey = "FarmASU_StoryMilestones_v1";

        public static StoryMilestoneCinematicController Instance { get; private set; }

        public string WindowId => "StoryMilestoneCinematic";
        public bool IsOpen => _isPlaying;

        private Canvas _canvas;
        private TMP_FontAsset _font;
        private RectTransform _topBarRect;
        private RectTransform _bottomBarRect;
        private CanvasGroup _subtitleGroup;
        private TextMeshProUGUI _subtitleText;
        private CanvasGroup _titleGroup;
        private TextMeshProUGUI _titleMainText;
        private TextMeshProUGUI _titleSubText;
        private CanvasGroup _skipGroup;

        private bool _isPlaying;
        private Coroutine _activeRoutine;
        private int _seenMask;

        // Camera & HUD restoration state
        private Camera _mainCamera;
        private CinemachineBrain _cinemachineBrain;
        private bool _hadCinemachineBrainEnabled;
        private bool _cameraTakeoverActive;
        private Vector3 _savedCamPos;
        private Quaternion _savedCamRot;
        private float _savedCamFov = 60f;
        private Vector3 _cinematicCamPos;
        private Quaternion _cinematicCamRot;

        private readonly List<CanvasGroup> _hiddenHudGroups = new List<CanvasGroup>();
        private readonly List<float> _hiddenHudPrevAlphas = new List<float>();
        private readonly List<bool> _hiddenHudPrevBlocks = new List<bool>();
        private readonly List<bool> _hiddenHudPrevInteract = new List<bool>();

        // Engine start SFX for Truck Restoration
        private AudioSource _sfxSource;
        private static AudioClip s_engineStartClip;

        // Finale post-banner info
        private string _pendingSpeaker;
        private string _pendingSpeech;
        private float _pendingSpeechDuration;

        public static StoryMilestoneCinematicController EnsureInstance()
        {
            if (Instance != null) return Instance;

            StoryMilestoneCinematicController existing = FindAnyObjectByType<StoryMilestoneCinematicController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[StoryMilestoneCinematicController]");
            Instance = go.AddComponent<StoryMilestoneCinematicController>();
            return Instance;
        }

        public static void ResetForNewGame()
        {
            PlayerPrefs.SetInt(MilestonesPrefsKey, 0);
            PlayerPrefs.Save();
            if (Instance != null)
            {
                Instance._seenMask = 0;
            }
        }

        public static int ExportSeenMaskForSave()
        {
            return Instance != null ? Instance._seenMask : PlayerPrefs.GetInt(MilestonesPrefsKey, 0);
        }

        public static int ExportSeenMask() => ExportSeenMaskForSave();

        public static void LoadSeenMaskFromSave(int savedMask)
        {
            int clean = Mathf.Max(0, savedMask);
            PlayerPrefs.SetInt(MilestonesPrefsKey, clean);
            PlayerPrefs.Save();
            if (Instance != null)
            {
                Instance._seenMask = clean;
            }
        }

        public static void LoadSeenMask(int mask) => LoadSeenMaskFromSave(mask);

        public static bool HasSeen(StoryMilestoneId id)
        {
            int mask = Instance != null ? Instance._seenMask : PlayerPrefs.GetInt(MilestonesPrefsKey, 0);
            return (mask & (int)id) != 0;
        }

        private void MarkSeen(StoryMilestoneId id)
        {
            _seenMask |= (int)id;
            PlayerPrefs.SetInt(MilestonesPrefsKey, _seenMask);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Called by BuildMenuUI right after placing a structure or animal.
        /// Triggers the matching Chapter 2-5 mini-cinematic the FIRST time that landmark is built.
        /// </summary>
        public static void NotifyLandmarkPlaced(string buildId, Vector3 worldPos)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(buildId)) return;
            if (OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen) return;

            string key = buildId.ToLowerInvariant();
            StoryMilestoneCinematicController ctrl = EnsureInstance();
            if (ctrl == null || ctrl._isPlaying) return;

            if (key == "bakery" && !HasSeen(StoryMilestoneId.Chapter2Bakery))
            {
                ctrl.MarkSeen(StoryMilestoneId.Chapter2Bakery);
                ctrl.StartLandmarkOrbitCinematic(
                    targetPos: worldPos + Vector3.up * 1.8f,
                    orbitRadius: 7.5f,
                    orbitHeight: 4.2f,
                    duration: 4.2f,
                    subtitle: "Köyün taş fırını yıllar sonra yeniden tütmeye başladı!",
                    titleMain: "BÖLÜM 2 • KÖY FIRINI",
                    titleSub: "Sıcak ekmek kokusu tüm vadiye yayılıyor",
                    spawnSmoke: true,
                    smokeOffset: Vector3.up * 3.4f,
                    postSpeaker: "MUHTAR KAZIM",
                    postSpeech: "\"Ooo yeğenim, taze ekmek kokusu ta köy meydanına kadar geldi! Ellerine sağlık!\"",
                    postSpeechDuration: 5.5f);
            }
            else if (key == "farm_chicken" && !HasSeen(StoryMilestoneId.Chapter3Chicken))
            {
                ctrl.MarkSeen(StoryMilestoneId.Chapter3Chicken);
                ctrl.StartLandmarkOrbitCinematic(
                    targetPos: worldPos + Vector3.up * 0.55f,
                    orbitRadius: 4.6f,
                    orbitHeight: 2.2f,
                    duration: 3.8f,
                    subtitle: "Boş kalan kümes yıllar sonra yeniden şenlendi!",
                    titleMain: "BÖLÜM 3 • KÜMES ŞENLENDİ",
                    titleSub: "İlk tavukların çimenlere adım attı",
                    spawnSmoke: false,
                    smokeOffset: Vector3.zero,
                    postSpeaker: "MUHTAR KAZIM",
                    postSpeech: "\"Gıdak seslerini özlemişiz be! Taze yumurtalar çıktı mı ilk sipariş benden!\"",
                    postSpeechDuration: 5.2f);
            }
            else if (key == "farm_cow" && !HasSeen(StoryMilestoneId.Chapter4Cow))
            {
                ctrl.MarkSeen(StoryMilestoneId.Chapter4Cow);
                ctrl.StartLandmarkOrbitCinematic(
                    targetPos: worldPos + Vector3.up * 1.15f,
                    orbitRadius: 5.8f,
                    orbitHeight: 2.8f,
                    duration: 4.2f,
                    subtitle: "Büyük ahır yeniden dolmaya başladı... Vadi eski bereketine kavuşuyor!",
                    titleMain: "BÖLÜM 4 • BÜYÜK AHIR",
                    titleSub: "Çiftçi Dede'den kasabadan kartpostal var",
                    spawnSmoke: false,
                    smokeOffset: Vector3.zero,
                    postSpeaker: "ÇİFTÇİ DEDE (KARTPOSTAL)",
                    postSpeech: "\"Duyduğuma göre ahır ineklerle şenlenmiş evlat! Seninle ne kadar gurur duysam az. — Deden\"",
                    postSpeechDuration: 6.2f);
            }
            else if ((key == "dairy" || key == "sugar_mill") && !HasSeen(StoryMilestoneId.Chapter5Artisan))
            {
                ctrl.MarkSeen(StoryMilestoneId.Chapter5Artisan);
                string label = key == "dairy" ? "Mandıra" : "Şeker Değirmeni";
                ctrl.StartLandmarkOrbitCinematic(
                    targetPos: worldPos + Vector3.up * 1.9f,
                    orbitRadius: 7.8f,
                    orbitHeight: 4.4f,
                    duration: 4.2f,
                    subtitle: $"{label} faaliyete geçti! Çiftliğin artık vadinin gözde üretim merkezi...",
                    titleMain: "BÖLÜM 5 • MANDIRA & ŞEKER",
                    titleSub: "Vadi ürünleri çevre köylerde konuşuluyor",
                    spawnSmoke: true,
                    smokeOffset: Vector3.up * 3.0f,
                    postSpeaker: "MUHTAR KAZIM",
                    postSpeech: "\"Yeğenim çevre köylerden sipariş yağıyor! Bu gidişle vadiye festival kuracağız!\"",
                    postSpeechDuration: 5.8f);
            }
        }

        /// <summary>
        /// Plays the 4.2s 3D Red Farm Truck Restoration mini-cinematic (engine ignition + sparks + exhaust).
        /// </summary>
        public static void PlayTruckRestoredCinematic(Transform truckTransform, bool forcePreview = false)
        {
            if (!Application.isPlaying || truckTransform == null) return;
            StoryMilestoneCinematicController ctrl = EnsureInstance();
            if (ctrl == null || ctrl._isPlaying) return;

            if (!forcePreview)
            {
                ctrl.MarkSeen(StoryMilestoneId.TruckRepaired);
            }

            ctrl.PlayEngineStartSfx();
            ctrl.SpawnCelebrationParticles(truckTransform.position + Vector3.up * 1.2f, new Color(1f, 0.82f, 0.30f, 1f), 28);
            ctrl.SpawnCelebrationParticles(truckTransform.position - truckTransform.forward * 2.2f + Vector3.up * 0.55f, new Color(0.82f, 0.82f, 0.85f, 0.85f), 20);

            ctrl.StartLandmarkOrbitCinematic(
                targetPos: truckTransform.position + Vector3.up * 1.15f,
                orbitRadius: 6.8f,
                orbitHeight: 2.9f,
                duration: 4.4f,
                subtitle: "Dedenin emektar kırmızı kamyoneti yıllar sonra yeniden çalıştı!",
                titleMain: "KAMYONET ONARILDI",
                titleSub: "[E] ile direksiyona geçip vadiyi gezebilirsin",
                spawnSmoke: false,
                smokeOffset: Vector3.zero,
                postSpeaker: "MUHTAR KAZIM",
                postSpeech: "\"Vay be yeğenim! Dedenin paslı kamyonetini canavar gibi yapmışsın, tozu dumana kat bakalım!\"",
                postSpeechDuration: 6.0f);
        }

        /// <summary>
        /// Plays the Chapter 6 Grand Finale golden-sunset valley flyover ("Vadinin Ustası — Hasat Bayramı").
        /// </summary>
        public static void PlayGrandFinaleCinematic(bool forcePreview = false)
        {
            if (!Application.isPlaying) return;
            StoryMilestoneCinematicController ctrl = EnsureInstance();
            if (ctrl == null || ctrl._isPlaying) return;
            if (!forcePreview && HasSeen(StoryMilestoneId.Chapter6GrandFinale)) return;

            if (!forcePreview)
            {
                ctrl.MarkSeen(StoryMilestoneId.Chapter6GrandFinale);
            }

            ctrl.StartGrandFinale();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _seenMask = PlayerPrefs.GetInt(MilestonesPrefsKey, 0);
            ResolveFont();
            BuildAudio();
            BuildCanvasUI();
            BindProgressionEvents();
        }

        private void OnDestroy()
        {
            RestoreCameraAndHudImmediate();
            if (FarmProgressionManager.Instance != null)
            {
                FarmProgressionManager.Instance.OnLevelUp -= HandleFarmLevelUp;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void BindProgressionEvents()
        {
            FarmProgressionManager prog = FarmProgressionManager.Instance;
            if (prog != null)
            {
                prog.OnLevelUp -= HandleFarmLevelUp;
                prog.OnLevelUp += HandleFarmLevelUp;
            }
        }

        private void HandleFarmLevelUp(int newLevel, int newMaxSoilPlots)
        {
            if (newLevel >= 6 && !HasSeen(StoryMilestoneId.Chapter6GrandFinale))
            {
                StartCoroutine(DelayedGrandFinaleTrigger());
            }
        }

        private IEnumerator DelayedGrandFinaleTrigger()
        {
            // Wait until LevelUpPopupUI closes so we don't overlap modals
            float safety = 0f;
            while (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen && safety < 25f)
            {
                safety += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.45f);
            PlayGrandFinaleCinematic(forcePreview: false);
        }

        public void Open() { }

        public void Close()
        {
            if (_isPlaying)
            {
                FinishCinematic(wasSkipped: true);
            }
        }

        private void Update()
        {
            if (!_isPlaying) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                FinishCinematic(wasSkipped: true);
            }
        }

        private void LateUpdate()
        {
            if (_isPlaying && _cameraTakeoverActive && _mainCamera != null)
            {
                _mainCamera.transform.SetPositionAndRotation(_cinematicCamPos, _cinematicCamRot);
            }
        }

        // =========================================================================
        // MINI-CINEMATIC & GRAND FINALE RUNNERS
        // =========================================================================

        private void StartLandmarkOrbitCinematic(
            Vector3 targetPos,
            float orbitRadius,
            float orbitHeight,
            float duration,
            string subtitle,
            string titleMain,
            string titleSub,
            bool spawnSmoke,
            Vector3 smokeOffset,
            string postSpeaker,
            string postSpeech,
            float postSpeechDuration)
        {
            BeginCinematicShell(postSpeaker, postSpeech, postSpeechDuration);
            if (spawnSmoke)
            {
                SpawnCelebrationParticles(targetPos + smokeOffset, new Color(0.95f, 0.92f, 0.86f, 0.78f), 24);
            }
            _activeRoutine = StartCoroutine(RunLandmarkOrbitRoutine(targetPos, orbitRadius, orbitHeight, duration, subtitle, titleMain, titleSub));
        }

        private void StartGrandFinale()
        {
            BeginCinematicShell(
                "ÇİFTÇİ DEDE (VADİYE DÖNÜŞ)",
                "\"Bıraktığım o sessiz vadiyi cennete çevirmişsin torunum... Artık bu toprakların gerçek ustası sensin!\"",
                7.0f);

            // Set breathtaking golden sunset hour (18:10) for the Grand Finale
            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (tm != null)
            {
                tm.SetTimeAndNotify(Mathf.Max(1, tm.Day), 18, 10);
            }

            FarmAudioAndVfxFeedback.PlayLevelUpCelebration();
            _activeRoutine = StartCoroutine(RunGrandFinaleRoutine());
        }

        private void BeginCinematicShell(string postSpeaker, string postSpeech, float postSpeechDuration)
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }

            RestoreCameraAndHudImmediate();

            _pendingSpeaker = postSpeaker;
            _pendingSpeech = postSpeech;
            _pendingSpeechDuration = postSpeechDuration;
            _isPlaying = true;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            HideGameplayHud();
            CaptureGameplayCameraPose();
            BeginCameraTakeover();

            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(true);
            }
            if (_skipGroup != null)
            {
                _skipGroup.alpha = 1f;
                _skipGroup.interactable = true;
                _skipGroup.blocksRaycasts = true;
            }
            if (_subtitleGroup != null) _subtitleGroup.alpha = 0f;
            if (_titleGroup != null) _titleGroup.alpha = 0f;
            SetLetterboxHeight(0f);
        }

        private IEnumerator RunLandmarkOrbitRoutine(
            Vector3 targetPos,
            float radius,
            float height,
            float duration,
            string subtitle,
            string titleMain,
            string titleSub)
        {
            if (_subtitleText != null) _subtitleText.text = subtitle;
            if (_titleMainText != null) _titleMainText.text = titleMain;
            if (_titleSubText != null) _titleSubText.text = titleSub;

            // Choose an orbit arc starting from the camera's current horizontal angle
            Vector3 flatFromTarget = _savedCamPos - targetPos;
            flatFromTarget.y = 0f;
            float baseAngle = flatFromTarget.sqrMagnitude > 0.1f
                ? Mathf.Atan2(flatFromTarget.z, flatFromTarget.x)
                : -Mathf.PI * 0.5f;

            float startAngle = baseAngle - 0.55f;
            float endAngle = baseAngle + 0.65f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float eased = SmoothStep01(u);

                float ang = Mathf.Lerp(startAngle, endAngle, eased);
                Vector3 orbitPos = targetPos + new Vector3(Mathf.Cos(ang) * radius, height + Mathf.Sin(u * Mathf.PI) * 0.65f, Mathf.Sin(ang) * radius);
                orbitPos = GroundSafePoint(orbitPos, 1.4f);

                // Smoothly blend out of gameplay camera (first 16%) and back into gameplay camera (last 20%)
                Vector3 finalPos = orbitPos;
                Quaternion orbitRot = Quaternion.LookRotation((targetPos - orbitPos).normalized, Vector3.up);
                Quaternion finalRot = orbitRot;

                if (u < 0.16f)
                {
                    float inU = SmoothStep01(u / 0.16f);
                    finalPos = Vector3.Lerp(_savedCamPos, orbitPos, inU);
                    finalRot = Quaternion.Slerp(_savedCamRot, orbitRot, inU);
                    SetLetterboxHeight(Mathf.Lerp(0f, 82f, inU));
                }
                else if (u > 0.80f)
                {
                    float outU = SmoothStep01((u - 0.80f) / 0.20f);
                    finalPos = Vector3.Lerp(orbitPos, _savedCamPos, outU);
                    finalRot = Quaternion.Slerp(orbitRot, _savedCamRot, outU);
                    SetLetterboxHeight(Mathf.Lerp(82f, 0f, outU));
                    SetGameplayHudAlpha(outU);
                }
                else
                {
                    SetLetterboxHeight(82f);
                }

                _cinematicCamPos = finalPos;
                _cinematicCamRot = finalRot;

                // Subtitle & compact top title fade
                float textAlpha = 0f;
                if (u >= 0.12f && u <= 0.26f) textAlpha = SmoothStep01((u - 0.12f) / 0.14f);
                else if (u > 0.26f && u < 0.78f) textAlpha = 1f;
                else if (u >= 0.78f && u <= 0.92f) textAlpha = 1f - SmoothStep01((u - 0.78f) / 0.14f);

                if (_subtitleGroup != null) _subtitleGroup.alpha = textAlpha;
                if (_titleGroup != null) _titleGroup.alpha = textAlpha;

                yield return null;
            }

            FinishCinematic(wasSkipped: false);
        }

        private IEnumerator RunGrandFinaleRoutine()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            Vector3 center = pc != null ? pc.transform.position : Vector3.zero;

            if (_titleMainText != null) _titleMainText.text = "VADİNİN USTASI";
            if (_titleSubText != null) _titleSubText.text = "BÖLÜM 6  •  HASAT BAYRAMI";

            // Shot 1 (5.0s): Wide golden sunset arc sweeping over the entire thriving farmstead
            Vector3 s1Start = GroundSafePoint(center + new Vector3(-28f, 15.5f, -24f), 5.0f);
            Vector3 s1End = GroundSafePoint(center + new Vector3(24f, 13.5f, -18f), 5.0f);
            if (_subtitleText != null) _subtitleText.text = "Bir avuç buğdayla başlayan yolculuk, altın bir vadiye dönüştü...";

            float dur1 = 5.0f;
            float elapsed = 0f;
            while (elapsed < dur1)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur1);
                float eased = SmoothStep01(u);

                Vector3 pos = Vector3.Lerp(s1Start, s1End, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 2.4f;
                _cinematicCamPos = pos;
                _cinematicCamRot = Quaternion.LookRotation((center + Vector3.up * 2.0f - pos).normalized, Vector3.up);

                if (u < 0.15f) SetLetterboxHeight(Mathf.Lerp(0f, 96f, SmoothStep01(u / 0.15f)));
                else SetLetterboxHeight(96f);

                if (_subtitleGroup != null)
                {
                    float a = u < 0.15f ? SmoothStep01(u / 0.15f) : (u > 0.85f ? 1f - SmoothStep01((u - 0.85f) / 0.15f) : 1f);
                    _subtitleGroup.alpha = a;
                }
                yield return null;
            }

            // Shot 2 (4.5s): Hero descent back behind the master farmer with Grand Finale title card
            Vector3 s2Start = GroundSafePoint(center + new Vector3(2f, 8.8f, -14.5f), 3.0f);
            Quaternion s2StartRot = Quaternion.LookRotation((center + Vector3.up * 1.5f - s2Start).normalized, Vector3.up);
            if (_subtitleText != null) _subtitleText.text = "Deden bu vadiye baksa seninle gurur duyardı. Nice bereketli hasatlara!";

            float dur2 = 4.5f;
            elapsed = 0f;
            while (elapsed < dur2)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur2);
                float eased = SmoothStep01(u);

                Vector3 pos = Vector3.Lerp(s2Start, _savedCamPos, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.1f * (1f - u);
                _cinematicCamPos = pos;
                _cinematicCamRot = Quaternion.Slerp(s2StartRot, _savedCamRot, eased);

                if (_titleGroup != null)
                {
                    float a = u < 0.22f ? SmoothStep01(u / 0.22f) : (u > 0.72f ? 1f - SmoothStep01((u - 0.72f) / 0.28f) : 1f);
                    _titleGroup.alpha = a;
                }
                if (_subtitleGroup != null)
                {
                    float a = u < 0.18f ? SmoothStep01(u / 0.18f) : (u > 0.78f ? 1f - SmoothStep01((u - 0.78f) / 0.22f) : 1f);
                    _subtitleGroup.alpha = a;
                }

                if (u >= 0.72f)
                {
                    float outU = SmoothStep01((u - 0.72f) / 0.28f);
                    SetLetterboxHeight(Mathf.Lerp(96f, 0f, outU));
                    SetGameplayHudAlpha(outU);
                }

                yield return null;
            }

            FinishCinematic(wasSkipped: false);
        }

        private void FinishCinematic(bool wasSkipped)
        {
            if (!_isPlaying) return;

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }

            _isPlaying = false;
            SetLetterboxHeight(0f);
            if (_subtitleGroup != null) _subtitleGroup.alpha = 0f;
            if (_titleGroup != null) _titleGroup.alpha = 0f;
            if (_skipGroup != null) _skipGroup.alpha = 0f;
            if (_canvas != null) _canvas.gameObject.SetActive(false);

            RestoreCameraAndHudImmediate();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }

            if (!string.IsNullOrEmpty(_pendingSpeaker) && !string.IsNullOrEmpty(_pendingSpeech))
            {
                OpeningStoryIntroController.ShowVillageSpeechBanner(_pendingSpeaker, _pendingSpeech, _pendingSpeechDuration);
            }
        }

        // =========================================================================
        // CAMERA, HUD & VFX HELPERS
        // =========================================================================

        private void CaptureGameplayCameraPose()
        {
            _mainCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (_mainCamera == null) return;
            _savedCamPos = _mainCamera.transform.position;
            _savedCamRot = _mainCamera.transform.rotation;
            _savedCamFov = _mainCamera.fieldOfView;
        }

        private void BeginCameraTakeover()
        {
            if (_mainCamera == null) CaptureGameplayCameraPose();
            if (_mainCamera == null) return;

            _cinemachineBrain = _mainCamera.GetComponent<CinemachineBrain>();
            if (_cinemachineBrain != null)
            {
                _hadCinemachineBrainEnabled = _cinemachineBrain.enabled;
                _cinemachineBrain.enabled = false;
            }
            _cameraTakeoverActive = true;
        }

        private void RestoreCameraAndHudImmediate()
        {
            if (_cameraTakeoverActive)
            {
                _cameraTakeoverActive = false;
                if (_mainCamera != null)
                {
                    _mainCamera.transform.SetPositionAndRotation(_savedCamPos, _savedCamRot);
                    _mainCamera.fieldOfView = _savedCamFov;
                }
                if (_cinemachineBrain != null)
                {
                    _cinemachineBrain.enabled = _hadCinemachineBrainEnabled;
                }
            }
            RestoreGameplayHud();
        }

        private void HideGameplayHud()
        {
            RestoreGameplayHud();
            HashSet<Canvas> hudCanvases = new HashSet<Canvas>();

            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas c = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (c != null && c != _canvas) hudCanvases.Add(c);
            }
            if (StarterQuestHUD.Instance != null)
            {
                Canvas c = StarterQuestHUD.Instance.GetComponentInParent<Canvas>();
                if (c != null && c != _canvas) hudCanvases.Add(c);
            }
            HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Exclude);
            if (hb != null)
            {
                Canvas c = hb.GetComponentInParent<Canvas>();
                if (c != null && c != _canvas) hudCanvases.Add(c);
            }

            foreach (Canvas hudCanvas in hudCanvases)
            {
                CanvasGroup cg = hudCanvas.GetComponent<CanvasGroup>();
                if (cg == null) cg = hudCanvas.gameObject.AddComponent<CanvasGroup>();
                _hiddenHudGroups.Add(cg);
                _hiddenHudPrevAlphas.Add(cg.alpha);
                _hiddenHudPrevBlocks.Add(cg.blocksRaycasts);
                _hiddenHudPrevInteract.Add(cg.interactable);
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }
        }

        private void SetGameplayHudAlpha(float normalized)
        {
            for (int i = 0; i < _hiddenHudGroups.Count; i++)
            {
                if (_hiddenHudGroups[i] != null)
                {
                    _hiddenHudGroups[i].alpha = Mathf.Lerp(0f, _hiddenHudPrevAlphas[i], normalized);
                }
            }
        }

        private void RestoreGameplayHud()
        {
            for (int i = 0; i < _hiddenHudGroups.Count; i++)
            {
                CanvasGroup cg = _hiddenHudGroups[i];
                if (cg != null)
                {
                    cg.alpha = _hiddenHudPrevAlphas[i];
                    cg.blocksRaycasts = _hiddenHudPrevBlocks[i];
                    cg.interactable = _hiddenHudPrevInteract[i];
                }
            }
            _hiddenHudGroups.Clear();
            _hiddenHudPrevAlphas.Clear();
            _hiddenHudPrevBlocks.Clear();
            _hiddenHudPrevInteract.Clear();
        }

        private void SpawnCelebrationParticles(Vector3 worldPos, Color color, int count)
        {
            GameObject go = new GameObject("MilestoneVfxBurst");
            go.transform.position = worldPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.8f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.48f);
            main.startColor = color;
            main.gravityModifier = -0.18f; // Gentle upward rise like chimney smoke / warm sparks

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                Material mat = new Material(sh);
                mat.color = color;
                psr.sharedMaterial = mat;
            }

            ps.Play();
            Destroy(go, 3.0f);
        }

        private static Vector3 GroundSafePoint(Vector3 pt, float minClearance)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                float groundY = terrain.SampleHeight(pt) + terrain.GetPosition().y;
                if (pt.y < groundY + minClearance) pt.y = groundY + minClearance;
            }
            return pt;
        }

        private static float SmoothStep01(float x)
        {
            float c = Mathf.Clamp01(x);
            return c * c * (3f - 2f * c);
        }

        // =========================================================================
        // UI & PROCEDURAL ENGINE AUDIO
        // =========================================================================

        private void ResolveFont()
        {
            if (TMP_Settings.defaultFontAsset != null) { _font = TMP_Settings.defaultFontAsset; return; }
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (existing != null && existing.font != null) _font = existing.font;
        }

        private void BuildAudio()
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.55f;

            if (s_engineStartClip == null)
            {
                const int sr = 22050;
                const float dur = 1.6f;
                int total = (int)(sr * dur);
                float[] data = new float[total];
                System.Random rng = new System.Random(108);

                for (int i = 0; i < total; i++)
                {
                    float t = i / (float)sr;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    // Starter crank (0..0.55s) -> warm low vintage truck engine rev (0.55..1.6s)
                    float sample;
                    if (t < 0.55f)
                    {
                        float crank = Mathf.Sin(2f * Mathf.PI * 14f * t);
                        sample = (Mathf.Sin(2f * Mathf.PI * (78f + crank * 16f) * t) * 0.5f + noise * 0.25f) * Mathf.Clamp01(t / 0.08f);
                    }
                    else
                    {
                        float rt = t - 0.55f;
                        float revFreq = Mathf.Lerp(58f, 118f, Mathf.Sin(Mathf.Clamp01(rt / 0.7f) * Mathf.PI * 0.85f));
                        float rumble = Mathf.Sin(2f * Mathf.PI * revFreq * t) * 0.52f
                                     + Mathf.Sin(2f * Mathf.PI * (revFreq * 0.5f) * t) * 0.34f
                                     + noise * 0.14f;
                        float fade = 1f - Mathf.Clamp01((rt - 0.65f) / 0.40f);
                        sample = rumble * fade;
                    }
                    data[i] = Mathf.Clamp(sample * 0.55f, -0.85f, 0.85f);
                }

                s_engineStartClip = AudioClip.Create("TruckEngineStart", total, 1, sr, false);
                s_engineStartClip.SetData(data, 0);
            }
        }

        private void PlayEngineStartSfx()
        {
            if (_sfxSource != null && s_engineStartClip != null)
            {
                _sfxSource.PlayOneShot(s_engineStartClip, 0.72f);
            }
        }

        private void BuildCanvasUI()
        {
            GameObject canvasGo = new GameObject("StoryMilestoneCinematicCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 490;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _topBarRect = CreateBar(canvasGo.transform, "TopBar", isTop: true);
            _bottomBarRect = CreateBar(canvasGo.transform, "BottomBar", isTop: false);

            // Title Card (Upper-center)
            GameObject titleGo = new GameObject("MilestoneTitle", typeof(RectTransform));
            titleGo.transform.SetParent(canvasGo.transform, false);
            RectTransform tRt = titleGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 1f);
            tRt.anchorMax = new Vector2(0.5f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -112f);
            tRt.sizeDelta = new Vector2(960f, 118f);
            _titleGroup = titleGo.AddComponent<CanvasGroup>();
            _titleGroup.alpha = 0f;
            _titleGroup.blocksRaycasts = false;

            _titleMainText = CreateTMP("TitleMain", titleGo.transform, "", 44f, FontStyles.Bold, new Color32(250, 214, 124, 255));
            _titleMainText.rectTransform.anchorMin = new Vector2(0f, 0.42f);
            _titleMainText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleMainText.characterSpacing = 4f;

            _titleSubText = CreateTMP("TitleSub", titleGo.transform, "", 22f, FontStyles.Italic, new Color32(248, 240, 218, 240));
            _titleSubText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _titleSubText.rectTransform.anchorMax = new Vector2(1f, 0.42f);

            // Subtitle Bar (Lower-center)
            GameObject subGo = new GameObject("MilestoneSubtitle", typeof(RectTransform));
            subGo.transform.SetParent(canvasGo.transform, false);
            RectTransform sRt = subGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.16f, 0f);
            sRt.anchorMax = new Vector2(0.84f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 108f);
            sRt.sizeDelta = new Vector2(0f, 68f);

            Image subBg = subGo.AddComponent<Image>();
            subBg.color = new Color(0.05f, 0.03f, 0.02f, 0.76f);
            subBg.raycastTarget = false;

            _subtitleGroup = subGo.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;
            _subtitleGroup.blocksRaycasts = false;

            _subtitleText = CreateTMP("SubText", subGo.transform, "", 25f, FontStyles.Italic, new Color32(252, 241, 212, 255));
            _subtitleText.rectTransform.anchorMin = Vector2.zero;
            _subtitleText.rectTransform.anchorMax = Vector2.one;
            _subtitleText.rectTransform.offsetMin = new Vector2(24f, 6f);
            _subtitleText.rectTransform.offsetMax = new Vector2(-24f, -6f);

            // Skip Button (Bottom-right)
            GameObject skipGo = new GameObject("MilestoneSkip", typeof(RectTransform));
            skipGo.transform.SetParent(canvasGo.transform, false);
            RectTransform skRt = skipGo.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 0f);
            skRt.anchorMax = new Vector2(1f, 0f);
            skRt.pivot = new Vector2(1f, 0f);
            skRt.anchoredPosition = new Vector2(-34f, 22f);
            skRt.sizeDelta = new Vector2(216f, 40f);

            Image skBg = skipGo.AddComponent<Image>();
            skBg.color = new Color(0.12f, 0.08f, 0.05f, 0.80f);
            _skipGroup = skipGo.AddComponent<CanvasGroup>();
            _skipGroup.alpha = 0f;

            Button skBtn = skipGo.AddComponent<Button>();
            skBtn.targetGraphic = skBg;
            skBtn.onClick.AddListener(() => FinishCinematic(wasSkipped: true));

            TextMeshProUGUI skTxt = CreateTMP("SkipTxt", skipGo.transform, "[Space / Esc] Geç", 17f, FontStyles.Bold, new Color32(246, 228, 186, 255));
            skTxt.rectTransform.anchorMin = Vector2.zero;
            skTxt.rectTransform.anchorMax = Vector2.one;

            canvasGo.SetActive(false);
        }

        private static RectTransform CreateBar(Transform parent, string name, bool isTop)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            rt.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rt.pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.03f, 0.02f, 0.02f, 1f);
            img.raycastTarget = false;
            return rt;
        }

        private void SetLetterboxHeight(float px)
        {
            if (_topBarRect != null) _topBarRect.sizeDelta = new Vector2(0f, px);
            if (_bottomBarRect != null) _bottomBarRect.sizeDelta = new Vector2(0f, px);
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
