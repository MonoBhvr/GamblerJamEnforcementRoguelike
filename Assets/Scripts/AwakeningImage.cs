using System.Collections;
using Enforcement.PostProcessing;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class AwakeningImage : MonoBehaviour, IPointerClickHandler
{
    private const float RevealDuration = 0.13f;
    private const float MergeDuration = 0.10f;
    private const float AfterimageDuration = 0.22f;
    private const float RevealOutlineWeight = 0.15f;
    private const float OutlineHoldDuration = 0.10f;

    private static readonly int EffectId = Shader.PropertyToID("_Effect");
    private static readonly int OutlineSettingsId = Shader.PropertyToID("_OutlineSettings");
    private static readonly int OutlineEdgeColorId = Shader.PropertyToID("_OutlineEdgeColor");
    private static readonly int OutlineInnerColorId = Shader.PropertyToID("_OutlineInnerColor");
    private static readonly Color ShadowColor = new(0.30f, 0.12f, 0.42f, 0.95f);
    private static readonly Color FlashColor = new(1f, 0.93f, 0.78f, 0.96f);
    private static readonly Color AfterimageColor = new(1f, 0.47f, 0.16f, 0.9f);

    [SerializeField] private Sprite awakenedSprite;
    
    [SerializeField] private Shader overlayShader;
    [SerializeField] private bool previewOnClick;
    [SerializeField] private VolumeProfile _outlineProfile;

    private Image _icon;
    private Image _overlay;
    private Material _overlayMaterial;
    private Sprite _initialSprite;
    private Coroutine _transition;
    private ScreenEdgeGlow _outlineSettings;
    private Canvas _screenOutlineCanvas;
    private AwakeningScreenOutline _screenOutline;

    private void Awake()
    {
        _icon = GetComponent<Image>();
        _initialSprite = _icon.overrideSprite;
    }

    public bool Play(Sprite sprite)
    {
        awakenedSprite = sprite;
        return Play();
    }

    public bool Play()
    {
        if (_icon == null)
            _icon = GetComponent<Image>();

        if (!isActiveAndEnabled || _transition != null || awakenedSprite == null ||
            overlayShader == null || _icon.overrideSprite == null || _icon.overrideSprite == awakenedSprite)
            return false;

        if (_overlay == null)
            CreateOverlay();

        _outlineSettings = null;
        if (_outlineProfile != null && _outlineProfile.TryGet(out ScreenEdgeGlow glow) && glow.active && glow.IsActive())
            _outlineSettings = glow;
        _transition = StartCoroutine(Animate(_icon.overrideSprite, awakenedSprite));
        return true;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!previewOnClick || eventData.button != PointerEventData.InputButton.Left || _transition != null)
            return;

        if (_icon.overrideSprite == awakenedSprite)
            SetIconSprite(_initialSprite);

        Play();
    }

    private void OnDisable()
    {
        if (_transition != null)
        {
            StopCoroutine(_transition);
            SetOutlinePulse(0f);
            _transition = null;
        }

        if (_overlay != null)
            _overlay.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_overlay != null)
            Destroy(_overlay.gameObject);

        if (_overlayMaterial != null)
            Destroy(_overlayMaterial);

        if (_screenOutlineCanvas != null)
            Destroy(_screenOutlineCanvas.gameObject);
    }

    private IEnumerator Animate(Sprite baseSprite, Sprite nextSprite)
    {
        RectTransform iconRect = _icon.rectTransform;
        RectTransform overlayRect = _overlay.rectTransform;
        overlayRect.SetParent(iconRect.parent, false);
        overlayRect.SetAsLastSibling();
        overlayRect.SetSiblingIndex(iconRect.GetSiblingIndex());
        _overlay.preserveAspect = _icon.preserveAspect;
        _overlay.sprite = nextSprite;
        _overlay.gameObject.SetActive(true);

        float pixelHeight = iconRect.rect.height / nextSprite.rect.height;
        for (float elapsed = 0f; elapsed < RevealDuration; elapsed += Time.unscaledDeltaTime)
        {
            float reveal = Mathf.SmoothStep(0f, 1f, elapsed / RevealDuration);
            AlignOverlay(Mathf.Round(Mathf.Lerp(2f, 7f, reveal)) * pixelHeight);
            Color tint = ShadowColor;
            tint.a *= reveal;
            SetOverlay(tint, 1f, 0f, 0f, 0.45f * reveal);
            SetOutlinePulse(reveal * RevealOutlineWeight);
            yield return null;
        }

        for (float elapsed = 0f; elapsed < MergeDuration; elapsed += Time.unscaledDeltaTime)
        {
            float merge = elapsed / MergeDuration;
            AlignOverlay(Mathf.Round(7f * (1f - merge * merge)) * pixelHeight);
            SetOverlay(Color.Lerp(ShadowColor, FlashColor, merge * merge * merge), 1f - merge, 0f, 0f,
                Mathf.Lerp(0.45f, 1f, merge));
            SetOutlinePulse(Mathf.Lerp(RevealOutlineWeight, 1f, merge * merge));
            yield return null;
        }

        overlayRect.SetAsLastSibling();
        overlayRect.SetSiblingIndex(iconRect.GetSiblingIndex() + 1);
        AlignOverlay(0f);
        SetIconSprite(nextSprite);
        SetOverlay(FlashColor, 0f, 0f, 0f, 1f);
        SetOutlinePulse(1f);
        yield return null;

        if (_outlineSettings != null)
        {
            for (float elapsed = 0f; elapsed < OutlineHoldDuration; elapsed += Time.unscaledDeltaTime)
            {
                float hold = elapsed / OutlineHoldDuration;
                Color tint = _outlineSettings.innerColor.value;
                tint.a *= Mathf.Lerp(1f, 0.4f, hold);
                SetOverlay(tint, 0f, 0f, 1f, 1f);
                SetOutlinePulse(Mathf.Lerp(1f, 0.55f, hold));
                yield return null;
            }
        }

        _overlay.sprite = baseSprite;
        for (float elapsed = 0f; elapsed < AfterimageDuration; elapsed += Time.unscaledDeltaTime)
        {
            float breakup = elapsed / AfterimageDuration;
            float remaining = 1f - breakup;
            AlignOverlay(Mathf.Round(Mathf.Lerp(2f, 13f, breakup)) * pixelHeight);
            Color tint = AfterimageColor;
            tint.a *= remaining;
            SetOverlay(tint, 0f, breakup, 1f, 0f);
            float fadeStart = _outlineSettings != null ? 0.55f : 1f;
            SetOutlinePulse(fadeStart * remaining * remaining);
            yield return null;
        }

        _overlay.gameObject.SetActive(false);
        SetOutlinePulse(0f);
        _transition = null;
    }

    private void CreateOverlay()
    {
        var effectObject = new GameObject("Awakening Overlay", typeof(RectTransform), typeof(CanvasRenderer));
        effectObject.SetActive(false);
        effectObject.layer = gameObject.layer;
        _overlay = effectObject.AddComponent<Image>();
        _overlay.raycastTarget = false;
        _overlay.maskable = _icon.maskable;
        effectObject.AddComponent<LayoutElement>().ignoreLayout = true;
        effectObject.AddComponent<PixelSwirlImage>();

        _overlayMaterial = new Material(overlayShader);
        _overlay.material = _overlayMaterial;
    }

    private void AlignOverlay(float verticalOffset)
    {
        RectTransform source = _icon.rectTransform;
        RectTransform target = _overlay.rectTransform;
        target.anchorMin = source.anchorMin;
        target.anchorMax = source.anchorMax;
        target.pivot = source.pivot;
        target.sizeDelta = source.sizeDelta;
        target.anchoredPosition3D = source.anchoredPosition3D + Vector3.up * verticalOffset;
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
    }

    private void SetIconSprite(Sprite sprite)
    {
        _icon.sprite = sprite;
        _icon.overrideSprite = null;
    }

    private void SetOutlinePulse(float strength)
    {
        if (strength <= 0f || _outlineSettings == null)
        {
            if (_screenOutlineCanvas != null)
                _screenOutlineCanvas.gameObject.SetActive(false);
            return;
        }

        if (_screenOutlineCanvas == null)
            CreateScreenOutline();

        _screenOutline.SetPulse(_outlineSettings, strength);
        _screenOutlineCanvas.gameObject.SetActive(true);
    }

    private void CreateScreenOutline()
    {
        var canvasObject = new GameObject("Awakening Screen Outline", typeof(RectTransform), typeof(Canvas));
        canvasObject.SetActive(false);
        if (canvasObject.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);

        _screenOutlineCanvas = canvasObject.GetComponent<Canvas>();
        _screenOutlineCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Canvas iconCanvas = _icon.canvas;
        if (iconCanvas != null)
        {
            Canvas rootCanvas = iconCanvas.rootCanvas;
            _screenOutlineCanvas.targetDisplay = rootCanvas.targetDisplay;
            _screenOutlineCanvas.sortingOrder = rootCanvas.sortingOrder + 1;
        }

        var outlineObject = new GameObject("Screen Border", typeof(RectTransform), typeof(CanvasRenderer));
        RectTransform rect = (RectTransform)outlineObject.transform;
        rect.SetParent(_screenOutlineCanvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        _screenOutline = outlineObject.AddComponent<AwakeningScreenOutline>();
        _screenOutline.raycastTarget = false;
    }

    private void SetOverlay(Color color, float rim, float breakup, float outlineOnly, float outlineStrength)
    {
        color.a *= _icon.color.a;
        _overlay.color = color;
        Vector4 effect = new(rim, breakup, outlineOnly, _outlineSettings != null ? outlineStrength : 0f);
        SetOverlayParameters(_overlayMaterial, effect);
        Material renderingMaterial = _overlay.materialForRendering;
        if (renderingMaterial != _overlayMaterial)
            SetOverlayParameters(renderingMaterial, effect);
    }

    private void SetOverlayParameters(Material material, Vector4 effect)
    {
        material.SetVector(EffectId, effect);
        if (_outlineSettings == null || effect.w <= 0f)
            return;

        material.SetVector(OutlineSettingsId, new Vector4(
            _outlineSettings.thickness.value * 0.01f,
            _outlineSettings.gradientWidth.value,
            _outlineSettings.intensity.value, 0f));
        material.SetColor(OutlineEdgeColorId, _outlineSettings.edgeColor.value);
        material.SetColor(OutlineInnerColorId, _outlineSettings.innerColor.value);
    }
}
