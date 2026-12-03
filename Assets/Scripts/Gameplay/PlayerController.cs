using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonSurvivor
{
    /// <summary>
    /// Top-down player movement (Unity Input System + Rigidbody2D), dash with i-frames, and auto-aimed vector bolts.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Stats")]
        [SerializeField] private int maxHp = 5;
        [SerializeField] private float moveSpeed = 7.2f;
        [SerializeField] private float dashSpeed = 19f;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashCooldown = 1.15f;

        [Header("Weapon")]
        [SerializeField] private float fireInterval = 0.42f;
        [SerializeField] private float attackRange = 14f;
        [SerializeField] private float projectileDamage = 12f;
        [SerializeField] private float projectileSpeed = 18f;
        [SerializeField] private int projectileCount = 1;
        [SerializeField] private float magnetRadius = 3.2f;

        public int CurrentHp { get; private set; }
        public int MaxHp => maxHp;
        public float MagnetRadius => magnetRadius;
        public Vector2 Velocity => _rb != null ? _rb.linearVelocity : Vector2.zero;
        public float DashCooldownRatio => _dashCooldownTimer <= 0f ? 1f : 1f - Mathf.Clamp01(_dashCooldownTimer / dashCooldown);

        public event Action<int, int> HealthChanged;

        private Rigidbody2D _rb;
        private Transform _visualRoot;
        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _ringRenderer;
        private Transform _aimChevron;
        private Vector3 _baseVisualScale = Vector3.one;

        private Vector2 _moveInput;
        private Vector2 _lastAimDir = Vector2.right;
        private float _fireTimer;
        private float _invulnTimer;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private Vector2 _dashDir;
        private Coroutine _popCoroutine;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = GetComponent<CircleCollider2D>();
            col.radius = 0.42f;
            col.isTrigger = false;

            CurrentHp = maxHp;
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            _visualRoot = new GameObject("Visuals").transform;
            _visualRoot.SetParent(transform, false);
            _baseVisualScale = Vector3.one;

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(_visualRoot, false);
            bodyGo.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
            _bodyRenderer = bodyGo.AddComponent<SpriteRenderer>();
            _bodyRenderer.sprite = VectorSprites.Hexagon(96);
            _bodyRenderer.color = Palette.PlayerPrimary;
            _bodyRenderer.sortingOrder = 10;

            var ringGo = new GameObject("InnerRing");
            ringGo.transform.SetParent(_visualRoot, false);
            ringGo.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            _ringRenderer = ringGo.AddComponent<SpriteRenderer>();
            _ringRenderer.sprite = VectorSprites.Circle(64, 0.55f);
            _ringRenderer.color = Palette.PlayerSecondary;
            _ringRenderer.sortingOrder = 11;

            var haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(_visualRoot, false);
            haloGo.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            var halo = haloGo.AddComponent<SpriteRenderer>();
            halo.sprite = VectorSprites.SoftGlow(64);
            halo.color = new Color(Palette.PlayerPrimary.r, Palette.PlayerPrimary.g, Palette.PlayerPrimary.b, 0.28f);
            halo.sortingOrder = 8;

            var chevronGo = new GameObject("AimChevron");
            chevronGo.transform.SetParent(_visualRoot, false);
            chevronGo.transform.localPosition = new Vector3(0.62f, 0f, 0f);
            chevronGo.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
            var chevronRenderer = chevronGo.AddComponent<SpriteRenderer>();
            chevronRenderer.sprite = VectorSprites.Triangle(48);
            chevronRenderer.color = Palette.PlayerSecondary;
            chevronRenderer.sortingOrder = 12;
            _aimChevron = chevronGo.transform;
        }

        private void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
            {
                _moveInput = Vector2.zero;
                return;
            }

            ReadInput();
            UpdateTimers();
            UpdateVisualMotion();
            TryAutoFire();
        }

        private void FixedUpdate()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
            {
                _rb.linearVelocity = Vector2.zero;
                return;
            }

            if (_dashTimer > 0f)
            {
                _rb.linearVelocity = _dashDir * dashSpeed;
            }
            else
            {
                Vector2 targetVel = _moveInput * moveSpeed;
                _rb.linearVelocity = Vector2.Lerp(_rb.linearVelocity, targetVel, 18f * Time.fixedDeltaTime);
            }

            ClampInsideArena();
        }

        private void ReadInput()
        {
            Vector2 move = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

                if ((kb.spaceKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame) && CanDash())
                    StartDash(move);
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 stick = gp.leftStick.ReadValue();
                if (stick.sqrMagnitude > 0.04f)
                    move = stick;
                if (gp.buttonSouth.wasPressedThisFrame && CanDash())
                    StartDash(move);
            }

            if (move.sqrMagnitude > 1f)
                move.Normalize();

            _moveInput = move;
            if (_moveInput.sqrMagnitude > 0.01f)
                _lastAimDir = _moveInput.normalized;
        }

        private bool CanDash()
        {
            return _dashTimer <= 0f && _dashCooldownTimer <= 0f;
        }

        private void StartDash(Vector2 inputDir)
        {
            _dashDir = inputDir.sqrMagnitude > 0.01f ? inputDir.normalized : _lastAimDir;
            _dashTimer = dashDuration;
            _dashCooldownTimer = dashCooldown;
            _invulnTimer = Mathf.Max(_invulnTimer, dashDuration + 0.06f);
            SynthAudio.Instance?.PlayDash();
            FeedbackManager.Instance?.SpawnBurst(transform.position, Palette.PlayerSecondary, 10, 4.5f);
            CameraFollow2D.Instance?.AddImpulse(-_dashDir * 0.14f);
        }

        private void UpdateTimers()
        {
            if (_invulnTimer > 0f)
                _invulnTimer -= Time.deltaTime;
            if (_dashTimer > 0f)
                _dashTimer -= Time.deltaTime;
            if (_dashCooldownTimer > 0f)
                _dashCooldownTimer -= Time.deltaTime;
        }

        private void UpdateVisualMotion()
        {
            if (_visualRoot == null) return;

            // Subtle breathing + movement lean
            float breath = 1f + Mathf.Sin(Time.time * 3.5f) * 0.025f;
            if (_popCoroutine == null)
            {
                _visualRoot.localScale = _baseVisualScale * breath;
            }

            if (_ringRenderer != null)
                _ringRenderer.transform.Rotate(0f, 0f, 90f * Time.deltaTime);

            float tiltZ = -_moveInput.x * 8f;
            _visualRoot.localRotation = Quaternion.Lerp(
                _visualRoot.localRotation,
                Quaternion.Euler(0f, 0f, tiltZ),
                14f * Time.deltaTime
            );

            // Invulnerability blink
            if (_bodyRenderer != null)
            {
                bool blinkOff = _invulnTimer > 0f && Mathf.Repeat(_invulnTimer * 16f, 1f) > 0.5f && _dashTimer <= 0f;
                Color targetColor = blinkOff ? Palette.DamageFlash : (_dashTimer > 0f ? Palette.PlayerSecondary : Palette.PlayerPrimary);
                _bodyRenderer.color = targetColor;
            }

            if (_aimChevron != null)
            {
                float angle = Mathf.Atan2(_lastAimDir.y, _lastAimDir.x) * Mathf.Rad2Deg;
                _aimChevron.localPosition = (Vector3)(_lastAimDir * 0.65f);
                _aimChevron.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private void TryAutoFire()
        {
            _fireTimer -= Time.deltaTime;
            if (_fireTimer > 0f)
                return;

            Enemy nearest = EnemySpawner.Instance != null
                ? EnemySpawner.Instance.FindNearestEnemy(transform.position, attackRange)
                : null;

            if (nearest == null)
                return;

            _fireTimer = fireInterval;
            Vector2 dir = ((Vector2)nearest.transform.position - (Vector2)transform.position).normalized;
            _lastAimDir = dir;

            FireVolley(dir);
        }

        private void FireVolley(Vector2 baseDir)
        {
            if (ProjectilePool.Instance == null)
                return;

            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
            float spreadStep = 10f;
            float startOffset = -0.5f * (projectileCount - 1) * spreadStep;

            for (int i = 0; i < projectileCount; i++)
            {
                float angle = baseAngle + startOffset + i * spreadStep;
                float rad = angle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector3 spawnPos = transform.position + (Vector3)(dir * 0.55f);
                ProjectilePool.Instance.Spawn(spawnPos, dir, projectileSpeed, projectileDamage);
            }

            SynthAudio.Instance?.PlayShoot();
        }

        public void TriggerPickupPop()
        {
            if (_visualRoot == null) return;
            if (_popCoroutine != null)
                StopCoroutine(_popCoroutine);
            _popCoroutine = StartCoroutine(PopRoutine());
        }

        private IEnumerator PopRoutine()
        {
            yield return Ease.Tween(0.14f, t =>
            {
                float s = Mathf.Lerp(1.25f, 1f, t);
                _visualRoot.localScale = _baseVisualScale * s;
            }, Ease.OutBack, unscaled: false);
            _visualRoot.localScale = _baseVisualScale;
            _popCoroutine = null;
        }

        public void TakeDamage(int amount)
        {
            if (_invulnTimer > 0f)
                return;
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            CurrentHp = Mathf.Max(0, CurrentHp - amount);
            _invulnTimer = 0.75f;
            HealthChanged?.Invoke(CurrentHp, MaxHp);

            SynthAudio.Instance?.PlayPlayerHurt();
            FeedbackManager.Instance?.PlayHitStop(0.055f);
            FeedbackManager.Instance?.SpawnBurst(transform.position, Palette.EnemyChaser, 14, 5f);
            CameraFollow2D.Instance?.AddImpulse(UnityEngine.Random.insideUnitCircle.normalized * 0.35f);

            if (CurrentHp <= 0)
            {
                GameLoop.Instance?.Lose();
            }
        }

        private void ClampInsideArena()
        {
            if (GameLoop.Instance == null) return;
            Vector2 half = GameLoop.Instance.ArenaHalfSize - new Vector2(0.55f, 0.55f);
            Vector2 pos = _rb.position;
            pos.x = Mathf.Clamp(pos.x, -half.x, half.x);
            pos.y = Mathf.Clamp(pos.y, -half.y, half.y);
            _rb.position = pos;
        }

        public void MultiplyFireRate(float mult) => fireInterval = Mathf.Max(0.10f, fireInterval / mult);
        public void AddProjectiles(int count) => projectileCount = Mathf.Min(7, projectileCount + count);
        public void MultiplyDamage(float mult) => projectileDamage *= mult;
        public void BoostMobility(float mult)
        {
            moveSpeed *= mult;
            dashCooldown = Mathf.Max(0.45f, dashCooldown / Mathf.Sqrt(mult));
        }
        public void MultiplyMagnetRadius(float mult) => magnetRadius *= mult;
        public void UpgradeHealth(int addMax, int heal)
        {
            maxHp += addMax;
            CurrentHp = Mathf.Min(maxHp, CurrentHp + heal);
            HealthChanged?.Invoke(CurrentHp, MaxHp);
        }
    }
}
