using UnityEngine;

namespace KulVeKum.Core
{
    /// <summary>
    /// Time.timeScale'i tek yerden yönetir: hit-stop (tam donma) ve yavaşlatma (slow-motion).
    /// İkisi çakışırsa hit-stop önceliklidir. Süreler gerçek zamanla (unscaled) sayılır.
    /// Sahneye bir şey eklemek gerekmez: ilk çağrıda gizli bir runner oluşturur.
    /// Kullanım: TimeController.HitStop(0.08f); TimeController.SlowMotion(0.25f, 0.5f);
    /// </summary>
    public static class TimeController
    {
        private static Runner runner;
        private static float hitStopUntil;
        private static float slowUntil;
        private static float slowScale = 1f;
        private static float lastApplied = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            runner = null;
            hitStopUntil = 0f;
            slowUntil = 0f;
            slowScale = 1f;
            lastApplied = 1f;
        }

        public static bool IsHitStopped => Time.unscaledTime < hitStopUntil;
        public static bool IsSlowMotion => Time.unscaledTime < slowUntil;

        /// <summary>Oyunu verilen gerçek süre kadar dondurur. Üst üste çağrılar süreyi uzatmaz, en geç bitişi alır.</summary>
        public static void HitStop(float duration)
        {
            if (duration <= 0f)
                return;
            EnsureRunner();
            hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + duration);
            Apply();
        }

        /// <summary>Oyunu verilen gerçek süre boyunca 'scale' hızında oynatır.</summary>
        public static void SlowMotion(float scale, float duration)
        {
            if (duration <= 0f)
                return;
            EnsureRunner();
            slowScale = Mathf.Clamp(scale, 0.01f, 1f);
            slowUntil = Mathf.Max(slowUntil, Time.unscaledTime + duration);
            Apply();
        }

        private static void Apply()
        {
            float now = Time.unscaledTime;
            float desired = now < hitStopUntil ? 0f : now < slowUntil ? slowScale : 1f;
            // Sadece kendi istediğimiz değer değişince yaz: dışarıdan ayarlanan timeScale'i ezmeyelim.
            if (!Mathf.Approximately(desired, lastApplied))
            {
                Time.timeScale = desired;
                lastApplied = desired;
            }
        }

        private static void EnsureRunner()
        {
            if (runner != null)
                return;
            var go = new GameObject("[TimeController]") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        private class Runner : MonoBehaviour
        {
            private void Update() => Apply();

            private void OnDestroy()
            {
                if (!Mathf.Approximately(lastApplied, 1f))
                    Time.timeScale = 1f;
                lastApplied = 1f;
            }
        }
    }
}
