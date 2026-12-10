using System.Collections.Generic;
using UnityEngine;

public class BuffController : MonoBehaviour
{
    public static BuffController Instance { get; private set; }

    private class BuffInstance
    {
        public string buffId;
        public StatType statType;
        public float amount;
        public float endTime;
    }

    private readonly List<BuffInstance> _buffs = new List<BuffInstance>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Update()
    {
        Stat stat = Stat.Instance;
        if (stat == null) return;

        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            if (Time.time < _buffs[i].endTime) continue;

            stat.DoEffect(_buffs[i].statType, -_buffs[i].amount, 0f);
            _buffs.RemoveAt(i);
        }
    }

    public void AddBuff(string buffId, StatType statType, float amount, float duration, int maxStacks = 0, bool refreshDuration = false)
    {
        Stat stat = Stat.Instance;
        if (stat == null) return;

        float newEndTime = float.IsPositiveInfinity(duration) ? float.PositiveInfinity : Time.time + duration;

        if (maxStacks > 0)
        {
            int currentCount = 0;
            int oldestIndex = -1;
            float oldestEndTime = float.MaxValue;

            for (int i = 0; i < _buffs.Count; i++)
            {
                if (_buffs[i].buffId != buffId || _buffs[i].statType != statType) continue;

                currentCount++;
                if (refreshDuration) _buffs[i].endTime = newEndTime;
                if (_buffs[i].endTime < oldestEndTime)
                {
                    oldestEndTime = _buffs[i].endTime;
                    oldestIndex = i;
                }
            }

            if (currentCount >= maxStacks)
            {
                if (refreshDuration && oldestIndex >= 0) _buffs[oldestIndex].endTime = newEndTime;
                return;
            }
        }
        else if (refreshDuration)
        {
            for (int i = 0; i < _buffs.Count; i++)
            {
                if (_buffs[i].buffId == buffId && _buffs[i].statType == statType)
                {
                    _buffs[i].endTime = newEndTime;
                }
            }
        }

        _buffs.Add(new BuffInstance
        {
            buffId = buffId,
            statType = statType,
            amount = amount,
            endTime = newEndTime
        });
        stat.DoEffect(statType, amount, 0f);
    }

    public void RemoveBuffsById(string buffId)
    {
        Stat stat = Stat.Instance;
        for (int i = _buffs.Count - 1; i >= 0; i--)
        {
            if (_buffs[i].buffId != buffId) continue;

            if (stat != null) stat.DoEffect(_buffs[i].statType, -_buffs[i].amount, 0f);
            _buffs.RemoveAt(i);
        }
    }
}
