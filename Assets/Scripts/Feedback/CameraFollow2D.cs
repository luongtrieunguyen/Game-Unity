using UnityEngine;

namespace NeonSurvivor
{
    /// <summary>
    /// Smoothly damped 2D follow camera with velocity look-ahead and impulse shake.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        public static CameraFollow2D Instance { get; private set; }

        [SerializeField] private float smoothTime = 0.16f;
        [SerializeField] private float lookAheadFactor = 0.18f;

        private PlayerController _target;
        private Vector3 _velocity;
        private Vector2 _shakeOffset;
        private Vector2 _shakeVelocity;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BindTarget(PlayerController target)
        {
            _target = target;
            if (_target != null)
            {
                Vector3 pos = _target.transform.position;
                pos.z = -10f;
                transform.position = pos;
            }
        }

        public void AddImpulse(Vector2 impulse)
        {
            _shakeOffset += impulse;
        }

        private void LateUpdate()
        {
            if (_target == null)
                return;

            Vector2 lookAhead = _target.Velocity * lookAheadFactor;
            Vector3 desired = new Vector3(
                _target.transform.position.x + lookAhead.x,
                _target.transform.position.y + lookAhead.y,
                -10f
            );

            // Clamp camera slightly inside arena so edges remain visible but framing stays balanced
            if (GameLoop.Instance != null)
            {
                Vector2 limit = GameLoop.Instance.ArenaHalfSize - new Vector2(4f, 2f);
                desired.x = Mathf.Clamp(desired.x, -Mathf.Max(0f, limit.x), Mathf.Max(0f, limit.x));
                desired.y = Mathf.Clamp(desired.y, -Mathf.Max(0f, limit.y), Mathf.Max(0f, limit.y));
            }

            Vector3 smoothed = Vector3.SmoothDamp(transform.position - (Vector3)_shakeOffset, desired, ref _velocity, smoothTime);
            _shakeOffset = Vector2.SmoothDamp(_shakeOffset, Vector2.zero, ref _shakeVelocity, 0.08f);
            transform.position = smoothed + (Vector3)_shakeOffset;
        }
    }
}
