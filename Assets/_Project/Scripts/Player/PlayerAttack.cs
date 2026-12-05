using System;
using System.Collections.Generic;
using KulVeKum.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KulVeKum.Player
{
    /// <summary>
    /// Kılıç saldırısı: 3'lü kombo, yön tuşuna göre yan / yukarı / (havada) aşağı vuruş.
    /// Aşamalar: hazırlık (windup) → vuruş (active, isabet kontrolü) → toparlanma (recovery).
    /// Dodge her aşamada saldırıyı iptal eder. Havada aşağı vuruş isabet ederse oyuncu seker (pogo).
    /// Input: Player/Attack (sol tık, J, Enter, gamepad X/Kare).
    /// </summary>
    [RequireComponent(typeof(PlayerController2D))]
    public class PlayerAttack : MonoBehaviour
    {
        private enum Phase { Idle, Windup, Active, Recovery }

        [Header("Zamanlama (sn)")]
        [SerializeField] private float windupTime = 0.05f;
        [SerializeField] private float activeTime = 0.1f;
        [SerializeField] private float recoveryTime = 0.16f;
        [Tooltip("Saldırı bitmeden basılan saldırı bu süre kadar hatırlanır.")]
        [SerializeField] private float inputBuffer = 0.15f;

        [Header("Kombo")]
        [SerializeField] private int maxCombo = 3;
        [Tooltip("Savurma bittikten sonra komboyu sürdürmek için kalan süre.")]
        [SerializeField] private float comboWindow = 0.25f;
        [SerializeField] private float finisherDamageMultiplier = 2f;
        [SerializeField] private float finisherKnockbackMultiplier = 1.8f;
        [Tooltip("Son vuruşun toparlanması bu kadar uzun sürer (güçlü vuruşun bedeli).")]
        [SerializeField] private float finisherRecoveryMultiplier = 1.6f;

        [Header("Vuruş")]
        [SerializeField] private float damage = 1f;
        [SerializeField] private float knockback = 6f;
        [Tooltip("Yan vuruş kutusu (genişlik, yükseklik) ve oyuncu merkezinden uzaklığı.")]
        [SerializeField] private Vector2 sideHitbox = new Vector2(1.7f, 1.3f);
        [SerializeField] private float sideOffset = 1.05f;
        [Tooltip("Yukarı / aşağı vuruş kutusu (genişlik, yükseklik) ve uzaklığı.")]
        [SerializeField] private Vector2 verticalHitbox = new Vector2(1.4f, 1.6f);
        [SerializeField] private float verticalOffset = 1.25f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Hareket")]
        [Tooltip("Yerde saldırırken yürüme hız çarpanı (havada etkilenmez).")]
        [Range(0f, 1f)]
        [SerializeField] private float groundMoveMultiplier = 0.35f;
        [Tooltip("Havada aşağı vuruş isabet edince yukarı sekme süresi (sn).")]
        [SerializeField] private float pogoRiseTime = 0.12f;

        [Header("Görsel (opsiyonel)")]
        [Tooltip("Vuruş anında açılıp vuruş kutusuna yerleşen çocuk obje (kılıç izi).")]
        [SerializeField] private Transform slashVisual;

        /// <summary>Savurma başladı: yön ve kombo sırası (0, 1, 2).</summary>
        public event Action<Vector2, int> AttackStarted;
        /// <summary>Bir hedefe isabet etti.</summary>
        public event Action<IDamageable, HitInfo> HitLanded;

        public bool IsAttacking => phase != Phase.Idle;
        public int ComboIndex => comboIndex;
        /// <summary>Lanet / miras bonusları için hasar çarpanı.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        private PlayerController2D controller;
        private InputAction attackAction;
        private InputAction moveAction;

        private Phase phase = Phase.Idle;
        private float phaseTimeLeft;
        private float bufferLeft;
        private float comboWindowLeft;
        private int comboIndex;
        private Vector2 attackDirection = Vector2.right;

        private readonly List<Collider2D> overlapResults = new List<Collider2D>(16);
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();
        private ContactFilter2D hitFilter;

        private bool IsFinisher => comboIndex >= maxCombo - 1;

        private void Awake()
        {
            controller = GetComponent<PlayerController2D>();
            attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
            moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);

            hitFilter = new ContactFilter2D();
            hitFilter.SetLayerMask(hitMask);
            hitFilter.useTriggers = true; // kuklalar, taretler, mermiler trigger olabilir

            ShowSlash(false);
        }

        private void OnEnable()
        {
            attackAction.Enable();
            attackAction.performed += OnAttackPerformed;
            controller.DodgeStarted += OnDodgeStarted;
        }

        private void OnDisable()
        {
            attackAction.performed -= OnAttackPerformed;
            controller.DodgeStarted -= OnDodgeStarted;
            Cancel();
        }

        private void OnAttackPerformed(InputAction.CallbackContext _) => bufferLeft = inputBuffer;

        private void OnDodgeStarted(Vector2 _) => Cancel();

        private void Update()
        {
            float dt = Time.deltaTime;
            bufferLeft -= dt;
            comboWindowLeft -= dt;

            if (controller.IsControlLocked)
                Cancel();

            switch (phase)
            {
                case Phase.Idle:
                    if (bufferLeft > 0f && CanStart())
                        StartSwing(comboWindowLeft > 0f ? (comboIndex + 1) % maxCombo : 0);
                    break;

                case Phase.Windup:
                    phaseTimeLeft -= dt;
                    if (phaseTimeLeft <= 0f)
                    {
                        phase = Phase.Active;
                        phaseTimeLeft = activeTime;
                        ShowSlash(true);
                    }
                    break;

                case Phase.Active:
                    CheckHits();
                    phaseTimeLeft -= dt;
                    if (phaseTimeLeft <= 0f)
                    {
                        phase = Phase.Recovery;
                        phaseTimeLeft = recoveryTime * (IsFinisher ? finisherRecoveryMultiplier : 1f);
                        ShowSlash(false);
                    }
                    break;

                case Phase.Recovery:
                    // Toparlanmada basılan saldırı sonraki komboya geçer (son vuruştan sonra baştan başlar).
                    if (bufferLeft > 0f && !IsFinisher && CanStart())
                    {
                        StartSwing(comboIndex + 1);
                        break;
                    }
                    phaseTimeLeft -= dt;
                    if (phaseTimeLeft <= 0f)
                    {
                        phase = Phase.Idle;
                        comboWindowLeft = IsFinisher ? 0f : comboWindow;
                    }
                    break;
            }

            controller.SpeedMultiplier = IsAttacking && controller.IsGrounded ? groundMoveMultiplier : 1f;
        }

        private bool CanStart() => !controller.IsDodging && !controller.IsControlLocked;

        private void StartSwing(int index)
        {
            comboIndex = Mathf.Clamp(index, 0, maxCombo - 1);
            bufferLeft = 0f;
            hitThisSwing.Clear();

            // Yön: yukarı tuşu → yukarı, havada aşağı tuşu → aşağı (pogo), yoksa baktığı yön.
            Vector2 input = moveAction.ReadValue<Vector2>();
            if (input.y > 0.5f)
                attackDirection = Vector2.up;
            else if (input.y < -0.5f && !controller.IsGrounded)
                attackDirection = Vector2.down;
            else
                attackDirection = new Vector2(controller.FacingSign, 0f);

            phase = Phase.Windup;
            phaseTimeLeft = windupTime;
            AttackStarted?.Invoke(attackDirection, comboIndex);
        }

        private void Cancel()
        {
            if (phase == Phase.Idle)
                return;
            phase = Phase.Idle;
            comboWindowLeft = 0f;
            ShowSlash(false);
            controller.SpeedMultiplier = 1f;
        }

        private void GetHitbox(out Vector2 center, out Vector2 size)
        {
            bool vertical = attackDirection.y != 0f;
            size = vertical ? verticalHitbox : sideHitbox;
            center = (Vector2)transform.position + attackDirection * (vertical ? verticalOffset : sideOffset);
        }

        private void CheckHits()
        {
            GetHitbox(out Vector2 center, out Vector2 size);
            int count = Physics2D.OverlapBox(center, size, 0f, hitFilter, overlapResults);
            bool pogo = false;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = overlapResults[i];
                if (col.transform == transform || col.transform.IsChildOf(transform))
                    continue;

                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || !hitThisSwing.Add(target))
                    continue;

                float amount = damage * DamageMultiplier * (IsFinisher ? finisherDamageMultiplier : 1f);
                float push = knockback * (IsFinisher ? finisherKnockbackMultiplier : 1f);
                var hit = new HitInfo(amount, attackDirection, push, gameObject, IsFinisher);

                if (target.TakeHit(hit))
                {
                    HitLanded?.Invoke(target, hit);
                    if (attackDirection.y < 0f)
                        pogo = true;
                }
            }

            // Pogo: havada aşağı vuruş bir şeye değdi → sek, dodge hakkı yenilensin.
            if (pogo && !controller.IsGrounded)
                controller.Bounce(pogoRiseTime);
        }

        private void ShowSlash(bool visible)
        {
            if (slashVisual == null)
                return;
            slashVisual.gameObject.SetActive(visible);
            if (!visible)
                return;

            GetHitbox(out Vector2 center, out Vector2 size);
            slashVisual.position = center;
            slashVisual.localScale = new Vector3(size.x, size.y, 1f);
        }

        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || phase != Phase.Active)
                return;
            GetHitbox(out Vector2 center, out Vector2 size);
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(center, size);
        }
    }
}
