using System.Collections.Generic;

public enum SkillId
{
    Core,
    Radius,
    Echo,
    Cluster,
    Acceleration,
    Nova,
    Speed,
    Rate,
    Ricochet,
    Multi,
    Burst,
    Luck,
    Alchemy,
    Jackpot,
    Stamina,
    Recovery,
    Walk,
    Health,
    Mana,
    Regen,
    Flight
}

internal sealed class PlayerSkills
{
    private readonly Dictionary<SkillId, int> astralRanks = new();

    internal int Rank(SkillId id) => astralRanks.TryGetValue(id, out int rank) ? rank : 0;

    internal void Commit(SkillId id, int rank) => astralRanks[id] = rank;
}
