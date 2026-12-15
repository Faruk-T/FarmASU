using System.Collections;
using System.Collections.Generic;
using System.Text;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Handles BOTH:
    /// 1. The ONE-TIME visual defense animation showing how lantern light & fences slow wolves
    ///    and shelters keep animals safe (replaces spammy text alerts!).
    /// 2. The 3 varied morning attack flashback animations + rustic "Sabah Çiftlik Raporu" modal
    ///    shown automatically when morning arrives (06:00+ in normal time) after unchecked night wolf raids.
    /// </summary>
    public class WolfMorningCinematicAndReportUI : MonoBehaviour, IModalUI
    {
        public static WolfMorningCinematicAndReportUI Instance { get; private set; }

        public string WindowId => "WolfMorningCinematicAndReport";
        public bool IsOpen => _isPlayingCinematic || (_reportCardRoot != null && _reportCardRoot.activeSelf);

        public void Open() { }

        public void Close()
        {
            if (_reportCardRoot != null && _reportCardRoot.activeSelf)
            {
                _reportCardRoot.SetActive(false);
            }
        }

        private Canvas _canvas;
        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private CanvasGroup _captionGroup;
        private TextMeshProUGUI _captionText;
        private TextMeshProUGUI _skipHintText;

        private GameObject _reportCardRoot;
        private TextMeshProUGUI _reportTitleText;
        private TextMeshProUGUI _reportBodyText;

        private bool _isPlayingCinematic;
        private Coroutine _activeRoutine;

        // Safe camera takeover state
        private Camera _mainCam;
        private CinemachineBrain _cmBrain;
        private bool _prevBrainEnabled;
        private bool _camTakenOver;
        private Vector3 _savedCamPos;
        private Quaternion _savedCamRot;
        private float _savedCamFov = 60f;
        private Vector3 _desiredCamPos;
        private Quaternion _desiredCamRot;

        private readonly List<GameObject> _tempDioramaObjects = new List<GameObject>(8);
        private readonly List<CanvasGroup> _hiddenHudGroups = new List<CanvasGroup>(8);
        private readonly List<float> _hiddenHudPrevAlphas = new List<float>(8);
        private readonly List<bool> _hiddenHudPrevBlocks = new List<bool>(8);
        private readonly List<bool> _hiddenHudPrevInteract = new List<bool>(8);

        public static WolfMorningCinematicAndReportUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            WolfMorningCinematicAndReportUI existing = FindAnyObjectByType<WolfMorningCinematicAndReportUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[WolfMorningCinematicAndReportUI]");
            Instance = go.AddComponent<WolfMorningCinematicAndReportUI>();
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
            BuildUI();
        }

        private void OnDestroy()
        {
            CleanupTempDiorama();
            RestoreGameHud();
            ReleaseCameraTakeover();
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (_camTakenOver && _mainCam != null)
            {
                _mainCam.transform.position = _desiredCamPos;
                _mainCam.transform.rotation = _desiredCamRot;
            }
        }

        private void Update()
        {
            if (_reportCardRoot != null && _reportCardRoot.activeSelf && Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    CloseReportCard();
                }
            }
        }

        /// <summary>
        /// Plays ONCE EVER per save: shows a short visual animation demonstrating that lantern light
        /// & fences slow wolves down and shelters protect farm animals.
        /// </summary>
        public void PlayOneTimeDefenseShowcase(Vector3 anchorWorldPos)
        {
            if (_isPlayingCinematic) return;
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(OneTimeDefenseShowcaseRoutine(anchorWorldPos));
        }

        /// <summary>
        /// Plays at morning (06:00+) after unchecked overnight wolf attacks:
        /// runs one of 3 varied dramatic flashback animations at the pasture, then opens the rustic Morning Report.
        /// </summary>
        public void PlayMorningRaidSequence(List<NightWolfIncidentRecord> incidents, int safeAnimalCount)
        {
            if (incidents == null || incidents.Count == 0) return;
            if (_isPlayingCinematic) return;
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            _activeRoutine = StartCoroutine(MorningRaidSequenceRoutine(incidents, safeAnimalCount));
        }

        private IEnumerator OneTimeDefenseShowcaseRoutine(Vector3 anchorPos)
        {
            _isPlayingCinematic = true;
            UIManager.Instance?.OpenModal(this);
            HideGameHud();
            AcquireCameraTakeover();
            SetLetterboxVisible(true);

            Vector3 groundAnchor = SampleGround(anchorPos.x, anchorPos.z);

            // Spawn compact temporary visual diorama: a wooden fence + glowing lantern + phantom wolf recoiling from light
            GameObject diorama = new GameObject("WolfDefenseShowcaseDiorama");
            _tempDioramaObjects.Add(diorama);
            diorama.transform.position = groundAnchor;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = new Material(lit) { color = new Color(0.45f, 0.28f, 0.14f, 1f) };
            Material ironMat = new Material(lit) { color = new Color(0.18f, 0.19f, 0.22f, 1f) };
            Material glowMat = new Material(lit) { color = new Color(1.0f, 0.82f, 0.36f, 1f) };
            if (glowMat.HasProperty("_EmissionColor"))
            {
                glowMat.EnableKeyword("_EMISSION");
                glowMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.30f) * 2.2f);
            }

            // Fence section
            MakeTempPart(diorama.transform, PrimitiveType.Cube, "FenceRail1", new Vector3(0f, 0.65f, 0f), new Vector3(2.8f, 0.12f, 0.08f), woodMat);
            MakeTempPart(diorama.transform, PrimitiveType.Cube, "FenceRail2", new Vector3(0f, 0.35f, 0f), new Vector3(2.8f, 0.12f, 0.08f), woodMat);
            MakeTempPart(diorama.transform, PrimitiveType.Cube, "FencePostL", new Vector3(-1.3f, 0.50f, 0f), new Vector3(0.14f, 1.0f, 0.14f), woodMat);
            MakeTempPart(diorama.transform, PrimitiveType.Cube, "FencePostR", new Vector3(1.3f, 0.50f, 0f), new Vector3(0.14f, 1.0f, 0.14f), woodMat);

            // Warm lantern shining on the fence
            MakeTempPart(diorama.transform, PrimitiveType.Cylinder, "LanternPole", new Vector3(1.55f, 1.05f, -0.25f), new Vector3(0.10f, 1.05f, 0.10f), ironMat);
            GameObject lampGo = MakeTempPart(diorama.transform, PrimitiveType.Cube, "LanternGlass", new Vector3(1.55f, 2.18f, -0.25f), new Vector3(0.28f, 0.34f, 0.28f), glowMat);
            Light warmLight = lampGo.AddComponent<Light>();
            warmLight.type = LightType.Point;
            warmLight.color = new Color(1.0f, 0.78f, 0.36f);
            warmLight.range = 8.5f;
            warmLight.intensity = 4.2f;

            // Temporary wolf approaching fence & recoiling from warm light
            Transform wolf = SpawnPhantomWolf(diorama.transform, new Vector3(-0.3f, 0f, 3.6f), out Transform[] legs, out Transform headPivot);
            wolf.localRotation = Quaternion.Euler(0f, 180f, 0f);

            ShowCaption("Çitler ve fener ışığı gece kurtlarını yavaşlatır — hayvanları ahıra ve kümese almak onları korur.");

            float duration = 4.5f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsSkipPressed()) break;
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);

                // Wolf stalks forward, then slows & recoils with head lowered when hitting lantern light + fence
                float zPos = u < 0.55f
                    ? Mathf.Lerp(3.8f, 1.15f, Mathf.SmoothStep(0f, 1f, u / 0.55f))
                    : Mathf.Lerp(1.15f, 1.85f, Mathf.SmoothStep(0f, 1f, (u - 0.55f) / 0.45f));
                wolf.localPosition = new Vector3(-0.25f, 0f, zPos);

                bool recoiling = u >= 0.55f;
                AnimatePhantomWolf(legs, headPivot, elapsed, recoiling ? 5.5f : 11f, recoiling);

                // Smooth cinema camera pan across the fence, glowing lantern, and hesitating wolf
                Vector3 camStart = groundAnchor + new Vector3(-4.2f, 2.2f, 4.6f);
                Vector3 camEnd = groundAnchor + new Vector3(3.8f, 2.5f, 3.4f);
                _desiredCamPos = Vector3.Lerp(camStart, camEnd, Mathf.SmoothStep(0f, 1f, u));
                Vector3 lookTarget = groundAnchor + new Vector3(0.2f, 1.0f, 0.8f);
                _desiredCamRot = Quaternion.LookRotation((lookTarget - _desiredCamPos).normalized, Vector3.up);

                yield return null;
            }

            HideCaption();
            SetLetterboxVisible(false);
            CleanupTempDiorama();
            RestoreGameHud();
            ReleaseCameraTakeover();
            _isPlayingCinematic = false;
            UIManager.Instance?.CloseModal(this);
            _activeRoutine = null;
        }

        private IEnumerator MorningRaidSequenceRoutine(List<NightWolfIncidentRecord> incidents, int safeAnimalCount)
        {
            _isPlayingCinematic = true;
            UIManager.Instance?.OpenModal(this);
            HideGameHud();
            AcquireCameraTakeover();
            SetLetterboxVisible(true);

            NightWolfIncidentRecord primary = incidents[0];
            Vector3 focusGround = SampleGround(primary.WorldPosition.x, primary.WorldPosition.z);
            int variant = Mathf.Abs(primary.VariantIndex) % 3;

            GameObject diorama = new GameObject("MorningWolfFlashbackDiorama");
            _tempDioramaObjects.Add(diorama);
            diorama.transform.position = focusGround;

            Transform wolf = SpawnPhantomWolf(diorama.transform, Vector3.zero, out Transform[] legs, out Transform headPivot);

            string caption = variant == 0
                ? $"Gece karanlığında bir kurt {primary.AnimalName} üzerine atıldı..."
                : (variant == 1
                    ? $"Korumasız kalan otlakta gece ani bir kurt baskını yaşandı..."
                    : $"Şafak sökerken kurt ormana çekildi, ardında panik içindeki çiftliği bıraktı...");
            ShowCaption(caption);

            NightWolfRaidController.PlayWolfGrowl(focusGround);
            bool triggeredDust = false;

            float duration = 4.0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (IsSkipPressed()) break;
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);

                if (variant == 0)
                {
                    // Variant 0 ("Karanlıktan Süzülüş"): Low ground-level stalk & sudden lunge
                    Vector3 wStart = new Vector3(-5.2f, 0f, -3.5f);
                    Vector3 wEnd = new Vector3(0.4f, 0f, 0.2f);
                    wolf.localPosition = Vector3.Lerp(wStart, wEnd, Mathf.Pow(u, 0.82f));
                    wolf.localRotation = Quaternion.LookRotation((wEnd - wStart).normalized, Vector3.up);
                    AnimatePhantomWolf(legs, headPivot, elapsed, u > 0.55f ? 17f : 9f, headLow: u < 0.55f);

                    Vector3 camA = focusGround + new Vector3(-2.6f, 0.95f, -5.8f);
                    Vector3 camB = focusGround + new Vector3(2.4f, 1.55f, -3.2f);
                    _desiredCamPos = Vector3.Lerp(camA, camB, Mathf.SmoothStep(0f, 1f, u));
                    _desiredCamRot = Quaternion.LookRotation((wolf.position + Vector3.up * 0.65f - _desiredCamPos).normalized, Vector3.up);
                }
                else if (variant == 1)
                {
                    // Variant 1 ("Pusu & Panik"): High diagonal swoop orbiting the yard while wolf darts across
                    float sweepAng = Mathf.Lerp(-0.75f, 1.15f, u);
                    wolf.localPosition = new Vector3(Mathf.Lerp(4.8f, -4.4f, u), 0f, Mathf.Sin(u * Mathf.PI) * 1.6f);
                    wolf.localRotation = Quaternion.LookRotation(new Vector3(-1f, 0f, Mathf.Cos(u * Mathf.PI) * 0.4f).normalized, Vector3.up);
                    AnimatePhantomWolf(legs, headPivot, elapsed, 15.5f, headLow: false);

                    float radius = Mathf.Lerp(7.2f, 4.6f, u);
                    _desiredCamPos = focusGround + new Vector3(Mathf.Cos(sweepAng) * radius, Mathf.Lerp(4.2f, 1.85f, u), Mathf.Sin(sweepAng) * radius);
                    _desiredCamRot = Quaternion.LookRotation((focusGround + Vector3.up * 0.7f - _desiredCamPos).normalized, Vector3.up);
                }
                else
                {
                    // Variant 2 ("Şafak İzleri"): Wolf retreating toward treeline as camera sweeps across pasture
                    Vector3 wStart = new Vector3(0.2f, 0f, 0.4f);
                    Vector3 wEnd = new Vector3(7.5f, 0f, 6.2f);
                    wolf.localPosition = Vector3.Lerp(wStart, wEnd, Mathf.SmoothStep(0f, 1f, u));
                    wolf.localRotation = Quaternion.LookRotation((wEnd - wStart).normalized, Vector3.up);
                    AnimatePhantomWolf(legs, headPivot, elapsed, 13.5f, headLow: true);

                    Vector3 camA = focusGround + new Vector3(-3.8f, 1.8f, -3.5f);
                    Vector3 camB = focusGround + new Vector3(-5.8f, 3.6f, -5.2f);
                    _desiredCamPos = Vector3.Lerp(camA, camB, Mathf.SmoothStep(0f, 1f, u));
                    Vector3 look = Vector3.Lerp(focusGround + Vector3.up * 0.6f, wolf.position + Vector3.up * 0.8f, 0.55f);
                    _desiredCamRot = Quaternion.LookRotation((look - _desiredCamPos).normalized, Vector3.up);
                }

                if (!triggeredDust && u >= 0.52f)
                {
                    triggeredDust = true;
                    FarmAudioAndVfxFeedback.PlayBuildFeedback(focusGround + Vector3.up * 0.5f);
                }

                yield return null;
            }

            HideCaption();
            SetLetterboxVisible(false);
            CleanupTempDiorama();
            RestoreGameHud();
            ReleaseCameraTakeover();
            _isPlayingCinematic = false;
            _activeRoutine = null;

            // Now display the crisp rustic Morning Incident Report modal!
            ShowMorningReportCard(incidents, safeAnimalCount);
        }

        private void ShowMorningReportCard(List<NightWolfIncidentRecord> incidents, int safeAnimalCount)
        {
            if (_reportCardRoot == null) return;

            int injuredCount = 0;
            int lostCount = 0;
            List<string> injuredNames = new List<string>();
            List<string> lostNames = new List<string>();

            for (int i = 0; i < incidents.Count; i++)
            {
                if (incidents[i].WasLost)
                {
                    lostCount++;
                    lostNames.Add(incidents[i].AnimalName);
                }
                else
                {
                    injuredCount++;
                    injuredNames.Add(incidents[i].AnimalName);
                }
            }

            StringBuilder sb = new StringBuilder(256);
            sb.AppendLine("Gece kontrol edilmeden dışarıda kalan hayvanların kurt baskınına uğradı:\n");

            if (injuredCount > 0)
            {
                sb.AppendLine($"<color=#F2B84B>• Korktu / Yaralandı ({injuredCount}):</color> {string.Join(", ", injuredNames)}");
                sb.AppendLine("  <size=14><color=#D8C8AE>(2 gün boyunca süt/yumurta/yün üretimi durdu — korumasız kalırsa tekrar saldırıda kaybedilebilir!)</color></size>\n");
            }

            if (lostCount > 0)
            {
                sb.AppendLine($"<color=#E65A4F>• Kaybedildi ({lostCount}):</color> {string.Join(", ", lostNames)}");
                sb.AppendLine("  <size=14><color=#E8B4AE>(Zaten yaralıyken tekrar dışarıda kaldığı için kurt tarafından götürüldü.)</color></size>\n");
            }

            if (safeAnimalCount > 0)
            {
                sb.AppendLine($"<color=#8BE07B>• Barınakta Güvende ({safeAnimalCount}):</color> Ahır ve kümesteki hayvanların zarar görmedi.");
            }
            else
            {
                sb.AppendLine("<color=#D8C8AE>İpucu: Akşam ahır/kümes çanıyla hayvanlarını içeri çağır, fener ve çitlerle kurdu yavaşlat.</color>");
            }

            _reportTitleText.text = lostCount > 0 ? "SABAH RAPORU — KURT BASKINI!" : "SABAH RAPORU — GECE KURT İZLERİ";
            _reportBodyText.text = sb.ToString().TrimEnd();
            _reportCardRoot.SetActive(true);
            UIManager.Instance?.OpenModal(this);
        }

        public void CloseReportCard()
        {
            if (_reportCardRoot != null) _reportCardRoot.SetActive(false);
            UIManager.Instance?.CloseModal(this);
        }

        private Transform SpawnPhantomWolf(Transform parent, Vector3 localPos, out Transform[] legs, out Transform headPivot)
        {
            GameObject root = new GameObject("PhantomWolf");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material dark = new Material(lit) { color = new Color(0.16f, 0.17f, 0.20f, 1f) };
            Material silver = new Material(lit) { color = new Color(0.42f, 0.44f, 0.48f, 1f) };
            Material eye = new Material(lit) { color = new Color(1.0f, 0.72f, 0.16f, 1f) };
            if (eye.HasProperty("_EmissionColor"))
            {
                eye.EnableKeyword("_EMISSION");
                eye.SetColor("_EmissionColor", new Color(1.0f, 0.66f, 0.12f) * 2.4f);
            }

            GameObject torso = MakeTempPart(root.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 0.58f, 0.46f), dark);
            torso.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakeTempPart(root.transform, PrimitiveType.Sphere, "Mane", new Vector3(0f, 0.80f, 0.34f), new Vector3(0.52f, 0.48f, 0.44f), silver);

            legs = new Transform[4];
            Vector3[] anchors =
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
                lp.transform.localPosition = anchors[l];
                MakeTempPart(lp.transform, PrimitiveType.Cylinder, "Limb", new Vector3(0f, -0.32f, 0f), new Vector3(0.11f, 0.32f, 0.11f), dark);
                legs[l] = lp.transform;
            }

            GameObject hp = new GameObject("HeadPivot");
            hp.transform.SetParent(root.transform, false);
            hp.transform.localPosition = new Vector3(0f, 0.88f, 0.54f);
            headPivot = hp.transform;

            MakeTempPart(hp.transform, PrimitiveType.Sphere, "Skull", Vector3.zero, new Vector3(0.32f, 0.28f, 0.38f), dark);
            MakeTempPart(hp.transform, PrimitiveType.Cube, "Snout", new Vector3(0f, -0.04f, 0.24f), new Vector3(0.15f, 0.13f, 0.24f), silver);
            MakeTempPart(hp.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.095f, 0.05f, 0.14f), new Vector3(0.055f, 0.045f, 0.045f), eye);
            MakeTempPart(hp.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.095f, 0.05f, 0.14f), new Vector3(0.055f, 0.045f, 0.045f), eye);
            MakeTempPart(root.transform, PrimitiveType.Capsule, "Tail", new Vector3(0f, 0.64f, -0.74f), new Vector3(0.15f, 0.28f, 0.15f), silver)
                .transform.localRotation = Quaternion.Euler(58f, 0f, 0f);

            return root.transform;
        }

        private static void AnimatePhantomWolf(Transform[] legs, Transform headPivot, float time, float freq, bool headLow)
        {
            float swing = Mathf.Sin(time * freq) * 28f;
            legs[0].localRotation = Quaternion.Euler(swing, 0f, 0f);
            legs[3].localRotation = Quaternion.Euler(swing, 0f, 0f);
            legs[1].localRotation = Quaternion.Euler(-swing, 0f, 0f);
            legs[2].localRotation = Quaternion.Euler(-swing, 0f, 0f);
            headPivot.localRotation = headLow ? Quaternion.Euler(24f, 0f, 0f) : Quaternion.identity;
        }

        private void CleanupTempDiorama()
        {
            for (int i = 0; i < _tempDioramaObjects.Count; i++)
            {
                if (_tempDioramaObjects[i] != null) Destroy(_tempDioramaObjects[i]);
            }
            _tempDioramaObjects.Clear();
        }

        private void AcquireCameraTakeover()
        {
            _mainCam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            if (_mainCam == null) return;

            _savedCamPos = _mainCam.transform.position;
            _savedCamRot = _mainCam.transform.rotation;
            _savedCamFov = _mainCam.fieldOfView;
            _desiredCamPos = _savedCamPos;
            _desiredCamRot = _savedCamRot;

            _cmBrain = _mainCam.GetComponent<CinemachineBrain>();
            if (_cmBrain != null)
            {
                _prevBrainEnabled = _cmBrain.enabled;
                _cmBrain.enabled = false;
            }
            _camTakenOver = true;
        }

        private void ReleaseCameraTakeover()
        {
            if (!_camTakenOver) return;
            _camTakenOver = false;

            if (_mainCam != null)
            {
                _mainCam.transform.position = _savedCamPos;
                _mainCam.transform.rotation = _savedCamRot;
                _mainCam.fieldOfView = _savedCamFov;
            }
            if (_cmBrain != null)
            {
                _cmBrain.enabled = _prevBrainEnabled;
            }
        }

        private static bool IsSkipPressed()
        {
            return Keyboard.current != null &&
                   (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame);
        }

        private void HideGameHud()
        {
            RestoreGameHud();
            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null || c == _canvas || !c.isRootCanvas) continue;
                if (c.sortingOrder >= 300) continue;

                CanvasGroup cg = c.GetComponent<CanvasGroup>();
                if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();

                _hiddenHudGroups.Add(cg);
                _hiddenHudPrevAlphas.Add(cg.alpha);
                _hiddenHudPrevBlocks.Add(cg.blocksRaycasts);
                _hiddenHudPrevInteract.Add(cg.interactable);

                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;
            }
        }

        private void RestoreGameHud()
        {
            for (int i = 0; i < _hiddenHudGroups.Count; i++)
            {
                CanvasGroup cg = _hiddenHudGroups[i];
                if (cg == null) continue;
                cg.alpha = _hiddenHudPrevAlphas[i];
                cg.blocksRaycasts = _hiddenHudPrevBlocks[i];
                cg.interactable = _hiddenHudPrevInteract[i];
            }
            _hiddenHudGroups.Clear();
            _hiddenHudPrevAlphas.Clear();
            _hiddenHudPrevBlocks.Clear();
            _hiddenHudPrevInteract.Clear();
        }

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("WolfCinematicCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 320;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Cinema letterbox bars
            _topBar = CreateBar(canvasGo.transform, "TopLetterbox", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), 96f);
            _bottomBar = CreateBar(canvasGo.transform, "BottomLetterbox", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), 116f);

            GameObject capGo = new GameObject("Caption", typeof(RectTransform), typeof(CanvasGroup), typeof(TextMeshProUGUI));
            capGo.transform.SetParent(_bottomBar, false);
            RectTransform capRt = capGo.GetComponent<RectTransform>();
            capRt.anchorMin = Vector2.zero;
            capRt.anchorMax = Vector2.one;
            capRt.offsetMin = new Vector2(80f, 16f);
            capRt.offsetMax = new Vector2(-80f, -12f);
            _captionGroup = capGo.GetComponent<CanvasGroup>();
            _captionGroup.alpha = 0f;

            _captionText = capGo.GetComponent<TextMeshProUGUI>();
            _captionText.alignment = TextAlignmentOptions.Center;
            _captionText.fontSize = 24f;
            _captionText.color = new Color32(252, 240, 212, 255);
            _captionText.raycastTarget = false;

            GameObject skipGo = new GameObject("SkipHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            skipGo.transform.SetParent(_topBar, false);
            RectTransform skipRt = skipGo.GetComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 0.5f);
            skipRt.anchorMax = new Vector2(1f, 0.5f);
            skipRt.pivot = new Vector2(1f, 0.5f);
            skipRt.anchoredPosition = new Vector2(-28f, 0f);
            skipRt.sizeDelta = new Vector2(280f, 36f);
            _skipHintText = skipGo.GetComponent<TextMeshProUGUI>();
            _skipHintText.alignment = TextAlignmentOptions.Right;
            _skipHintText.fontSize = 16f;
            _skipHintText.color = new Color32(210, 198, 178, 200);
            _skipHintText.text = "[Boşluk / Esc] Geç";
            _skipHintText.raycastTarget = false;

            SetLetterboxVisible(false);

            // Rustic Morning Incident Report Modal Card
            GameObject backdrop = new GameObject("MorningReportBackdrop", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(canvasGo.transform, false);
            RectTransform bdRt = backdrop.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = new Color32(14, 10, 8, 175);
            _reportCardRoot = backdrop;

            GameObject panel = new GameObject("ReportPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(backdrop.transform, false);
            RectTransform pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(720f, 430f);
            panel.GetComponent<Image>().color = new Color32(48, 32, 20, 248);

            Outline ol = panel.AddComponent<Outline>();
            ol.effectColor = new Color32(182, 132, 66, 255);
            ol.effectDistance = new Vector2(3f, -3f);

            GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(panel.transform, false);
            RectTransform tRt = titleGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -24f);
            tRt.sizeDelta = new Vector2(-48f, 46f);
            _reportTitleText = titleGo.GetComponent<TextMeshProUGUI>();
            _reportTitleText.alignment = TextAlignmentOptions.Center;
            _reportTitleText.fontSize = 26f;
            _reportTitleText.fontStyle = FontStyles.Bold;
            _reportTitleText.color = new Color32(252, 214, 126, 255);

            GameObject bodyGo = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI));
            bodyGo.transform.SetParent(panel.transform, false);
            RectTransform bRt = bodyGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.offsetMin = new Vector2(38f, 92f);
            bRt.offsetMax = new Vector2(-38f, -84f);
            _reportBodyText = bodyGo.GetComponent<TextMeshProUGUI>();
            _reportBodyText.alignment = TextAlignmentOptions.TopLeft;
            _reportBodyText.fontSize = 18f;
            _reportBodyText.color = new Color32(246, 236, 216, 255);
            _reportBodyText.textWrappingMode = TextWrappingModes.Normal;

            GameObject btnGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(panel.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0f);
            btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.pivot = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(0f, 24f);
            btnRt.sizeDelta = new Vector2(240f, 48f);
            Image btnImg = btnGo.GetComponent<Image>();
            btnImg.color = new Color32(158, 102, 42, 255);

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(CloseReportCard);

            GameObject btnTxtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            btnTxtGo.transform.SetParent(btnGo.transform, false);
            RectTransform btRt = btnTxtGo.GetComponent<RectTransform>();
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = Vector2.zero;
            btRt.offsetMax = Vector2.zero;
            TextMeshProUGUI bt = btnTxtGo.GetComponent<TextMeshProUGUI>();
            bt.alignment = TextAlignmentOptions.Center;
            bt.fontSize = 18f;
            bt.fontStyle = FontStyles.Bold;
            bt.color = new Color32(255, 248, 230, 255);
            bt.text = "Tamam [Enter]";

            _reportCardRoot.SetActive(false);
        }

        private static RectTransform CreateBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, height);
            Image img = go.GetComponent<Image>();
            img.color = new Color32(8, 7, 6, 255);
            img.raycastTarget = false;
            return rt;
        }

        private void SetLetterboxVisible(bool visible)
        {
            if (_topBar != null) _topBar.gameObject.SetActive(visible);
            if (_bottomBar != null) _bottomBar.gameObject.SetActive(visible);
        }

        private void ShowCaption(string text)
        {
            if (_captionText != null) _captionText.text = text;
            if (_captionGroup != null) _captionGroup.alpha = 1f;
        }

        private void HideCaption()
        {
            if (_captionGroup != null) _captionGroup.alpha = 0f;
        }

        private static Vector3 SampleGround(float x, float z)
        {
            Vector3 probe = new Vector3(x, 20f, z);
            SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 grounded, out _);
            return grounded;
        }

        private static GameObject MakeTempPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }
    }
}
