using System;
using UnityEngine;

namespace KulVeKum.Player
{
    /// <summary>
    /// Oyuncunun canı. Saldırılar ReceiveHit çağırır; dokunulmazlıkta (dodge i-frame) hasar yok sayılır
    /// ve kusursuz dodge kontrol edilir. Sadece mantık: efektler PlayerFeel'de.
    /// </summary>
    [RequireComponent(typeof(PlayerController2D))]
    public class PlayerHealth : MonoBehaviour
    {
        public enum HitResult { Hit, Dodged, PerfectDodged }

        [SerializeField] private int maxHealth = 5;
        [Tooltip("Hasar aldıktan sonra dokunulmazlık süresi (sn).")]
        [SerializeField] private float hurtInvulnerableTime = 0.8f;
        [Tooltip("Geri tepme hızı (x: saldırıdan uzağa, y: yukarı).")]
        [SerializeField] private Vector2 knockbackVelocity = new Vector2(8f, 5f);
        [Tooltip("Geri tepme sırasında kontrol kilidi (sn).")]
        [SerializeField] private float hurtControlLock = 0.18f;
        [Tooltip("Can bitince buraya ışınlanır. Boşsa başlangıç konumu kullanılır.")]
        [SerializeField] private Transform respawnPoint;

        /// <summary>Hasar alındı: kalan can ve saldırı kaynağının konumu.</summary>
        public event Action<int, Vector2> Damaged;
        public event Action Died;

        public int Current { get; private set; }
        public int Max => maxHealth;
        public float HurtInvulnerableTime => hurtInvulnerableTime;

        private PlayerController2D controller;
        private Vector2 spawnPosition;

        private void Awake()
        {
            controller = GetComponent<PlayerController2D>();
            Current = maxHealth;
            spawnPosition = transform.position;
        }

        public HitResult ReceiveHit(int damage, Vector2 sourcePosition)
        {
            if (controller.IsInvulnerable)
                return controller.TryPerfectDodge() ? HitResult.PerfectDodged : HitResult.Dodged;

            Current = Mathf.Max(0, Current - damage);
            controller.GrantInvulnerability(hurtInvulnerableTime);

            float side = Mathf.Sign(transform.position.x - sourcePosition.x);
            if (side == 0f)
                side = -controller.FacingSign;
            controller.Knockback(new Vector2(knockbackVelocity.x * side, knockbackVelocity.y), hurtControlLock);

            Damaged?.Invoke(Current, sourcePosition);

            if (Current <= 0)
            {
                Died?.Invoke();
                Current = maxHealth;
                controller.Teleport(respawnPoint != null ? (Vector2)respawnPoint.position : spawnPosition);
            }
            return HitResult.Hit;
        }
    }
}
