using UnityEngine;

namespace NeonSurvivor
{
    public enum EnemyKind
    {
        Chaser,
        Dasher
    }

    /// <summary>
    /// Pooled geometric enemy supporting Chaser (crimson diamond) and Dasher (amber lunging triangle) archetypes.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class Enemy : MonoBehaviour
    {
        private Rigidbody2D _rb;
        private SpriteRenderer _renderer;
        private SpriteRenderer _coreRenderer;

        private EnemyKind _kind;
        private Transform _target;
        private float _hp;
        private float _speed;
        private int _xpValue;
        private Color _baseColor;
        private float _hitFlashTimer;
        private Vector2 _knockbackVel;

        // Dasher state
        private float _lungeCycleTimer;
        private bool _isLunging;
        private Vector2 _lungeDir;

        private System.Action<Enemy> _releaseCallback;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = GetComponent<CircleCollider2D>();
            col.radius = 0.42f;
            col.isTrigger = true;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            visual.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            _renderer = visual.AddComponent<SpriteRenderer>();
            _renderer.sortingOrder = 6;

            var core = new GameObject("Core");
            core.transform.SetParent(visual.transform, false);
            core.transform.localScale = new Vector3(0.36f, 0.36f, 1f);
            _coreRenderer = core.AddComponent<SpriteRenderer>();
            _coreRenderer.sprite = VectorSprites.Circle(32);
            _coreRenderer.color = Palette.Abyss;
            _coreRenderer.sortingOrder = 7;
        }

        public void Initialize(EnemyKind kind, Transform target, float difficultyScale, System.Action<Enemy> releaseCallback)
        {
            _kind = kind;
            _target = target;
            _releaseCallback = releaseCallback;
            _hitFlashTimer = 0f;
            _knockbackVel = Vector2.zero;
            _lungeCycleTimer = Random.Range(0.4f, 1.5f);
            _isLunging = false;

            if (kind == EnemyKind.Chaser)
            {
                _hp = 20f * difficultyScale;
                _speed = 3.1f + Mathf.Min(1.6f, (difficultyScale - 1f) * 1.4f);
                _xpValue = 1;
                _baseColor = Palette.EnemyChaser;
                _renderer.sprite = VectorSprites.Diamond(64);
                transform.localScale = Vector3.one;
            }
            else
            {
                _hp = 15f * difficultyScale;
                _speed = 4.2f + Mathf.Min(1.8f, (difficultyScale - 1f) * 1.5f);
                _xpValue = 2;
                _baseColor = Palette.EnemyDasher;
                _renderer.sprite = VectorSprites.Triangle(64);
                transform.localScale = new Vector3(0.95f, 0.95f, 1f);
            }

            _renderer.color = _baseColor;
        }

        private void Update()
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.deltaTime;
                if (_hitFlashTimer <= 0f)
                    _renderer.color = _baseColor;
            }
        }

        private void FixedUpdate()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            if (_target == null)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 toTarget = (Vector2)_target.position - _rb.position;
            float dist = toTarget.magnitude;
            Vector2 dir = dist > 0.001f ? toTarget / dist : Vector2.right;

            Vector2 moveVel;
            if (_kind == EnemyKind.Dasher)
            {
                _lungeCycleTimer -= Time.fixedDeltaTime;
                if (!_isLunging && _lungeCycleTimer <= 0f && dist < 8.5f)
                {
                    _isLunging = true;
                    _lungeDir = dir;
                    _lungeCycleTimer = 0.35f;
                }
                else if (_isLunging && _lungeCycleTimer <= 0f)
                {
                    _isLunging = false;
                    _lungeCycleTimer = 1.65f;
                }

                moveVel = _isLunging ? _lungeDir * (_speed * 2.25f) : dir * _speed;
                float angle = Mathf.Atan2((_isLunging ? _lungeDir : dir).y, (_isLunging ? _lungeDir : dir).x) * Mathf.Rad2Deg;
                _renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                moveVel = dir * _speed;
                _renderer.transform.Rotate(0f, 0f, 75f * Time.fixedDeltaTime);
            }

            Vector2 separation = EnemySpawner.Instance != null
                ? EnemySpawner.Instance.ComputeSeparation(this, 1.05f)
                : Vector2.zero;

            _knockbackVel = Vector2.Lerp(_knockbackVel, Vector2.zero, 12f * Time.fixedDeltaTime);
            _rb.linearVelocity = moveVel + separation * 2.8f + _knockbackVel;
        }

        public void TakeDamage(float amount, Vector2 hitDir)
        {
            if (!gameObject.activeInHierarchy)
                return;

            _hp -= amount;
            _hitFlashTimer = 0.08f;
            _renderer.color = Palette.DamageFlash;
            _knockbackVel = hitDir * 4.5f;

            FeedbackManager.Instance?.SpawnBurst(transform.position, _baseColor, 5, 3.2f);
            SynthAudio.Instance?.PlayHit();

            if (_hp <= 0f)
            {
                Die();
            }
        }

        private void Die()
        {
            FeedbackManager.Instance?.SpawnBurst(transform.position, _baseColor, 12, 5.2f);
            ExpGemPool.Instance?.Spawn(transform.position, _xpValue);
            GameLoop.Instance?.RegisterKill();
            _releaseCallback?.Invoke(this);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            if (other.TryGetComponent<PlayerController>(out var player))
            {
                player.TakeDamage(1);
            }
        }
    }
}
