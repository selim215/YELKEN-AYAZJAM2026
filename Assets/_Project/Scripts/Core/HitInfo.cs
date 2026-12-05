using UnityEngine;

namespace KulVeKum.Core
{
    /// <summary>Bir vuruşun bilgisi. İleride lanet sistemi için IsCursed gibi alanlar buraya eklenir.</summary>
    public readonly struct HitInfo
    {
        public readonly float Amount;
        /// <summary>Vuruş yönü (normalize).</summary>
        public readonly Vector2 Direction;
        /// <summary>Geri itme hızı.</summary>
        public readonly float Knockback;
        public readonly GameObject Source;
        /// <summary>Kombonun son (güçlü) vuruşu mu.</summary>
        public readonly bool IsFinisher;

        public HitInfo(float amount, Vector2 direction, float knockback, GameObject source, bool isFinisher)
        {
            Amount = amount;
            Direction = direction;
            Knockback = knockback;
            Source = source;
            IsFinisher = isFinisher;
        }
    }
}
