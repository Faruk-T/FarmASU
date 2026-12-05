using FarmASU.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Modern center-dot Crosshair HUD that stays centered on screen during active gameplay,
    /// Placement Mode, and Remove Mode (and hides automatically when modal menus unlock the cursor).
    /// Dynamically adapts size & color when aiming at interactables, placing structures, or removing structures.
    /// </summary>
    public class CrosshairHUD : MonoBehaviour
    {
        public static CrosshairHUD Instance { get; private set; }

        private static Sprite s_dotSprite;

        private RectTransform _dotRect;
        private Image _dotImage;
        private PlayerInteractionDetector _detector;
        private float _currentSize = 7f;
        private Color _currentColor = new Color(1f, 1f, 1f, 0.88f);

        private static readonly Color DefaultColor = new Color(1f, 1f, 1f, 0.88f);
        private static readonly Color InteractColor = new Color32(255, 218, 92, 255);
        private static readonly Color PlaceColor = new Color32(98, 232, 114, 245);
        private static readonly Color RemoveColor = new Color32(244, 72, 62, 255);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            TryAttachToGameplayScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToGameplayScene();
        }

        public static void TryAttachToGameplayScene()
        {
            // Only show gameplay crosshair when a PlayerController exists (skip MainMenu)
            if (FindAnyObjectByType<PlayerController>() == null) return;
            if (Instance != null) return;

            Canvas hudCanvas = FindRootOverlayCanvas();
            if (hudCanvas == null) return;

            GameObject go = new GameObject("CrosshairHUD", typeof(RectTransform));
            go.transform.SetParent(hudCanvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(24f, 24f);

            CrosshairHUD hud = go.AddComponent<CrosshairHUD>();
            hud.BuildDotVisual();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildDotVisual()
        {
            if (s_dotSprite == null)
            {
                s_dotSprite = CreateCrispDotSprite(32);
            }

            GameObject dotObj = new GameObject("CenterDot", typeof(RectTransform), typeof(Image));
            dotObj.transform.SetParent(transform, false);
            _dotRect = dotObj.GetComponent<RectTransform>();
            _dotRect.anchorMin = new Vector2(0.5f, 0.5f);
            _dotRect.anchorMax = new Vector2(0.5f, 0.5f);
            _dotRect.pivot = new Vector2(0.5f, 0.5f);
            _dotRect.anchoredPosition = Vector2.zero;
            _dotRect.sizeDelta = new Vector2(_currentSize, _currentSize);

            _dotImage = dotObj.GetComponent<Image>();
            _dotImage.sprite = s_dotSprite;
            _dotImage.color = _currentColor;
            _dotImage.raycastTarget = false;
        }

        private void LateUpdate()
        {
            if (_dotImage == null || _dotRect == null) return;

            bool buildPlacing = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsPlacing;
            bool buildRemoving = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsRemoving;
            bool modalBlocking = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen && !buildPlacing && !buildRemoving;
            bool shouldShow = !modalBlocking && (Cursor.lockState == CursorLockMode.Locked || buildPlacing || buildRemoving);

            if (_dotImage.enabled != shouldShow)
            {
                _dotImage.enabled = shouldShow;
            }

            if (!shouldShow) return;

            if (_detector == null)
            {
                _detector = FindAnyObjectByType<PlayerInteractionDetector>();
            }

            float targetSize;
            Color targetColor;

            if (buildRemoving)
            {
                targetSize = 11f;
                targetColor = RemoveColor;
            }
            else if (buildPlacing)
            {
                targetSize = 9.5f;
                targetColor = PlaceColor;
            }
            else if (_detector != null && _detector.CurrentTarget != null)
            {
                targetSize = 10.5f;
                targetColor = InteractColor;
            }
            else
            {
                targetSize = 7.5f;
                targetColor = DefaultColor;
            }

            float lerp = Time.unscaledDeltaTime * 16f;
            _currentSize = Mathf.Lerp(_currentSize, targetSize, lerp);
            _currentColor = Color.Lerp(_currentColor, targetColor, lerp);

            _dotRect.sizeDelta = new Vector2(_currentSize, _currentSize);
            _dotImage.color = _currentColor;
        }

        private static Sprite CreateCrispDotSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float center = (size - 1) * 0.5f;
            float outerRadius = size * 0.45f;
            float innerRadius = size * 0.30f;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= innerRadius)
                    {
                        pixels[y * size + x] = Color.white;
                    }
                    else if (dist <= outerRadius)
                    {
                        float t = Mathf.InverseLerp(innerRadius, innerRadius + 1.4f, dist);
                        float edgeAlpha = Mathf.Clamp01(outerRadius - dist + 0.5f);
                        Color ringCol = Color.Lerp(Color.white, new Color(0.08f, 0.06f, 0.04f, 0.85f), t);
                        ringCol.a *= edgeAlpha;
                        pixels[y * size + x] = ringCol;
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Canvas FindRootOverlayCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay && canvases[i].isRootCanvas)
                {
                    return canvases[i];
                }
            }
            return canvases.Length > 0 ? canvases[0] : null;
        }
    }
}
