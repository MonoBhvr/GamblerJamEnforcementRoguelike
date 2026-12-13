using System.Collections.Generic;
using UnityEngine;

public class SacrificeAltar : Interaction
{
    [SerializeField] private Rarity sacrificeRarity = Rarity.Common;
    [SerializeField] private int sacrificeCount = 3;
    [SerializeField] private Rarity rewardRarity = Rarity.Epic;
    [SerializeField] private Color color = new Color(0.72f, 0.3f, 1f, 1f);
    [SerializeField] private float messageDuration = 2f;

    private Transform _crystal;
    private string _message;
    private float _messageUntil;
    private bool _busy;

    protected override bool CanInteract => !_busy;

    protected override string PromptText
    {
        get
        {
            if (Time.time < _messageUntil)
                return _message;
            return "[" + InteractKey + "] " + sacrificeCount + " " + sacrificeRarity.ToString().ToUpper() + " > 1 " +
                rewardRarity.ToString().ToUpper() + " (" + Owned().Count + "/" + sacrificeCount + ")";
        }
    }

    private void Awake()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Crystal";
        Destroy(cube.GetComponent<Collider>());
        _crystal = cube.transform;
        _crystal.SetParent(transform, false);
        _crystal.localPosition = new Vector3(0f, 1.3f, 0f);
        _crystal.localScale = Vector3.one * 0.9f;

        Renderer crystalRenderer = cube.GetComponent<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        crystalRenderer.SetPropertyBlock(block);
        crystalRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    protected override void Update()
    {
        base.Update();
        if (_crystal == null)
            return;
        _crystal.localRotation = Quaternion.Euler(45f, Time.time * 60f, 45f);
        _crystal.localPosition = new Vector3(0f, 1.3f + Mathf.Sin(Time.time * 2f) * 0.12f, 0f);
    }

    protected override void Interact()
    {
        ItemInventory inventory = ItemInventory.Instance;
        GameManager gm = GameManager.Instance;
        if (inventory == null || gm == null || gm.itemList == null)
            return;

        List<ItemSO> owned = Owned();
        if (owned.Count < sacrificeCount)
        {
            Show("NEED " + sacrificeCount + " " + sacrificeRarity.ToString().ToUpper());
            return;
        }

        ItemSO reward = RollReward(gm.itemList, inventory.items);
        if (reward == null)
        {
            Show("NO REWARD");
            return;
        }

        List<ItemSO> chosen = new List<ItemSO>();
        for (int i = 0; i < sacrificeCount; i++)
        {
            int index = Random.Range(0, owned.Count);
            chosen.Add(owned[index]);
            owned.RemoveAt(index);
        }

        _busy = true;
        SacrificeCinematic.Begin(chosen, reward, () =>
        {
            foreach (ItemSO item in chosen)
                inventory.RemoveItem(item);
            inventory.AddItem(reward);
        }, () => _busy = false);
    }

    private List<ItemSO> Owned()
    {
        List<ItemSO> result = new List<ItemSO>();
        ItemInventory inventory = ItemInventory.Instance;
        if (inventory == null)
            return result;
        foreach (ItemSO item in inventory.items)
            if (item != null && item.rarity == sacrificeRarity)
                result.Add(item);
        return result;
    }

    private ItemSO RollReward(ItemList pool, List<ItemSO> inventory)
    {
        List<ItemSO> fresh = new List<ItemSO>();
        List<ItemSO> any = new List<ItemSO>();
        foreach (ItemSO item in pool.itemList)
        {
            if (item == null || item.replacementOnly || item.rarity != rewardRarity)
                continue;
            any.Add(item);
            if (!inventory.Contains(item))
                fresh.Add(item);
        }
        List<ItemSO> source = fresh.Count > 0 ? fresh : any;
        return source.Count > 0 ? source[Random.Range(0, source.Count)] : null;
    }

    private void Show(string text)
    {
        _message = text;
        _messageUntil = Time.time + messageDuration;
    }
}
