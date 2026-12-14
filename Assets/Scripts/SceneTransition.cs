using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransition : MonoBehaviour
{
    private sealed class CardView
    {
        public RectTransform rect;
        public CanvasGroup group;
        public ItemSO item;
        public float hover;
        public float wobbleSeed;
    }

    private const int StripCount = 14;
    private const int CardCount = 3;
    private const float StripDuration = 0.4f;
    private const float StripStagger = 0.035f;
    private const float CardAppearDelay = 0.12f;
    private const float CardAppearDuration = 0.45f;
    private const float SelectDuration = 0.4f;
    private const float SelectHold = 0.7f;
    private const float MapPortion = 0.5f;
    private const float CreepCap = 0.95f;
    private const float CreepTime = 2.5f;
    private const float PlacementTimeout = 6f;
    private const float CardWidth = 340f;
    private const float CardHeight = 500f;
    private const float CardSpacing = 400f;

    private static readonly Color Backdrop = new Color(0.035f, 0.035f, 0.06f, 1f);
    private static readonly Color CardBody = new Color(0.09f, 0.09f, 0.13f, 1f);

    private static readonly Color[] RarityColors =
    {
        new Color(0.78f, 0.8f, 0.85f),
        new Color(0.25f, 0.55f, 1f),
        new Color(0.72f, 0.3f, 1f),
        new Color(1f, 0.72f, 0.15f)
    };

    private static readonly string[] RarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

    private static SceneTransition _instance;
    private static List<ItemSO> _carried;
    private static bool _freezeNewScene;

    public static bool Busy => _instance != null;

    private readonly List<CardView> _cards = new List<CardView>();
    private readonly List<RectTransform> _strips = new List<RectTransform>();
    private Canvas _canvas;
    private Image _backdrop;
    private CanvasGroup _content;
    private RectTransform _barFill;
    private TextMeshProUGUI _title;
    private TextMeshProUGUI _status;
    private CardView _selected;
    private float _selectedAt;
    private float _cardsStart;

    public static void Begin(string sceneName, ItemList pool, System.Action onCovered = null)
    {
        if (Busy || string.IsNullOrEmpty(sceneName))
            return;

        GameObject go = new GameObject("SceneTransition");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SceneTransition>();
        _instance.StartCoroutine(_instance.Run(sceneName, pool, onCovered));
    }

    public static void CoverThen(System.Action onCovered, float delay = 0f)
    {
        if (Busy)
            return;

        GameObject go = new GameObject("SceneTransition");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<SceneTransition>();
        _instance.StartCoroutine(_instance.RunCover(onCovered, delay));
    }

    private IEnumerator RunCover(System.Action onCovered, float delay)
    {
        BuildCanvas();
        _title.text = string.Empty;
        _status.text = string.Empty;
        _content.alpha = 0f;

        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime)
            yield return null;

        yield return AnimateStrips(true);
        _backdrop.enabled = true;
        onCovered?.Invoke();
        yield return null;
        yield return null;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private IEnumerator Run(string sceneName, ItemList pool, System.Action onCovered)
    {
        BuildCanvas();

        List<ItemSO> choices = pool != null ? RollChoices(pool) : new List<ItemSO>();
        bool pick = choices.Count > 0;
        if (pick)
            BuildCards(choices);
        _title.text = pick ? "PICK ONE" : string.Empty;
        _status.text = string.Empty;
        _content.alpha = 0f;

        yield return AnimateStrips(true);
        _backdrop.enabled = true;
        for (int i = 0; i < _strips.Count; i++)
            _strips[i].gameObject.SetActive(false);
        onCovered?.Invoke();

        List<ItemSO> snapshot = null;
        if (pick && ItemInventory.Instance != null)
            snapshot = new List<ItemSO>(ItemInventory.Instance.items);

        _carried = snapshot;
        _freezeNewScene = pick;
        SceneManager.sceneLoaded += ApplyCarried;

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        op.allowSceneActivation = false;

        float fade = 0f;
        float shown = 0f;
        bool activated = false;
        bool settled = false;
        int settleFrames = 0;
        float activatedAt = 0f;
        float settledAt = 0f;
        _cardsStart = Time.unscaledTime;
        while (true)
        {
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime * 3f);
            _content.alpha = fade;

            bool ready = false;
            float target;
            if (!activated)
            {
                target = Mathf.Clamp01(op.progress / 0.9f) * MapPortion;
            }
            else
            {
                float elapsed = Time.unscaledTime - activatedAt;
                target = MapPortion + (CreepCap - MapPortion) * (1f - Mathf.Exp(-elapsed / CreepTime));
                if (settled)
                {
                    GameManager gm = GameManager.Instance;
                    bool placed = gm == null || gm.enemySimulation == null || gm.enemySimulation.initialPlacementDone;
                    ready = placed || Time.unscaledTime - settledAt >= PlacementTimeout;
                    if (ready)
                        target = 1f;
                }
            }
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * (ready ? 1.5f : 0.35f));
            SetProgress(shown);

            if (pick)
                UpdateCards();

            if (!activated && op.progress >= 0.9f && shown >= MapPortion - 0.001f)
            {
                op.allowSceneActivation = true;
                activated = true;
                activatedAt = Time.unscaledTime;
            }

            if (activated && !settled && op.isDone && ++settleFrames >= 2)
            {
                settled = true;
                settledAt = Time.unscaledTime;
            }

            bool loaded = ready && shown >= 0.999f;
            bool chosen = !pick || (_selected != null && Time.unscaledTime - _selectedAt >= SelectHold);
            if (loaded && chosen)
                break;

            if (loaded && pick && _selected == null)
                _status.text = "All set! Pick your item";
            else if (loaded)
                _status.text = "All set! Off we go";
            else
                _status.text = StageLabel(shown, Time.unscaledTime - _cardsStart);

            yield return null;
        }

        SceneManager.sceneLoaded -= ApplyCarried;

        ItemSO picked = _selected != null ? _selected.item : null;
        if (picked != null && ItemInventory.Instance != null)
        {
            ItemInventory.Instance.items.Remove(picked);
            ItemInventory.Instance.AddItem(picked);
        }
        _carried = null;
        _freezeNewScene = false;
        if (pick && GameManager.Instance != null)
            GameManager.Instance.holdTime = false;

        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            _content.alpha = 1f - t / 0.3f;
            yield return null;
        }
        _content.alpha = 0f;

        _backdrop.enabled = false;
        for (int i = 0; i < _strips.Count; i++)
            _strips[i].gameObject.SetActive(true);
        yield return AnimateStrips(false);

        Destroy(gameObject);
    }

    private static readonly string[][] StagePhrases =
    {
        new[] { "Unrolling the map", "Paving the roads", "Sweeping the floors" },
        new[] { "Painting the shadows", "Tucking darkness into corners", "Patching up light leaks" },
        new[] { "Waking up the monsters", "Monsters are lining up", "Setting up ambushes" },
        new[] { "Working hard on the finishing touches", "Dusting off the last bits", "Almost there" }
    };

    private static string StageLabel(float progress, float time)
    {
        int stage = progress < MapPortion ? 0 : progress < 0.7f ? 1 : progress < 0.88f ? 2 : 3;
        string[] phrases = StagePhrases[stage];
        string phrase = phrases[(int)(time / 1.6f) % phrases.Length];
        return phrase + new string('.', 1 + (int)(time * 2.5f) % 3);
    }

    private static void ApplyCarried(Scene scene, LoadSceneMode mode)
    {
        if (_freezeNewScene && GameManager.Instance != null)
            GameManager.Instance.holdTime = true;

        if (_carried == null)
            return;

        ItemInventory inventory = FindFirstObjectByType<ItemInventory>();
        if (inventory == null)
            return;

        inventory.items.Clear();
        inventory.items.AddRange(_carried);
    }

    private static List<ItemSO> RollChoices(ItemList pool)
    {
        List<ItemSO> owned = ItemInventory.Instance != null ? ItemInventory.Instance.items : null;
        List<ItemSO> candidates = new List<ItemSO>();
        List<ItemSO> fallback = new List<ItemSO>();
        foreach (ItemSO item in pool.itemList)
        {
            if (item == null || item.replacementOnly)
                continue;
            fallback.Add(item);
            if (owned == null || !owned.Contains(item))
                candidates.Add(item);
        }

        if (candidates.Count < CardCount)
            candidates = fallback;

        List<ItemSO> result = new List<ItemSO>();
        while (result.Count < CardCount && candidates.Count > 0)
        {
            int index = Random.Range(0, candidates.Count);
            result.Add(candidates[index]);
            candidates.RemoveAt(index);
        }
        return result;
    }

    private IEnumerator AnimateStrips(bool closing)
    {
        float total = StripDuration + StripStagger * (StripCount - 1);
        for (float t = 0f; t < total + 0.02f; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < _strips.Count; i++)
            {
                float k = Mathf.Clamp01((t - i * StripStagger) / StripDuration);
                k = k * k * (3f - 2f * k);
                float y = closing ? k : 1f - k;
                _strips[i].localScale = new Vector3(1f, y, 1f);
            }
            yield return null;
        }

        for (int i = 0; i < _strips.Count; i++)
            _strips[i].localScale = new Vector3(1f, closing ? 1f : 0f, 1f);
    }

    private void SetProgress(float value)
    {
        _barFill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }

    private void UpdateCards()
    {
        Vector2 mouse = Input.mousePosition;
        float now = Time.unscaledTime;
        bool locked = _selected != null;

        if (!locked)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(_cards[i].rect, mouse, null);
                if (over && Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    Select(_cards[i]);
                    locked = true;
                    break;
                }
            }
        }

        for (int i = 0; i < _cards.Count; i++)
        {
            CardView card = _cards[i];
            float appear = EaseOutBack((now - _cardsStart - i * CardAppearDelay) / CardAppearDuration);
            bool over = !locked && RectTransformUtility.RectangleContainsScreenPoint(card.rect, mouse, null);
            card.hover = Mathf.MoveTowards(card.hover, over ? 1f : 0f, Time.unscaledDeltaTime * 8f);

            float scale = appear * (1f + 0.08f * card.hover);
            float alpha = Mathf.Clamp01(appear);
            float lift = 0f;

            if (locked)
            {
                float k = Mathf.Clamp01((now - _selectedAt) / SelectDuration);
                k = k * k * (3f - 2f * k);
                if (card == _selected)
                {
                    scale = appear * (1f + 0.25f * k);
                    lift = 20f * k;
                }
                else
                {
                    scale = appear * (1f - 0.2f * k);
                    alpha = Mathf.Clamp01(appear) * (1f - k);
                }
            }

            float wobble = (Mathf.PerlinNoise(now * 2f, card.wobbleSeed) - 0.5f) * 8f * card.hover;
            card.rect.localScale = Vector3.one * Mathf.Max(0f, scale);
            card.rect.localRotation = Quaternion.Euler(0f, 0f, wobble);
            card.rect.anchoredPosition = new Vector2((i - (CardCount - 1) * 0.5f) * CardSpacing, 10f + lift);
            card.group.alpha = alpha;
        }
    }

    private void Select(CardView card)
    {
        _selected = card;
        _selectedAt = Time.unscaledTime;
        _title.text = card.item.itemName;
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

    private void BuildCanvas()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 5000;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)transform;

        _backdrop = CreateImage("Backdrop", root, Backdrop);
        Stretch(_backdrop.rectTransform);
        _backdrop.enabled = false;

        for (int i = 0; i < StripCount; i++)
        {
            Image strip = CreateImage("Strip" + i, root, Backdrop);
            RectTransform rect = strip.rectTransform;
            rect.anchorMin = new Vector2((float)i / StripCount, 0f);
            rect.anchorMax = new Vector2((float)(i + 1) / StripCount, 1f);
            rect.offsetMin = new Vector2(-1f, 0f);
            rect.offsetMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, i % 2 == 0 ? 0f : 1f);
            rect.localScale = new Vector3(1f, 0f, 1f);
            _strips.Add(rect);
        }

        GameObject contentObject = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform content = (RectTransform)contentObject.transform;
        content.SetParent(root, false);
        Stretch(content);
        _content = contentObject.GetComponent<CanvasGroup>();
        _content.interactable = false;
        _content.blocksRaycasts = false;

        _title = CreateText("Title", content, string.Empty, 56f, Color.white, TextAlignmentOptions.Center);
        _title.rectTransform.anchorMin = new Vector2(0f, 1f);
        _title.rectTransform.anchorMax = new Vector2(1f, 1f);
        _title.rectTransform.pivot = new Vector2(0.5f, 1f);
        _title.rectTransform.anchoredPosition = new Vector2(0f, -90f);
        _title.rectTransform.sizeDelta = new Vector2(0f, 90f);

        Image barBack = CreateImage("BarBack", content, new Color(1f, 1f, 1f, 0.12f));
        RectTransform barRect = barBack.rectTransform;
        barRect.anchorMin = new Vector2(0.25f, 0f);
        barRect.anchorMax = new Vector2(0.75f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 90f);
        barRect.sizeDelta = new Vector2(0f, 10f);

        Image fill = CreateImage("BarFill", barRect, Color.white);
        _barFill = fill.rectTransform;
        _barFill.anchorMin = Vector2.zero;
        _barFill.anchorMax = new Vector2(0f, 1f);
        _barFill.offsetMin = Vector2.zero;
        _barFill.offsetMax = Vector2.zero;

        _status = CreateText("Status", content, string.Empty, 30f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
        _status.rectTransform.anchorMin = new Vector2(0f, 0f);
        _status.rectTransform.anchorMax = new Vector2(1f, 0f);
        _status.rectTransform.pivot = new Vector2(0.5f, 0f);
        _status.rectTransform.anchoredPosition = new Vector2(0f, 110f);
        _status.rectTransform.sizeDelta = new Vector2(0f, 50f);
    }

    private void BuildCards(List<ItemSO> choices)
    {
        RectTransform parent = (RectTransform)_content.transform;
        for (int i = 0; i < choices.Count; i++)
        {
            ItemSO item = choices[i];
            Color accent = RarityColors[Mathf.Clamp((int)item.rarity, 0, RarityColors.Length - 1)];

            Image border = CreateImage("Card" + i, parent, accent);
            RectTransform rect = border.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);
            CanvasGroup group = border.gameObject.AddComponent<CanvasGroup>();

            Image body = CreateImage("Body", rect, CardBody);
            Stretch(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(5f, 5f);
            body.rectTransform.offsetMax = new Vector2(-5f, -5f);

            Image glow = CreateImage("Glow", body.rectTransform, new Color(accent.r, accent.g, accent.b, 0.18f));
            glow.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            glow.rectTransform.anchorMax = new Vector2(1f, 1f);
            glow.rectTransform.offsetMin = Vector2.zero;
            glow.rectTransform.offsetMax = Vector2.zero;

            Image icon = CreateImage("Icon", body.rectTransform, Color.white);
            icon.sprite = item.icon;
            icon.enabled = item.icon != null;
            icon.preserveAspect = true;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            icon.rectTransform.pivot = new Vector2(0.5f, 1f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            icon.rectTransform.sizeDelta = new Vector2(180f, 180f);

            TextMeshProUGUI rarity = CreateText("Rarity", body.rectTransform,
                RarityNames[Mathf.Clamp((int)item.rarity, 0, RarityNames.Length - 1)], 22f, accent, TextAlignmentOptions.Center);
            PlaceText(rarity, -240f, 30f);

            TextMeshProUGUI nameText = CreateText("Name", body.rectTransform, item.itemName, 36f, Color.white, TextAlignmentOptions.Center);
            PlaceText(nameText, -275f, 50f);

            TextMeshProUGUI description = CreateText("Description", body.rectTransform, item.description, 24f,
                new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Top);
            description.enableAutoSizing = true;
            description.fontSizeMin = 16f;
            description.fontSizeMax = 24f;
            PlaceText(description, -335f, 150f);

            _cards.Add(new CardView
            {
                rect = rect,
                group = group,
                item = item,
                wobbleSeed = Random.value * 100f
            });
        }
    }

    private static void PlaceText(TextMeshProUGUI text, float top, float height)
    {
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(20f, 0f);
        rect.offsetMax = new Vector2(-20f, 0f);
        rect.anchoredPosition = new Vector2(0f, top + 20f);
        rect.sizeDelta = new Vector2(-40f, height);
    }

    private static Image CreateImage(string name, RectTransform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI CreateText(string name, RectTransform parent, string value, float size, Color color,
        TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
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
