using KulVeKum.Core;
using UnityEngine;

namespace KulVeKum.Player
{
    /// <summary>
    /// Oyuncunun "his" katmanı — sadece sunum, oyun mantığına dokunmaz:
    /// esneme-sıkışma (squash &amp; stretch), toz parçacıkları, sprite yönü/renkleri,
    /// hasar ve kusursuz dodge tepkileri (hit-stop, yavaşlatma, kamera sarsıntısı).
    /// Görsel (sprite) collider'dan ayrı bir çocuk objede olmalı ki esnetmek fiziği bozmasın.
    /// </summary>
    public class PlayerFeel : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private PlayerController2D controller;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerAttack attack;
        [Tooltip("Esnetilecek görsel çocuk obje (SpriteRenderer'ı taşıyan).")]
        [SerializeField] private Transform visual;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [Tooltip("Toz parçacığı sprite'ı (beyaz kare yeterli).")]
        [SerializeField] private Sprite dustSprite;

        [Header("Esneme-sıkışma")]
        [SerializeField] private Vector2 jumpStretch = new Vector2(0.75f, 1.3f);
        [Tooltip("En sert inişteki sıkışma (düşüş hızına göre ölçeklenir).")]
        [SerializeField] private Vector2 landSquash = new Vector2(1.4f, 0.65f);
        [Tooltip("Bu düşüş hızının altındaki inişlerde sıkışma yok.")]
        [SerializeField] private float minLandSpeed = 4f;
        [SerializeField] private Vector2 dodgeStretch = new Vector2(1.4f, 0.7f);
        [Tooltip("Ölçeğin normale dönme hızı.")]
        [SerializeField] private float scaleReturnSpeed = 14f;

        [Header("Toz")]
        [SerializeField] private int dustPoolSize = 32;
        [SerializeField] private Color dustColor = new Color(0.85f, 0.8f, 0.7f, 0.9f);
        [SerializeField] private float dustLifetime = 0.35f;
        [SerializeField] private float dustSize = 0.18f;
        [SerializeField] private int jumpDustCount = 6;
        [SerializeField] private int landDustCount = 10;
        [SerializeField] private int dodgeDustCount = 7;

        [Header("Renkler")]
        [SerializeField] private Color dodgeTint = new Color(1f, 1f, 1f, 0.45f);
        [SerializeField] private Color hurtFlashColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color perfectFlashColor = new Color(0.4f, 1f, 1f, 1f);
        [SerializeField] private float flashDuration = 0.12f;
        [Tooltip("Hasar sonrası dokunulmazlıkta yanıp sönme aralığı (sn).")]
        [SerializeField] private float blinkInterval = 0.08f;

        [Header("Hasar tepkisi")]
        [SerializeField] private float hurtHitStop = 0.09f;
        [SerializeField] private float hurtShakeStrength = 0.35f;
        [SerializeField] private float hurtShakeDuration = 0.25f;

        [Header("Kusursuz dodge tepkisi")]
        [Range(0.05f, 1f)]
        [SerializeField] private float perfectSlowScale = 0.25f;
        [Tooltip("Yavaşlatma süresi (gerçek zaman, sn).")]
        [SerializeField] private float perfectSlowDuration = 0.45f;
        [SerializeField] private float perfectShakeStrength = 0.15f;
        [SerializeField] private float perfectShakeDuration = 0.12f;
        [SerializeField] private int perfectDustCount = 14;

        [Header("Kılıç isabeti")]
        [SerializeField] private float hitStopTime = 0.05f;
        [SerializeField] private float finisherHitStopTime = 0.11f;
        [SerializeField] private float hitShakeStrength = 0.08f;
        [SerializeField] private float finisherShakeStrength = 0.25f;
        [SerializeField] private float hitShakeDuration = 0.12f;
        [SerializeField] private int hitSparkCount = 5;
        [SerializeField] private Color hitSparkColor = new Color(1f, 0.95f, 0.7f, 1f);

        [Header("İniş sarsıntısı")]
        [Tooltip("Bu düşüş hızının üstündeki inişlerde kamera hafifçe sarsılır (hızlı düşüş).")]
        [SerializeField] private float landShakeMinSpeed = 24f;
        [SerializeField] private float landShakeStrength = 0.15f;

        private Vector3 baseScale;
        private Vector3 baseLocalPos;
        private Vector2 scaleMul = Vector2.one;
        private Color baseColor;
        private Color flashColor;
        private float flashLeft;
        private float blinkLeft;
        private Collider2D bodyCollider;

        // Toz havuzu (paralel diziler, Update'te GC yok)
        private Transform[] dustT;
        private SpriteRenderer[] dustR;
        private Vector2[] dustVel;
        private float[] dustLife;
        private Color[] dustCol;
        private int dustNext;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController2D>();
            if (health == null) health = GetComponent<PlayerHealth>();
            if (attack == null) attack = GetComponent<PlayerAttack>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visual == null && spriteRenderer != null) visual = spriteRenderer.transform;
            bodyCollider = GetComponent<Collider2D>();

            baseScale = visual.localScale;
            baseLocalPos = visual.localPosition;
            baseColor = spriteRenderer.color;
            if (dustSprite == null) dustSprite = spriteRenderer.sprite;
            CreateDustPool();
        }

        private void OnEnable()
        {
            controller.Jumped += OnJumped;
            controller.Landed += OnLanded;
            controller.DodgeStarted += OnDodgeStarted;
            controller.PerfectDodged += OnPerfectDodged;
            if (health != null) health.Damaged += OnDamaged;
            if (attack != null)
            {
                attack.AttackStarted += OnAttackStarted;
                attack.HitLanded += OnHitLanded;
            }
        }

        private void OnDisable()
        {
            controller.Jumped -= OnJumped;
            controller.Landed -= OnLanded;
            controller.DodgeStarted -= OnDodgeStarted;
            controller.PerfectDodged -= OnPerfectDodged;
            if (health != null) health.Damaged -= OnDamaged;
            if (attack != null)
            {
                attack.AttackStarted -= OnAttackStarted;
                attack.HitLanded -= OnHitLanded;
            }
        }

        private void OnDestroy()
        {
            if (dustT == null) return;
            for (int i = 0; i < dustT.Length; i++)
                if (dustT[i] != null) Destroy(dustT[i].gameObject);
        }

        // ---------- Olaylar ----------

        private void OnJumped()
        {
            scaleMul = jumpStretch;
            EmitDust(Feet(), jumpDustCount, Vector2.down, 160f, 1.5f, 3.5f);
        }

        private void OnLanded(float fallSpeed)
        {
            if (fallSpeed < minLandSpeed)
                return;
            float t = Mathf.InverseLerp(minLandSpeed, controller.MaxFallSpeed, fallSpeed);
            scaleMul = Vector2.Lerp(Vector2.one, landSquash, Mathf.Lerp(0.35f, 1f, t));
            int count = Mathf.RoundToInt(Mathf.Lerp(landDustCount * 0.4f, landDustCount, t));
            EmitDust(Feet(), count / 2, Vector2.left, 25f, 2f, 4.5f);
            EmitDust(Feet(), count - count / 2, Vector2.right, 25f, 2f, 4.5f);
            if (fallSpeed >= landShakeMinSpeed)
                CameraFollow2D.Shake(landShakeStrength, 0.12f);
        }

        private void OnDodgeStarted(Vector2 dir)
        {
            // Hareket yönünde uzama: yatay dodge'da yatay, dikeyde dikey.
            scaleMul = Mathf.Abs(dir.x) >= Mathf.Abs(dir.y) ? dodgeStretch : new Vector2(dodgeStretch.y, dodgeStretch.x);
            EmitDust((Vector2)transform.position, dodgeDustCount, -dir, 40f, 2f, 5f);
        }

        private void OnPerfectDodged()
        {
            TimeController.SlowMotion(perfectSlowScale, perfectSlowDuration);
            CameraFollow2D.Shake(perfectShakeStrength, perfectShakeDuration);
            Flash(perfectFlashColor);
            EmitDust((Vector2)transform.position, perfectDustCount, Vector2.up, 360f, 3f, 6f);
        }

        private void OnAttackStarted(Vector2 dir, int comboIndex)
        {
            // Savururken hafif öne/yukarı uzama.
            scaleMul = dir.y != 0f ? new Vector2(0.85f, 1.15f) : new Vector2(1.15f, 0.9f);
        }

        private void OnHitLanded(IDamageable target, HitInfo hit)
        {
            TimeController.HitStop(hit.IsFinisher ? finisherHitStopTime : hitStopTime);
            CameraFollow2D.Shake(hit.IsFinisher ? finisherShakeStrength : hitShakeStrength, hitShakeDuration);

            // Kıvılcım: hedefin konumunda, vuruş yönüne saçılır.
            Vector2 at = target is Component c ? (Vector2)c.transform.position : (Vector2)transform.position + hit.Direction;
            EmitDust(at, hit.IsFinisher ? hitSparkCount * 2 : hitSparkCount, hit.Direction, 70f, 4f, 8f, hitSparkColor);
        }

        private void OnDamaged(int remaining, Vector2 source)
        {
            TimeController.HitStop(hurtHitStop);
            CameraFollow2D.Shake(hurtShakeStrength, hurtShakeDuration);
            Flash(hurtFlashColor);
            blinkLeft = health.HurtInvulnerableTime;
            scaleMul = landSquash;
        }

        // ---------- Her kare ----------

        private void Update()
        {
            // Gerçek zaman: hit-stop sırasında da flaş/yanıp sönme görünsün.
            float udt = Time.unscaledDeltaTime;
            float dt = Time.deltaTime;

            // Esneme-sıkışma: normale dön. Ayaklar yerde kalsın diye görseli aşağı kaydır.
            scaleMul = Vector2.Lerp(scaleMul, Vector2.one, 1f - Mathf.Exp(-scaleReturnSpeed * dt));
            visual.localScale = new Vector3(baseScale.x * scaleMul.x, baseScale.y * scaleMul.y, baseScale.z);
            float halfH = baseScale.y * 0.5f;
            visual.localPosition = baseLocalPos + new Vector3(0f, -(1f - scaleMul.y) * halfH, 0f);

            spriteRenderer.flipX = controller.FacingSign < 0;

            // Renk: flaş > yanıp sönme (hasar dokunulmazlığı) > dodge saydamlığı > normal
            flashLeft -= udt;
            blinkLeft -= dt;
            Color c = baseColor;
            if (flashLeft > 0f)
                c = flashColor;
            else if (blinkLeft > 0f)
                c.a = Mathf.Repeat(blinkLeft, blinkInterval * 2f) > blinkInterval ? 0.25f : 1f;
            else if (controller.IsInvulnerable)
                c *= dodgeTint;
            spriteRenderer.color = c;

            UpdateDust(dt);
        }

        private void Flash(Color color)
        {
            flashColor = color;
            flashLeft = flashDuration;
        }

        private Vector2 Feet()
        {
            if (bodyCollider == null)
                return transform.position;
            Bounds b = bodyCollider.bounds;
            return new Vector2(b.center.x, b.min.y);
        }

        // ---------- Toz havuzu ----------

        private void CreateDustPool()
        {
            dustT = new Transform[dustPoolSize];
            dustR = new SpriteRenderer[dustPoolSize];
            dustVel = new Vector2[dustPoolSize];
            dustLife = new float[dustPoolSize];
            dustCol = new Color[dustPoolSize];
            int order = spriteRenderer.sortingOrder - 1;
            for (int i = 0; i < dustPoolSize; i++)
            {
                var go = new GameObject("Toz");
                go.hideFlags = HideFlags.HideInHierarchy;
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = dustSprite;
                r.color = dustColor;
                r.sortingOrder = order;
                go.SetActive(false);
                dustT[i] = go.transform;
                dustR[i] = r;
            }
        }

        /// <summary>dir yönünde, spreadDeg açı içinde, rastgele hızlarla toz saçar (sadece görsel).</summary>
        private void EmitDust(Vector2 position, int count, Vector2 dir, float spreadDeg, float minSpeed, float maxSpeed)
            => EmitDust(position, count, dir, spreadDeg, minSpeed, maxSpeed, dustColor);

        private void EmitDust(Vector2 position, int count, Vector2 dir, float spreadDeg, float minSpeed, float maxSpeed, Color color)
        {
            if (dustT == null || count <= 0)
                return;
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            for (int n = 0; n < count; n++)
            {
                int i = dustNext;
                dustNext = (dustNext + 1) % dustT.Length;
                float a = (baseAngle + Random.Range(-spreadDeg, spreadDeg) * 0.5f) * Mathf.Deg2Rad;
                dustVel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(minSpeed, maxSpeed);
                dustLife[i] = dustLifetime * Random.Range(0.7f, 1.2f);
                dustCol[i] = color;
                dustT[i].position = position + Random.insideUnitCircle * 0.1f;
                dustT[i].localScale = Vector3.one * dustSize;
                dustT[i].gameObject.SetActive(true);
            }
        }

        private void UpdateDust(float dt)
        {
            for (int i = 0; i < dustT.Length; i++)
            {
                if (dustLife[i] <= 0f)
                    continue;
                dustLife[i] -= dt;
                if (dustLife[i] <= 0f)
                {
                    dustT[i].gameObject.SetActive(false);
                    continue;
                }
                dustVel[i] *= 1f - Mathf.Clamp01(6f * dt); // sürtünme
                dustT[i].position += (Vector3)(dustVel[i] * dt);
                float k = Mathf.Clamp01(dustLife[i] / dustLifetime);
                dustT[i].localScale = Vector3.one * (dustSize * k);
                Color c = dustCol[i];
                c.a *= k;
                dustR[i].color = c;
            }
        }
    }
}
