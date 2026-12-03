using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace NeonSurvivor
{
    /// <summary>
    /// Spawns pooled geometric enemies outside the camera view and tracks active instances for fast targeting.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        public static EnemySpawner Instance { get; private set; }

        [SerializeField] private float initialSpawnInterval = 1.05f;
        [SerializeField] private float minSpawnInterval = 0.24f;
        [SerializeField] private int maxActiveEnemies = 65;

        private readonly List<Enemy> _activeEnemies = new List<Enemy>();
        private ObjectPool<Enemy> _pool;
        private Transform _player;
        private float _spawnTimer;

        private void Awake()
        {
            Instance = this;
            _pool = new ObjectPool<Enemy>(
                createFunc: CreateEnemy,
                actionOnGet: e => e.gameObject.SetActive(true),
                actionOnRelease: e =>
                {
                    _activeEnemies.Remove(e);
                    e.gameObject.SetActive(false);
                },
                actionOnDestroy: e => Destroy(e.gameObject),
                collectionCheck: false,
                defaultCapacity: 24,
                maxSize: 100
            );
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindPlayer(Transform player)
        {
            _player = player;
        }

        private Enemy CreateEnemy()
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(transform, false);
            return go.AddComponent<Enemy>();
        }

        private void Update()
        {
            if (_player == null || GameLoop.Instance == null)
                return;
            if (GameLoop.Instance.State != RunState.Running)
                return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f && _activeEnemies.Count < maxActiveEnemies)
            {
                float progress = Mathf.Clamp01(GameLoop.Instance.ElapsedSeconds / GameLoop.Instance.SurviveTargetSeconds);
                float interval = Mathf.Lerp(initialSpawnInterval, minSpawnInterval, progress);
                _spawnTimer = interval;

                int batch = progress > 0.55f ? 2 : 1;
                for (int i = 0; i < batch && _activeEnemies.Count < maxActiveEnemies; i++)
                {
                    SpawnOne(progress);
                }
            }
        }

        private void SpawnOne(float progress)
        {
            Vector2 half = GameLoop.Instance.ArenaHalfSize - Vector2.one;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(10.5f, 13.5f);
            Vector2 rawPos = (Vector2)_player.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            rawPos.x = Mathf.Clamp(rawPos.x, -half.x, half.x);
            rawPos.y = Mathf.Clamp(rawPos.y, -half.y, half.y);

            // Ensure never spawning directly on top of the player near corners
            if ((rawPos - (Vector2)_player.position).sqrMagnitude < 36f)
            {
                Vector2 away = (rawPos - (Vector2)_player.position).normalized;
                if (away.sqrMagnitude < 0.01f) away = Vector2.right;
                rawPos = (Vector2)_player.position + away * 7.5f;
                rawPos.x = Mathf.Clamp(rawPos.x, -half.x, half.x);
                rawPos.y = Mathf.Clamp(rawPos.y, -half.y, half.y);
            }

            EnemyKind kind = (progress > 0.2f && Random.value < Mathf.Lerp(0.15f, 0.42f, progress))
                ? EnemyKind.Dasher
                : EnemyKind.Chaser;

            float difficultyScale = 1f + progress * 1.15f;
            Enemy enemy = _pool.Get();
            enemy.transform.position = rawPos;
            enemy.Initialize(kind, _player, difficultyScale, ReleaseEnemy);
            _activeEnemies.Add(enemy);
        }

        private void ReleaseEnemy(Enemy enemy)
        {
            if (enemy != null && enemy.gameObject.activeSelf)
                _pool.Release(enemy);
        }

        public Enemy FindNearestEnemy(Vector3 origin, float maxRange)
        {
            Enemy best = null;
            float bestSqr = maxRange * maxRange;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                Enemy e = _activeEnemies[i];
                if (e == null || !e.gameObject.activeInHierarchy)
                    continue;

                float sqr = (e.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = e;
                }
            }

            return best;
        }

        public Vector2 ComputeSeparation(Enemy self, float radius)
        {
            Vector2 push = Vector2.zero;
            float sqrRadius = radius * radius;
            Vector2 selfPos = self.transform.position;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                Enemy other = _activeEnemies[i];
                if (other == null || other == self || !other.gameObject.activeInHierarchy)
                    continue;

                Vector2 diff = selfPos - (Vector2)other.transform.position;
                float sqr = diff.sqrMagnitude;
                if (sqr > 0.0001f && sqr < sqrRadius)
                {
                    push += diff.normalized * (1f - Mathf.Sqrt(sqr) / radius);
                }
            }

            return push;
        }
    }
}
