using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SacrificeCinematic : MonoBehaviour
{
    private const float CardSize = 190f;
    private const float AppearTime = 0.9f;
    private const float HoldTime = 0.5f;
    private const float MergeTime = 0.55f;
    private const float RevealHold = 1.6f;
    private const float FadeTime = 0.35f;

    private static readonly Color[] RarityColors =
    {
        new Color(0.78f, 0.8f, 0.85f),
        new Color(0.25f, 0.55f, 1f),
        new Color(0.72f, 0.3f, 1f),
        new Color(1f, 0.72f, 0.15f)
    };

    private static bool _running;

    public static bool Running => _running;

    public static void Begin(List<ItemSO> sources, ItemSO reward, Action onMerge, Action onDone)
    {
        if (_running)
            return;

        GameObject go = new GameObject("SacrificeCinematic");
        SacrificeCinematic cinematic = go.AddComponent<SacrificeCinematic>();
        cinematic.StartCoroutine(cinematic.Run(sources, reward, onMerge, onDone));
    }

    private IEnumerator Run(List<ItemSO> sources, ItemSO reward, Action onMerge, Action onDone)
    {
        _running = true;
        GameManager gm = GameManager.Instance;
        if (gm != null)
            gm.holdTime = true;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)transform;

        Image dim = Img("Dim", root, new Color(0f, 0f, 0.02f, 0f));
        Stretch(dim.rectTransform);

        int count = sources.Count;
        List<RectTransform> cards = new List<RectTransform>();
        List<CanvasGroup> groups = new List<CanvasGroup>();
        List<Vector2> spots = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : (float)i / (count - 1);
            float x = (t - 0.5f) * Mathf.Min(1300f, 280f * (count - 1));
            float y = 40f - Mathf.Sin(t * Mathf.PI) * 70f;
            spots.Add(new Vector2(x, y));
            RectTransform card = BuildCard(root, sources[i], CardSize);
            cards.Add(card);
            groups.Add(card.GetComponent<CanvasGroup>());
            card.localScale = Vector3.zero;
        }

        Image flash = Img("Flash", root, new Color(1f, 1f, 1f, 0f));
        Stretch(flash.rectTransform);

        for (float t = 0f; t < AppearTime; t += Time.unscaledDeltaTime)
        {
            dim.color = new Color(0f, 0f, 0.02f, 0.7f * Mathf.Clamp01(t / 0.3f));
            for (int i = 0; i < count; i++)
            {
                float k = EaseOutBack((t - i * (AppearTime * 0.5f / count)) / 0.4f);
                cards[i].anchoredPosition = spots[i] + new Vector2(0f, (1f - Mathf.Clamp01(k)) * -60f);
                cards[i].localScale = Vector3.one * Mathf.Max(0f, k);
                groups[i].alpha = Mathf.Clamp01(k);
            }
            yield return null;
        }

        for (float t = 0f; t < HoldTime; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                float shake = Mathf.Sin(Time.unscaledTime * 55f + i) * 3f * (t / HoldTime);
                cards[i].anchoredPosition = spots[i] + new Vector2(shake, 0f);
                cards[i].localScale = Vector3.one * (1f + 0.06f * (t / HoldTime));
            }
            yield return null;
        }

        for (float t = 0f; t < MergeTime; t += Time.unscaledDeltaTime)
        {
            float k = t / MergeTime;
            k = k * k * k;
            for (int i = 0; i < count; i++)
            {
                cards[i].anchoredPosition = Vector2.Lerp(spots[i], new Vector2(0f, 20f), k);
                cards[i].localScale = Vector3.one * Mathf.Lerp(1.06f, 0.5f, k);
                cards[i].localRotation = Quaternion.Euler(0f, 0f, k * 360f * (i % 2 == 0 ? 1f : -1f));
            }
            flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01((k - 0.5f) * 2f));
            yield return null;
        }

        foreach (RectTransform card in cards)
            Destroy(card.gameObject);
        onMerge?.Invoke();

        Color accent = RarityColors[Mathf.Clamp((int)reward.rarity, 0, RarityColors.Length - 1)];
        RectTransform result = BuildCard(root, reward, CardSize * 1.7f);
        result.anchoredPosition = new Vector2(0f, 40f);
        CanvasGroup resultGroup = result.GetComponent<CanvasGroup>();

        TextMeshProUGUI title = Txt("Title", root, "UPGRADED", 54f, accent);
        title.rectTransform.anchoredPosition = new Vector2(0f, 330f);
        TextMeshProUGUI nameText = Txt("Name", root, reward.itemName, 46f, Color.white);
        nameText.rectTransform.anchoredPosition = new Vector2(0f, -250f);
        title.alpha = 0f;
        nameText.alpha = 0f;

        List<RectTransform> rings = new List<RectTransform>();
        List<Image> ringImages = new List<Image>();
        for (int i = 0; i < 3; i++)
        {
            Image ring = Img("Ring" + i, root, new Color(accent.r, accent.g, accent.b, 0f));
            ring.rectTransform.sizeDelta = new Vector2(100f, 100f);
            ring.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            rings.Add(ring.rectTransform);
            ringImages.Add(ring);
        }

        for (float t = 0f; t < RevealHold; t += Time.unscaledDeltaTime)
        {
            float appear = EaseOutBack(t / 0.5f);
            result.localScale = Vector3.one * Mathf.Max(0f, appear);
            resultGroup.alpha = Mathf.Clamp01(appear);
            result.localRotation = Quaternion.Euler(0f, 0f, (1f - Mathf.Clamp01(t / 0.5f)) * -25f);
            flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t / 0.35f));
            title.alpha = Mathf.Clamp01((t - 0.25f) / 0.25f);
            nameText.alpha = Mathf.Clamp01((t - 0.4f) / 0.25f);
            for (int i = 0; i < rings.Count; i++)
            {
                float k = Mathf.Clamp01((t - i * 0.12f) / 0.8f);
                rings[i].sizeDelta = Vector2.one * Mathf.Lerp(100f, 1100f, 1f - (1f - k) * (1f - k));
                ringImages[i].color = new Color(accent.r, accent.g, accent.b, (1f - k) * 0.5f * (k > 0f ? 1f : 0f));
            }
            yield return null;
        }

        for (float t = 0f; t < FadeTime; t += Time.unscaledDeltaTime)
        {
            float a = 1f - t / FadeTime;
            resultGroup.alpha = a;
            title.alpha = a;
            nameText.alpha = a;
            dim.color = new Color(0f, 0f, 0.02f, 0.7f * a);
            yield return null;
        }

        if (gm != null)
            gm.holdTime = false;
        _running = false;
        onDone?.Invoke();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!_running)
            return;
        _running = false;
        if (GameManager.Instance != null)
            GameManager.Instance.holdTime = false;
    }

    private static RectTransform BuildCard(RectTransform parent, ItemSO item, float size)
    {
        Color accent = RarityColors[Mathf.Clamp((int)item.rarity, 0, RarityColors.Length - 1)];
        Image border = Img("Card", parent, accent);
        RectTransform rect = border.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        border.gameObject.AddComponent<CanvasGroup>();

        Image body = Img("Body", rect, new Color(0.09f, 0.09f, 0.13f, 1f));
        Stretch(body.rectTransform);
        body.rectTransform.offsetMin = new Vector2(5f, 5f);
        body.rectTransform.offsetMax = new Vector2(-5f, -5f);

        Image glow = Img("Glow", body.rectTransform, new Color(accent.r, accent.g, accent.b, 0.22f));
        Stretch(glow.rectTransform);

        Image icon = Img("Icon", body.rectTransform, Color.white);
        icon.sprite = item.icon;
        icon.enabled = item.icon != null;
        icon.preserveAspect = true;
        Stretch(icon.rectTransform);
        icon.rectTransform.offsetMin = new Vector2(size * 0.12f, size * 0.12f);
        icon.rectTransform.offsetMax = new Vector2(-size * 0.12f, -size * 0.12f);
        return rect;
    }

    private static float EaseOutBack(float t)
    {
        if (t <= 0f)
            return 0f;
        const float c1 = 2.2f;
        const float c3 = c1 + 1f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    private static Image Img(string name, RectTransform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Txt(string name, RectTransform parent, string value, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        text.rectTransform.sizeDelta = new Vector2(1200f, 90f);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
