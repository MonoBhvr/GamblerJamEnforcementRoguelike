using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class ResonanceIconSlot
{
    public resonance_id id;
    public Image image;
    public AwakeningImage awakening;
    public Sprite[] sprites;
    public Color gaugeColor = Color.white;

    [NonSerialized] public int heldLevel = -1;
    [NonSerialized] public int pendingSteps;
    [NonSerialized] public int inFlight;
    [NonSerialized] public bool stepping;

    [NonSerialized] public int shownLevel = -1;
    [NonSerialized] public Vector2 homePosition;
    [NonSerialized] public int slotIndex = -1;
    [NonSerialized] public Vector3 baseScale = Vector3.one;
    [NonSerialized] public bool scaleCached;
    [NonSerialized] public float popTime = -1f;
    [NonSerialized] public int moveStage;
    [NonSerialized] public bool wrapDown;
    [NonSerialized] public float moveTime;
    [NonSerialized] public Vector2 moveFrom;
    [NonSerialized] public Vector2 moveTo;
}

public partial class ResonanceManager : MonoBehaviour
{
    public static ResonanceManager Instance { get; private set; }
    public List<Resonance> resonances = new List<Resonance>();
    public List<ResonanceIconSlot> iconSlots = new List<ResonanceIconSlot>();

    public int iconMinLevel = 3;
    public int[] iconDisplayOrder = { 6, 7, 8, 9, 10, 0, 1, 2, 3, 4, 5 };

    private const int AwakenLevel = 11;
    public float iconPopDuration = 0.45f;
    public float iconPopOvershoot = 2f;
    public float iconMoveDuration = 0.35f;
    public float iconWrapOffset = 90f;

    private List<Vector2> _iconPositions;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        SceneManager.activeSceneChanged += ResetStageStacks;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.activeSceneChanged -= ResetStageStacks;
        Instance = null;
    }

    private void ResetStageStacks(Scene previous, Scene next) => GetResonance<SUBCULTURE>()?.ClearOverdoseStacks();

    public T GetResonance<T>() where T : Resonance
    {
        for (int i = 0; i < resonances.Count; i++)
        {
            if (resonances[i] is T match) return match;
        }
        return null;
    }

    void Update()
    {
        RefreshIcons();
        AnimateIcons();
        if (Stat.Instance == null) return;
        foreach (Resonance resonance in resonances)
        {
            if (resonance == null) continue;
            resonance.LevelEffect();
            resonance.Passive();
        }
    }

    private void CacheIconPositions()
    {
        _iconPositions = new List<Vector2>();
        for (int n = 0; n < iconDisplayOrder.Length; n++)
        {
            int index = iconDisplayOrder[n];
            if (index < 0 || index >= iconSlots.Count) continue;

            ResonanceIconSlot slot = iconSlots[index];
            if (slot == null || slot.image == null) continue;

            slot.homePosition = ((RectTransform)slot.image.transform).anchoredPosition;
            _iconPositions.Add(slot.homePosition);
        }
    }

    private void RefreshIcons()
    {
        if (_iconPositions == null) CacheIconPositions();

        bool changed = false;
        for (int i = 0; i < iconSlots.Count; i++)
        {
            ResonanceIconSlot slot = iconSlots[i];
            if (slot == null || slot.image == null || slot.sprites == null || slot.sprites.Length == 0) continue;

            Resonance resonance = GetResonance(slot.id);
            int level = resonance != null ? Mathf.Clamp(resonance.resonanceLv, 0, AwakenLevel) : 0;
            if (slot.heldLevel >= 0) level = Mathf.Clamp(slot.heldLevel, 0, AwakenLevel);
            if (level == slot.shownLevel) continue;

            Sprite sprite = GetIconSprite(slot.sprites, level);
            bool awaken = level == AwakenLevel && slot.shownLevel >= 0 && slot.shownLevel < AwakenLevel;
            slot.shownLevel = level;
            changed = true;

            if (level >= iconMinLevel && !slot.image.gameObject.activeSelf) slot.image.gameObject.SetActive(true);
            if (awaken && slot.awakening != null && slot.awakening.Play(sprite)) continue;
            slot.image.sprite = sprite;
        }

        if (changed) LayoutIcons();
    }

    private void LayoutIcons()
    {
        int next = 0;
        for (int n = 0; n < iconDisplayOrder.Length; n++)
        {
            int index = iconDisplayOrder[n];
            if (index < 0 || index >= iconSlots.Count) continue;

            ResonanceIconSlot slot = iconSlots[index];
            if (slot == null || slot.image == null) continue;

            RectTransform rect = (RectTransform)slot.image.transform;
            if (!slot.scaleCached)
            {
                slot.baseScale = rect.localScale;
                slot.scaleCached = true;
            }

            bool show = slot.shownLevel >= iconMinLevel && next < _iconPositions.Count;
            if (!show)
            {
                slot.slotIndex = -1;
                slot.popTime = -1f;
                slot.moveStage = 0;
                rect.localScale = slot.baseScale;
                slot.image.gameObject.SetActive(false);
                continue;
            }

            Vector2 target = _iconPositions[next];
            bool wasShown = slot.slotIndex >= 0;
            slot.image.gameObject.SetActive(true);

            if (!wasShown)
            {
                rect.anchoredPosition = target;
                rect.localScale = Vector3.zero;
                slot.popTime = 0f;
                slot.moveStage = 0;
            }
            else if (slot.slotIndex != next)
            {
                bool wrap = !Mathf.Approximately(_iconPositions[slot.slotIndex].x, target.x);
                slot.wrapDown = next > slot.slotIndex;
                slot.moveFrom = rect.anchoredPosition;
                slot.moveTo = target;
                slot.moveTime = 0f;
                slot.moveStage = wrap ? 1 : 3;
            }
            else if (slot.moveStage == 0)
            {
                rect.anchoredPosition = target;
            }
            else
            {
                slot.moveTo = target;
            }

            slot.slotIndex = next;
            next++;
        }
    }

    private void AnimateIcons()
    {
        if (_iconPositions == null || _iconPositions.Count == 0) return;

        float dt = Time.unscaledDeltaTime;
        float bottomY = float.MaxValue;
        float topY = float.MinValue;
        for (int i = 0; i < _iconPositions.Count; i++)
        {
            bottomY = Mathf.Min(bottomY, _iconPositions[i].y);
            topY = Mathf.Max(topY, _iconPositions[i].y);
        }
        bottomY -= iconWrapOffset;
        topY += iconWrapOffset;

        for (int i = 0; i < iconSlots.Count; i++)
        {
            ResonanceIconSlot slot = iconSlots[i];
            if (slot == null || slot.image == null || slot.slotIndex < 0) continue;

            RectTransform rect = (RectTransform)slot.image.transform;

            if (slot.popTime >= 0f)
            {
                slot.popTime += dt;
                float t = Mathf.Clamp01(slot.popTime / Mathf.Max(0.01f, iconPopDuration));
                rect.localScale = slot.baseScale * EaseOutBack(t, iconPopOvershoot);
                if (t >= 1f) slot.popTime = -1f;
            }

            if (slot.moveStage == 0) continue;

            float duration = Mathf.Max(0.01f, iconMoveDuration);
            slot.moveTime += dt;
            if (slot.moveStage == 1)
            {
                float t = Mathf.Clamp01(slot.moveTime / (duration * 0.5f));
                Vector2 exit = new Vector2(slot.moveFrom.x, slot.wrapDown ? bottomY : topY);
                rect.anchoredPosition = Vector2.LerpUnclamped(slot.moveFrom, exit, EaseInCubic(t));
                if (t >= 1f)
                {
                    slot.moveStage = 2;
                    slot.moveTime = 0f;
                    slot.moveFrom = new Vector2(slot.moveTo.x, slot.wrapDown ? topY : bottomY);
                    rect.anchoredPosition = slot.moveFrom;
                }
            }
            else
            {
                float length = slot.moveStage == 2 ? duration * 0.5f : duration;
                float t = Mathf.Clamp01(slot.moveTime / length);
                rect.anchoredPosition = Vector2.LerpUnclamped(slot.moveFrom, slot.moveTo, EaseOutCubic(t));
                if (t >= 1f) slot.moveStage = 0;
            }
        }
    }

    private static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

    private static float EaseInCubic(float t) => t * t * t;

    private static float EaseOutBack(float t, float overshoot)
    {
        float c3 = overshoot + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + overshoot * u * u;
    }

    private static Sprite GetIconSprite(Sprite[] sprites, int level)
    {
        int last = sprites.Length - 1;
        if (level >= AwakenLevel) return sprites[last];
        if (last == 0) return sprites[0];
        return sprites[Mathf.Min(Mathf.RoundToInt(level * (last - 1) / (float)(AwakenLevel - 1)), last - 1)];
    }

    public Resonance GetResonance(resonance_id id)
    {
        for (int i = 0; i < resonances.Count; i++)
        {
            if (resonances[i] != null && resonances[i].id == id) return resonances[i];
        }
        return null;
    }

    public void OnAttackHit(EnemyBase[] enemies, bool isCritical = false)
    {
        if (enemies == null || enemies.Length == 0) return;
        foreach (Resonance resonance in resonances)
        {
            if (resonance == null) continue;
            resonance.OnAttackHit(enemies, isCritical);
        }
    }
}
