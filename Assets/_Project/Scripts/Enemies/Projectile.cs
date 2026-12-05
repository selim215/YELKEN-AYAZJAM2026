using KulVeKum.Core;
using KulVeKum.Player;
using UnityEngine;

namespace KulVeKum.Enemies
{
    /// <summary>
    /// Düz giden mermi. Oyuncuya değince PlayerHealth.ReceiveHit çağırır; dodge ile savuşturulursa
    /// oyuncunun içinden geçer (aynı mermi bir daha vurmaz). Duvara çarpınca kaybolur.
    /// Havuz: sahibi SetActive(false) olanları yeniden kullanır.
    /// Gereken: Rigidbody2D (Kinematic) + trigger Collider2D.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour, IDamageable
    {
        public bool IsAlive => gameObject.activeSelf;

        /// <summary>Kılıçla kesilince kaybolur (havada aşağı vuruşla üstünden sekilebilir).</summary>
        public bool TakeHit(in HitInfo hit)
        {
            if (!IsAlive)
                return false;
            gameObject.SetActive(false);
            return true;
        }

        [SerializeField] private int damage = 1;
        [SerializeField] private float lifetime = 4f;

        private Rigidbody2D body;
        private Vector2 velocity;
        private float lifeLeft;
        private bool ignorePlayer;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            // Kinematic gövde statik duvarlarla da temas üretsin (duvara çarpınca kaybolmak için).
            body.useFullKinematicContacts = true;
        }

        public void Launch(Vector2 position, Vector2 direction, float speed)
        {
            // Önce konumu ver, sonra aç: pasif oluşturulan havuz objesinde Awake ilk SetActive'de çalışır.
            transform.position = position;
            velocity = direction.normalized * speed;
            lifeLeft = lifetime;
            ignorePlayer = false;
            gameObject.SetActive(true);
            body.position = position;
        }

        private void FixedUpdate()
        {
            lifeLeft -= Time.fixedDeltaTime;
            if (lifeLeft <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            body.MovePosition(body.position + velocity * Time.fixedDeltaTime);
        }

        private void OnTriggerEnter2D(Collider2D other) => HandleContact(other);
        private void OnTriggerStay2D(Collider2D other) => HandleContact(other);

        private void HandleContact(Collider2D other)
        {
            if (!gameObject.activeSelf || other.isTrigger)
                return;

            Rigidbody2D otherBody = other.attachedRigidbody;
            if (otherBody != null && otherBody.TryGetComponent(out PlayerHealth player))
            {
                if (ignorePlayer)
                    return;
                if (player.ReceiveHit(damage, body.position) == PlayerHealth.HitResult.Hit)
                    gameObject.SetActive(false);
                else
                    ignorePlayer = true; // savuşturuldu: içinden geçsin
                return;
            }

            // Duvar / zemin
            gameObject.SetActive(false);
        }
    }
}
