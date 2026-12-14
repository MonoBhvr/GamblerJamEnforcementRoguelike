using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class EnemyContentBuilder
{
    private const string EssentialsPath = "Assets/Prefabs/Essentials.prefab";
    private const string AtlasFolder = "Assets/Sprites/EnemyAtlas";
    private const string EnemyPrefabFolder = "Assets/Prefabs/Enemy";
    private const string BossPrefabFolder = "Assets/Prefabs/Bosses";
    private const string ProjectilePrefabPath = EnemyPrefabFolder + "/EnemyProjectile.prefab";
    private const string ProjectileMaterialPath = EnemyPrefabFolder + "/EnemyProjectile.mat";
    private const int BaseSheetCount = 6;
    private const int BaseClipCount = 10;
    private const float ClipFps = 10f;
    private const float LegacyPixelScale = 1.2f / 128f;
    private const float EnemyPixelScale = 0.0125f;
    private const float BossPixelScale = 0.02f;

    private struct Stat
    {
        public string key;
        public string name;
        public float hp;
        public float speed;
        public EnemyAttackKind attack;
        public float damage;
        public float range;
        public float cooldown;
        public float windup;
        public int count;
        public float spread;
        public float projectileSpeed;
    }

    private static Stat M(string key, string name, float hp, float speed, float damage, float range, float cooldown,
        float windup) => new Stat
    {
        key = key, name = name, hp = hp, speed = speed, attack = EnemyAttackKind.Melee, damage = damage,
        range = range, cooldown = cooldown, windup = windup
    };

    private static Stat R(string key, string name, float hp, float speed, float damage, float range, float cooldown,
        int count, float spread, float projectileSpeed) => new Stat
    {
        key = key, name = name, hp = hp, speed = speed, attack = EnemyAttackKind.Ranged, damage = damage,
        range = range, cooldown = cooldown, count = count, spread = spread, projectileSpeed = projectileSpeed
    };

    private static readonly Stat[] Stats =
    {
        M("user1", "Gnasher", 10f, 1.25f, 40f, 0.8f, 1.4f, 0.4f),
        R("user2", "Spitter", 8f, 1.1f, 30f, 7f, 2.2f, 1, 0f, 7f),
        M("skeleton1", "Skeleton", 14f, 1.3f, 45f, 0.9f, 1.4f, 0.4f),
        M("skeleton2", "Skeleton Brute", 18f, 1.4f, 55f, 1f, 1.2f, 0.35f),
        M("spider1", "Crypt Spider", 6f, 2.4f, 25f, 0.7f, 1f, 0.25f),
        R("spider2", "Web Spitter", 8f, 1.8f, 30f, 6f, 2f, 3, 30f, 8f),
        M("undead", "Undead", 20f, 1f, 60f, 0.9f, 1.6f, 0.5f),
        M("bat1", "Bat", 5f, 2.6f, 20f, 0.7f, 0.9f, 0.2f),
        R("bat2", "Screech Bat", 6f, 2.2f, 22f, 5f, 1.8f, 2, 20f, 9f),
        M("mutantrat", "Mutant Rat", 10f, 2f, 30f, 0.8f, 1f, 0.3f),
        R("viper", "Viper", 9f, 1.5f, 35f, 6f, 2.2f, 1, 0f, 10f),
        M("depths1", "Depths Brute", 30f, 1f, 70f, 1.2f, 1.8f, 0.6f),
        M("depths1v", "Depths Raider", 26f, 1.2f, 60f, 1.1f, 1.5f, 0.5f),
        M("depths2", "Depths Goblin", 12f, 2.2f, 35f, 0.8f, 1f, 0.3f),
        R("potcreature", "Pot Creature", 24f, 0.9f, 45f, 7f, 2.6f, 5, 60f, 6f),
        M("grass1", "Marauder", 28f, 1.1f, 65f, 1.2f, 1.7f, 0.55f),
        R("grass1v", "Marauder Archer", 14f, 1.3f, 40f, 8f, 2f, 1, 0f, 9f),
        R("imp", "Imp", 10f, 1.8f, 35f, 7f, 1.8f, 3, 40f, 8f),
        R("elemental", "Elemental", 40f, 0.9f, 50f, 8f, 3f, 8, 360f, 5f),
        M("crab", "Claw Crab", 22f, 1.2f, 50f, 1f, 1.5f, 0.45f),
        R("female", "Huntress", 12f, 1.6f, 35f, 7f, 1.6f, 1, 0f, 11f),
        M("silly", "Luck Critter", 8f, 2.2f, 20f, 0.7f, 1f, 0.25f)
    };

    private struct BossDef
    {
        public string key;
        public string name;
        public float hp;
        public float damage;
        public float chase;
        public float interval;
        public string minion;
        public BossPatternStep[] patterns;
    }

    private static BossPatternStep Slam(float radius, float damage, float telegraph, int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Slam, radius = radius, damage = damage, telegraph = telegraph, minPhase = phase, weight = weight };

    private static BossPatternStep Charge(float distance, float speed, float radius, float damage, float telegraph,
        int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Charge, distance = distance, speed = speed, radius = radius, damage = damage, telegraph = telegraph, minPhase = phase, weight = weight };

    private static BossPatternStep Leap(float distance, float speed, float radius, float damage, float telegraph,
        int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Leap, distance = distance, speed = speed, radius = radius, damage = damage, telegraph = telegraph, minPhase = phase, weight = weight };

    private static BossPatternStep Volley(int count, float spread, float speed, float damage, int repeats,
        float telegraph, int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Volley, count = count, spread = spread, speed = speed, damage = damage, repeats = repeats, telegraph = telegraph, distance = 16f, interval = 0.35f, minPhase = phase, weight = weight };

    private static BossPatternStep Ring(int count, float speed, float damage, int repeats, float telegraph,
        int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Ring, count = count, spread = 360f, speed = speed, damage = damage, repeats = repeats, telegraph = telegraph, distance = 16f, interval = 0.5f, minPhase = phase, weight = weight };

    private static BossPatternStep Spiral(int count, float step, float speed, float damage, int repeats,
        float telegraph, int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Spiral, count = count, spread = step, speed = speed, damage = damage, repeats = repeats, telegraph = telegraph, distance = 16f, interval = 0.22f, minPhase = phase, weight = weight };

    private static BossPatternStep Summon(int count, float radius, float telegraph, int phase = 0, float weight = 1f) =>
        new BossPatternStep { type = BossPatternType.Summon, count = count, radius = radius, telegraph = telegraph, minPhase = phase, weight = weight };

    private static readonly BossDef[] Bosses =
    {
        new BossDef { key = "depthsboss", name = "Depths Warlord", hp = 5000f, damage = 100f, chase = 2.2f, interval = 1.4f, minion = "depths2",
            patterns = new[] { Slam(3.2f, 1.2f, 0.9f), Charge(9f, 14f, 1.4f, 1.4f, 0.8f), Volley(5, 50f, 9f, 0.6f, 2, 0.6f), Ring(12, 7f, 0.5f, 2, 0.7f, 1), Summon(3, 2.5f, 0.9f, 1, 0.7f) } },
        new BossDef { key = "moose1", name = "Moose Alpha", hp = 3000f, damage = 80f, chase = 2.4f, interval = 1.6f, minion = "spider1",
            patterns = new[] { Charge(8f, 13f, 1.3f, 1.2f, 0.8f), Slam(2.8f, 1f, 0.8f), Volley(3, 40f, 9f, 0.5f, 2, 0.6f, 1) } },
        new BossDef { key = "moose2", name = "Moose Leaper", hp = 3200f, damage = 85f, chase = 2.2f, interval = 1.5f, minion = "bat1",
            patterns = new[] { Leap(8f, 12f, 3f, 1.3f, 0.7f), Slam(3f, 1f, 0.8f), Ring(10, 6f, 0.5f, 2, 0.7f, 1) } },
        new BossDef { key = "moose3", name = "Moose Spiral", hp = 3400f, damage = 85f, chase = 2.1f, interval = 1.5f, minion = "spider1",
            patterns = new[] { Spiral(4, 18f, 7f, 0.45f, 8, 0.7f), Charge(8f, 13f, 1.3f, 1.2f, 0.8f), Summon(3, 2.5f, 0.9f, 1, 0.8f) } },
        new BossDef { key = "moose4", name = "Moose Marksman", hp = 3600f, damage = 90f, chase = 2.3f, interval = 1.4f, minion = "skeleton1",
            patterns = new[] { Volley(5, 60f, 10f, 0.5f, 3, 0.6f), Leap(9f, 13f, 3f, 1.3f, 0.7f), Slam(3f, 1.1f, 0.8f, 1) } },
        new BossDef { key = "moose5", name = "Moose Warden", hp = 3800f, damage = 90f, chase = 2.2f, interval = 1.4f, minion = "bat1",
            patterns = new[] { Ring(14, 6.5f, 0.5f, 2, 0.7f), Charge(10f, 15f, 1.4f, 1.3f, 0.8f), Summon(4, 2.8f, 0.9f, 1, 0.8f) } },
        new BossDef { key = "moose6", name = "Moose King", hp = 4800f, damage = 100f, chase = 2.5f, interval = 1.2f, minion = "undead",
            patterns = new[] { Charge(10f, 15f, 1.4f, 1.4f, 0.7f), Leap(9f, 13f, 3.2f, 1.4f, 0.7f), Slam(3.4f, 1.2f, 0.8f), Spiral(5, 14f, 7.5f, 0.45f, 8, 0.7f, 1), Summon(4, 2.8f, 0.9f, 1, 0.8f) } },
        new BossDef { key = "golem1", name = "Stone Golem", hp = 4200f, damage = 110f, chase = 1.5f, interval = 1.8f, minion = "crab",
            patterns = new[] { Slam(4.2f, 1.4f, 1.1f), Leap(7f, 10f, 3.6f, 1.5f, 0.9f), Ring(16, 5f, 0.5f, 2, 0.9f, 1) } },
        new BossDef { key = "golem2", name = "Moss Golem", hp = 4400f, damage = 110f, chase = 1.5f, interval = 1.8f, minion = "crab",
            patterns = new[] { Slam(4f, 1.4f, 1.1f), Spiral(6, 12f, 6f, 0.45f, 10, 0.9f), Summon(3, 3f, 1f, 1, 0.8f) } },
        new BossDef { key = "rocky", name = "Rocky Brute", hp = 2800f, damage = 90f, chase = 2.6f, interval = 1.3f, minion = "imp",
            patterns = new[] { Charge(9f, 16f, 1.3f, 1.3f, 0.6f), Slam(2.6f, 1f, 0.7f), Volley(7, 90f, 9f, 0.45f, 2, 0.6f, 1) } },
        new BossDef { key = "worm1", name = "Crypt Worm", hp = 3000f, damage = 80f, chase = 1.2f, interval = 1.5f, minion = "spider2",
            patterns = new[] { Ring(12, 6f, 0.5f, 3, 0.7f), Spiral(3, 22f, 7f, 0.45f, 9, 0.7f), Volley(5, 45f, 9f, 0.5f, 2, 0.6f), Summon(3, 2.4f, 0.9f, 1, 0.8f) } },
        new BossDef { key = "worm2", name = "Venom Worm", hp = 3200f, damage = 85f, chase = 1.3f, interval = 1.4f, minion = "spider2",
            patterns = new[] { Slam(2.8f, 1f, 0.8f), Charge(7f, 12f, 1.2f, 1.2f, 0.8f), Ring(10, 7f, 0.5f, 2, 0.7f), Summon(4, 2.6f, 0.9f, 1, 0.8f) } }
    };

    private const string AutoBuildKey = "EnemyContentBuilder.AutoBuild";

    [InitializeOnLoadMethod]
    private static void AutoBuild()
    {
        if (SessionState.GetBool(AutoBuildKey, false)) return;
        SessionState.SetBool(AutoBuildKey, true);
        EditorApplication.delayCall += () =>
        {
            if (!NeedsBuild()) return;
            try
            {
                Build();
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("EnemyContentBuilder auto build failed, run Enemy/Build Enemy Content manually: " + exception.Message);
            }
        };
    }

    private static bool NeedsBuild()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EssentialsPath);
        if (prefab == null || AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasFolder + "/EnemyAtlas0.png") == null) return false;
        var controller = prefab.GetComponentInChildren<GameSimulationController>(true);
        return controller != null && (controller.enemyArchetypes == null || controller.enemyArchetypes.Length == 0);
    }

    [MenuItem("Enemy/Build Enemy Content")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        EnsureFolder(EnemyPrefabFolder);
        EnsureFolder(BossPrefabFolder);

        Texture2D[] atlases = LoadAtlases();
        GameObject projectile = BuildProjectilePrefab();
        var clipByKey = new Dictionary<string, ushort>();
        var scaleByKey = new Dictionary<string, float>();
        SpriteClip[] clips = BuildClips(clipByKey, scaleByKey);
        var archetypeByKey = new Dictionary<string, int>();
        EnemyArchetypeData[] archetypes = BuildArchetypes(clipByKey, scaleByKey, archetypeByKey);

        ConfigureEssentials(atlases, clips, archetypes, projectile);
        foreach (BossDef boss in Bosses)
            BuildBossPrefab(boss, clipByKey, scaleByKey, archetypeByKey, projectile);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"EnemyContentBuilder: {archetypes.Length} archetypes, {Bosses.Length} bosses, {clips.Length} clips.");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    private static Texture2D[] LoadAtlases()
    {
        var result = new Texture2D[EnemyAtlasLayout.SheetCount];
        for (int i = 0; i < result.Length; i++)
        {
            string path = $"{AtlasFolder}/EnemyAtlas{i}.png";
            result[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (result[i] == null) throw new System.Exception("Missing atlas texture " + path);
        }
        return result;
    }

    private static GameObject BuildProjectilePrefab()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(ProjectileMaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            material = new Material(shader) { name = "EnemyProjectile" };
            AssetDatabase.CreateAsset(material, ProjectileMaterialPath);
        }
        material.color = new Color(1f, 0.28f, 0.12f, 1f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
        EditorUtility.SetDirty(material);

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "EnemyProjectile";
        go.transform.localScale = Vector3.one * 0.35f;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        go.AddComponent<CombatProjectile>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, ProjectilePrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static SpriteClip[] BuildClips(Dictionary<string, ushort> clipByKey, Dictionary<string, float> scaleByKey)
    {
        var clips = new SpriteClip[EnemyAtlasLayout.Entries.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            EnemyAtlasLayout.Entry e = EnemyAtlasLayout.Entries[i];
            clips[i] = new SpriteClip
            {
                textureSlice = BaseSheetCount + e.sheet,
                frameCount = e.frames,
                fps = ClipFps,
                flags = SpriteClipFlags.Loop | SpriteClipFlags.FlipByFacing,
                cellUVSize = new Vector2(e.cw, e.ch),
                baseUVOffset = new Vector2(e.u, e.v),
                colsPerRow = e.cols,
                dirRowStride = 0
            };
            clipByKey[e.key] = (ushort)(BaseClipCount + i);
            float pixel = e.key.StartsWith("user") ? LegacyPixelScale : e.boss ? BossPixelScale : EnemyPixelScale;
            scaleByKey[e.key] = (e.cell + 2) * pixel;
        }
        return clips;
    }

    private static EnemyArchetypeData[] BuildArchetypes(Dictionary<string, ushort> clipByKey,
        Dictionary<string, float> scaleByKey, Dictionary<string, int> archetypeByKey)
    {
        var list = new EnemyArchetypeData[Stats.Length];
        for (int i = 0; i < Stats.Length; i++)
        {
            Stat s = Stats[i];
            float scale = scaleByKey[s.key];
            archetypeByKey[s.key] = i;
            list[i] = new EnemyArchetypeData
            {
                name = s.name,
                clipIndex = clipByKey[s.key],
                scale = scale,
                radius = Mathf.Max(0.28f, scale * 0.55f),
                hp = s.hp,
                moveSpeed = s.speed,
                attack = s.attack,
                damage = s.damage,
                range = s.range,
                cooldown = s.cooldown,
                windup = s.windup,
                projectileCount = s.count,
                spread = s.spread,
                projectileSpeed = s.projectileSpeed
            };
        }
        return list;
    }

    private static void ConfigureEssentials(Texture2D[] atlases, SpriteClip[] clips, EnemyArchetypeData[] archetypes,
        GameObject projectile)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(EssentialsPath);
        try
        {
            var controller = root.GetComponentInChildren<GameSimulationController>(true);
            if (controller == null) throw new System.Exception("GameSimulationController not found in Essentials.");

            var sheets = new List<Texture2D>(controller.spriteSheets);
            if (sheets.Count > BaseSheetCount) sheets.RemoveRange(BaseSheetCount, sheets.Count - BaseSheetCount);
            sheets.AddRange(atlases);
            controller.spriteSheets = sheets.ToArray();

            var all = new List<SpriteClip>(controller.spriteClips);
            if (all.Count > BaseClipCount) all.RemoveRange(BaseClipCount, all.Count - BaseClipCount);
            all.AddRange(clips);
            controller.spriteClips = all.ToArray();

            controller.enemyArchetypes = archetypes;
            controller.enemyProjectilePrefab = projectile;
            PrefabUtility.SaveAsPrefabAsset(root, EssentialsPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildBossPrefab(BossDef def, Dictionary<string, ushort> clipByKey,
        Dictionary<string, float> scaleByKey, Dictionary<string, int> archetypeByKey, GameObject projectile)
    {
        var go = new GameObject("Boss_" + def.name.Replace(" ", ""));
        var actor = go.AddComponent<IndirectSpriteActor>();
        actor.clipIndex = clipByKey[def.key];
        actor.scale = scaleByKey[def.key];
        actor.animSpeed = 1f;

        var boss = go.AddComponent<SpriteBoss>();
        boss.maxHp = def.hp;
        boss.hp = def.hp;
        boss.goldGrade = EnemyGoldGrade.Elite;
        boss.attackDamage = def.damage;
        boss.patternInterval = def.interval;
        boss.chaseSpeed = def.chase;
        boss.keepDistance = Mathf.Max(1.2f, scaleByKey[def.key] * 0.45f);
        boss.projectilePrefab = projectile;
        boss.minionArchetype = archetypeByKey[def.minion];
        boss.patterns = def.patterns;

        PrefabUtility.SaveAsPrefabAsset(go, $"{BossPrefabFolder}/{go.name}.prefab");
        Object.DestroyImmediate(go);
    }
}
