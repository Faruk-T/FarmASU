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
using Random = UnityEngine.Random;

namespace FarmASU.UI
{
    /// <summary>
    /// Hybrid Opening Story Intro ("Dedenin Mektubu & Miras Kalan Vadi"):
    /// - Phase 1: Interactive Wax-Sealed Aged Parchment Letter from Çiftçi Dede
    /// - Phase 2: Real-Time 3D Cinematic Valley Flyover Cutscene with letterbox bars,
    ///            golden dawn lighting, Turkish film subtitles, and title card
    /// - Phase 3: Seamless glide directly into the player's gameplay camera + HUD fade-in
    /// Plays ONLY on Fresh New Game (never on SaveManager.LoadGame) and via Editor Preview menu.
    /// </summary>
    public class OpeningStoryIntroController : MonoBehaviour, IModalUI
    {
        public static OpeningStoryIntroController Instance { get; private set; }

        public string WindowId => "OpeningStoryIntro";
        public bool IsOpen => _isPlaying;

        private enum IntroPhase
        {
            None,
            SealedEnvelope,
            ReadingLetter,
            CinematicFlyover
        }

        // Cached procedural sprites (created once per session)
        private static Sprite s_woodFrameSprite;
        private static Sprite s_parchmentSprite;
        private static Sprite s_waxSealSprite;
        private static Sprite s_greenButtonSprite;
        private static Sprite s_skipPillSprite;
        private static Sprite s_softVignetteSprite;

        private static readonly Color32 InkEspresso = new Color32(46, 24, 10, 255);
        private static readonly Color32 InkWarmBrown = new Color32(92, 54, 24, 255);
        private static readonly Color32 GoldAccent = new Color32(248, 212, 122, 255);

        private Canvas _canvas;
        private TMP_FontAsset _font;

        // Phase 1 UI (Wax-Sealed Letter)
        private CanvasGroup _backdropGroup;
        private CanvasGroup _letterCardGroup;
        private RectTransform _letterCardRect;
        private CanvasGroup _sealedViewGroup;
        private RectTransform _waxSealRect;
        private Button _waxSealButton;
        private CanvasGroup _openLetterGroup;
        private readonly List<CanvasGroup> _paragraphGroups = new List<CanvasGroup>();
        private CanvasGroup _startJourneyBtnGroup;
        private Button _startJourneyButton;

        // Phase 2 UI (Cinema Letterbox + Subtitles + Title Card)
        private RectTransform _topBarRect;
        private RectTransform _bottomBarRect;
        private CanvasGroup _subtitleGroup;
        private TextMeshProUGUI _subtitleText;
        private CanvasGroup _titleCardGroup;
        private TextMeshProUGUI _titleMainText;
        private TextMeshProUGUI _titleSubText;
        private CanvasGroup _skipGroup;
        private Button _skipButton;
        private TextMeshProUGUI _skipLabel;

        // Reusable non-blocking village character speech banner (Muhtar Kazım / Çiftçi Dede)
        private Canvas _speechCanvas;
        private CanvasGroup _speechBannerGroup;
        private TextMeshProUGUI _speechSpeakerText;
        private TextMeshProUGUI _speechBodyText;
        private Coroutine _speechBannerRoutine;

        // Procedural cozy intro audio (dawn acoustic arpeggio + wax seal crack / parchment rustle)
        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private static AudioClip s_dawnMusicClip;
        private static AudioClip s_waxCrackClip;
        private Coroutine _musicFadeRoutine;

        // Runtime State
        private bool _isPlaying;
        private IntroPhase _phase = IntroPhase.None;
        private Coroutine _activeRoutine;
        private float _sealPulseTime;
        private bool _paragraphRevealFastForward;

        // Camera & HUD Restoration State
        private Camera _mainCamera;
        private CinemachineBrain _cinemachineBrain;
        private bool _hadCinemachineBrainEnabled;
        private bool _cameraTakeoverActive;
        private Vector3 _savedGameplayCamPos;
        private Quaternion _savedGameplayCamRot;
        private float _savedGameplayCamFov = 60f;
        private Vector3 _cinematicCamPos;
        private Quaternion _cinematicCamRot;

        private readonly List<CanvasGroup> _hiddenHudGroups = new List<CanvasGroup>();
        private readonly List<float> _hiddenHudPrevAlphas = new List<float>();
        private readonly List<bool> _hiddenHudPrevBlocks = new List<bool>();
        private readonly List<bool> _hiddenHudPrevInteract = new List<bool>();

        private Action _onCompletedCallback;

        public static OpeningStoryIntroController EnsureInstance()
        {
            if (Instance != null) return Instance;

            OpeningStoryIntroController existing = FindAnyObjectByType<OpeningStoryIntroController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[OpeningStoryIntroController]");
            Instance = go.AddComponent<OpeningStoryIntroController>();
            return Instance;
        }

        /// <summary>
        /// Triggers the full Hybrid Opening Story Intro (Wax-Sealed Letter -> 3D Valley Flyover -> Gameplay).
        /// </summary>
        public static void PlayNewGameIntro(Action onCompleted = null)
        {
            if (!Application.isPlaying) return;

            OpeningStoryIntroController ctrl = EnsureInstance();
            if (ctrl == null)
            {
                onCompleted?.Invoke();
                return;
            }

            ctrl.StartIntro(onCompleted);
        }

        /// <summary>
        /// Displays a non-blocking, cozy carved-wood village character speech banner (e.g. Muhtar Kazım or Çiftçi Dede)
        /// near the bottom of the screen without locking player movement.
        /// </summary>
        public static void ShowVillageSpeechBanner(string speakerName, string message, float durationSeconds = 5.5f)
        {
            if (!Application.isPlaying) return;
            OpeningStoryIntroController ctrl = EnsureInstance();
            if (ctrl == null) return;
            ctrl.ShowSpeechBannerInternal(speakerName, message, durationSeconds);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ResolveFont();
            BuildProceduralSprites();
            BuildProceduralAudio();
            BuildCanvasUI();
            BuildSpeechBannerUI();
            SetAllVisualsHidden();
        }

        private void OnDestroy()
        {
            RestoreCameraAndHudImmediate();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Open()
        {
            if (!_isPlaying)
            {
                StartIntro(null);
            }
        }

        public void Close()
        {
            if (_isPlaying)
            {
                FinishIntro(wasSkipped: true);
            }
        }

        private void StartIntro(Action onCompleted)
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            CleanupActiveWaxShards();

            RestoreCameraAndHudImmediate();

            _onCompletedCallback = onCompleted;
            _isPlaying = true;
            _phase = IntroPhase.SealedEnvelope;
            _paragraphRevealFastForward = false;

            // Set golden dawn time (06:00) so the valley looks magical during the opening
            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (tm != null)
            {
                tm.SetTimeAndNotify(Mathf.Max(1, tm.Day), 6, 0);
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }

            // Ensure cursor is visible & unlocked for clicking the wax seal and buttons
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            HideGameplayHud();

            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(true);
            }

            StartDawnMusic();
            _activeRoutine = StartCoroutine(RunOpeningSequence());
        }

        private void Update()
        {
            if (!_isPlaying) return;

            // Gentle breathing pulse on the crimson wax seal
            if (_phase == IntroPhase.SealedEnvelope && _waxSealRect != null)
            {
                _sealPulseTime += Time.unscaledDeltaTime;
                float s = 1f + Mathf.Sin(_sealPulseTime * 3.1f) * 0.045f;
                _waxSealRect.localScale = new Vector3(s, s, 1f);
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // [Space] or [Enter] advances the current step cleanly
            bool confirmPressed = kb.spaceKey.wasPressedThisFrame ||
                                  kb.enterKey.wasPressedThisFrame ||
                                  kb.numpadEnterKey.wasPressedThisFrame;

            if (confirmPressed)
            {
                if (_phase == IntroPhase.SealedEnvelope)
                {
                    OnWaxSealClicked();
                }
                else if (_phase == IntroPhase.ReadingLetter)
                {
                    if (!_paragraphRevealFastForward && _startJourneyBtnGroup != null && _startJourneyBtnGroup.alpha < 0.95f)
                    {
                        _paragraphRevealFastForward = true;
                    }
                    else
                    {
                        OnStartJourneyClicked();
                    }
                }
                else if (_phase == IntroPhase.CinematicFlyover)
                {
                    FinishIntro(wasSkipped: true);
                }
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
        // MAIN HYBRID INTRO SEQUENCE
        // =========================================================================

        private IEnumerator RunOpeningSequence()
        {
            // Wait 1 frame so starter plots, structures, and Cinemachine settle into exact Day-1 poses
            yield return null;

            CaptureGameplayCameraPose();

            // --- PHASE 1A: WAX-SEALED ENVELOPE ---
            _phase = IntroPhase.SealedEnvelope;
            SetAllVisualsHidden();
            if (_waxSealRect != null) _waxSealRect.gameObject.SetActive(true);
            if (_waxSealButton != null) _waxSealButton.interactable = true;

            if (_skipGroup != null)
            {
                _skipGroup.alpha = 1f;
                _skipGroup.interactable = true;
                _skipGroup.blocksRaycasts = true;
            }
            if (_skipLabel != null)
            {
                _skipLabel.text = "[Esc] Hikayeyi Geç";
            }

            if (_sealedViewGroup != null)
            {
                _sealedViewGroup.alpha = 1f;
                _sealedViewGroup.interactable = true;
                _sealedViewGroup.blocksRaycasts = true;
            }
            if (_openLetterGroup != null)
            {
                _openLetterGroup.alpha = 0f;
                _openLetterGroup.interactable = false;
                _openLetterGroup.blocksRaycasts = false;
            }

            // Fade in warm dark backdrop + letter card pop-in
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.unscaledDeltaTime;
                float u = SmoothStep01(t / 0.55f);
                if (_backdropGroup != null) _backdropGroup.alpha = u * 0.80f;
                if (_letterCardGroup != null)
                {
                    _letterCardGroup.alpha = u;
                    _letterCardGroup.interactable = true;
                    _letterCardGroup.blocksRaycasts = true;
                }
                if (_letterCardRect != null)
                {
                    float scale = Mathf.Lerp(0.92f, 1.0f, u);
                    _letterCardRect.localScale = new Vector3(scale, scale, 1f);
                }
                yield return null;
            }

            // Wait until player breaks the wax seal
            while (_phase == IntroPhase.SealedEnvelope)
            {
                yield return null;
            }

            // --- PHASE 1B: READING DEDE'S LETTER ---
            PlayWaxSealCrackSfx();

            yield return ShatterWaxSeal();

            if (_openLetterGroup != null)
            {
                _openLetterGroup.alpha = 1f;
                _openLetterGroup.interactable = true;
                _openLetterGroup.blocksRaycasts = true;
            }

            // Staggered warm fade-in of each paragraph (instant if player taps Space/Enter)
            for (int i = 0; i < _paragraphGroups.Count; i++)
            {
                CanvasGroup pg = _paragraphGroups[i];
                if (pg == null) continue;

                float pt = 0f;
                float duration = _paragraphRevealFastForward ? 0.08f : 0.45f;
                while (pt < duration)
                {
                    if (_paragraphRevealFastForward) break;
                    pt += Time.unscaledDeltaTime;
                    pg.alpha = SmoothStep01(pt / duration);
                    yield return null;
                }
                pg.alpha = 1f;

                if (!_paragraphRevealFastForward)
                {
                    float pause = 0f;
                    while (pause < 0.22f && !_paragraphRevealFastForward)
                    {
                        pause += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }

            // Reveal "VADİYE ADIM AT" button
            if (_startJourneyBtnGroup != null)
            {
                _startJourneyBtnGroup.interactable = true;
                _startJourneyBtnGroup.blocksRaycasts = true;
                float bt = 0f;
                while (bt < 0.35f)
                {
                    bt += Time.unscaledDeltaTime;
                    _startJourneyBtnGroup.alpha = SmoothStep01(bt / 0.35f);
                    yield return null;
                }
                _startJourneyBtnGroup.alpha = 1f;
            }

            // Wait until player clicks "VADİYE ADIM AT" or presses Space/Enter
            while (_phase == IntroPhase.ReadingLetter)
            {
                yield return null;
            }

            // --- PHASE 2: REAL-TIME 3D CINEMATIC VALLEY FLYOVER ---
            if (_skipLabel != null)
            {
                _skipLabel.text = "[Space / Esc] Geç";
            }

            // Refresh gameplay camera pose right before takeover
            CaptureGameplayCameraPose();
            BeginCameraTakeover();

            // Gather live world landmarks for dynamic, collision-free framing
            Vector3 playerPos = GetPlayerFocusPoint();
            Vector3 farmCenter = GetFarmsteadFocusPoint(playerPos);
            Vector3 boardPos = GetOrderBoardFocusPoint(farmCenter);
            Vector3 truckPos = GetTruckOrValleyFocusPoint(farmCenter);

            // Shot 1 start & end: High sweeping golden dawn panorama over the valley
            Vector3 s1Start = GroundSafePoint(farmCenter + new Vector3(-34f, 18.5f, -26f), 6.0f);
            Vector3 s1End = GroundSafePoint(farmCenter + new Vector3(-18f, 13.5f, 18f), 5.0f);
            Vector3 s1LookStart = farmCenter + new Vector3(4f, 2.2f, 4f);
            Vector3 s1LookEnd = Vector3.Lerp(farmCenter, truckPos, 0.35f) + Vector3.up * 1.8f;

            // Initialize camera at Shot 1 start immediately while letter fades out
            _cinematicCamPos = s1Start;
            _cinematicCamRot = Quaternion.LookRotation((s1LookStart - s1Start).normalized, Vector3.up);

            // Fade out letter & vignette while sliding in black cinema letterbox bars
            t = 0f;
            while (t < 0.65f)
            {
                t += Time.unscaledDeltaTime;
                float u = SmoothStep01(t / 0.65f);
                if (_backdropGroup != null) _backdropGroup.alpha = (1f - u) * 0.80f;
                if (_letterCardGroup != null)
                {
                    _letterCardGroup.alpha = 1f - u;
                    _letterCardGroup.interactable = false;
                    _letterCardGroup.blocksRaycasts = false;
                }
                if (_letterCardRect != null)
                {
                    float scale = Mathf.Lerp(1.0f, 1.06f, u);
                    _letterCardRect.localScale = new Vector3(scale, scale, 1f);
                }
                SetLetterboxHeight(Mathf.Lerp(0f, 96f, u));
                yield return null;
            }
            SetLetterboxHeight(96f);

            // SHOT 1 (4.6s): Mountain Dawn Sweep over the valley & swaying grass
            yield return PlayCinematicShot(
                duration: 4.6f,
                startPos: s1Start,
                endPos: s1End,
                startLook: s1LookStart,
                endLook: s1LookEnd,
                arcLift: 2.2f,
                subtitle: "Yıllar sonra, dedenden miras kalan vadi yeniden uyanıyor..."
            );

            // SHOT 2 (4.4s): Low scenic glide past the starter plots, Order Board, and distant red truck
            Vector3 s2Start = GroundSafePoint(boardPos + new Vector3(11.5f, 4.8f, -10.5f), 2.5f);
            Vector3 s2End = GroundSafePoint(Vector3.Lerp(playerPos + new Vector3(-9.5f, 5.2f, -8.5f), truckPos + new Vector3(-7.5f, 4.8f, -7.5f), 0.35f), 2.5f);
            Vector3 s2LookStart = boardPos + Vector3.up * 1.5f;
            Vector3 s2LookEnd = Vector3.Lerp(farmCenter, truckPos, 0.45f) + Vector3.up * 1.5f;

            yield return PlayCinematicShot(
                duration: 4.4f,
                startPos: s2Start,
                endPos: s2End,
                startLook: s2LookStart,
                endLook: s2LookEnd,
                arcLift: 1.1f,
                subtitle: "Soğuyan fırın, boş kalan kümes ve otların arasındaki eski kamyonet seni bekliyor..."
            );

            // SHOT 3 (4.0s): Smooth hero descent into the exact gameplay camera pose + Title Card
            Vector3 s3Start = GroundSafePoint(playerPos + new Vector3(0.5f, 7.2f, -11.0f), 3.0f);
            Vector3 s3End = _savedGameplayCamPos;
            Quaternion s3StartRot = Quaternion.LookRotation((playerPos + Vector3.up * 1.4f - s3Start).normalized, Vector3.up);
            Quaternion s3EndRot = _savedGameplayCamRot;

            if (_titleMainText != null) _titleMainText.text = "VALLEY OF LEGACY";
            if (_titleSubText != null) _titleSubText.text = "MİRAS KALAN VADİ  •  BÖLÜM 1  •  BAHAR, 1. GÜN";

            float shot3Dur = 4.0f;
            float elapsed = 0f;
            while (elapsed < shot3Dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / shot3Dur);
                float eased = SmoothStep01(u);

                // Smooth arc that lands cleanly on the exact gameplay camera position
                Vector3 pos = Vector3.Lerp(s3Start, s3End, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.25f * (1f - u);
                _cinematicCamPos = pos;
                _cinematicCamRot = Quaternion.Slerp(s3StartRot, s3EndRot, eased);

                // Title card fades in cleanly (0.12 -> 0.32), holds, fades out (0.72 -> 0.92)
                if (_titleCardGroup != null)
                {
                    float titleAlpha = 0f;
                    if (u >= 0.10f && u <= 0.30f)
                        titleAlpha = SmoothStep01((u - 0.10f) / 0.20f);
                    else if (u > 0.30f && u < 0.72f)
                        titleAlpha = 1f;
                    else if (u >= 0.72f && u <= 0.94f)
                        titleAlpha = 1f - SmoothStep01((u - 0.72f) / 0.22f);
                    _titleCardGroup.alpha = titleAlpha;
                }

                // Retract letterbox bars & fade gameplay HUD smoothly back in during final 30%
                if (u >= 0.70f)
                {
                    float endU = SmoothStep01((u - 0.70f) / 0.30f);
                    SetLetterboxHeight(Mathf.Lerp(96f, 0f, endU));
                    SetGameplayHudAlpha(endU);
                    if (_skipGroup != null) _skipGroup.alpha = 1f - endU;
                }

                yield return null;
            }

            FinishIntro(wasSkipped: false);
        }

        private IEnumerator PlayCinematicShot(
            float duration,
            Vector3 startPos,
            Vector3 endPos,
            Vector3 startLook,
            Vector3 endLook,
            float arcLift,
            string subtitle)
        {
            if (_subtitleText != null)
            {
                _subtitleText.text = subtitle;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float eased = SmoothStep01(u);

                Vector3 pos = Vector3.Lerp(startPos, endPos, eased);
                pos.y += Mathf.Sin(u * Mathf.PI) * arcLift;

                Vector3 look = Vector3.Lerp(startLook, endLook, eased);
                Vector3 dir = look - pos;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;

                _cinematicCamPos = pos;
                _cinematicCamRot = Quaternion.LookRotation(dir.normalized, Vector3.up);

                // Subtitle fade in (0.08..0.22), hold, fade out (0.82..0.96)
                if (_subtitleGroup != null)
                {
                    float subAlpha = 0f;
                    if (u >= 0.08f && u <= 0.22f)
                        subAlpha = SmoothStep01((u - 0.08f) / 0.14f);
                    else if (u > 0.22f && u < 0.82f)
                        subAlpha = 1f;
                    else if (u >= 0.82f && u <= 0.96f)
                        subAlpha = 1f - SmoothStep01((u - 0.82f) / 0.14f);
                    _subtitleGroup.alpha = subAlpha;
                }

                yield return null;
            }

            if (_subtitleGroup != null)
            {
                _subtitleGroup.alpha = 0f;
            }
        }

        // =========================================================================
        // BUTTON HANDLERS & CLEAN COMPLETION
        // =========================================================================

        private void OnWaxSealClicked()
        {
            if (_phase == IntroPhase.SealedEnvelope)
            {
                _phase = IntroPhase.ReadingLetter;
            }
        }

        private readonly List<GameObject> _activeWaxShards = new List<GameObject>();

        private void CleanupActiveWaxShards()
        {
            for (int i = 0; i < _activeWaxShards.Count; i++)
            {
                if (_activeWaxShards[i] != null) Destroy(_activeWaxShards[i]);
            }
            _activeWaxShards.Clear();
        }

        private IEnumerator ShatterWaxSeal()
        {
            if (_waxSealButton != null) _waxSealButton.interactable = false;

            Transform parent = _letterCardRect != null ? _letterCardRect : transform;
            Vector3 origin = _waxSealRect != null ? _waxSealRect.position : parent.position;
            if (_waxSealRect != null) _waxSealRect.gameObject.SetActive(false);

            CleanupActiveWaxShards();
            Sprite chip = GetWaxChipSprite();
            var shards = new List<SealShard>(18);
            const int count = 18;
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("WaxShard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(parent, false);
                _activeWaxShards.Add(go);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.position = origin;
                float size = UnityEngine.Random.Range(16f, 44f);
                rt.sizeDelta = new Vector2(size, size * UnityEngine.Random.Range(0.5f, 1.2f));
                rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

                Image img = go.GetComponent<Image>();
                img.sprite = chip;
                img.color = Color.Lerp(new Color(0.42f, 0.05f, 0.04f, 1f), new Color(0.86f, 0.22f, 0.14f, 1f), UnityEngine.Random.value);
                img.raycastTarget = false;

                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.3f, 0.3f);
                float speed = UnityEngine.Random.Range(380f, 920f);
                shards.Add(new SealShard
                {
                    Rect = rt,
                    Velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed + new Vector2(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(40f, 220f)),
                    Spin = UnityEngine.Random.Range(-480f, 480f)
                });
            }

            float duration = 0.78f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float u = SmoothStep01(elapsed / duration);
                for (int i = 0; i < shards.Count; i++)
                {
                    SealShard shard = shards[i];
                    if (shard.Rect == null) continue;
                    shard.Velocity += new Vector2(0f, -1500f) * dt;
                    shard.Rect.anchoredPosition += shard.Velocity * dt;
                    shard.Rect.Rotate(0f, 0f, shard.Spin * dt);
                    Image img = shard.Rect.GetComponent<Image>();
                    if (img != null)
                    {
                        Color c = img.color;
                        c.a = 1f - u;
                        img.color = c;
                    }
                }

                if (_sealedViewGroup != null)
                {
                    float fade = SmoothStep01(Mathf.Clamp01((elapsed - 0.16f) / 0.42f));
                    _sealedViewGroup.alpha = 1f - fade;
                    _sealedViewGroup.interactable = false;
                    _sealedViewGroup.blocksRaycasts = false;
                }
                yield return null;
            }

            CleanupActiveWaxShards();
            if (_sealedViewGroup != null) _sealedViewGroup.alpha = 0f;
        }

        private sealed class SealShard
        {
            public RectTransform Rect;
            public Vector2 Velocity;
            public float Spin;
        }

        private static Sprite s_waxChipSprite;

        private static Sprite GetWaxChipSprite()
        {
            if (s_waxChipSprite != null) return s_waxChipSprite;
            const int s = 32;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2(s * 0.5f, s * 0.5f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 d = new Vector2(x, y) - center;
                    float ang = Mathf.Atan2(d.y, d.x);
                    float edge = 11.5f + Mathf.Sin(ang * 3f) * 2.4f + Mathf.Cos(ang * 5f) * 1.4f;
                    float a = Mathf.Clamp01(edge - d.magnitude);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            s_waxChipSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return s_waxChipSprite;
        }

        private void OnStartJourneyClicked()
        {
            if (_phase == IntroPhase.ReadingLetter)
            {
                FarmAudioAndVfxFeedback.PlayCoinReward();
                _phase = IntroPhase.CinematicFlyover;
            }
        }

        private void FinishIntro(bool wasSkipped)
        {
            if (!_isPlaying) return;

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            CleanupActiveWaxShards();

            _isPlaying = false;
            _phase = IntroPhase.None;

            SetAllVisualsHidden();
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }

            RestoreCameraAndHudImmediate();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }

            FadeOutDawnMusic(wasSkipped ? 0.35f : 1.4f);

            ToastNotificationUI.Show(
                "Çiftliğine hoş geldin! Sağ üstteki Bölüm 1 rehberiyle ilk buğdayını ek.",
                ToastType.Info);

            // Charming Muhtar Kazım village welcome banner (non-blocking)
            ShowSpeechBannerInternal(
                "MUHTAR KAZIM",
                "\"Hele şükür geldin yeğenim! Deden anahtarı bıraktı kasabaya tüydü, tarlalar da panodaki siparişler de seni bekler!\"",
                6.2f);

            Action cb = _onCompletedCallback;
            _onCompletedCallback = null;
            cb?.Invoke();
        }

        // =========================================================================
        // CAMERA, LANDMARKS & HUD MANAGEMENT
        // =========================================================================

        private void CaptureGameplayCameraPose()
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                _mainCamera = FindAnyObjectByType<Camera>();
            }
            if (_mainCamera == null) return;

            _savedGameplayCamPos = _mainCamera.transform.position;
            _savedGameplayCamRot = _mainCamera.transform.rotation;
            _savedGameplayCamFov = _mainCamera.fieldOfView;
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
                    _mainCamera.transform.SetPositionAndRotation(_savedGameplayCamPos, _savedGameplayCamRot);
                    _mainCamera.fieldOfView = _savedGameplayCamFov;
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

            HotbarController hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Exclude);
            if (hotbar != null)
            {
                Canvas c = hotbar.GetComponentInParent<Canvas>();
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
                CanvasGroup cg = _hiddenHudGroups[i];
                if (cg != null)
                {
                    cg.alpha = Mathf.Lerp(0f, _hiddenHudPrevAlphas[i], normalized);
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

        private static Vector3 GetPlayerFocusPoint()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            return pc != null ? pc.transform.position : Vector3.zero;
        }

        private static Vector3 GetFarmsteadFocusPoint(Vector3 fallback)
        {
            GameObject cottage = GameObject.Find("Cottage");
            if (cottage != null)
            {
                return Vector3.Lerp(fallback, cottage.transform.position, 0.45f);
            }
            return fallback + new Vector3(0f, 0f, 4f);
        }

        private static Vector3 GetOrderBoardFocusPoint(Vector3 fallback)
        {
            GameObject board = GameObject.Find("OrderBoard_3D");
            return board != null ? board.transform.position : fallback + new Vector3(4f, 0f, 4f);
        }

        private static Vector3 GetTruckOrValleyFocusPoint(Vector3 fallback)
        {
            if (FarmTruckVehicleController.ActiveTruck != null)
            {
                return FarmTruckVehicleController.ActiveTruck.transform.position;
            }

            FarmTruckVehicleController truckComp = FindAnyObjectByType<FarmTruckVehicleController>(FindObjectsInactive.Include);
            if (truckComp != null)
            {
                return truckComp.transform.position;
            }

            GameObject truck = GameObject.Find("FarmTruck");
            if (truck != null) return truck.transform.position;
            return fallback + new Vector3(-16f, 0f, 18f);
        }

        private static Vector3 GroundSafePoint(Vector3 pt, float minClearanceAboveTerrain)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                float groundY = terrain.SampleHeight(pt) + terrain.GetPosition().y;
                if (pt.y < groundY + minClearanceAboveTerrain)
                {
                    pt.y = groundY + minClearanceAboveTerrain;
                }
            }
            return pt;
        }

        private static float SmoothStep01(float x)
        {
            float c = Mathf.Clamp01(x);
            return c * c * (3f - 2f * c);
        }

        // =========================================================================
        // UI CONSTRUCTION (CARVED WOOD + AGED PARCHMENT + CINEMA LETTERBOX)
        // =========================================================================

        private void BuildCanvasUI()
        {
            GameObject canvasGo = new GameObject("OpeningStoryIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Warm dark vignette backdrop (Phase 1)
            GameObject backdropGo = CreateUIObject("Backdrop", canvasGo.transform);
            StretchFull(backdropGo.GetComponent<RectTransform>());
            Image backdropImg = backdropGo.AddComponent<Image>();
            backdropImg.sprite = s_softVignetteSprite;
            backdropImg.color = new Color(0.08f, 0.05f, 0.03f, 1f);
            backdropImg.raycastTarget = true;
            _backdropGroup = backdropGo.AddComponent<CanvasGroup>();

            // 2. Cinema Letterbox Bars (Phase 2)
            _topBarRect = CreateLetterboxBar(canvasGo.transform, "TopLetterbox", isTop: true);
            _bottomBarRect = CreateLetterboxBar(canvasGo.transform, "BottomLetterbox", isTop: false);

            // 3. Subtitle Strip (Phase 2)
            BuildSubtitleOverlay(canvasGo.transform);

            // 4. Golden Valley Title Card (Phase 2 Finale)
            BuildTitleCardOverlay(canvasGo.transform);

            // 5. Carved Wood & Parchment Letter Card (Phase 1)
            BuildLetterCard(canvasGo.transform);

            // 6. Always-accessible bottom-right Skip Pill
            BuildSkipButton(canvasGo.transform);

            canvasGo.SetActive(false);
        }

        private RectTransform CreateLetterboxBar(Transform parent, string name, bool isTop)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = isTop ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
            rt.anchorMax = isTop ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
            rt.pivot = isTop ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 0f);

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

        private void BuildSubtitleOverlay(Transform parent)
        {
            GameObject go = CreateUIObject("CinemaSubtitleBar", parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.14f, 0f);
            rt.anchorMax = new Vector2(0.86f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 118f);
            rt.sizeDelta = new Vector2(0f, 76f);

            Image bg = go.AddComponent<Image>();
            bg.sprite = s_skipPillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.03f, 0.02f, 0.78f);
            bg.raycastTarget = false;

            _subtitleGroup = go.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;
            _subtitleGroup.blocksRaycasts = false;

            _subtitleText = CreateTMP("SubtitleText", go.transform, "", 27f, FontStyles.Italic, new Color32(252, 241, 212, 255), TextAlignmentOptions.Center);
            StretchFull(_subtitleText.rectTransform, 28f, 8f, 28f, 8f);
        }

        private void BuildTitleCardOverlay(Transform parent)
        {
            GameObject go = CreateUIObject("ValleyTitleCard", parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 35f);
            rt.sizeDelta = new Vector2(960f, 210f);

            _titleCardGroup = go.AddComponent<CanvasGroup>();
            _titleCardGroup.alpha = 0f;
            _titleCardGroup.blocksRaycasts = false;

            _titleMainText = CreateTMP("TitleMain", go.transform, "MİRAS KALAN VADİ", 64f, FontStyles.Bold, GoldAccent, TextAlignmentOptions.Center);
            RectTransform mainRt = _titleMainText.rectTransform;
            mainRt.anchorMin = new Vector2(0f, 0.42f);
            mainRt.anchorMax = new Vector2(1f, 1f);
            mainRt.offsetMin = Vector2.zero;
            mainRt.offsetMax = Vector2.zero;
            _titleMainText.characterSpacing = 6f;

            // Golden divider line
            GameObject lineGo = CreateUIObject("TitleDivider", go.transform);
            RectTransform lineRt = lineGo.GetComponent<RectTransform>();
            lineRt.anchorMin = new Vector2(0.28f, 0.38f);
            lineRt.anchorMax = new Vector2(0.72f, 0.38f);
            lineRt.sizeDelta = new Vector2(0f, 3f);
            Image lineImg = lineGo.AddComponent<Image>();
            lineImg.color = new Color(0.95f, 0.80f, 0.42f, 0.90f);
            lineImg.raycastTarget = false;

            _titleSubText = CreateTMP("TitleSub", go.transform, "BÖLÜM 1  •  BAHAR, 1. GÜN", 24f, FontStyles.Bold, new Color32(248, 238, 212, 240), TextAlignmentOptions.Center);
            RectTransform subRt = _titleSubText.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0.05f);
            subRt.anchorMax = new Vector2(1f, 0.34f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            _titleSubText.characterSpacing = 4f;
        }

        private void BuildLetterCard(Transform parent)
        {
            // Outer carved walnut wood frame
            GameObject cardGo = CreateUIObject("LetterCardFrame", parent);
            _letterCardRect = cardGo.GetComponent<RectTransform>();
            _letterCardRect.anchorMin = new Vector2(0.5f, 0.5f);
            _letterCardRect.anchorMax = new Vector2(0.5f, 0.5f);
            _letterCardRect.pivot = new Vector2(0.5f, 0.5f);
            _letterCardRect.anchoredPosition = Vector2.zero;
            _letterCardRect.sizeDelta = new Vector2(860f, 700f);

            Image frameImg = cardGo.AddComponent<Image>();
            frameImg.sprite = s_woodFrameSprite;
            frameImg.type = Image.Type.Sliced;

            _letterCardGroup = cardGo.AddComponent<CanvasGroup>();
            _letterCardGroup.alpha = 0f;

            // Inner aged parchment sheet
            GameObject paperGo = CreateUIObject("ParchmentSheet", cardGo.transform);
            StretchFull(paperGo.GetComponent<RectTransform>(), 24f, 24f, 24f, 24f);
            Image paperImg = paperGo.AddComponent<Image>();
            paperImg.sprite = s_parchmentSprite;
            paperImg.type = Image.Type.Sliced;

            // --- VIEW A: SEALED ENVELOPE ---
            GameObject sealedGo = CreateUIObject("SealedEnvelopeView", paperGo.transform);
            StretchFull(sealedGo.GetComponent<RectTransform>());
            _sealedViewGroup = sealedGo.AddComponent<CanvasGroup>();

            TextMeshProUGUI stampTop = CreateTMP("Postmark", sealedGo.transform, "KÖY POSTASI  •  BAHAR, 1. GÜN", 19f, FontStyles.Bold, InkWarmBrown, TextAlignmentOptions.Center);
            SetAnchoredBox(stampTop.rectTransform, 0.5f, 0.84f, 680f, 36f);
            stampTop.characterSpacing = 3.5f;

            TextMeshProUGUI envTitle = CreateTMP("EnvelopeTitle", sealedGo.transform, "DEDENİN MEKTUBU", 46f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            SetAnchoredBox(envTitle.rectTransform, 0.5f, 0.72f, 720f, 64f);

            TextMeshProUGUI envSub = CreateTMP("EnvelopeSub", sealedGo.transform, "Miras Kalan Vadi'nin eski sahibinden sana özel bir zarf ulaştı...", 23f, FontStyles.Italic, InkWarmBrown, TextAlignmentOptions.Center);
            SetAnchoredBox(envSub.rectTransform, 0.5f, 0.61f, 680f, 44f);

            // Clickable Crimson Wax Seal
            GameObject sealGo = CreateUIObject("CrimsonWaxSealButton", sealedGo.transform);
            _waxSealRect = sealGo.GetComponent<RectTransform>();
            SetAnchoredBox(_waxSealRect, 0.5f, 0.36f, 168f, 168f);

            Image sealImg = sealGo.AddComponent<Image>();
            sealImg.sprite = s_waxSealSprite;
            sealImg.preserveAspect = true;

            _waxSealButton = sealGo.AddComponent<Button>();
            _waxSealButton.targetGraphic = sealImg;
            _waxSealButton.onClick.AddListener(OnWaxSealClicked);

            TextMeshProUGUI sealPrompt = CreateTMP("SealPrompt", sealedGo.transform, "MÜHRÜ KIR VE OKU  [Space / Tıkla]", 22f, FontStyles.Bold, new Color32(142, 34, 24, 255), TextAlignmentOptions.Center);
            SetAnchoredBox(sealPrompt.rectTransform, 0.5f, 0.14f, 600f, 40f);

            // --- VIEW B: OPEN LETTER CONTENT ---
            GameObject openGo = CreateUIObject("OpenLetterView", paperGo.transform);
            StretchFull(openGo.GetComponent<RectTransform>(), 54f, 40f, 54f, 36f);
            _openLetterGroup = openGo.AddComponent<CanvasGroup>();
            _openLetterGroup.alpha = 0f;

            VerticalLayoutGroup vlg = openGo.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.spacing = 18f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            _paragraphGroups.Clear();

            AddLetterParagraph(openGo.transform, "Sevgili Torunum,", 32f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Left, 44f);

            AddLetterParagraph(
                openGo.transform,
                "Dizlerim artık eski gücünde değil... Yıllarca emek verdiğim bu güzel vadiyi sana emanet etme vakti geldi. Ben kasabaya dinlenmeye gidiyorum, ama evin de tarlaların da anahtarı artık senin elinde.",
                22f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.Left, 88f);

            AddLetterParagraph(
                openGo.transform,
                "Köyün taş fırını uzun zamandır soğuk, kümes boş kaldı; emektar kırmızı kamyonetimiz bile uzak otların arasında paslanıp unutuldu. Muhtar Kazım her sabah panonun başında \"Yeni çiftçi ne zaman geliyor?\" diye söylenip durur.",
                22f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.Left, 88f);

            AddLetterParagraph(
                openGo.transform,
                "Gözün hiç korkmasın evlat. Önce şu ilk buğdayı toprağa ek, gerisi bereketiyle gelir. Bu toprak emeğini asla karşılıksız bırakmaz.",
                22f, FontStyles.Italic, InkWarmBrown, TextAlignmentOptions.Left, 64f);

            AddLetterParagraph(openGo.transform, "— Çiftçi Dede", 26f, FontStyles.Bold | FontStyles.Italic, InkEspresso, TextAlignmentOptions.Right, 38f);

            // Spacer + Green CTA Button
            GameObject btnRow = CreateUIObject("StartJourneyRow", openGo.transform);
            LayoutElement btnRowLe = btnRow.AddComponent<LayoutElement>();
            btnRowLe.minHeight = 76f;
            btnRowLe.preferredHeight = 76f;

            _startJourneyBtnGroup = btnRow.AddComponent<CanvasGroup>();
            _startJourneyBtnGroup.alpha = 0f;
            _startJourneyBtnGroup.interactable = false;
            _startJourneyBtnGroup.blocksRaycasts = false;

            GameObject btnGo = CreateUIObject("StartJourneyButton", btnRow.transform);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, -4f);
            btnRt.sizeDelta = new Vector2(360f, 62f);

            Image btnImg = btnGo.AddComponent<Image>();
            btnImg.sprite = s_greenButtonSprite;
            btnImg.type = Image.Type.Sliced;

            _startJourneyButton = btnGo.AddComponent<Button>();
            _startJourneyButton.targetGraphic = btnImg;
            _startJourneyButton.onClick.AddListener(OnStartJourneyClicked);

            TextMeshProUGUI btnText = CreateTMP("BtnText", btnGo.transform, "VADİYE ADIM AT", 25f, FontStyles.Bold, new Color32(252, 248, 232, 255), TextAlignmentOptions.Center);
            StretchFull(btnText.rectTransform);
        }

        private void AddLetterParagraph(Transform parent, string text, float fontSize, FontStyles style, Color32 color, TextAlignmentOptions align, float preferredHeight)
        {
            GameObject go = CreateUIObject("LetterParagraph", parent);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;

            CanvasGroup cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            _paragraphGroups.Add(cg);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
        }

        private void BuildSkipButton(Transform parent)
        {
            GameObject go = CreateUIObject("SkipIntroButton", parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-34f, 26f);
            rt.sizeDelta = new Vector2(236f, 44f);

            Image bg = go.AddComponent<Image>();
            bg.sprite = s_skipPillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.12f, 0.08f, 0.05f, 0.82f);

            _skipGroup = go.AddComponent<CanvasGroup>();
            _skipGroup.alpha = 0f;

            _skipButton = go.AddComponent<Button>();
            _skipButton.targetGraphic = bg;
            _skipButton.onClick.AddListener(() => FinishIntro(wasSkipped: true));

            _skipLabel = CreateTMP("SkipText", go.transform, "[Space / Esc] Geç", 18f, FontStyles.Bold, new Color32(246, 228, 186, 255), TextAlignmentOptions.Center);
            StretchFull(_skipLabel.rectTransform);
        }

        private void SetAllVisualsHidden()
        {
            if (_backdropGroup != null) _backdropGroup.alpha = 0f;
            if (_letterCardGroup != null)
            {
                _letterCardGroup.alpha = 0f;
                _letterCardGroup.interactable = false;
                _letterCardGroup.blocksRaycasts = false;
            }
            if (_sealedViewGroup != null)
            {
                _sealedViewGroup.alpha = 0f;
                _sealedViewGroup.interactable = false;
                _sealedViewGroup.blocksRaycasts = false;
            }
            if (_openLetterGroup != null)
            {
                _openLetterGroup.alpha = 0f;
                _openLetterGroup.interactable = false;
                _openLetterGroup.blocksRaycasts = false;
            }
            for (int i = 0; i < _paragraphGroups.Count; i++)
            {
                if (_paragraphGroups[i] != null) _paragraphGroups[i].alpha = 0f;
            }
            if (_startJourneyBtnGroup != null)
            {
                _startJourneyBtnGroup.alpha = 0f;
                _startJourneyBtnGroup.interactable = false;
                _startJourneyBtnGroup.blocksRaycasts = false;
            }
            if (_subtitleGroup != null) _subtitleGroup.alpha = 0f;
            if (_titleCardGroup != null) _titleCardGroup.alpha = 0f;
            if (_skipGroup != null)
            {
                _skipGroup.alpha = 0f;
                _skipGroup.interactable = false;
                _skipGroup.blocksRaycasts = false;
            }
            SetLetterboxHeight(0f);
        }

        // =========================================================================
        // UI HELPERS & PROCEDURAL RUSTIC SPRITES
        // =========================================================================

        private void ResolveFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
            {
                _font = TMP_Settings.defaultFontAsset;
                return;
            }

            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (existing != null && existing.font != null)
            {
                _font = existing.font;
            }
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetAnchoredBox(RectTransform rt, float ax, float ay, float w, float h)
        {
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color, TextAlignmentOptions align)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void BuildProceduralSprites()
        {
            if (s_woodFrameSprite == null) s_woodFrameSprite = CreateWoodFrameSprite();
            if (s_parchmentSprite == null) s_parchmentSprite = CreateParchmentSprite();
            if (s_waxSealSprite == null) s_waxSealSprite = CreateWaxSealSprite();
            if (s_greenButtonSprite == null) s_greenButtonSprite = CreateGreenButtonSprite();
            if (s_skipPillSprite == null) s_skipPillSprite = CreateRoundedPillSprite();
            if (s_softVignetteSprite == null) s_softVignetteSprite = CreateVignetteSprite();
        }

        private static Sprite CreateWoodFrameSprite()
        {
            const int S = 96;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            Color woodBase = new Color(0.32f, 0.18f, 0.09f, 1f);
            Color woodLight = new Color(0.46f, 0.28f, 0.14f, 1f);
            Color woodDark = new Color(0.16f, 0.08f, 0.04f, 1f);
            Color brass = new Color(0.86f, 0.69f, 0.28f, 1f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, S - 1 - x), Mathf.Min(y, S - 1 - y));
                    if (edge < 2)
                    {
                        tex.SetPixel(x, y, woodDark);
                        continue;
                    }

                    float grain = Mathf.Sin((x * 0.22f) + Mathf.Sin(y * 0.15f) * 1.6f) * 0.06f;
                    Color c = Color.Lerp(woodDark, woodBase, Mathf.Clamp01(edge / 10f));
                    if (edge >= 4 && edge <= 6) c = Color.Lerp(c, woodLight, 0.55f);
                    c.r += grain;
                    c.g += grain * 0.7f;
                    c.b += grain * 0.4f;

                    // Corner brass rivets
                    float dTL = Vector2.Distance(new Vector2(x, y), new Vector2(12f, S - 13f));
                    float dTR = Vector2.Distance(new Vector2(x, y), new Vector2(S - 13f, S - 13f));
                    float dBL = Vector2.Distance(new Vector2(x, y), new Vector2(12f, 12f));
                    float dBR = Vector2.Distance(new Vector2(x, y), new Vector2(S - 13f, 12f));
                    float minPin = Mathf.Min(Mathf.Min(dTL, dTR), Mathf.Min(dBL, dBR));
                    if (minPin < 4.0f)
                    {
                        c = Color.Lerp(brass, Color.white, Mathf.Clamp01(1f - minPin / 4.0f) * 0.35f);
                    }
                    else if (minPin < 5.2f)
                    {
                        c = woodDark;
                    }

                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
        }

        private static Sprite CreateParchmentSprite()
        {
            const int S = 96;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            Color centerCol = new Color(0.96f, 0.91f, 0.78f, 1f);
            Color edgeCol = new Color(0.84f, 0.73f, 0.54f, 1f);
            Color borderLine = new Color(0.58f, 0.43f, 0.24f, 1f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (float)(S - 1)) * 2f - 1f;
                    float ny = (y / (float)(S - 1)) * 2f - 1f;
                    float vig = Mathf.Clamp01(Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)));
                    float noise = (Mathf.PerlinNoise(x * 0.14f, y * 0.14f) - 0.5f) * 0.045f;

                    Color c = Color.Lerp(centerCol, edgeCol, vig * vig * 0.75f);
                    c.r = Mathf.Clamp01(c.r + noise);
                    c.g = Mathf.Clamp01(c.g + noise * 0.9f);
                    c.b = Mathf.Clamp01(c.b + noise * 0.7f);

                    int edge = Mathf.Min(Mathf.Min(x, S - 1 - x), Mathf.Min(y, S - 1 - y));
                    if (edge == 0 || edge == 1) c = borderLine;
                    else if (edge == 6) c = Color.Lerp(c, borderLine, 0.45f);

                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
        }

        private static Sprite CreateWaxSealSprite()
        {
            const int S = 160;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            Vector2 center = new Vector2(S * 0.5f, S * 0.5f);
            Color waxMain = new Color(0.68f, 0.12f, 0.10f, 1f);
            Color waxBright = new Color(0.86f, 0.24f, 0.18f, 1f);
            Color waxDark = new Color(0.38f, 0.05f, 0.05f, 1f);
            Color goldStamp = new Color(0.95f, 0.80f, 0.44f, 1f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    Vector2 d = new Vector2(x, y) - center;
                    float r = d.magnitude;
                    float ang = Mathf.Atan2(d.y, d.x);

                    // Organic melted wax scalloped outer edge
                    float outerR = 66f + Mathf.Sin(ang * 9f) * 3.2f + Mathf.Cos(ang * 5f + 1.1f) * 2.4f;
                    if (r > outerR + 2f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = Mathf.Clamp01((outerR + 1.5f - r) / 2.2f);

                    // Top-left studio lighting gradient across the wax
                    float lightDot = Mathf.Clamp01((-d.x * 0.6f + d.y * 0.8f) / 70f * 0.5f + 0.5f);
                    Color c = Color.Lerp(waxDark, waxMain, lightDot);

                    // Raised inner ring rim
                    float ringDist = Mathf.Abs(r - 48f);
                    if (ringDist < 5.5f)
                    {
                        float rim = 1f - (ringDist / 5.5f);
                        c = Color.Lerp(c, waxBright, rim * 0.70f);
                    }
                    else if (r < 44f)
                    {
                        c = Color.Lerp(c, waxDark, 0.22f);
                    }

                    // Stamped golden wheat / crest emblem in the center
                    bool inStem = Mathf.Abs(d.x) < 2.3f && d.y > -24f && d.y < 24f;
                    bool inGrains = false;
                    for (int g = -2; g <= 2; g++)
                    {
                        float gy = g * 8.5f;
                        Vector2 gL = new Vector2(-8.5f, gy + 2f);
                        Vector2 gR = new Vector2(8.5f, gy + 2f);
                        if (Vector2.Distance(d, gL) < 5.2f || Vector2.Distance(d, gR) < 5.2f)
                        {
                            inGrains = true;
                            break;
                        }
                    }
                    if (inStem || inGrains)
                    {
                        c = Color.Lerp(c, goldStamp, 0.85f);
                    }

                    c.a = alpha;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGreenButtonSprite()
        {
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            Color topCol = new Color(0.32f, 0.60f, 0.24f, 1f);
            Color botCol = new Color(0.20f, 0.42f, 0.14f, 1f);
            Color border = new Color(0.14f, 0.24f, 0.08f, 1f);

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, S - 1 - x), Mathf.Min(y, S - 1 - y));
                    Color c = edge < 3 ? border : Color.Lerp(botCol, topCol, y / (float)(S - 1));
                    if (edge == 3 && y > S / 2) c = Color.Lerp(c, Color.white, 0.22f);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
        }

        private static Sprite CreateRoundedPillSprite()
        {
            const int S = 48;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (S - 1) * 0.5f) - (S * 0.5f - 10f));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (S - 1) * 0.5f) - (S * 0.5f - 10f));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((10f - dist) * 1.4f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12, 12, 12, 12));
        }

        private static Sprite CreateVignetteSprite()
        {
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (float)(S - 1)) * 2f - 1f;
                    float ny = (y / (float)(S - 1)) * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) * 0.78f);
                    float a = Mathf.Lerp(0.68f, 0.96f, d * d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        // =========================================================================
        // NON-BLOCKING VILLAGE CHARACTER SPEECH BANNER (MUHTAR KAZIM / DEDE)
        // =========================================================================

        private void BuildSpeechBannerUI()
        {
            GameObject canvasGo = new GameObject("VillageSpeechBannerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            _speechCanvas = canvasGo.GetComponent<Canvas>();
            _speechCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _speechCanvas.sortingOrder = 420;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject cardGo = CreateUIObject("SpeechBannerCard", canvasGo.transform);
            RectTransform cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 134f);
            cardRt.sizeDelta = new Vector2(880f, 118f);

            Image frameImg = cardGo.AddComponent<Image>();
            frameImg.sprite = s_woodFrameSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = false;

            _speechBannerGroup = cardGo.AddComponent<CanvasGroup>();
            _speechBannerGroup.alpha = 0f;
            _speechBannerGroup.blocksRaycasts = false;
            _speechBannerGroup.interactable = false;

            GameObject innerGo = CreateUIObject("SpeechParchment", cardGo.transform);
            StretchFull(innerGo.GetComponent<RectTransform>(), 12f, 12f, 12f, 12f);
            Image innerImg = innerGo.AddComponent<Image>();
            innerImg.sprite = s_parchmentSprite;
            innerImg.type = Image.Type.Sliced;
            innerImg.raycastTarget = false;

            _speechSpeakerText = CreateTMP("SpeakerName", innerGo.transform, "MUHTAR KAZIM", 19f, FontStyles.Bold, new Color32(142, 42, 18, 255), TextAlignmentOptions.Left);
            RectTransform spRt = _speechSpeakerText.rectTransform;
            spRt.anchorMin = new Vector2(0f, 0.64f);
            spRt.anchorMax = new Vector2(1f, 0.96f);
            spRt.offsetMin = new Vector2(22f, 0f);
            spRt.offsetMax = new Vector2(-22f, 0f);

            _speechBodyText = CreateTMP("SpeechBody", innerGo.transform, "", 21f, FontStyles.Italic, InkEspresso, TextAlignmentOptions.Left);
            RectTransform bdRt = _speechBodyText.rectTransform;
            bdRt.anchorMin = new Vector2(0f, 0.06f);
            bdRt.anchorMax = new Vector2(1f, 0.66f);
            bdRt.offsetMin = new Vector2(22f, 0f);
            bdRt.offsetMax = new Vector2(-22f, 0f);

            canvasGo.SetActive(false);
        }

        private void ShowSpeechBannerInternal(string speakerName, string message, float durationSeconds)
        {
            if (_speechCanvas == null || _speechBannerGroup == null) return;

            if (_speechBannerRoutine != null)
            {
                StopCoroutine(_speechBannerRoutine);
            }

            _speechSpeakerText.text = speakerName;
            _speechBodyText.text = message;
            _speechCanvas.gameObject.SetActive(true);
            _speechBannerRoutine = StartCoroutine(RunSpeechBannerRoutine(Mathf.Max(2.0f, durationSeconds)));
        }

        private IEnumerator RunSpeechBannerRoutine(float holdSeconds)
        {
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                _speechBannerGroup.alpha = SmoothStep01(t / 0.35f);
                yield return null;
            }
            _speechBannerGroup.alpha = 1f;

            float hold = 0f;
            while (hold < holdSeconds)
            {
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                _speechBannerGroup.alpha = 1f - SmoothStep01(t / 0.45f);
                yield return null;
            }
            _speechBannerGroup.alpha = 0f;
            if (_speechCanvas != null) _speechCanvas.gameObject.SetActive(false);
            _speechBannerRoutine = null;
        }

        // =========================================================================
        // PROCEDURAL COZY DAWN AUDIO (ACOUSTIC ARPEGGIO + WAX SEAL CRACK)
        // =========================================================================

        private void BuildProceduralAudio()
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.volume = 0f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.55f;

            if (s_dawnMusicClip == null)
            {
                FarmSoundBank bank = FarmSoundBank.Load();
                s_dawnMusicClip = bank != null && bank.menuMusic != null
                    ? bank.menuMusic
                    : SynthesizeDawnArpeggioClip();
            }
            if (s_waxCrackClip == null) s_waxCrackClip = SynthesizeWaxSealCrackClip();
        }

        private void StartDawnMusic()
        {
            if (_musicSource == null || s_dawnMusicClip == null) return;
            if (_musicFadeRoutine != null) StopCoroutine(_musicFadeRoutine);

            _musicSource.clip = s_dawnMusicClip;
            _musicSource.volume = 0f;
            _musicSource.Play();
            _musicFadeRoutine = StartCoroutine(FadeAudioSource(_musicSource, 0f, 0.24f, 1.2f, stopAtEnd: false));
        }

        private void FadeOutDawnMusic(float duration)
        {
            if (_musicSource == null || !_musicSource.isPlaying) return;
            if (_musicFadeRoutine != null) StopCoroutine(_musicFadeRoutine);
            _musicFadeRoutine = StartCoroutine(FadeAudioSource(_musicSource, _musicSource.volume, 0f, duration, stopAtEnd: true));
        }

        private void PlayWaxSealCrackSfx()
        {
            if (_sfxSource != null && s_waxCrackClip != null)
            {
                _sfxSource.PlayOneShot(s_waxCrackClip, 0.65f);
            }
        }

        private static IEnumerator FadeAudioSource(AudioSource src, float from, float to, float duration, bool stopAtEnd)
        {
            float d = Mathf.Max(0.05f, duration);
            float t = 0f;
            while (t < d && src != null)
            {
                t += Time.unscaledDeltaTime;
                src.volume = Mathf.Lerp(from, to, SmoothStep01(t / d));
                yield return null;
            }
            if (src != null)
            {
                src.volume = to;
                if (stopAtEnd) src.Stop();
            }
        }

        private static AudioClip SynthesizeDawnArpeggioClip()
        {
            const int sampleRate = 22050;
            const float loopSeconds = 8.0f;
            int totalSamples = (int)(sampleRate * loopSeconds);
            float[] data = new float[totalSamples];

            // Warm cozy acoustic arpeggio: D major -> A major -> B minor -> G major
            float[] freqs =
            {
                293.66f, 369.99f, 440.00f, 587.33f,
                220.00f, 277.18f, 329.63f, 440.00f,
                246.94f, 293.66f, 369.99f, 493.88f,
                196.00f, 246.94f, 293.66f, 392.00f
            };

            float noteStep = loopSeconds / freqs.Length; // 0.5s per plucked note
            for (int n = 0; n < freqs.Length; n++)
            {
                float startSec = n * noteStep;
                float noteDur = 1.45f;
                int startSample = (int)(startSec * sampleRate);
                int noteSamples = (int)(noteDur * sampleRate);
                float f = freqs[n];

                for (int i = 0; i < noteSamples; i++)
                {
                    int idx = (startSample + i) % totalSamples;
                    float localT = i / (float)sampleRate;
                    float env = Mathf.Min(1f, localT / 0.018f) * Mathf.Exp(-localT * 2.6f);
                    float tone = Mathf.Sin(2f * Mathf.PI * f * localT) * 0.65f
                               + Mathf.Sin(2f * Mathf.PI * (f * 2f) * localT) * 0.22f
                               + Mathf.Sin(2f * Mathf.PI * (f * 0.5f) * localT) * 0.13f;
                    data[idx] += tone * env * 0.28f;
                }
            }

            // Soft limiter
            for (int i = 0; i < totalSamples; i++)
            {
                data[i] = Mathf.Clamp(data[i], -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create("IntroDawnArpeggio", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeWaxSealCrackClip()
        {
            const int sampleRate = 22050;
            const float dur = 0.34f;
            int total = (int)(sampleRate * dur);
            float[] data = new float[total];
            System.Random rng = new System.Random(42);

            for (int i = 0; i < total; i++)
            {
                float t = i / (float)sampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Crisp wax snap in first 60ms + soft paper unfold rustle over 300ms
                float crack = t < 0.06f ? Mathf.Exp(-t * 58f) * (white * 0.65f + Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.35f) : 0f;
                float rustle = Mathf.Exp(-Mathf.Abs(t - 0.14f) * 14f) * white * 0.22f;
                data[i] = Mathf.Clamp((crack + rustle) * 0.7f, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("WaxSealCrack", total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
