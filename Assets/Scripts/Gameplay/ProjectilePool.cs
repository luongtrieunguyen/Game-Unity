using UnityEngine;
using UnityEngine.Pool;

namespace NeonSurvivor
{
    /// <summary>
    /// Pooled neon bolt fired by the player's auto-weapon.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D), typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private TrailRenderer _trail;
        private Vector2 _direction;
        private float _speed;
        private float _damage;
        private float _lifetime;
        private System.Action<Projectile> _releaseCallback;
        private bool _released;

        private void Awake()
        {
            var rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;

            var col = GetComponent<CircleCollider2D>();
            col.radius = 0.22f;
            col.isTrigger = true;

            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = VectorSprites.Capsule(48, 22);
            _renderer.color = Palette.Projectile;
            _renderer.sortingOrder = 14;
            transform.localScale = new Vector3(0.55f, 0.36f, 1f);

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.14f;
            _trail.startWidth = 0.18f;
            _trail.endWidth = 0.0f;
            _trail.material = new Material(Shader.Find("Sprites/Default"));
            _trail.startColor = new Color(Palette.Projectile.r, Palette.Projectile.g, Palette.Projectile.b, 0.7f);
            _trail.endColor = new Color(Palette.Projectile.r, Palette.Projectile.g, Palette.Projectile.b, 0f);
            _trail.sortingOrder = 13;
        }

        public void Launch(Vector2 dir, float speed, float damage, System.Action<Projectile> releaseCallback)
        {
            _direction = dir.normalized;
            _speed = speed;
            _damage = damage;
            _lifetime = 1.6f;
            _releaseCallback = releaseCallback;
            _released = false;

            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            if (_trail != null) _trail.Clear();
        }

        private void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            transform.position += (Vector3)(_direction * (_speed * Time.deltaTime));
            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0f)
                ReleaseSelf();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_released) return;

            if (other.TryGetComponent<Enemy>(out var enemy))
            {
                enemy.TakeDamage(_damage, _direction);
                ReleaseSelf();
            }
        }

        private void ReleaseSelf()
        {
            if (_released) return;
            _released = true;
            _releaseCallback?.Invoke(this);
        }
    }

    public class ProjectilePool : MonoBehaviour
    {
        public static ProjectilePool Instance { get; private set; }

        private ObjectPool<Projectile> _pool;

        private void Awake()
        {
            Instance = this;
            _pool = new ObjectPool<Projectile>(
                createFunc: () =>
                {
                    var go = new GameObject("Projectile");
                    go.transform.SetParent(transform, false);
                    return go.AddComponent<Projectile>();
                },
                actionOnGet: p => p.gameObject.SetActive(true),
                actionOnRelease: p => p.gameObject.SetActive(false),
                actionOnDestroy: p => Destroy(p.gameObject),
                collectionCheck: false,
                defaultCapacity: 32,
                maxSize: 160
            );
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Spawn(Vector3 position, Vector2 dir, float speed, float damage)
        {
            Projectile p = _pool.Get();
            p.transform.position = position;
            p.Launch(dir, speed, damage, Release);
        }

        private void Release(Projectile p)
        {
            if (p != null && p.gameObject.activeSelf)
                _pool.Release(p);
        }
    }
}
