using System.Collections.Generic;
using UnityEngine;

public class ItemInventory : MonoBehaviour
{
    public static ItemInventory Instance { get; private set; }

    public List<ItemSO> items = new List<ItemSO>();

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
        if (ResonanceManager.Instance != null) ResonanceManager.Instance.PlayAcquire(item);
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
