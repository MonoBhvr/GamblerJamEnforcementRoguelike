using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class FixedResolutionViewport : MonoBehaviour
{
    [SerializeField, Min(16)] private int referenceWidth = 640;
    [SerializeField, Min(16)] private int referenceHeight = 320;
    [SerializeField, Range(2, 8)] private int blockSize = 4;
    [SerializeField, Range(2, 8)] private int webGLBlockSize = 2;
    [SerializeField, Range(0f, 1f)] private float maxLetterboxWaste = 0.2f;
    [SerializeField] private Color letterboxColor = Color.black;

    public static int ActiveReferenceHeight { get; private set; }

    private Camera target;
    private Camera background;
    private RenderTexture buffer;
    private GameObject presentRoot;
    private RawImage presentImage;
    private RectTransform presentRect;
    private int lastScreenWidth;
    private int lastScreenHeight;

    private void OnEnable()
    {
        target = GetComponent<Camera>();

        int block = blockSize;
        if (Application.platform == RuntimePlatform.WebGLPlayer) block = Mathf.Min(block, webGLBlockSize);
        int maxSize = SystemInfo.maxTextureSize;
        while (block > 2 && (referenceWidth * block > maxSize || referenceHeight * block > maxSize)) block--;

        var colorFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormatUsage.Render)
            ? GraphicsFormat.R8G8B8A8_SRGB
            : SystemInfo.GetGraphicsFormat(DefaultFormat.LDR);
        var depthFormat = SystemInfo.GetGraphicsFormat(DefaultFormat.DepthStencil);

        buffer = new RenderTexture(referenceWidth * block, referenceHeight * block, colorFormat, depthFormat)
        {
            name = "Fixed Resolution Buffer",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
            hideFlags = HideFlags.HideAndDontSave
        };
        if (!buffer.Create())
        {
            DestroyImmediate(buffer);
            buffer = null;
            enabled = false;
            return;
        }

        var go = new GameObject("Letterbox Background") { hideFlags = HideFlags.HideAndDontSave };
        background = go.AddComponent<Camera>();
        background.clearFlags = CameraClearFlags.SolidColor;
        background.cullingMask = 0;
        background.useOcclusionCulling = false;
        background.allowHDR = false;
        background.allowMSAA = false;
        background.backgroundColor = letterboxColor;
        background.depth = target.depth + 1f;
        var backgroundData = background.GetUniversalAdditionalCameraData();
        backgroundData.renderShadows = false;
        backgroundData.renderPostProcessing = false;
        backgroundData.antialiasing = AntialiasingMode.None;
        backgroundData.requiresColorOption = CameraOverrideOption.Off;
        backgroundData.requiresDepthOption = CameraOverrideOption.Off;
        backgroundData.volumeLayerMask = 0;

        presentRoot = new GameObject("Fixed Resolution Present") { hideFlags = HideFlags.HideAndDontSave };
        var canvas = presentRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MinValue;

        var imageObject = new GameObject("Image") { hideFlags = HideFlags.HideAndDontSave };
        imageObject.transform.SetParent(presentRoot.transform, false);
        presentImage = imageObject.AddComponent<RawImage>();
        presentImage.texture = buffer;
        presentImage.raycastTarget = false;
        presentRect = presentImage.rectTransform;
        presentRect.anchorMin = presentRect.anchorMax = presentRect.pivot = new Vector2(0.5f, 0.5f);
        presentRect.anchoredPosition = Vector2.zero;

        target.targetTexture = buffer;
        ActiveReferenceHeight = referenceHeight;
        lastScreenWidth = 0;
        lastScreenHeight = 0;
        Layout();
    }

    private void Start() => AdjustCanvasScalers();

    private void AdjustCanvasScalers()
    {
        if (!buffer) return;

        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            if (canvas.hideFlags != HideFlags.None) continue;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight)
                scaler.matchWidthOrHeight = 1f;
        }
    }

    private void LateUpdate() => Layout();

    private void OnDisable()
    {
        ActiveReferenceHeight = 0;
        if (target) target.targetTexture = null;
        if (background) DestroyImmediate(background.gameObject);
        if (presentRoot) DestroyImmediate(presentRoot);
        presentRoot = null;
        presentImage = null;
        presentRect = null;
        if (buffer)
        {
            buffer.Release();
            DestroyImmediate(buffer);
        }
        buffer = null;
    }

    private void Layout()
    {
        if (!buffer || !presentRect) return;

        int screenWidth = Screen.width;
        int screenHeight = Screen.height;
        if (screenWidth == lastScreenWidth && screenHeight == lastScreenHeight) return;
        lastScreenWidth = screenWidth;
        lastScreenHeight = screenHeight;

        float fit = Mathf.Min(screenWidth / (float)referenceWidth, screenHeight / (float)referenceHeight);
        float floor = Mathf.Floor(fit);
        bool integer = floor >= 1f && fit / floor <= 1f + maxLetterboxWaste;
        float scale = integer ? floor : fit;
        int width = Mathf.Clamp(Mathf.RoundToInt(referenceWidth * scale), 1, screenWidth);
        int height = Mathf.Clamp(Mathf.RoundToInt(referenceHeight * scale), 1, screenHeight);

        buffer.filterMode = integer ? FilterMode.Point : FilterMode.Bilinear;
        presentRect.sizeDelta = new Vector2(width, height);
    }
}
