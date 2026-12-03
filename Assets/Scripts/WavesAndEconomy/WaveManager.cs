using System;
using System.Collections;
using UnityEngine;

// Sits at the start of the path and spawns the waves.
// Every wave has a few more enemies than the one before. When a wave has finished spawning,
// a countdown starts and the next wave begins automatically.
public class WaveManager : MonoBehaviour
{
    [SerializeField] EnemyPath path;

    [Tooltip("Wave 1 uses the first type, wave 2 the second, and so on. After the last one it starts over.")]
    [SerializeField] Enemy[] enemyTypes;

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

    [Header("Boss")]
    [SerializeField] Enemy bossEnemy;
    [Tooltip("A boss comes at the end of every Nth wave (5 = waves 5, 10, 15...). 0 turns bosses off.")]
    [SerializeField] int bossEveryNthWave = 5;
    [SerializeField] float delayBeforeBoss = 2f;

    float countdown;
    bool spawning;

    // Wave number (starting at 1). The HUD listens to this instead of checking CurrentWave every frame.
    public event Action<int> WaveStarted;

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

        int enemyCount = enemiesInFirstWave + (CurrentWave - 1) * extraEnemiesPerWave;
        Enemy enemyType = enemyTypes[(CurrentWave - 1) % enemyTypes.Length];
        float healthMultiplier = 1f + healthGrowthPerWave * (CurrentWave - 1);
        bool boss = IsBossWave(CurrentWave);
        Debug.Log("Wave " + CurrentWave + ": " + enemyCount + " x " + enemyType.name + (boss ? " + boss" : ""));

        WaveStarted?.Invoke(CurrentWave);

        for (int i = 0; i < enemyCount; i++)
        {
            SpawnEnemy(enemyType, healthMultiplier);
            yield return new WaitForSeconds(timeBetweenSpawns);
        }

        if (boss)
        {
            yield return new WaitForSeconds(delayBeforeBoss);
            SpawnEnemy(bossEnemy, healthMultiplier);
        }

        countdown = timeBetweenWaves;
        spawning = false;
    }

    void SpawnEnemy(Enemy prefab, float healthMultiplier)
    {
        Enemy enemy = Instantiate(prefab, transform.position, transform.rotation);
        enemy.ScaleHealth(healthMultiplier);
        enemy.SetPath(path);
    }
}
