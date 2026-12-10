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

    private void Roll()
    {
        _pool.Clear();
        foreach (ItemSO item in GameManager.Instance.itemList.itemList)
        {
            if (item != null && !item.replacementOnly) _pool.Add(item);
        }

        for (int i = _pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (_pool[i], _pool[j]) = (_pool[j], _pool[i]);
        }

        for (int i = 0; i < SlotCount; i++)
        {
            _items[i] = i < _pool.Count ? _pool[i] : null;
            _sold[i] = false;
        }
        _selected = -1;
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
