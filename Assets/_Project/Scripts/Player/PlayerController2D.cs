using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KulVeKum.Player
{
    /// <summary>
    /// Yandan görünüş (platformer) hareketi: ivmesiz yürüme, yerçekimsiz (kodla) zıplama/düşüş,
    /// hızlı düşüş, köşe düzeltmesi, dodge ve kusursuz dodge.
    /// Input: proje geneli action'lar (Player/Move, Player/Jump, Player/Dodge).
    /// Görsel işler (sprite çevirme, renk, esneme) PlayerFeel'dedir; burası sadece hareket mantığı.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("Yürüme")]
        [Tooltip("Yatay hız. İvme yok: yerde ve havada tuşa basınca anında bu hız, bırakınca anında durur.")]
        [SerializeField] private float moveSpeed = 7f;

        [Header("Zıplama (yerçekimsiz, elle kontrol)")]
        [Tooltip("Tuş basılı tutuldukça bu sabit hızla yükselir (birim/sn).")]
        [SerializeField] private float jumpRiseSpeed = 12f;
        [Tooltip("En fazla bu kadar süre basılı tutarak yükselebilir (sn). Uzun basış = yüksek zıplama.")]
        [SerializeField] private float maxJumpHoldTime = 0.22f;
        [Tooltip("Tuşa ne kadar kısa basılırsa basılsın en az bu kadar yükselir (sn).")]
        [SerializeField] private float minJumpHoldTime = 0.05f;
        [Tooltip("Tuş bırakılınca / süre bitince yükselme hızının sıfıra inme ivmesi (tepe noktası yumuşaklığı).")]
        [SerializeField] private float apexDeceleration = 120f;
        [Tooltip("Zemin bittikten sonra hâlâ zıplanabilen süre (sn).")]
        [SerializeField] private float coyoteTime = 0.1f;
        [Tooltip("Yere değmeden önce basılan zıplama bu süre kadar hatırlanır (sn).")]
        [SerializeField] private float jumpBufferTime = 0.1f;

        [Header("Düşüş (yerçekimsiz, elle kontrol)")]
        [Tooltip("Düşerken hızın artma ivmesi (birim/sn²). Yüksek = hızlı, tok düşüş.")]
        [SerializeField] private float fallAcceleration = 90f;
        [SerializeField] private float maxFallSpeed = 22f;

        [Header("Hızlı düşüş (havada aşağı tuşu)")]
        [SerializeField] private float fastFallAcceleration = 180f;
        [SerializeField] private float fastFallMaxSpeed = 32f;
        [Tooltip("Aşağı tuşu bu eşiğin altına inince hızlı düşüş başlar.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float fastFallInputThreshold = 0.5f;

        [Header("Köşe düzeltmesi")]
        [Tooltip("Yükselirken kafa bir köşeye takılırsa en fazla bu kadar yana kaydırılır (birim).")]
        [SerializeField] private float cornerCorrectionDistance = 0.35f;
        [Tooltip("Kaydırma denemesi adım sayısı (her iki yön için).")]
        [SerializeField] private int cornerCorrectionSteps = 7;

        [Header("Dodge")]
        [SerializeField] private float dodgeSpeed = 20f;
        [SerializeField] private float dodgeDuration = 0.15f;
        [Tooltip("Dodge bittikten sonra yenisi için bekleme (sn).")]
        [SerializeField] private float dodgeCooldown = 0.3f;
        [Tooltip("Dodge başından itibaren dokunulmazlık süresi (i-frame, sn).")]
        [SerializeField] private float dodgeInvulnerableTime = 0.18f;
        [Tooltip("Yere değmeden yapılabilecek dodge sayısı.")]
        [SerializeField] private int airDodges = 1;
        [Tooltip("Dodge bitince korunan dikey hız oranı (yukarı dodge sonrası süzülme). Yatay hız hep girişe göre.")]
        [Range(0f, 1f)]
        [SerializeField] private float dodgeEndSpeedKeep = 0.4f;
        [Tooltip("Dodge'dan sonra bu süre içinde basılan dodge kaybolmaz.")]
        [SerializeField] private float dodgeBufferTime = 0.1f;
        [Tooltip("Açıksa yukarı/aşağı/çapraz dodge da yapılır; kapalıysa sadece sağa/sola.")]
        [SerializeField] private bool eightWayDodge = true;

        [Header("Kusursuz dodge")]
        [Tooltip("Dodge başladıktan sonraki bu süre içinde bir saldırı gelirse 'kusursuz dodge' sayılır (sn).")]
        [SerializeField] private float perfectDodgeWindow = 0.12f;
        [Tooltip("Kusursuz dodge'da dodge hakkı ve bekleme süresi yenilenir.")]
        [SerializeField] private bool perfectDodgeRefund = true;

        /// <summary>Zıplama başladı.</summary>
        public event Action Jumped;
        /// <summary>Yere indi: iniş anındaki düşüş hızı (pozitif).</summary>
        public event Action<float> Landed;
        /// <summary>Dodge başladı (yönüyle).</summary>
        public event Action<Vector2> DodgeStarted;
        public event Action DodgeEnded;
        /// <summary>Kusursuz dodge: saldırı dodge'un ilk anlarında savuşturuldu.</summary>
        public event Action PerfectDodged;

        public bool IsGrounded { get; private set; }
        public bool IsDodging => dodgeTimeLeft > 0f;
        /// <summary>Can sistemi buna bakıp hasarı yok sayar (i-frame: dodge veya hasar sonrası).</summary>
        public bool IsInvulnerable => invulnerableLeft > 0f;
        public bool IsFastFalling { get; private set; }
        public bool IsControlLocked => controlLockLeft > 0f;
        public float MoveInputX { get; private set; }
        public int FacingSign { get; private set; } = 1;
        public Vector2 Velocity => body.linearVelocity;
        public float MaxFallSpeed => maxFallSpeed;
        /// <summary>Yürüme hız çarpanı (saldırırken yavaşlama vb.). Dodge'u etkilemez.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        private Rigidbody2D body;
        private Collider2D mainCollider;
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dodgeAction;
        private ContactFilter2D groundFilter;
        private ContactFilter2D ceilingFilter;
        private ContactFilter2D solidFilter;
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[8];

        private Vector2 moveInput;
        private float coyoteLeft;
        private float jumpBufferLeft;
        private bool jumpHeld;
        private bool isJumping;   // tuşla yükselme aşamasında
        private float jumpHoldTime;
        private float bounceRiseLeft; // pogo sekmesi: bu süre boyunca sabit hızla yükselir
        private bool wasGrounded;
        private float lastVelocityY;

        private Vector2 dodgeDirection;
        private float dodgeTimeLeft;
        private float dodgeCooldownLeft;
        private float dodgeBufferLeft;
        private float invulnerableLeft;
        private float perfectWindowLeft;
        private int airDodgesLeft;

        private float controlLockLeft;
        private float knockbackX;

        private void Reset()
        {
            var rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            mainCollider = GetComponent<Collider2D>();
            body.freezeRotation = true;
            // Dikey hareketin tamamı kodla: Unity yerçekimi kullanılmaz.
            body.gravityScale = 0f;

            moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
            jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
            dodgeAction = InputSystem.actions.FindAction("Player/Dodge", throwIfNotFound: true);

            // Yalnızca yukarı bakan yüzeyler (normal açısı ~45°–135°) zemin sayılır; duvarlar sayılmaz.
            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetNormalAngle(45f, 135f);
            // Aşağı bakan yüzeyler tavan sayılır.
            ceilingFilter = new ContactFilter2D { useTriggers = false };
            ceilingFilter.SetNormalAngle(225f, 315f);
            // Köşe düzeltmesi için katı objeler (trigger'lar hariç, oyuncunun çarpıştığı layer'lar).
            solidFilter = new ContactFilter2D { useTriggers = false };
            solidFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));

            airDodgesLeft = airDodges;
        }

        private void OnEnable()
        {
            moveAction.Enable();
            jumpAction.Enable();
            dodgeAction.Enable();
            // Olay tabanlı: çok kısa basışlar (aynı karede bas-bırak) da kaçmaz.
            jumpAction.performed += OnJumpPerformed;
            jumpAction.canceled += OnJumpCanceled;
            dodgeAction.performed += OnDodgePerformed;
        }

        private void OnDisable()
        {
            jumpAction.performed -= OnJumpPerformed;
            jumpAction.canceled -= OnJumpCanceled;
            dodgeAction.performed -= OnDodgePerformed;
            jumpHeld = false;
        }

        private void OnJumpPerformed(InputAction.CallbackContext _)
        {
            jumpBufferLeft = jumpBufferTime;
            jumpHeld = true;
        }

        private void OnJumpCanceled(InputAction.CallbackContext _) => jumpHeld = false;

        private void OnDodgePerformed(InputAction.CallbackContext _) => dodgeBufferLeft = dodgeBufferTime;

        private void Update()
        {
            moveInput = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            MoveInputX = moveInput.x;

            // Not: zıplama/dodge tamponları FixedUpdate'te azalır; düşük FPS'te bir kare tampondan
            // uzun sürse bile basış en az bir fizik adımında görülür.
            float dt = Time.deltaTime;
            dodgeCooldownLeft -= dt;
            invulnerableLeft -= dt;
            perfectWindowLeft -= dt;

            if (!IsDodging && !IsControlLocked && Mathf.Abs(MoveInputX) > 0.01f)
                FacingSign = MoveInputX > 0f ? 1 : -1;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = body.linearVelocity;
            jumpBufferLeft -= dt;
            dodgeBufferLeft -= dt;
            controlLockLeft -= dt;

            IsGrounded = body.IsTouching(groundFilter) && velocity.y <= 0.01f;
            if (IsGrounded)
            {
                coyoteLeft = coyoteTime;
                isJumping = false;
                if (!IsDodging)
                    airDodgesLeft = airDodges;
                if (!wasGrounded)
                    Landed?.Invoke(Mathf.Max(0f, -lastVelocityY));
            }
            else
            {
                coyoteLeft -= dt;
            }
            wasGrounded = IsGrounded;

            // --- Hasar sonrası kontrol kilidi: geri tepme, girişler yok sayılır ---
            if (IsControlLocked)
            {
                velocity.x = knockbackX;
                // Geri tepmede yukarı hız tepe yavaşlamasıyla değil düşüş ivmesiyle azalır: görünür bir sekme olur.
                velocity.y = IsGrounded && velocity.y <= 0f ? 0f : Mathf.Max(-maxFallSpeed, velocity.y - fallAcceleration * dt);
                IsFastFalling = false;
                Commit(velocity);
                return;
            }

            // --- Dodge başlat ---
            if (dodgeBufferLeft > 0f && !IsDodging && dodgeCooldownLeft <= 0f && (IsGrounded || airDodgesLeft > 0))
                StartDodge();

            // --- Dodge sırasında: sabit hız, dikey kontrol yok ---
            if (IsDodging)
            {
                dodgeTimeLeft -= dt;
                if (dodgeTimeLeft > 0f)
                {
                    Commit(dodgeDirection * dodgeSpeed);
                    return;
                }
                EndDodge(ref velocity);
            }

            // --- Yatay hareket (yerde ve havada aynı): ivme yok, anında tam hız / anında dur ---
            velocity.x = MoveInputX * moveSpeed * SpeedMultiplier;

            // --- Zıplama (buffer + coyote time) ---
            if (jumpBufferLeft > 0f && coyoteLeft > 0f)
            {
                jumpBufferLeft = 0f;
                coyoteLeft = 0f;
                isJumping = true;
                jumpHoldTime = 0f;
                IsGrounded = false;
                wasGrounded = false;
                Jumped?.Invoke();
            }

            ApplyVertical(ref velocity, dt, allowFastFall: true);
            Commit(velocity);
        }

        /// <summary>Yerçekimsiz dikey hareket: yükselme, tepe yavaşlaması, (hızlı) düşüş.</summary>
        private void ApplyVertical(ref Vector2 velocity, float dt, bool allowFastFall)
        {
            if (bounceRiseLeft > 0f)
            {
                bounceRiseLeft -= dt;
                if (!body.IsTouching(ceilingFilter))
                {
                    velocity.y = jumpRiseSpeed;
                    IsFastFalling = false;
                    return;
                }
                bounceRiseLeft = 0f;
            }

            if (isJumping)
            {
                // Basılı tuttukça (en fazla maxJumpHoldTime) sabit hızla yüksel; kısa basışta en az minJumpHoldTime.
                jumpHoldTime += dt;
                bool keepRising = jumpHoldTime < maxJumpHoldTime && (jumpHeld || jumpHoldTime < minJumpHoldTime);
                if (keepRising && body.IsTouching(ceilingFilter) && !TryCornerCorrection())
                    keepRising = false;

                if (keepRising)
                {
                    velocity.y = jumpRiseSpeed;
                    IsFastFalling = false;
                    return;
                }
                isJumping = false;
            }

            IsFastFalling = allowFastFall && !IsGrounded && moveInput.y < -fastFallInputThreshold;

            if (IsGrounded)
                velocity.y = 0f;
            else if (velocity.y > 0f)
                // Tepe noktası: yükselme hızı hızla sıfıra iner. Hızlı düşüşte tepe beklenmez.
                velocity.y = IsFastFalling ? 0f : Mathf.Max(0f, velocity.y - apexDeceleration * dt);
            else if (IsFastFalling)
                velocity.y = Mathf.Max(-fastFallMaxSpeed, velocity.y - fastFallAcceleration * dt);
            else
                velocity.y = Mathf.Max(-maxFallSpeed, velocity.y - fallAcceleration * dt);
        }

        private void Commit(Vector2 velocity)
        {
            body.linearVelocity = velocity;
            lastVelocityY = velocity.y;
        }

        /// <summary>
        /// Kafa bir köşeye takıldıysa oyuncuyu biraz yana kaydırıp yükselmeye devam ettirir.
        /// Yan pozisyonda yukarısı boşsa kaydırır ve true döner.
        /// </summary>
        private bool TryCornerCorrection()
        {
            if (mainCollider == null || cornerCorrectionSteps <= 0)
                return false;

            Bounds b = mainCollider.bounds;
            Vector2 size = new Vector2(b.size.x * 0.95f, b.size.y * 0.95f);
            float probe = jumpRiseSpeed * Time.fixedDeltaTime + 0.02f;

            for (int i = 1; i <= cornerCorrectionSteps; i++)
            {
                float offset = cornerCorrectionDistance * i / cornerCorrectionSteps;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 origin = (Vector2)b.center + new Vector2(offset * sign, 0f);
                    if (IsBoxClear(origin, size, probe))
                    {
                        body.position += new Vector2(offset * sign, 0f);
                        return true;
                    }
                }
            }
            return false;
        }

        private bool IsBoxClear(Vector2 origin, Vector2 size, float distance)
        {
            int count = Physics2D.BoxCast(origin, size, 0f, Vector2.up, solidFilter, castHits, distance);
            for (int i = 0; i < count; i++)
            {
                if (castHits[i].rigidbody != body)
                    return false;
            }
            return true;
        }

        private void StartDodge()
        {
            Vector2 dir = eightWayDodge ? moveInput : new Vector2(moveInput.x, 0f);
            // Yön tuşu yoksa baktığı yöne dodge.
            dodgeDirection = dir.sqrMagnitude > 0.04f ? dir.normalized : new Vector2(FacingSign, 0f);
            // Yerdeyken aşağı dodge zemine gömülmesin: yatayda kal.
            if (IsGrounded && dodgeDirection.y < 0f)
                dodgeDirection = new Vector2(Mathf.Sign(dodgeDirection.x == 0f ? FacingSign : dodgeDirection.x), 0f);

            if (!IsGrounded)
                airDodgesLeft--;

            dodgeTimeLeft = dodgeDuration;
            dodgeCooldownLeft = dodgeDuration + dodgeCooldown;
            invulnerableLeft = Mathf.Max(invulnerableLeft, dodgeInvulnerableTime);
            perfectWindowLeft = perfectDodgeWindow;
            dodgeBufferLeft = 0f;

            // Dodge zıplamayı ve sekmeyi iptal eder; yeni zıplama için tuşa tekrar basılmalı.
            isJumping = false;
            bounceRiseLeft = 0f;
            jumpBufferLeft = 0f;

            DodgeStarted?.Invoke(dodgeDirection);
        }

        private void EndDodge(ref Vector2 velocity)
        {
            dodgeTimeLeft = 0f;
            // Yatay hız hemen ardından girişe göre ayarlanır (kayma yok); sadece dikey hız kısmen korunur.
            velocity = new Vector2(0f, dodgeDirection.y * dodgeSpeed * dodgeEndSpeedKeep);
            if (velocity.y > 0f)
                velocity.y *= 0.5f;
            DodgeEnded?.Invoke();
        }

        /// <summary>
        /// Can sistemi, dokunulmazken gelen bir saldırıda çağırır. Kusursuz dodge penceresindeyse
        /// (her dodge'da bir kez) true döner, ödülleri verir ve PerfectDodged olayını tetikler.
        /// </summary>
        public bool TryPerfectDodge()
        {
            if (perfectWindowLeft <= 0f)
                return false;

            perfectWindowLeft = 0f;
            if (perfectDodgeRefund)
            {
                dodgeCooldownLeft = 0f;
                airDodgesLeft = airDodges;
            }
            PerfectDodged?.Invoke();
            return true;
        }

        /// <summary>
        /// Pogo sekmesi (havada aşağı vuruş isabet edince): riseTime boyunca zıplama hızıyla yükselir,
        /// havada dodge hakkı yenilenir.
        /// </summary>
        public void Bounce(float riseTime)
        {
            isJumping = false;
            bounceRiseLeft = riseTime;
            airDodgesLeft = airDodges;
            IsGrounded = false;
            wasGrounded = false;
        }

        /// <summary>Belirtilen süre dokunulmaz yap (hasar sonrası vb.).</summary>
        public void GrantInvulnerability(float duration) => invulnerableLeft = Mathf.Max(invulnerableLeft, duration);

        /// <summary>Geri tepme: hız verir ve kısa süre girişleri kilitler. Dodge'u ve zıplamayı keser.</summary>
        public void Knockback(Vector2 velocity, float lockDuration)
        {
            dodgeTimeLeft = 0f;
            isJumping = false;
            bounceRiseLeft = 0f;
            knockbackX = velocity.x;
            controlLockLeft = lockDuration;
            body.linearVelocity = velocity;
            lastVelocityY = velocity.y;
            IsGrounded = false;
        }

        /// <summary>Anında ışınla (yeniden doğma). Tüm hareket durumunu sıfırlar.</summary>
        public void Teleport(Vector2 position)
        {
            body.position = position;
            transform.position = position;
            body.linearVelocity = Vector2.zero;
            dodgeTimeLeft = 0f;
            isJumping = false;
            bounceRiseLeft = 0f;
            controlLockLeft = 0f;
            airDodgesLeft = airDodges;
        }
    }
}
