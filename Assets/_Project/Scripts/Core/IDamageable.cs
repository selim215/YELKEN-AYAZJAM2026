namespace KulVeKum.Core
{
    /// <summary>Oyuncunun kılıcıyla vurulabilen her şey: düşman, kukla, taret, mermi.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        /// <summary>Vuruşu uygular. Vuruş "tuttuysa" (hit-stop / sekme verilecekse) true döner.</summary>
        bool TakeHit(in HitInfo hit);
    }
}
