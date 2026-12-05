using UnityEngine;

namespace KulVeKum.Core
{
    /// <summary>
    /// Yumuşak takip eden 2D kamera: gidilen yöne önden bakar (look-ahead), sahne sınırlarında durur,
    /// ekran sarsıntısı uygular. Gerçek zamanla çalışır: hit-stop ve yavaşlatmada da akıcı kalır.
    /// Sarsıntı: CameraFollow2D.Shake(0.2f, 0.15f) — her yerden çağrılabilir.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [Tooltip("Opsiyonel: hareket yönünü buradan okur (look-ahead için).")]
        [SerializeField] private Rigidbody2D targetBody;

        [Header("Takip")]
        [SerializeField] private float smoothTimeX = 0.12f;
        [SerializeField] private float smoothTimeY = 0.2f;
        [Tooltip("Kamera hedefin bu kadar üstüne bakar.")]
        [SerializeField] private float verticalOffset = 1f;

        [Header("Önden bakma (look-ahead)")]
        [SerializeField] private float lookAheadDistance = 2f;
        [SerializeField] private float lookAheadSmoothTime = 0.4f;
        [Tooltip("Bu yatay hızın üstünde yön değişmiş sayılır.")]
        [SerializeField] private float lookAheadMinSpeed = 0.5f;

        [Header("Sınırlar")]
        [SerializeField] private bool useBounds = true;
        [SerializeField] private Vector2 boundsMin = new Vector2(-15f, -7f);
        [SerializeField] private Vector2 boundsMax = new Vector2(47f, 9f);

        [Header("Sarsıntı")]
        [Tooltip("Sarsıntı gücü bu değerle çarpılır (0 = kapalı).")]
        [SerializeField] private float shakeMultiplier = 1f;
        [SerializeField] private float shakeFrequency = 30f;

        private static CameraFollow2D active;

        private Camera cam;
        private float lookDir = 1f;
        private float lookAhead;
        private float lookAheadVel;
        private float velX;
        private float velY;
        private Vector2 followPos;

        private float shakeStrength;
        private float shakeDuration;
        private float shakeTimeLeft;
        private float shakeSeed;

        /// <summary>Aktif kamerayı sarsar. strength: birim cinsinden en büyük kayma.</summary>
        public static void Shake(float strength, float duration)
        {
            if (active == null || duration <= 0f)
                return;
            // Daha güçlü sarsıntı zayıfı ezer; zayıf olan güçlüyü kesmez.
            float current = active.shakeTimeLeft > 0f ? active.shakeStrength * (active.shakeTimeLeft / active.shakeDuration) : 0f;
            if (strength < current)
                return;
            active.shakeStrength = strength;
            active.shakeDuration = duration;
            active.shakeTimeLeft = duration;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            shakeSeed = Random.value * 100f;
            if (target != null && targetBody == null)
                targetBody = target.GetComponent<Rigidbody2D>();
        }

        private void OnEnable() => active = this;

        private void OnDisable()
        {
            if (active == this)
                active = null;
        }

        private void Start()
        {
            if (target != null)
                followPos = Clamp((Vector2)target.position + new Vector2(0f, verticalOffset));
            else
                followPos = transform.position;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            if (target != null)
            {
                if (targetBody != null && Mathf.Abs(targetBody.linearVelocity.x) > lookAheadMinSpeed)
                    lookDir = Mathf.Sign(targetBody.linearVelocity.x);
                lookAhead = Mathf.SmoothDamp(lookAhead, lookDir * lookAheadDistance, ref lookAheadVel, lookAheadSmoothTime, Mathf.Infinity, dt);

                Vector2 desired = (Vector2)target.position + new Vector2(lookAhead, verticalOffset);
                followPos.x = Mathf.SmoothDamp(followPos.x, desired.x, ref velX, smoothTimeX, Mathf.Infinity, dt);
                followPos.y = Mathf.SmoothDamp(followPos.y, desired.y, ref velY, smoothTimeY, Mathf.Infinity, dt);
                followPos = Clamp(followPos);
            }

            Vector2 shake = Vector2.zero;
            if (shakeTimeLeft > 0f)
            {
                shakeTimeLeft -= dt;
                float k = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
                float amount = shakeStrength * k * k * shakeMultiplier;
                float t = Time.unscaledTime * shakeFrequency;
                shake = new Vector2(Mathf.PerlinNoise(shakeSeed, t) * 2f - 1f, Mathf.PerlinNoise(shakeSeed + 10f, t) * 2f - 1f) * amount;
            }

            transform.position = new Vector3(followPos.x + shake.x, followPos.y + shake.y, transform.position.z);
        }

        private Vector2 Clamp(Vector2 p)
        {
            if (!useBounds || cam == null || !cam.orthographic)
                return p;
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float minX = boundsMin.x + halfW, maxX = boundsMax.x - halfW;
            float minY = boundsMin.y + halfH, maxY = boundsMax.y - halfH;
            p.x = minX > maxX ? (boundsMin.x + boundsMax.x) * 0.5f : Mathf.Clamp(p.x, minX, maxX);
            p.y = minY > maxY ? (boundsMin.y + boundsMax.y) * 0.5f : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }
    }
}
