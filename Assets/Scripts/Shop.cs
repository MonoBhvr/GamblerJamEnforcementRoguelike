using System.Collections.Generic;
using UnityEngine;

public class Shop : Interaction
{
    private const int SlotCount = 10;

    public ShopUI shopUI;
    public float canvasDistance = 5f;
    public float screenFill = 0.8f;
    public KeyCode closeKey = KeyCode.Escape;

    private static readonly Color SlotColor = new Color(0.28f, 0.28f, 0.28f, 1f);
    private static readonly Color SoldColor = new Color(0.16f, 0.16f, 0.16f, 1f);
    private static readonly Color SelectedColor = new Color(0.4f, 0.4f, 0.4f, 1f);
    private static readonly Color TextColor = new Color(0.9f, 0.9f, 0.9f, 1f);
    private static readonly Color DisabledTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    private static readonly Color[] RarityColors =
    {
        new Color(0.55f, 0.55f, 0.55f),
        new Color(0.7f, 0.7f, 0.7f),
        new Color(0.85f, 0.85f, 0.85f),
        new Color(1f, 1f, 1f)
    };

    private readonly ItemSO[] _items = new ItemSO[SlotCount];
    private readonly bool[] _sold = new bool[SlotCount];
    private readonly List<ItemSO> _pool = new List<ItemSO>();

    private ShopUI _ui;
    private int _selected = -1;
    private int _rerollCount;
    private bool _open;

    protected override bool CanInteract => !_open;

    protected override void Interact()
    {
        Open();
    }

    protected override void Update()
    {
        base.Update();

        if (_open && Input.GetKeyDown(closeKey))
            Close();
    }

    protected override void OnDisable()
    {
        if (_open) Close();
        base.OnDisable();
    }

    private void LateUpdate()
    {
        if (_open) PlaceCanvas();
    }

    private void Open()
    {
        if (GameManager.Instance == null || GameManager.Instance.itemList == null) return;
        if (!EnsureUI()) return;

        _rerollCount = 0;
        Roll();

        _open = true;
        GameManager.Instance.onShop = true;
        _ui.canvas.gameObject.SetActive(true);
        PlaceCanvas();
        Refresh();
    }

    private void Close()
    {
        _open = false;
        if (GameManager.Instance != null) GameManager.Instance.onShop = false;
        if (_ui != null) _ui.canvas.gameObject.SetActive(false);
    }

    private bool EnsureUI()
    {
        if (_ui != null) return true;

        if (shopUI == null)
            shopUI = FindFirstObjectByType<ShopUI>(FindObjectsInactive.Include);

        if (shopUI == null)
        {
            Debug.LogWarning("Shop UI is not assigned.", this);
            return false;
        }

        _ui = shopUI;
        for (int i = 0; i < _ui.slots.Length; i++)
        {
            int index = i;
            _ui.slots[i].button.onClick.AddListener(() => SelectSlot(index));
        }
        _ui.buyButton.onClick.AddListener(Buy);
        _ui.rerollButton.onClick.AddListener(Reroll);
        _ui.exitButton.onClick.AddListener(Close);

        return true;
    }

    private static readonly float[] LuckThresholds = { 0f, 0.1f, 0.15f, 0.2f, 0.3f, 0.4f, 0.5f, 0.65f, 0.8f, 2f };

    private static readonly float[][] RarityWeights =
    {
        new[] { 55f, 35f, 9f, 1f },
        new[] { 53f, 36f, 9.6f, 1.4f },
        new[] { 52f, 36.5f, 9.9f, 1.6f },
        new[] { 51f, 37f, 10.2f, 1.8f },
        new[] { 49f, 38f, 10.8f, 2.2f },
        new[] { 47f, 39f, 11.4f, 2.6f },
        new[] { 45f, 40f, 12f, 3f },
        new[] { 42f, 41.5f, 12.9f, 3.6f },
        new[] { 39f, 43f, 13.8f, 4.2f },
        new[] { 15f, 55f, 20f, 10f }
    };

    private readonly List<ItemSO>[] _rarityPools =
    {
        new List<ItemSO>(), new List<ItemSO>(), new List<ItemSO>(), new List<ItemSO>()
    };

    private void Roll()
    {
        for (int r = 0; r < _rarityPools.Length; r++) _rarityPools[r].Clear();
        foreach (ItemSO item in GameManager.Instance.itemList.itemList)
        {
            if (item == null || item.replacementOnly) continue;
            int rarity = Mathf.Clamp((int)item.rarity, 0, _rarityPools.Length - 1);
            _rarityPools[rarity].Add(item);
        }

        float luck = Stat.Instance != null ? Stat.Instance.GetEffectiveStat(StatType.Luck) : 0f;
        int tier = 0;
        for (int t = 0; t < LuckThresholds.Length; t++)
        {
            if (luck >= LuckThresholds[t]) tier = t;
        }
        float[] weights = RarityWeights[tier];

        for (int i = 0; i < SlotCount; i++)
        {
            _items[i] = DrawItem(weights);
            _sold[i] = false;
        }
        _selected = -1;
    }

    private ItemSO DrawItem(float[] weights)
    {
        float total = 0f;
        for (int r = 0; r < _rarityPools.Length; r++)
        {
            if (_rarityPools[r].Count > 0) total += weights[r];
        }
        if (total <= 0f) return null;

        float roll = Random.value * total;
        int chosen = -1;
        for (int r = 0; r < _rarityPools.Length; r++)
        {
            if (_rarityPools[r].Count == 0) continue;
            chosen = r;
            roll -= weights[r];
            if (roll < 0f) break;
        }

        List<ItemSO> pool = _rarityPools[chosen];
        int index = Random.Range(0, pool.Count);
        ItemSO picked = pool[index];
        pool.RemoveAt(index);
        return picked;
    }

    private int PriceOf(ItemSO item)
    {
        int[] prices = GameManager.Instance.shopRarityPrices;
        int index = Mathf.Clamp((int)item.rarity, 0, prices.Length - 1);
        float mult = Stat.Instance != null ? Stat.Instance.GetEffectiveStat(StatType.ShopPrice) : 1f;
        return Mathf.Max(0, Mathf.RoundToInt(prices[index] * Mathf.Max(0f, mult)));
    }

    private int RerollPrice()
    {
        GameManager gm = GameManager.Instance;
        float mult = Stat.Instance != null ? Stat.Instance.GetEffectiveStat(StatType.ShopPrice) : 1f;
        return Mathf.Max(0, Mathf.RoundToInt((gm.shopRerollPrice + gm.shopRerollIncrease * _rerollCount) * Mathf.Max(0f, mult)));
    }

    private void SelectSlot(int index)
    {
        if (_items[index] == null || _sold[index]) return;

        _selected = index;
        Refresh();
    }

    private void Buy()
    {
        if (_selected < 0 || Stat.Instance == null || ItemInventory.Instance == null) return;

        ItemSO item = _items[_selected];
        if (item == null || _sold[_selected]) return;

        int price = PriceOf(item);
        if (Stat.Instance.gold < price) return;

        Stat.Instance.gold -= price;
        ItemInventory.Instance.AddItem(item);
        _sold[_selected] = true;
        _selected = -1;
        Refresh();
    }

    private void Reroll()
    {
        if (Stat.Instance == null) return;

        int price = RerollPrice();
        if (Stat.Instance.gold < price) return;

        Stat.Instance.gold -= price;
        _rerollCount++;
        Roll();
        Refresh();
    }

    private void Refresh()
    {
        Stat stat = Stat.Instance;
        int gold = stat != null ? stat.gold : 0;
        _ui.goldText.text = "Gold  " + gold;

        for (int i = 0; i < SlotCount && i < _ui.slots.Length; i++)
        {
            ShopUI.SlotView slot = _ui.slots[i];
            ItemSO item = _items[i];
            bool empty = item == null;
            bool sold = _sold[i];

            slot.background.color = empty || sold ? SoldColor : (i == _selected ? SelectedColor : SlotColor);
            slot.icon.enabled = !empty && !sold && item.icon != null;
            slot.rarityBar.enabled = !empty && !sold;

            if (empty)
            {
                slot.label.text = "";
                continue;
            }

            if (sold)
            {
                slot.label.text = "SOLD";
                continue;
            }

            slot.icon.sprite = item.icon;
            slot.rarityBar.color = RarityColors[Mathf.Clamp((int)item.rarity, 0, RarityColors.Length - 1)];
            slot.label.text = item.itemName + "\n" + PriceOf(item);
        }

        if (_selected >= 0)
        {
            ItemSO item = _items[_selected];
            string tags = item.tags != null && item.tags.Count > 0 ? string.Join(", ", item.tags) : "-";
            _ui.infoText.text = item.itemName + "  [" + item.rarity + "]  " + PriceOf(item) + "\n" + tags;
        }
        else
        {
            _ui.infoText.text = "";
        }

        bool canBuy = _selected >= 0 && gold >= PriceOf(_items[_selected]);
        _ui.buyLabel.color = canBuy ? TextColor : DisabledTextColor;
        _ui.rerollLabel.text = "Reroll  " + RerollPrice();
        _ui.rerollLabel.color = gold >= RerollPrice() ? TextColor : DisabledTextColor;
    }

    private void PlaceCanvas()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        if (!_ui.canvas.isRootCanvas)
        {
            _ui.canvas.transform.SetAsLastSibling();
            return;
        }

        _ui.canvas.worldCamera = cam;

        Transform t = _ui.canvas.transform;
        t.position = cam.transform.position + cam.transform.forward * canvasDistance;
        t.rotation = cam.transform.rotation;

        float panelHeight = ((RectTransform)t).sizeDelta.y;
        float height = cam.orthographic
            ? cam.orthographicSize * 2f
            : 2f * canvasDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        t.localScale = Vector3.one * (height * screenFill / panelHeight);
    }
}
