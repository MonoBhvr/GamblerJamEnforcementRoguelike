using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;

public class Chest : Interaction
{
    [Description("== 순서대로 common, rare, epic, legandary. 남는 수치는 골드 ==")]
    public int[] itemChances;

    public int goldMin;
    public int goldMax;
    
    public bool needMoney = false;
    public int price;

    private Stat _stat => Stat.Instance;
    private GameManager _gameManager => GameManager.Instance != null ? GameManager.Instance : FindObjectOfType<GameManager>();

    private bool _opened;

    private Animator _anim;

    [Range(0f, 1f)] public float dropNormalizedTime = 0.6f;
    public float fallbackDropDelay = 0.5f;
    public float dropAdvance = 0.2f;

    private static DroppedItem _dropPrefab;

    protected override bool CanInteract => !_opened;

    protected override string PromptText => needMoney ? base.PromptText + "\n" + price : base.PromptText;

    protected override void Interact()
    {
        if (Open())
            _opened = true;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        _anim =  GetComponent<Animator>();
        if (_anim != null)
            _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        GameManager gm = _gameManager;
        if (gm == null)
            return;
        float range = gm.chestPriceRangePercent / 100f;
        int maxPrice = Mathf.RoundToInt(gm.chestPrice * (1f + range));
        int minPrice = Mathf.RoundToInt(gm.chestPrice * (1f - range));

        price = Random.Range(minPrice, maxPrice + 1);
    }
    
    public bool Open()
    {
        if (_stat == null)
            return false;
        if (_anim == null)
            _anim = GetComponent<Animator>();
        if (needMoney)
        {
            if (_stat.gold < price)
                return false;
            _stat.gold -= price;
        }
        if (_anim != null)
            _anim.SetTrigger("Open");

        ItemSO picked = null;
        int roll = Random.Range(0, 100);
        int count = Mathf.Min(4, itemChances.Length);
        for (int i = 0 ; i < count ; i++)
        {
            roll -= itemChances[i];
            if (roll < 0)
            {
                picked = PickItem((Rarity)i);
                break;
            }
        }

        StartCoroutine(RewardRoutine(picked));
        return true;
    }

    IEnumerator RewardRoutine(ItemSO picked)
    {
        yield return null;

        float delay = fallbackDropDelay;
        if (_anim != null)
        {
            AnimatorStateInfo info = _anim.IsInTransition(0) ? _anim.GetNextAnimatorStateInfo(0) : _anim.GetCurrentAnimatorStateInfo(0);
            float speed = Mathf.Max(Mathf.Abs(info.speed * _anim.speed), 0.0001f);
            if (info.length > 0f && !float.IsInfinity(info.length))
                delay = info.length * dropNormalizedTime / speed;
        }

        delay -= dropAdvance;

        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        if (picked != null && SpawnDrop(picked))
            yield break;

        int before = _stat.gold;
        _stat.AddGold(Random.Range(goldMin, goldMax + 1));
        CoinBurst.Spawn(_stat.gold - before, transform.position + Vector3.up * 0.8f);
    }

    ItemSO PickItem(Rarity rarity)
    {
        ItemList iL = GameManager.Instance.itemList;
        List<ItemSO> currentRarity = new List<ItemSO>();

        foreach (ItemSO i in iL.itemList)
        {
            if (i.rarity == rarity)
                currentRarity.Add(i);
        }

        if (currentRarity.Count == 0)
            return null;

        return currentRarity[Random.Range(0, currentRarity.Count)];
    }

    bool SpawnDrop(ItemSO picked)
    {
        if (_dropPrefab == null)
            _dropPrefab = Resources.Load<DroppedItem>("DroppedItem");
        if (_dropPrefab == null)
            return false;

        DroppedItem.Spawn(_dropPrefab, picked, transform.position + Vector3.up * 0.8f);
        return true;
    }
}
