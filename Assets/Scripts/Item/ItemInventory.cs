using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemInventory : MonoBehaviour
{
    public static ItemInventory Instance { get; private set; }

    public List<ItemSO> items = new List<ItemSO>();

    public Canvas popupCanvas;
    public GameObject popupPrefab;
    public float popupDuration = 3f;
    public float popupEnterDuration = 0.35f;
    public float popupExitDuration = 0.15f;

    private readonly HashSet<ItemSO> _seenItems = new HashSet<ItemSO>();
    private readonly Queue<ItemSO> _popupQueue = new Queue<ItemSO>();
    private bool _popupRunning;

    private readonly Dictionary<ItemSO, List<List<ItemEffectRuntime>>> _activeRuntimes = new Dictionary<ItemSO, List<List<ItemEffectRuntime>>>();
    private readonly List<ItemEffectRuntime> _tickList = new List<ItemEffectRuntime>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private const int MaxResonanceLevel = 11;

    private void Start()
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null) EquipRuntimes(items[i]);
        }
        RecalculateResonanceLevels();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < _tickList.Count; i++)
        {
            _tickList[i].OnTick(dt);
        }
    }

    public void AddItem(ItemSO item)
    {
        if (item == null) return;

        items.Add(item);
        EquipRuntimes(item);
        RecalculateResonanceLevels();
        if (popupCanvas != null && popupPrefab != null && _seenItems.Add(item))
        {
            _popupQueue.Enqueue(item);
            if (!_popupRunning) StartCoroutine(PopupRoutine());
        }
        else if (ResonanceManager.Instance != null)
        {
            ResonanceManager.Instance.PlayAcquire(item);
        }
    }

    private IEnumerator PopupRoutine()
    {
        _popupRunning = true;
        if (GameManager.Instance != null) GameManager.Instance.holdTime = true;

        while (_popupQueue.Count > 0)
        {
            ItemSO item = _popupQueue.Dequeue();
            GameObject go = Instantiate(popupPrefab, popupCanvas.transform, false);
            TMP_Text nameText = FindText(go.transform, "Name");
            TMP_Text descText = FindText(go.transform, "Description");
            Image icon = null;
            Transform iconTransform = go.transform.Find("Icon");
            if (iconTransform != null) icon = iconTransform.GetComponent<Image>();

            if (icon != null)
            {
                icon.sprite = item.icon;
                icon.preserveAspect = true;
                icon.enabled = item.icon != null;
            }
            if (nameText != null) nameText.text = item.itemName;
            if (descText != null) descText.text = item.description;

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)go.transform);

            Transform popupTransform = go.transform;
            popupTransform.localScale = Vector3.zero;
            for (float t = 0f; t < popupEnterDuration; t += Time.unscaledDeltaTime)
            {
                popupTransform.localScale = Vector3.one * EaseOutBack(t / popupEnterDuration);
                yield return null;
            }
            popupTransform.localScale = Vector3.one;

            float end = Time.unscaledTime + popupDuration;
            yield return null;
            while (Time.unscaledTime < end && !Input.anyKeyDown) yield return null;

            RectTransform handoff = null;
            if (icon != null && icon.enabled)
            {
                handoff = (RectTransform)icon.transform;
                Vector2 size = handoff.rect.size;
                handoff.SetParent(popupCanvas.transform, true);
                handoff.SetAsLastSibling();
                handoff.sizeDelta = size;
                LayoutElement element = icon.GetComponent<LayoutElement>();
                if (element != null) Destroy(element);
            }

            for (float t = 0f; t < popupExitDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / popupExitDuration;
                popupTransform.localScale = Vector3.one * (1f - k * k * k);
                yield return null;
            }

            Destroy(go);
            if (ResonanceManager.Instance != null) ResonanceManager.Instance.PlayAcquire(item, handoff);
            else if (handoff != null) Destroy(handoff.gameObject);
        }

        if (GameManager.Instance != null) GameManager.Instance.holdTime = false;
        _popupRunning = false;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 2.2f;
        const float c3 = c1 + 1f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    private static TMP_Text FindText(Transform root, string childName)
    {
        Transform t = root.Find("Texts/" + childName);
        return t != null ? t.GetComponent<TMP_Text>() : null;
    }

    public bool RemoveItem(ItemSO item)
    {
        if (item == null || !items.Remove(item)) return false;

        UnequipRuntimes(item);
        RecalculateResonanceLevels();
        return true;
    }

    public static int ResonanceLevelFromCount(int count)
    {
        if (count <= 0) return 0;
        return Mathf.Min(count, MaxResonanceLevel);
    }

    public void RecalculateResonanceLevels()
    {
        ResonanceManager manager = ResonanceManager.Instance;
        if (manager == null) return;

        Dictionary<resonance_id, int> counts = new Dictionary<resonance_id, int>();
        HashSet<ItemSO> counted = new HashSet<ItemSO>();
        for (int i = 0; i < items.Count; i++)
        {
            ItemSO item = items[i];
            if (item == null || item.tags == null) continue;
            if (!counted.Add(item)) continue;

            HashSet<resonance_id> distinctTags = new HashSet<resonance_id>(item.tags);
            foreach (resonance_id tag in distinctTags)
            {
                if (tag == resonance_id.NONE) continue;
                counts.TryGetValue(tag, out int current);
                counts[tag] = current + 1;
            }
        }

        for (int i = 0; i < manager.resonances.Count; i++)
        {
            Resonance resonance = manager.resonances[i];
            if (resonance == null) continue;

            counts.TryGetValue(resonance.id, out int count);
            if (CharacterManager.Instance != null) count += CharacterManager.Instance.GetBaseResonanceCount(resonance.id);
            resonance.resonanceLv = ResonanceLevelFromCount(count);
        }
    }

    public void ReplaceItem(ItemSO oldItem, ItemSO newItem)
    {
        RemoveItem(oldItem);
        if (newItem != null) AddItem(newItem);
    }

    private void EquipRuntimes(ItemSO item)
    {
        if (item.effects == null) return;

        List<ItemEffectRuntime> list = new List<ItemEffectRuntime>();
        for (int i = 0; i < item.effects.Count; i++)
        {
            ItemEffect effect = item.effects[i];
            if (effect == null) continue;

            ItemEffectRuntime runtime = effect.CreateRuntime(this, item);
            if (runtime == null) continue;

            runtime.OnEquip();
            list.Add(runtime);
            _tickList.Add(runtime);
        }

        if (!_activeRuntimes.TryGetValue(item, out List<List<ItemEffectRuntime>> stacks))
        {
            stacks = new List<List<ItemEffectRuntime>>();
            _activeRuntimes[item] = stacks;
        }
        stacks.Add(list);
    }

    private void UnequipRuntimes(ItemSO item)
    {
        if (!_activeRuntimes.TryGetValue(item, out List<List<ItemEffectRuntime>> stacks) || stacks.Count == 0) return;

        List<ItemEffectRuntime> list = stacks[stacks.Count - 1];
        stacks.RemoveAt(stacks.Count - 1);
        for (int i = 0; i < list.Count; i++)
        {
            list[i].OnUnequip();
            _tickList.Remove(list[i]);
        }

        if (stacks.Count == 0) _activeRuntimes.Remove(item);
    }
}
