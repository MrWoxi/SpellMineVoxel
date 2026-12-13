namespace SpellMineVoxel.Enemies
{
    public interface IEnemyAttack
    {
        // A positive distance allows pursuit between attacks up to this limit.
        float StandOffDistance => 0f;
        bool UseBodyCenter => false;

        // Contact attacks check range every physics step and may continue after losing the target.
        bool TriggersOnContact => false;
        bool IsArmed => false;
        bool TryFinish(EnemyAgent owner, PlayerCombatTarget target) => false;
        void Cancel() { }

        // A sensed target may be behind a wall: attacks must do their own obstruction check.
        bool CanAttack(EnemyAgent owner, PlayerCombatTarget target);
        bool TryAttack(EnemyAgent owner, PlayerCombatTarget target);
    }
}
