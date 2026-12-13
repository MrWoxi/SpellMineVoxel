using System;
using UnityEngine;

public partial class PlayerStats
{
    internal float? AstralWalkSpeed { get; private set; }

    private void ApplyAstralStat(SkillId id, float value)
    {
        switch (id)
        {
            case SkillId.Health: UpgradeCapacity(ref currentHp, ref maxHp, value, HealthChanged, doNotRevive: true); break;
            case SkillId.Mana: UpgradeCapacity(ref currentMana, ref maxMana, value, ManaChanged); break;
            case SkillId.Regen: ManaRegenPerSecond = value; break;
            case SkillId.Stamina: UpgradeCapacity(ref currentFlightStamina, ref maxFlightStamina, value, FlightStaminaChanged); break;
            case SkillId.Recovery: FlightStaminaRegenPerSecond = value; break;
            case SkillId.Walk: AstralWalkSpeed = value; break;
            case SkillId.Flight: FlightSpeed = value; break;
            case SkillId.Radius: RadiusAttack = value; break;
            case SkillId.Speed: SpeedBulletInSecond = value; break;
            case SkillId.Rate: SpeedAttackInSecond = value; break;
        }
    }

    private static void UpgradeCapacity(ref float current, ref float maximum, float value,
        Action<float, float> changed, bool doNotRevive = false)
    {
        if (!IsPositive(value) || maximum == value) return;

        // Unlock the gained capacity immediately without clearing existing damage or spent mana.
        if (!doNotRevive || current > 0f)
            current = Mathf.Clamp(current + Mathf.Max(0f, value - maximum), 0f, value);
        maximum = value;
        changed?.Invoke(current, maximum);
    }
}
