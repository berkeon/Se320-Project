using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// One rule for mixed waves: from wave "fromWave" on, "share" of that wave's enemies are of the type
// at "enemyTypeIndex" in WaveManager.enemyTypes. The rest of the wave keeps the normal type.
// It uses an index instead of an Enemy reference so the existing scene keeps working without a rebuild.
[Serializable]
public class WaveMix
{
    [Tooltip("First wave where this type is mixed in.")]
    public int fromWave = 4;
    [Tooltip("Position in the Enemy Types list (0 = first type).")]
    public int enemyTypeIndex = 1;
    [Tooltip("Part of the wave that is this type (0.4 = 40%).")]
    [Range(0f, 1f)] public float share = 0.4f;
}

// Sits at the start of the path and spawns the waves.
// Every wave has a few more enemies than the one before. When a wave has finished spawning,
// a countdown starts and the next wave begins automatically.
public class WaveManager : MonoBehaviour
{
    [SerializeField] EnemyPath path;

    [Tooltip("All enemy types. The first 'Base Type Count' of them take turns as the main type of a wave, the others only come in through Mixed Waves.")]
    [SerializeField] Enemy[] enemyTypes;
    [Tooltip("Wave 1 uses the first type, wave 2 the second, and so on, then it starts over. 0 = use all types.")]
    [SerializeField] int baseTypeCount = 3;

    [Header("Waves")]
    [SerializeField] int enemiesInFirstWave = 8;
    [SerializeField] int extraEnemiesPerWave = 1;
    [SerializeField] float timeBetweenSpawns = 0.9f;
    [SerializeField] float timeBeforeFirstWave = 8f;
    [SerializeField] float timeBetweenWaves = 10f;

    // Waves now grow by 1 enemy instead of 2, so without this from wave 5 on they were smaller than
    // before the balance pass. +5% health per wave keeps the later waves about as hard as they were.
    [Tooltip("Enemy health grows by this much every wave (0.05 = +5% per wave). 0 = off. Raise it if later waves feel too easy.")]
    [SerializeField] float healthGrowthPerWave = 0.05f;

    // The default list gives: wave 4+ has some fast enemies, wave 6+ armored ones, wave 7+ tanks and wave 8+
    // splitters. Edit it in the Inspector. The index is the position in Enemy Types.
    [Header("Mixed waves")]
    [Tooltip("Without these a wave is only one type. Each rule mixes another type into later waves.")]
    [SerializeField] List<WaveMix> mixedWaves = new List<WaveMix>
    {
        new WaveMix { fromWave = 4, enemyTypeIndex = 1, share = 0.3f },
        new WaveMix { fromWave = 6, enemyTypeIndex = 3, share = 0.2f },
        new WaveMix { fromWave = 7, enemyTypeIndex = 2, share = 0.2f },
        new WaveMix { fromWave = 8, enemyTypeIndex = 4, share = 0.2f },
    };

    // The bonus grows a little every wave so it keeps up with the more expensive towers.
    [Header("Wave clear bonus")]
    [SerializeField] int clearBonusBase = 20;
    [SerializeField] int clearBonusPerWave = 5;
    [Tooltip("Extra bonus when the cleared wave had a boss.")]
    [SerializeField] int bossClearBonus = 50;

    [Header("Boss")]
    [SerializeField] Enemy bossEnemy;
    [Tooltip("A boss comes at the end of every Nth wave (5 = waves 5, 10, 15...). 0 turns bosses off.")]
    [SerializeField] int bossEveryNthWave = 5;
    [SerializeField] float delayBeforeBoss = 2f;

    float countdown;
    bool spawning;

    // How many enemies of a wave are still alive, and whether the wave has finished spawning.
    class WaveProgress
    {
        public int alive;
        public bool allSpawned;
    }

    readonly Dictionary<int, WaveProgress> progress = new Dictionary<int, WaveProgress>();
    readonly Dictionary<Enemy, int> waveOfEnemy = new Dictionary<Enemy, int>();

    // Wave number (starting at 1). The HUD listens to this instead of checking CurrentWave every frame.
    public event Action<int> WaveStarted;

    // Wave number and bonus money, fired when every enemy of that wave is gone (killed or reached the base).
    // It is static like Enemy.Died, so MoneyManager (and later the UI) can listen without a scene reference.
    public static event Action<int, int> WaveCleared;

    public int CurrentWave { get; private set; }
    public float Countdown => countdown;

    public bool IsBossWave(int wave)
    {
        return bossEnemy != null && bossEveryNthWave > 0 && wave % bossEveryNthWave == 0;
    }

    void Start()
    {
        countdown = timeBeforeFirstWave;
    }

    void OnEnable()
    {
        Enemy.Died += OnEnemyGone;
        Enemy.ReachedBase += OnEnemyGone;
        Enemy.ChildSpawned += OnChildSpawned;
    }

    void OnDisable()
    {
        Enemy.Died -= OnEnemyGone;
        Enemy.ReachedBase -= OnEnemyGone;
        Enemy.ChildSpawned -= OnChildSpawned;
    }

    void Update()
    {
        if (spawning || enemyTypes == null || enemyTypes.Length == 0) return;

        countdown -= Time.deltaTime;
        if (countdown <= 0f)
            StartCoroutine(SpawnWave());
    }

    IEnumerator SpawnWave()
    {
        spawning = true;
        CurrentWave++;
        int wave = CurrentWave;
        progress[wave] = new WaveProgress();

        List<Enemy> enemies = BuildWave(wave);
        float healthMultiplier = 1f + healthGrowthPerWave * (wave - 1);
        bool boss = IsBossWave(wave);
        Debug.Log("Wave " + wave + ": " + enemies.Count + " enemies" + (boss ? " + boss" : ""));

        WaveStarted?.Invoke(wave);

        foreach (Enemy prefab in enemies)
        {
            SpawnEnemy(prefab, healthMultiplier, wave);
            yield return new WaitForSeconds(timeBetweenSpawns);
        }

        if (boss)
        {
            yield return new WaitForSeconds(delayBeforeBoss);
            SpawnEnemy(bossEnemy, healthMultiplier, wave);
        }

        progress[wave].allSpawned = true;
        TryFinishWave(wave);   // in case every enemy was already killed while we were still spawning

        countdown = timeBetweenWaves;
        spawning = false;
    }

    // Makes the list of enemy prefabs for one wave (without the boss): the normal type for this wave,
    // with part of it replaced by the types from the mixed wave rules, then shuffled.
    List<Enemy> BuildWave(int wave)
    {
        int enemyCount = enemiesInFirstWave + (wave - 1) * extraEnemiesPerWave;
        int cycle = baseTypeCount > 0 ? Mathf.Min(baseTypeCount, enemyTypes.Length) : enemyTypes.Length;
        Enemy normalType = enemyTypes[(wave - 1) % cycle];

        var list = new List<Enemy>();
        if (mixedWaves != null)
        {
            foreach (WaveMix mix in mixedWaves)
            {
                if (mix == null || wave < mix.fromWave) continue;
                if (mix.enemyTypeIndex < 0 || mix.enemyTypeIndex >= enemyTypes.Length)
                {
                    Debug.LogWarning("WaveManager: mixed wave rule uses enemy type index " + mix.enemyTypeIndex + " but there are only " + enemyTypes.Length + " types.");
                    continue;
                }

                // Never take more enemies than the wave has left.
                int amount = Mathf.Min(Mathf.RoundToInt(enemyCount * mix.share), enemyCount - list.Count);
                for (int i = 0; i < amount; i++)
                    list.Add(enemyTypes[mix.enemyTypeIndex]);
            }
        }

        while (list.Count < enemyCount)
            list.Add(normalType);

        // Fisher-Yates shuffle, so the types arrive mixed and not in blocks.
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    void SpawnEnemy(Enemy prefab, float healthMultiplier, int wave)
    {
        Enemy enemy = Instantiate(prefab, transform.position, transform.rotation);
        enemy.ScaleHealth(healthMultiplier);
        enemy.SetPath(path);

        waveOfEnemy[enemy] = wave;
        progress[wave].alive++;
    }

    // A child (from a SplitterEnemy) belongs to the wave of its parent.
    void OnChildSpawned(Enemy parent, Enemy child)
    {
        if (!waveOfEnemy.TryGetValue(parent, out int wave)) return;
        if (!progress.TryGetValue(wave, out WaveProgress p)) return;

        waveOfEnemy[child] = wave;
        p.alive++;
    }

    // Called for every enemy that dies or reaches the base. Enemies that this manager did not spawn are ignored.
    void OnEnemyGone(Enemy enemy)
    {
        if (!waveOfEnemy.TryGetValue(enemy, out int wave)) return;
        waveOfEnemy.Remove(enemy);

        if (progress.TryGetValue(wave, out WaveProgress p))
        {
            p.alive--;
            TryFinishWave(wave);
        }
    }

    // A wave is cleared when it has finished spawning and nothing of it is alive.
    // The progress entry is removed first, so the bonus can only be given once.
    void TryFinishWave(int wave)
    {
        if (!progress.TryGetValue(wave, out WaveProgress p)) return;
        if (!p.allSpawned || p.alive > 0) return;

        progress.Remove(wave);

        int bonus = clearBonusBase + clearBonusPerWave * (wave - 1);
        if (IsBossWave(wave)) bonus += bossClearBonus;
        Debug.Log("Wave " + wave + " cleared, bonus " + bonus);
        WaveCleared?.Invoke(wave, bonus);
    }
}
