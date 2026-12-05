using System;
using UnityEngine;

namespace KulVeKum.Core
{
    /// <summary>
    /// Genel can bileşeni (kukla, taret, düşman). Vurulunca parlar, isteğe bağlı görseli sarsar,
    /// Dynamic Rigidbody2D varsa geri itilir. Ölünce ya objeyi kapatır ya da (respawnDelay > 0)
    /// gizlenip süre sonunda yeniden doğar — test kuklaları için.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 3f;

        [Header("Vurulma efekti")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField] private float flashDuration = 0.08f;
        [Tooltip("Opsiyonel: vurulunca esnetilecek görsel. Boşsa esneme yok.")]
        [SerializeField] private Transform punchTarget;
        [SerializeField] private float punchAmount = 0.25f;
        [SerializeField] private float punchDuration = 0.15f;

        [Header("Ölüm")]
        [Tooltip("0 = ölünce obje kapanır. > 0 = gizlenir ve bu süre sonra yeniden doğar (sn).")]
        [SerializeField] private float respawnDelay = 0f;

        public event Action<HitInfo> Damaged;
        public event Action<HitInfo> Died;
        public event Action Respawned;

        public float Current { get; private set; }
        public float Max => maxHealth;
        public bool IsAlive => Current > 0f;

        private Rigidbody2D body;
        private Collider2D[] colliders;
        private Color restoreColor;
        private Vector3 punchBaseScale;
        private float flashLeft;
        private float punchLeft;
        private float respawnLeft;

        private void Awake()
        {
            Current = maxHealth;
            body = GetComponent<Rigidbody2D>();
            colliders = GetComponentsInChildren<Collider2D>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (punchTarget != null)
                punchBaseScale = punchTarget.localScale;
        }

        public bool TakeHit(in HitInfo hit)
        {
            if (!IsAlive)
                return false;

            Current = Mathf.Max(0f, Current - hit.Amount);

            if (body != null && body.bodyType == RigidbodyType2D.Dynamic && hit.Knockback > 0f)
                body.linearVelocity = hit.Direction * hit.Knockback;

            if (spriteRenderer != null && flashLeft <= 0f)
                restoreColor = spriteRenderer.color; // parlama bitince bu renge dön (başka sistemin rengini ezme)
            flashLeft = flashDuration;
            punchLeft = punchDuration;
            Damaged?.Invoke(hit);

            if (!IsAlive)
                Die(hit);
            return true;
        }

        private void Die(in HitInfo hit)
        {
            Died?.Invoke(hit);
            if (respawnDelay <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            respawnLeft = respawnDelay;
            SetPresent(false);
        }

        private void SetPresent(bool present)
        {
            for (int i = 0; i < colliders.Length; i++)
                colliders[i].enabled = present;
            if (spriteRenderer != null)
                spriteRenderer.enabled = present;
        }

        private void Update()
        {
            if (!IsAlive && respawnDelay > 0f)
            {
                respawnLeft -= Time.deltaTime;
                if (respawnLeft <= 0f)
                {
                    Current = maxHealth;
                    SetPresent(true);
                    Respawned?.Invoke();
                }
                return;
            }

            // Gerçek zaman: hit-stop sırasında da parlama görünsün.
            float udt = Time.unscaledDeltaTime;
            if (spriteRenderer != null && flashLeft > 0f)
            {
                flashLeft -= udt;
                spriteRenderer.color = flashLeft > 0f ? flashColor : restoreColor;
            }

            if (punchTarget != null && punchLeft > 0f)
            {
                punchLeft -= udt;
                float k = Mathf.Clamp01(punchLeft / punchDuration);
                // Yatay genişleme + dikey basılma, sönerek normale döner.
                punchTarget.localScale = new Vector3(
                    punchBaseScale.x * (1f + punchAmount * k),
                    punchBaseScale.y * (1f - punchAmount * 0.6f * k),
                    punchBaseScale.z);
            }
        }
    }
}
