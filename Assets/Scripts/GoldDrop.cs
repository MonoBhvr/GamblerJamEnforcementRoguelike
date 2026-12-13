using UnityEngine;

public enum EnemyGoldGrade
{
    Normal,
    Rare,
    Elite
}

public static class GoldDrop
{
    private static readonly int[] Amounts = { 3, 5, 7, 10, 15 };

    private static readonly float[][] Weights =
    {
        new[] { 50f, 30f, 12f, 6f, 2f },
        new[] { 32.79f, 29.51f, 17.70f, 13.28f, 6.64f },
        new[] { 21.01f, 25.21f, 20.17f, 20.17f, 13.45f }
    };

    public static int Roll(EnemyBase enemy)
    {
        float luck = Stat.Instance != null ? Stat.Instance.GetEffectiveStat(StatType.Luck) : 0f;
        float t = Mathf.Clamp01(luck) * 2f;
        int low = Mathf.Min((int)t, 1);
        float blend = t - low;

        float total = 0f;
        float[] weights = new float[Amounts.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = Mathf.Lerp(Weights[low][i], Weights[low + 1][i], blend);
            total += weights[i];
        }

        float roll = Random.value * total;
        int amount = Amounts[Amounts.Length - 1];
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= weights[i];
            if (roll < 0f)
            {
                amount = Amounts[i];
                break;
            }
        }

        return amount * Multiplier(enemy);
    }

    private static int Multiplier(EnemyBase enemy)
    {
        if (enemy.isBoss) return 30;
        switch (enemy.goldGrade)
        {
            case EnemyGoldGrade.Rare: return 5;
            case EnemyGoldGrade.Elite: return 10;
            default: return 1;
        }
    }
}
