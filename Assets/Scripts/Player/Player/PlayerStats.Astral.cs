public partial class PlayerStats
{
    private readonly PlayerSkills skills = new();

    internal int AstralRank(SkillId id) => skills.Rank(id);

    internal void CommitAstralRank(SkillId id, int rank)
    {
        skills.Commit(id, rank);
        if (AstralSkillCatalog.TryGetStatValue(id, rank, out float value))
            ApplyAstralStat(id, value);
    }
}
