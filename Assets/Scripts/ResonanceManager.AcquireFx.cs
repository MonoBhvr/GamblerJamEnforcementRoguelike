using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class ResonanceManager
{
    [Header("Acquire FX")]
    public float fxItemSize = 96f;
    public float fxGrowDuration = 0.35f;
    public float fxSpawnGap = 200f;
    public float fxSplitDuration = 0.3f;
    public float fxSplitGap = 12f;
    public float fxTintDuration = 0.4f;
    public float fxSuckDuration = 0.6f;
    public float fxShrinkRate = 6f;
    public float fxShrinkPower = 2.5f;
    public float fxStagger = 0.08f;
    public float fxFillDuration = 0.7f;
    public float fxGhostPopDuration = 0.2f;
    public float fxExitDuration = 0.5f;
    public float fxStartInterval = 0.12f;
    public float fxSpeedPerQueued = 0.25f;
    public float fxMinTimeScale = 0.4f;
    public int fxMergeThreshold = 3;
    public int fxMaxConcurrent = 12;
    public int fxSortingOrder = 100;

    private readonly List<ResonanceIconSlot> _ghostSlots = new List<ResonanceIconSlot>();
    private int _activeFx;
    private readonly List<SpawnBlock> _spawnBlocks = new List<SpawnBlock>();

    private sealed class SpawnBlock
    {
        public float center;
        public float half;
    }

    private SpawnBlock AllocateSpawnBlock(int count)
    {
        float spacing = fxItemSize + fxSplitGap;
        SpawnBlock block = new SpawnBlock { half = ((count - 1) * spacing + fxItemSize) * 0.5f + fxSplitGap * 0.5f };
        for (int i = 0; i < 40; i++)
        {
            float candidate = (i % 2 == 1 ? 1f : -1f) * ((i + 1) / 2) * spacing * 0.5f;
            bool free = true;
            for (int n = 0; n < _spawnBlocks.Count; n++)
            {
                if (Mathf.Abs(candidate - _spawnBlocks[n].center) < block.half + _spawnBlocks[n].half)
                {
                    free = false;
                    break;
                }
            }
            if (!free) continue;

            block.center = candidate;
            break;
        }
        _spawnBlocks.Add(block);
        return block;
    }
    private float _nextFxStart;

    private float FxTimeScale() => Mathf.Max(fxMinTimeScale, 1f / (1f + fxSpeedPerQueued * Mathf.Max(0, _activeFx - 1)));

    public void PlayAcquire(ItemSO item, RectTransform handoff = null)
    {
        RectTransform parent = item == null || item.icon == null || item.tags == null || _activeFx >= fxMaxConcurrent ? null : GetFxParent();
        if (parent == null)
        {
            if (handoff != null) Destroy(handoff.gameObject);
            return;
        }

        List<ResonanceIconSlot> targets = new List<ResonanceIconSlot>();
        HashSet<resonance_id> seen = new HashSet<resonance_id>();
        for (int i = 0; i < item.tags.Count; i++)
        {
            resonance_id tag = item.tags[i];
            if (tag == resonance_id.NONE || !seen.Add(tag)) continue;

            ResonanceIconSlot slot = GetIconSlot(tag);
            if (slot == null || slot.image == null || slot.sprites == null || slot.sprites.Length == 0) continue;

            if (slot.heldLevel < 0) slot.heldLevel = Mathf.Max(0, slot.shownLevel);
            if (slot.slotIndex < 0 && !_ghostSlots.Contains(slot)) _ghostSlots.Add(slot);
            slot.inFlight++;
            targets.Add(slot);
        }

        float now = Time.unscaledTime;
        float startAt = Mathf.Max(now, _nextFxStart);
        _nextFxStart = startAt + fxStartInterval;
        SpawnBlock block = AllocateSpawnBlock(Mathf.Max(1, targets.Count));
        _activeFx++;
        StartCoroutine(ItemFxRoutine(item.icon, parent, targets, startAt - now, block, handoff));
    }

    private ResonanceIconSlot GetIconSlot(resonance_id id)
    {
        for (int i = 0; i < iconSlots.Count; i++)
        {
            if (iconSlots[i] != null && iconSlots[i].id == id) return iconSlots[i];
        }
        return null;
    }

    private RectTransform GetFxParent()
    {
        for (int i = 0; i < iconSlots.Count; i++)
        {
            ResonanceIconSlot slot = iconSlots[i];
            if (slot != null && slot.image != null && slot.image.transform.parent is RectTransform parent)
            {
                EnsureFxSorting(parent);
                return parent;
            }
        }
        return null;
    }

    private void EnsureFxSorting(RectTransform parent)
    {
        Canvas canvas = parent.GetComponent<Canvas>();
        if (canvas == null) canvas = parent.gameObject.AddComponent<Canvas>();
        if (canvas.isRootCanvas) return;
        canvas.overrideSorting = true;
        canvas.sortingOrder = fxSortingOrder;
    }

    private static Vector3 GetCanvasLocalPoint(RectTransform local, Vector2 normalized, bool center)
    {
        Canvas canvas = local.GetComponentInParent<Canvas>();
        RectTransform canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
        if (canvasRect == null) return center ? (Vector3)local.rect.center : new Vector3(local.rect.xMax, 0f, 0f);

        Vector2 point = center ? canvasRect.rect.center : new Vector2(canvasRect.rect.xMax, canvasRect.rect.center.y);
        return local.InverseTransformPoint(canvasRect.TransformPoint(point));
    }

    private static Image CreateFxImage(string name, RectTransform parent, Sprite sprite, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private Vector3 GetSpawnPoint(RectTransform parent)
    {
        for (int i = 0; i < iconSlots.Count; i++)
        {
            ResonanceIconSlot slot = iconSlots[i];
            if (slot == null || slot.image == null || _iconPositions == null || _iconPositions.Count == 0) continue;

            RectTransform rect = (RectTransform)slot.image.transform;
            float minX = float.MaxValue;
            float sumY = 0f;
            for (int n = 0; n < _iconPositions.Count; n++)
            {
                Vector3 local = rect.localPosition + (Vector3)(_iconPositions[n] - rect.anchoredPosition);
                minX = Mathf.Min(minX, local.x);
                sumY += local.y;
            }
            return new Vector3(minX - fxSpawnGap, sumY / _iconPositions.Count, 0f);
        }
        return GetCanvasLocalPoint(parent, Vector2.zero, true);
    }

    private IEnumerator ItemFxRoutine(Sprite icon, RectTransform parent, List<ResonanceIconSlot> targets, float delay, SpawnBlock block, RectTransform handoff)
    {
        for (float wait = 0f; wait < delay; wait += Time.unscaledDeltaTime) yield return null;

        float k = FxTimeScale();
        float growDuration = fxGrowDuration * k;
        float splitDuration = fxSplitDuration * k;
        float tintDuration = fxTintDuration * k;
        Vector3 origin = GetSpawnPoint(parent) + Vector3.up * block.center;

        int count = Mathf.Max(1, targets.Count);
        List<Image> copies = new List<Image>(count);
        Image first;
        RectTransform firstRect;
        if (handoff != null)
        {
            first = handoff.GetComponent<Image>();
            firstRect = handoff;
            Vector2 fromSize = handoff.rect.size;
            handoff.SetParent(parent, true);
            handoff.anchorMin = handoff.anchorMax = handoff.pivot = new Vector2(0.5f, 0.5f);
            handoff.SetAsLastSibling();
            Vector3 fromPosition = handoff.localPosition;
            Vector3 fromScale = handoff.localScale;
            handoff.sizeDelta = fromSize;
            copies.Add(first);

            for (float elapsed = 0f; elapsed < growDuration; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / growDuration);
                float move = EaseOutCubic(t);
                float size = EaseOutBack(t, 2f);
                handoff.localPosition = Vector3.LerpUnclamped(fromPosition, origin, move);
                handoff.localScale = Vector3.LerpUnclamped(fromScale, Vector3.one, move);
                handoff.sizeDelta = Vector2.LerpUnclamped(fromSize, Vector2.one * fxItemSize, size);
                yield return null;
            }
            handoff.localPosition = origin;
            handoff.localScale = Vector3.one;
            handoff.sizeDelta = Vector2.one * fxItemSize;
        }
        else
        {
            first = CreateFxImage("Acquire Item", parent, icon, fxItemSize);
            first.transform.SetAsLastSibling();
            copies.Add(first);

            firstRect = (RectTransform)first.transform;
            firstRect.localPosition = origin;
            firstRect.localScale = Vector3.zero;

            for (float elapsed = 0f; elapsed < growDuration; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / growDuration);
                firstRect.localScale = Vector3.one * EaseOutBack(t, 2f);
                yield return null;
            }
            firstRect.localScale = Vector3.one;
        }

        for (int i = 1; i < count; i++)
        {
            Image copy = CreateFxImage("Acquire Item Copy", parent, icon, fxItemSize);
            copy.transform.SetAsLastSibling();
            ((RectTransform)copy.transform).localPosition = origin;
            copies.Add(copy);
        }

        float splitTotal = Mathf.Max(splitDuration, tintDuration);
        for (float elapsed = 0f; elapsed < splitTotal; elapsed += Time.unscaledDeltaTime)
        {
            float split = EaseOutCubic(Mathf.Clamp01(elapsed / Mathf.Max(0.01f, splitDuration)));
            float tint = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, tintDuration)));
            for (int i = 0; i < copies.Count; i++)
            {
                RectTransform rect = (RectTransform)copies[i].transform;
                float row = i - (count - 1) * 0.5f;
                rect.localPosition = origin + Vector3.up * (row * (fxItemSize + fxSplitGap) * split);
                if (i < targets.Count) copies[i].color = Color.Lerp(Color.white, targets[i].gaugeColor, tint);
            }
            yield return null;
        }

        _spawnBlocks.Remove(block);
        int running = copies.Count;
        for (int i = 0; i < copies.Count; i++)
        {
            ResonanceIconSlot slot = i < targets.Count ? targets[i] : null;
            StartCoroutine(SuckRoutine(copies[i], slot, fxStagger * k * i, fxSuckDuration * k, () => running--));
        }

        while (running > 0) yield return null;
        _activeFx = Mathf.Max(0, _activeFx - 1);
    }

    private IEnumerator SuckRoutine(Image copy, ResonanceIconSlot slot, float delay, float suckDuration, System.Action done)
    {
        RectTransform rect = (RectTransform)copy.transform;
        Vector3 start = rect.localPosition;
        float startScale = rect.localScale.x;

        for (float wait = 0f; wait < delay; wait += Time.unscaledDeltaTime) yield return null;

        float duration = Mathf.Max(0.01f, suckDuration);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(elapsed / duration);
            Vector3 target = slot != null ? GetSlotTargetLocal(slot) : start;
            rect.localPosition = Vector3.LerpUnclamped(start, target, EaseInCubic(u));
            rect.localScale = Vector3.one * (startScale * Mathf.Exp(-fxShrinkRate * Mathf.Pow(u, fxShrinkPower)));
            yield return null;
        }

        Destroy(copy.gameObject);
        done();

        if (slot == null) yield break;
        slot.inFlight = Mathf.Max(0, slot.inFlight - 1);
        slot.pendingSteps++;
        if (!slot.stepping) StartCoroutine(StepRoutine(slot));
    }

    private Vector3 GetSlotTargetLocal(ResonanceIconSlot slot)
    {
        RectTransform rect = (RectTransform)slot.image.transform;
        if (slot.slotIndex >= 0) return rect.localPosition;
        return rect.localPosition + (Vector3)(GetHiddenSlotPosition(slot) - rect.anchoredPosition);
    }

    private Vector2 GetHiddenSlotPosition(ResonanceIconSlot slot)
    {
        if (_iconPositions == null || _iconPositions.Count == 0) return ((RectTransform)slot.image.transform).anchoredPosition;

        Resonance resonance = GetResonance(slot.id);
        bool willActivate = resonance != null && resonance.resonanceLv >= iconMinLevel;

        int active = 0;
        int selfIndex = iconSlots.IndexOf(slot);
        int predicted = -1;
        for (int n = 0; n < iconDisplayOrder.Length; n++)
        {
            int index = iconDisplayOrder[n];
            if (index < 0 || index >= iconSlots.Count) continue;
            if (index == selfIndex) predicted = active;
            if (iconSlots[index] != null && iconSlots[index].slotIndex >= 0) active++;
        }

        int position = willActivate && predicted >= 0 ? predicted : active + Mathf.Max(0, _ghostSlots.IndexOf(slot));
        return _iconPositions[Mathf.Clamp(position, 0, _iconPositions.Count - 1)];
    }

    private IEnumerator StepRoutine(ResonanceIconSlot slot)
    {
        slot.stepping = true;
        while (slot.pendingSteps > 0)
        {
            int steps = slot.pendingSteps;
            slot.pendingSteps = 0;

            Resonance resonance = GetResonance(slot.id);
            int real = resonance != null ? Mathf.Clamp(resonance.resonanceLv, 0, AwakenLevel) : 0;
            int from = slot.heldLevel;
            if (from < 0 || from >= real) continue;

            int target = Mathf.Min(real, from + steps);
            if (steps >= fxMergeThreshold)
            {
                int fillTo = Mathf.Min(target, AwakenLevel - 1);
                if (fillTo > from) yield return FillRoutine(slot, from, fillTo);
                if (target >= AwakenLevel)
                {
                    slot.heldLevel = AwakenLevel;
                    yield return null;
                }
                continue;
            }

            for (int level = from; level < target; level++)
            {
                int to = level + 1;
                if (to >= AwakenLevel)
                {
                    slot.heldLevel = to;
                    yield return null;
                    continue;
                }

                yield return FillRoutine(slot, level, to);
            }
        }

        slot.stepping = false;
        if (slot.inFlight > 0) yield break;

        slot.heldLevel = -1;
        _ghostSlots.Remove(slot);
    }

    private IEnumerator FillRoutine(ResonanceIconSlot slot, int from, int to)
    {
        float k = FxTimeScale();
        RectTransform slotRect = (RectTransform)slot.image.transform;
        Sprite fromSprite = GetIconSprite(slot.sprites, from);
        Sprite toSprite = GetIconSprite(slot.sprites, to);

        RectTransform host = slotRect;
        Image ghost = null;
        bool ghostBecomesSlot = to >= iconMinLevel;
        if (slot.slotIndex < 0)
        {
            RectTransform parent = (RectTransform)slotRect.parent;
            ghost = CreateFxImage("Resonance Ghost", parent, fromSprite, slotRect.sizeDelta.x);
            host = (RectTransform)ghost.transform;
            host.anchorMin = slotRect.anchorMin;
            host.anchorMax = slotRect.anchorMax;
            host.pivot = slotRect.pivot;
            host.sizeDelta = slotRect.sizeDelta;
            host.localScale = Vector3.zero;
            host.anchoredPosition = GetHiddenSlotPosition(slot);
            host.SetAsLastSibling();

            float popDuration = fxGhostPopDuration * k;
            for (float elapsed = 0f; elapsed < popDuration; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, popDuration));
                host.localScale = slotRect.localScale * EaseOutBack(t, 2f);
                yield return null;
            }
            host.localScale = slotRect.localScale;
        }

        Image overlay = CreateFxImage("Resonance Fill", host, toSprite, 0f);
        RectTransform overlayRect = (RectTransform)overlay.transform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlayRect.localScale = Vector3.one;
        overlay.type = Image.Type.Filled;
        overlay.fillMethod = Image.FillMethod.Radial360;
        overlay.fillOrigin = (int)Image.Origin360.Bottom;
        overlay.fillClockwise = true;
        overlay.fillAmount = 0f;

        float duration = Mathf.Max(0.01f, fxFillDuration * k);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            overlay.fillAmount = EaseInOutCubic(Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        overlay.fillAmount = 1f;

        slot.heldLevel = to;
        if (ghost == null)
        {
            yield return null;
            yield return null;
            Destroy(overlay.gameObject);
            yield break;
        }

        if (ghostBecomesSlot)
        {
            _ghostSlots.Remove(slot);
            Destroy(ghost.gameObject);
            yield break;
        }

        Vector2 start = host.anchoredPosition;
        float leftmost = start.x;
        for (int i = 0; i < _iconPositions.Count; i++) leftmost = Mathf.Min(leftmost, _iconPositions[i].x);
        float leftmostLocalX = host.localPosition.x + (leftmost - start.x);
        float canvasRight = GetCanvasLocalPoint((RectTransform)host.parent, new Vector2(1f, 0f), false).x;
        float distance = canvasRight - leftmostLocalX + slotRect.sizeDelta.x * slotRect.localScale.x;
        float exit = Mathf.Max(0.01f, fxExitDuration * k);
        Vector3 startScale = host.localScale;
        for (float elapsed = 0f; elapsed < exit; elapsed += Time.unscaledDeltaTime)
        {
            float u = Mathf.Clamp01(elapsed / exit);
            host.anchoredPosition = start + Vector2.right * (distance * EaseInCubic(u));
            host.localScale = startScale * (1f - 0.4f * u);
            yield return null;
        }
        Destroy(ghost.gameObject);
    }

    private static float EaseInOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
}
