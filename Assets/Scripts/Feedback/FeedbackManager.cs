using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace NeonSurvivor
{
    /// <summary>
    /// Pooled VFX particles, floating XP text, and hit-stop feel manager.
    /// </summary>
    public class FeedbackManager : MonoBehaviour
    {
        public static FeedbackManager Instance { get; private set; }

        private ParticleSystem _burstPs;
        private ObjectPool<FloatingLabel> _textPool;
        private Font _worldFont;
        private Coroutine _hitStopCoroutine;
        private SpriteRenderer _screenFlash;

        private void Awake()
        {
            Instance = this;
            _worldFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 28);
            if (_worldFont == null)
                _worldFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildParticleSystem();
            BuildTextPool();
            BuildScreenFlash();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildParticleSystem()
        {
            var go = new GameObject("PooledBurstVFX");
            go.transform.SetParent(transform, false);
            _burstPs = go.AddComponent<ParticleSystem>();

            var main = _burstPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;

            var emission = _burstPs.emission;
            emission.enabled = false;

            var shape = _burstPs.shape;
            shape.enabled = false;

            var sizeOverLifetime = _burstPs.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var psRenderer = _burstPs.GetComponent<ParticleSystemRenderer>();
            psRenderer.material = new Material(Shader.Find("Sprites/Default"));
            psRenderer.sortingOrder = 20;
        }

        private void BuildTextPool()
        {
            _textPool = new ObjectPool<FloatingLabel>(
                createFunc: () =>
                {
                    var go = new GameObject("FloatingText");
                    go.transform.SetParent(transform, false);
                    var label = go.AddComponent<FloatingLabel>();
                    label.Setup(_worldFont);
                    return label;
                },
                actionOnGet: l => l.gameObject.SetActive(true),
                actionOnRelease: l => l.gameObject.SetActive(false),
                actionOnDestroy: l => Destroy(l.gameObject),
                collectionCheck: false,
                defaultCapacity: 12,
                maxSize: 40
            );
        }

        private void BuildScreenFlash()
        {
            var cam = Camera.main;
            if (cam == null) return;

            var go = new GameObject("ScreenFlashOverlay");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 2f);
            go.transform.localScale = new Vector3(45f, 30f, 1f);
            _screenFlash = go.AddComponent<SpriteRenderer>();
            _screenFlash.sprite = VectorSprites.SolidSquare();
            _screenFlash.color = new Color(Palette.AccentGold.r, Palette.AccentGold.g, Palette.AccentGold.b, 0f);
            _screenFlash.sortingOrder = 100;
        }

        public void SpawnBurst(Vector3 position, Color color, int count, float maxSpeed)
        {
            if (_burstPs == null) return;

            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
                float speed = Random.Range(maxSpeed * 0.35f, maxSpeed);

                var emitParams = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = (Vector3)(dir * speed),
                    startColor = Color.Lerp(color, Palette.TextPrimary, Random.Range(0f, 0.25f)),
                    startLifetime = Random.Range(0.22f, 0.44f),
                    startSize = Random.Range(0.11f, 0.22f)
                };
                _burstPs.Emit(emitParams, 1);
            }
        }

        public void SpawnFloatingText(Vector3 position, string text, Color color)
        {
            FloatingLabel label = _textPool.Get();
            label.Play(position, text, color, l =>
            {
                if (l != null && l.gameObject.activeSelf)
                    _textPool.Release(l);
            });
        }

        public void PlayHitStop(float unscaledDuration)
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            if (_hitStopCoroutine != null)
                StopCoroutine(_hitStopCoroutine);
            _hitStopCoroutine = StartCoroutine(HitStopRoutine(unscaledDuration));
        }

        private IEnumerator HitStopRoutine(float unscaledDuration)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(unscaledDuration);
            if (GameLoop.Instance == null || GameLoop.Instance.State == RunState.Running)
                Time.timeScale = 1f;
            _hitStopCoroutine = null;
        }

        public void PlayMilestoneMoment(Color flashColor)
        {
            if (_screenFlash != null)
                StartCoroutine(FlashRoutine(flashColor));

            var player = FindAnyObjectByType<PlayerController>();
            Vector3 center = player != null ? player.transform.position : Vector3.zero;
            SpawnBurst(center, Palette.AccentGold, 22, 7.5f);
            SpawnBurst(center, Palette.PlayerPrimary, 16, 6.5f);
        }

        private IEnumerator FlashRoutine(Color flashColor)
        {
            yield return Ease.Tween(0.16f, t =>
            {
                if (_screenFlash != null)
                    _screenFlash.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Lerp(0.45f, 0f, t));
            }, Ease.OutCubic, unscaled: true);
        }

        private class FloatingLabel : MonoBehaviour
        {
            private TextMesh _textMesh;
            private MeshRenderer _meshRenderer;
            private System.Action<FloatingLabel> _release;

            public void Setup(Font font)
            {
                _textMesh = gameObject.AddComponent<TextMesh>();
                _textMesh.font = font;
                _textMesh.fontSize = 32;
                _textMesh.characterSize = 0.09f;
                _textMesh.anchor = TextAnchor.MiddleCenter;
                _textMesh.alignment = TextAlignment.Center;
                _meshRenderer = GetComponent<MeshRenderer>();
                _meshRenderer.sortingOrder = 30;
            }

            public void Play(Vector3 startPos, string text, Color color, System.Action<FloatingLabel> release)
            {
                _release = release;
                transform.position = startPos;
                _textMesh.text = text;
                _textMesh.color = color;
                StopAllCoroutines();
                StartCoroutine(AnimateRoutine(startPos, color));
            }

            private IEnumerator AnimateRoutine(Vector3 startPos, Color baseColor)
            {
                yield return Ease.Tween(0.55f, t =>
                {
                    transform.position = startPos + Vector3.up * (0.85f * t);
                    _textMesh.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);
                }, Ease.OutCubic, unscaled: false);

                _release?.Invoke(this);
            }
        }
    }
}
