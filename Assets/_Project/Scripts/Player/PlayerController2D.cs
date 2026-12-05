using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KulVeKum.Player
{
    /// <summary>
    /// Yandan görünüş (platformer) hareketi: yürüme, zıplama, güçlü hava kontrolü ve dodge.
    /// Input: proje geneli action'lar (Player/Move, Player/Jump, Player/Dodge).
    /// Zemin kontrolü temas normaline göre yapılır, ayrıca layer ayarı gerekmez.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("Yürüme")]
        [Tooltip("Yatay hız. İvme yok: yerde ve havada tuşa basınca anında bu hız, bırakınca anında durur.")]
        [SerializeField] private float moveSpeed = 7f;

        [Header("Zıplama")]
        [SerializeField] private float jumpVelocity = 13f;
        [Tooltip("Zemin bittikten sonra hâlâ zıplanabilen süre (sn).")]
        [SerializeField] private float coyoteTime = 0.1f;
        [Tooltip("Yere değmeden önce basılan zıplama bu süre kadar hatırlanır (sn).")]
        [SerializeField] private float jumpBufferTime = 0.1f;
        [Tooltip("Tuş erken bırakılırsa yükselme hızı bu oranla kesilir (kısa zıplama).")]
        [Range(0f, 1f)]
        [SerializeField] private float jumpCutMultiplier = 0.5f;

        [Header("Yerçekimi")]
        [SerializeField] private float gravityScale = 3f;
        [Tooltip("Düşerken yerçekimi çarpanı (daha tok iniş).")]
        [SerializeField] private float fallGravityMultiplier = 1.6f;
        [SerializeField] private float maxFallSpeed = 20f;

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

        [Header("Görsel (opsiyonel)")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color invulnerableTint = new Color(1f, 1f, 1f, 0.45f);

        /// <summary>Dodge başladı (yönüyle). Efekt / ses / alışkanlık takibi için.</summary>
        public event Action<Vector2> DodgeStarted;
        public event Action DodgeEnded;

        public bool IsGrounded { get; private set; }
        public bool IsDodging => dodgeTimeLeft > 0f;
        /// <summary>Can sistemi buna bakıp hasarı yok sayacak (i-frame).</summary>
        public bool IsInvulnerable => invulnerableLeft > 0f;
        public float MoveInputX { get; private set; }
        public int FacingSign { get; private set; } = 1;

        private Rigidbody2D body;
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dodgeAction;
        private ContactFilter2D groundFilter;

        private Vector2 moveInput;
        private float coyoteLeft;
        private float jumpBufferLeft;
        private bool jumpHeld;
        private bool isJumping;
        private bool jumpCutDone;

        private Vector2 dodgeDirection;
        private float dodgeTimeLeft;
        private float dodgeCooldownLeft;
        private float dodgeBufferLeft;
        private float invulnerableLeft;
        private int airDodgesLeft;
        private Color originalColor;

        private void Reset()
        {
            var rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.freezeRotation = true;
            body.gravityScale = gravityScale;

            moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
            jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: true);
            dodgeAction = InputSystem.actions.FindAction("Player/Dodge", throwIfNotFound: true);

            // Yalnızca yukarı bakan yüzeyler (normal açısı ~45°–135°) zemin sayılır; duvarlar sayılmaz.
            groundFilter = new ContactFilter2D();
            groundFilter.useTriggers = false;
            groundFilter.SetNormalAngle(45f, 135f);

            if (spriteRenderer != null)
                originalColor = spriteRenderer.color;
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

            float dt = Time.deltaTime;
            // Not: zıplama/dodge tamponları FixedUpdate'te azalır; düşük FPS'te bir kare tampondan
            // uzun sürse bile basış en az bir fizik adımında görülür.
            dodgeCooldownLeft -= dt;
            invulnerableLeft -= dt;

            if (!IsDodging && Mathf.Abs(MoveInputX) > 0.01f)
                FacingSign = MoveInputX > 0f ? 1 : -1;

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = FacingSign < 0;
                spriteRenderer.color = IsInvulnerable ? originalColor * invulnerableTint : originalColor;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 velocity = body.linearVelocity;
            jumpBufferLeft -= dt;
            dodgeBufferLeft -= dt;

            IsGrounded = body.IsTouching(groundFilter) && velocity.y <= 0.01f;
            if (IsGrounded)
            {
                coyoteLeft = coyoteTime;
                isJumping = false;
                if (!IsDodging)
                    airDodgesLeft = airDodges;
            }
            else
            {
                coyoteLeft -= dt;
            }

            // --- Dodge başlat ---
            if (dodgeBufferLeft > 0f && !IsDodging && dodgeCooldownLeft <= 0f && (IsGrounded || airDodgesLeft > 0))
                StartDodge();

            // --- Dodge sırasında: sabit hız, yerçekimi yok ---
            if (IsDodging)
            {
                dodgeTimeLeft -= dt;
                if (dodgeTimeLeft > 0f)
                {
                    body.gravityScale = 0f;
                    body.linearVelocity = dodgeDirection * dodgeSpeed;
                    return;
                }
                EndDodge(ref velocity);
            }

            // --- Yatay hareket (yerde ve havada aynı): ivme yok, anında tam hız / anında dur ---
            velocity.x = MoveInputX * moveSpeed;

            // --- Zıplama (buffer + coyote time) ---
            if (jumpBufferLeft > 0f && coyoteLeft > 0f)
            {
                velocity.y = jumpVelocity;
                jumpBufferLeft = 0f;
                coyoteLeft = 0f;
                isJumping = true;
                jumpCutDone = false;
            }

            // Değişken zıplama yüksekliği: tuş yükselirken bırakılırsa yükselmeyi bir kez kes
            if (isJumping && !jumpHeld && !jumpCutDone && velocity.y > 0f)
            {
                velocity.y *= jumpCutMultiplier;
                jumpCutDone = true;
            }

            // --- Yerçekimi: düşerken daha güçlü + azami düşüş hızı ---
            body.gravityScale = velocity.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;
            if (velocity.y < -maxFallSpeed)
                velocity.y = -maxFallSpeed;

            body.linearVelocity = velocity;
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
            invulnerableLeft = dodgeInvulnerableTime;
            dodgeBufferLeft = 0f;

            // Dodge zıplamayı iptal eder; yeni zıplama için tuşa tekrar basılmalı.
            isJumping = false;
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
    }
}
