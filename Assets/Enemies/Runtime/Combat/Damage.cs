using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public enum Faction { Player, Enemy }

    public static class CombatLayers
    {
        public const int Enemy = 12;
    }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Faction Source;
        public readonly Vector3 Point;

        public DamageInfo(float amount, Faction source, Vector3 point)
        {
            Amount = amount;
            Source = source;
            Point = point;
        }
    }

    public interface IDamageable
    {
        Faction Faction { get; }
        void TakeDamage(DamageInfo damage);
    }
}
