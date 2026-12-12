namespace SpellMineVoxel.Enemies
{
    public interface IEnemyAttack
    {
        // A sensed target may be behind a wall: attacks must do their own obstruction check.
        bool CanAttack(EnemyAgent owner, PlayerCombatTarget target);
        bool TryAttack(EnemyAgent owner, PlayerCombatTarget target);
    }
}
