using KulVeKum.Core;
using UnityEngine;

namespace KulVeKum.Enemies
{
    /// <summary>
    /// Test/öğretici düşman: sabit aralıklarla oyuncuya mermi atar. Deterministik durum makinesi:
    /// Bekle → Uyar (telegraph: kızarır, büyür; nişan bu anda kilitlenir) → Ateş → Bekle.
    /// Kusursuz dodge'u denemek için: kızarma bitip mermi çıktığında, mermi değmeden hemen önce dodge at.
    /// </summary>
    public class ProjectileTurret : MonoBehaviour
    {
        private enum State { Idle, Telegraph }

        [SerializeField] private Transform target;
        [Tooltip("Havuzun kopyalanacağı mermi şablonu (pasif çocuk obje ya da prefab).")]
        [SerializeField] private Projectile projectileTemplate;
        [SerializeField] private int poolSize = 6;

        [Header("Zamanlama")]
        [Tooltip("İlk atıştan önce bekleme (sn). Birden fazla taret farklı değer alarak sırayla ateş eder.")]
        [SerializeField] private float startDelay = 1f;
        [SerializeField] private float idleTime = 1.6f;
        [Tooltip("Ateşten önce görsel uyarı süresi (sn).")]
        [SerializeField] private float telegraphTime = 0.6f;

        [Header("Atış")]
        [SerializeField] private float projectileSpeed = 9f;
        [Tooltip("Hedefe bu menzil içindeyse ateş eder.")]
        [SerializeField] private float range = 18f;
        [Tooltip("Açıksa uyarı başında oyuncuya nişan alır; kapalıysa hep fixedDirection yönüne atar.")]
        [SerializeField] private bool aimAtTarget = true;
        [SerializeField] private Vector2 fixedDirection = Vector2.left;

        [Header("Görsel")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color telegraphColor = new Color(1f, 0.15f, 0.1f);
        [SerializeField] private float telegraphScale = 1.25f;

        private Projectile[] pool;
        private Health health; // opsiyonel: varsa kılıçla kırılabilir
        private State state = State.Idle;
        private float timer;
        private Vector2 aimDirection;
        private Color baseColor;
        private Vector3 baseScale;

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            baseColor = spriteRenderer.color;
            baseScale = transform.localScale;
            health = GetComponent<Health>();

            pool = new Projectile[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                pool[i] = Instantiate(projectileTemplate);
                pool[i].name = name + " Mermi " + i;
                pool[i].gameObject.SetActive(false);
            }
            timer = startDelay;
        }

        private void OnDestroy()
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i] != null) Destroy(pool[i].gameObject);
        }

        private void Update()
        {
            // Kırıldıysa (Health yeniden doğmayı bekliyor) ateş etme, uyarıyı sıfırla.
            if (health != null && !health.IsAlive)
            {
                if (state != State.Idle)
                {
                    state = State.Idle;
                    spriteRenderer.color = baseColor;
                    transform.localScale = baseScale;
                }
                timer = idleTime;
                return;
            }

            timer -= Time.deltaTime;

            switch (state)
            {
                case State.Idle:
                    if (timer <= 0f && TargetInRange())
                    {
                        state = State.Telegraph;
                        timer = telegraphTime;
                        aimDirection = aimAtTarget && target != null
                            ? ((Vector2)target.position - (Vector2)transform.position).normalized
                            : fixedDirection.normalized;
                    }
                    break;

                case State.Telegraph:
                    float k = 1f - Mathf.Clamp01(timer / telegraphTime);
                    spriteRenderer.color = Color.Lerp(baseColor, telegraphColor, k);
                    transform.localScale = baseScale * Mathf.Lerp(1f, telegraphScale, k);
                    if (timer <= 0f)
                    {
                        // Önce duruma dön: ateşte bir hata olsa bile taret her karede ateşlemeye takılmasın.
                        spriteRenderer.color = baseColor;
                        transform.localScale = baseScale;
                        state = State.Idle;
                        timer = idleTime;
                        Fire();
                    }
                    break;
            }
        }

        private bool TargetInRange()
        {
            return target == null || ((Vector2)target.position - (Vector2)transform.position).sqrMagnitude <= range * range;
        }

        private void Fire()
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (!pool[i].gameObject.activeSelf)
                {
                    pool[i].Launch(transform.position, aimDirection, projectileSpeed);
                    return;
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
