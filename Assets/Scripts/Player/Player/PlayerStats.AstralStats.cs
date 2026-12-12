using System;
using UnityEngine;

public partial class PlayerStats
{
    internal float? AstralWalkSpeed { get; private set; }

    internal void ApplyAstralStat(string id, int rank)
    {
        if (!AstralSkillCatalog.TryGetStatValue(id, rank, out float value)) return;

        switch (id)
        {
            case "health": UpgradeCapacity(ref currentHp, ref maxHp, value, HpUpdate, doNotRevive: true); break;
            case "mana": UpgradeCapacity(ref currentMana, ref maxMana, value, ManaUpdate); break;
            case "regen": ManaRegenPerSecond = value; break;
            case "stamina": UpgradeCapacity(ref currentFlightStamina, ref maxFlightStamina, value, FlightStaminaUpdate); break;
            case "recovery": FlightStaminaRegenPerSecond = value; break;
            case "walk": AstralWalkSpeed = value; break;
            case "flight": FlightSpeed = value; break;
            case "radius": RadiusAttack = value; break;
            case "speed": SpeedBulletInSecond = value; break;
            case "rate": SpeedAttackInSecond = value; break;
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
