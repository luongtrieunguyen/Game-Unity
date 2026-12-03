using UnityEngine;
using UnityEngine.Pool;

namespace NeonSurvivor
{
    /// <summary>
    /// Pooled XP crystal dropped by defeated enemies; magnetically accelerates into the player when in range.
    /// </summary>
    public class ExpGem : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private int _xpAmount;
        private Vector2 _scatterVel;
        private bool _magnetized;
        private float _lifetime;
        private System.Action<ExpGem> _releaseCallback;
        private PlayerController _player;

        private void Awake()
        {
            _renderer = gameObject.AddComponent<SpriteRenderer>();
            _renderer.sprite = VectorSprites.Diamond(48, 0.72f);
            _renderer.sortingOrder = 5;
            transform.localScale = new Vector3(0.42f, 0.42f, 1f);
        }

        public void Initialize(int xpAmount, PlayerController player, System.Action<ExpGem> releaseCallback)
        {
            _xpAmount = xpAmount;
            _player = player;
            _releaseCallback = releaseCallback;
            _magnetized = false;
            _lifetime = 25f;
            _scatterVel = Random.insideUnitCircle.normalized * Random.Range(2.0f, 3.8f);
            _renderer.color = xpAmount > 1 ? Palette.AccentGold : Palette.ExpGem;
        }

        private void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0f)
            {
                _releaseCallback?.Invoke(this);
                return;
            }

            if (_scatterVel.sqrMagnitude > 0.01f)
            {
                transform.position += (Vector3)(_scatterVel * Time.deltaTime);
                _scatterVel = Vector2.Lerp(_scatterVel, Vector2.zero, 9f * Time.deltaTime);
            }

            transform.Rotate(0f, 0f, 90f * Time.deltaTime);

            if (_player == null)
                return;

            Vector2 toPlayer = (Vector2)_player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;

            if (dist <= _player.MagnetRadius)
                _magnetized = true;

            if (_magnetized)
            {
                float pullSpeed = 14.5f;
                transform.position += (Vector3)(toPlayer.normalized * (pullSpeed * Time.deltaTime));
                if (dist < 0.52f)
                {
                    Collect();
                }
            }
        }

        private void Collect()
        {
            _player?.TriggerPickupPop();
            SynthAudio.Instance?.PlayPickup();
            FeedbackManager.Instance?.SpawnBurst(transform.position, _renderer.color, 8, 3.4f);
            FeedbackManager.Instance?.SpawnFloatingText(transform.position + Vector3.up * 0.35f, $"+{_xpAmount} XP", _renderer.color);
            GameLoop.Instance?.AddXp(_xpAmount);
            _releaseCallback?.Invoke(this);
        }
    }

    public class ExpGemPool : MonoBehaviour
    {
        public static ExpGemPool Instance { get; private set; }

        private ObjectPool<ExpGem> _pool;
        private PlayerController _player;

        private void Awake()
        {
            Instance = this;
            _pool = new ObjectPool<ExpGem>(
                createFunc: () =>
                {
                    var go = new GameObject("ExpGem");
                    go.transform.SetParent(transform, false);
                    return go.AddComponent<ExpGem>();
                },
                actionOnGet: g => g.gameObject.SetActive(true),
                actionOnRelease: g => g.gameObject.SetActive(false),
                actionOnDestroy: g => Destroy(g.gameObject),
                collectionCheck: false,
                defaultCapacity: 32,
                maxSize: 200
            );
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindPlayer(PlayerController player)
        {
            _player = player;
        }

        public void Spawn(Vector3 position, int xpAmount)
        {
            ExpGem gem = _pool.Get();
            gem.transform.position = position;
            gem.Initialize(xpAmount, _player, Release);
        }

        private void Release(ExpGem gem)
        {
            if (gem != null && gem.gameObject.activeSelf)
                _pool.Release(gem);
        }
    }
}
