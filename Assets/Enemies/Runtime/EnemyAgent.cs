using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public enum EnemyState { Chase, Attack, Guard }

    [RequireComponent(typeof(CharacterController), typeof(EnemyHealth))]
    public sealed class EnemyAgent : MonoBehaviour
    {
        private const float ThinkInterval = 0.16f;
        [SerializeField] private EnemyDefinition definition;
        [SerializeField] private EnemyArrow arrowPrefab;
        [SerializeField] private EnemyWeaponMotion weaponMotion;
        [SerializeField] private Transform arrowLaunchPoint;
        public EnemyDefinition Definition => definition;
        private int depthSteps;
        internal float AttackDamage => definition.damage * (1.25f + 0.125f * depthSteps);
        internal float MoveSpeed => definition.moveSpeed * (1.20f + 0.075f * depthSteps);
        public EnemyArrow ArrowPrefab => arrowPrefab;
        public Vector3 ArrowLaunchPosition => arrowLaunchPoint != null ? arrowLaunchPoint.position : Eye;
        public bool IsInitialized { get; private set; }
        public bool IsArmed => attack?.IsArmed == true;
        public EnemyState State { get; private set; }
        public int WorldMask { get; private set; }
        public Vector3 Eye => attack?.UseBodyCenter == true && motor != null
            ? motor.bounds.center
            : transform.position + Vector3.up * 1.4f;
        public bool LastAttackSucceeded { get; internal set; }
        internal event System.Action<EnemyAgent> Removed;
        private PlayerCombatTarget target;
        private CharacterController motor;
        private EnemyHealth health;
        private EnemyMovement movement;
        private IEnemyAttack attack;
        private float nextThink, nextAttack;
        private float attackReleaseAt = float.PositiveInfinity;
        private bool canAdvanceDuringCooldown;
        public bool IsJumping => movement?.IsJumping == true;
        public bool IsGrounded => movement?.IsGrounded == true;
        private bool HasLiveTarget => target != null && target.CanBeAttacked;
        private float alertDistanceSquared, nextAlertCheck;

        internal void StandGuard(float distance)
        {
            alertDistanceSquared = distance * distance;
            State = EnemyState.Guard;
        }

        private bool IsStandingGuard()
        {
            if (Time.time >= nextAlertCheck)
            {
                nextAlertCheck = Time.time + 0.35f;
                Vector3 feet = transform.position;
                float squared = (feet - target.Feet).sqrMagnitude;
                if (State == EnemyState.Guard)
                {
                    if (squared <= alertDistanceSquared && CaveSpawn.Floor(feet) == CaveSpawn.Floor(target.Feet) &&
                        !Physics.Linecast(Eye, target.AimPoint, WorldMask, QueryTriggerInteraction.Ignore))
                        State = EnemyState.Chase;
                }
                else if (squared > alertDistanceSquared * 2.25f || CaveSpawn.Floor(target.Feet) == 0)
                {
                    attackReleaseAt = float.PositiveInfinity;
                    weaponMotion?.Stop();
                    movement.Stop();
                    State = EnemyState.Guard;
                }
            }
            return State == EnemyState.Guard;
        }

        public void Initialize(PlayerCombatTarget target,
            EnemyPathService paths, IEnemyAttack attack, int worldMask)
        {
            if (IsInitialized || definition == null || paths == null || attack == null) return;
            this.target = target;
            this.attack = attack;
            WorldMask = worldMask;
            motor = GetComponent<CharacterController>();
            health = GetComponent<EnemyHealth>();
            // Keep the spawn floor throughout pursuit, including jumps between halls.
            depthSteps = Mathf.Clamp(CaveSpawn.Floor(transform.position) - 1, 0, 4);
            AddHitbox(motor);
            health.Initialize(definition.health);
            health.Died += NotifyRemoved;
            State = EnemyState.Chase;
            int phase = Mathf.Abs(GetEntityId().GetHashCode() % 13);
            nextThink = Time.time + phase * 0.01f;
            movement = new EnemyMovement(this, motor, paths, target, phase);
            IsInitialized = true;
        }

        // The visuals are scaled by 1.5. Keep the smaller motor for cave navigation.
        internal static void AddHitbox(CharacterController controller)
        {
            var hitbox = controller.gameObject.AddComponent<CapsuleCollider>();
            hitbox.isTrigger = true;
            hitbox.height = controller.height * 1.5f;
            hitbox.radius = controller.radius * 1.5f;
            hitbox.center = controller.center + Vector3.up * ((hitbox.height - controller.height) * 0.5f);
        }

        private void FixedUpdate()
        {
            if (!IsInitialized) return;
            if (IsArmed)
            {
                if (!attack.TryFinish(this, target)) movement.Stay();
                return;
            }
            if (!HasLiveTarget)
            {
                attackReleaseAt = float.PositiveInfinity;
                weaponMotion?.Stop();
                movement.Stop();
                return;
            }
            if (IsJumping)
            {
                movement.StepJump();
                return;
            }
            if (alertDistanceSquared > 0 && IsStandingGuard())
            {
                movement.Stay();
                return;
            }
            if (attack.TriggersOnContact && attack.TryAttack(this, target)) return;
            if (Time.time >= attackReleaseAt)
            {
                attackReleaseAt = float.PositiveInfinity;
                if (weaponMotion != null) weaponMotion.ApplyReleasePose();
                LastAttackSucceeded = attack.TryAttack(this, target);
                if (!isActiveAndEnabled || !HasLiveTarget) return;
            }
            if (Time.time >= nextThink && (weaponMotion == null || !weaponMotion.IsPlaying))
            {
                nextThink = Time.time + ThinkInterval;
                Think();
                if (!isActiveAndEnabled || !HasLiveTarget) return;
            }
            if (State == EnemyState.Attack || ShouldKeepDistance())
                movement.Stay(faceTarget: true);
            else
            {
                movement.Follow();
                if (movement.NeedsReplan) nextThink = Time.time;
            }
        }

        private void Think()
        {
            LastAttackSucceeded = false;
            bool canAttack = !attack.TriggersOnContact && attack.CanAttack(this, target);
            canAdvanceDuringCooldown = canAttack && attack.StandOffDistance > 0;
            bool attackReady = Time.time >= nextAttack;
            if (canAttack && (!canAdvanceDuringCooldown || attackReady))
            {
                if (canAdvanceDuringCooldown) State = EnemyState.Attack;
                else if (State != EnemyState.Attack) HoldPositionForAttack();
                if (attackReady) BeginAttack();
                return;
            }

            bool leavingAttack = State == EnemyState.Attack;
            State = EnemyState.Chase;
            if (ShouldKeepDistance()) movement.Stop();
            else movement.Pursue(leavingAttack);
        }

        private bool ShouldKeepDistance() => canAdvanceDuringCooldown &&
            (target.Feet - transform.position).sqrMagnitude <= attack.StandOffDistance * attack.StandOffDistance;

        private void BeginAttack()
        {
            nextAttack = Time.time + Mathf.Max(0.1f, Definition.attackInterval);
            if (weaponMotion != null && weaponMotion.isActiveAndEnabled)
            {
                weaponMotion.Play();
                attackReleaseAt = Time.time + weaponMotion.ReleaseDelay;
            }
            else
            {
                LastAttackSucceeded = attack.TryAttack(this, target);
            }
        }

        internal void HoldPositionForAttack()
        {
            State = EnemyState.Attack;
            movement.Stop();
        }

        public bool StepPathSearch() => movement?.StepPathSearch() ?? true;

        internal void Despawn()
        {
            gameObject.SetActive(false);
            NotifyRemoved();
            Destroy(gameObject);
        }

        private void NotifyRemoved() => Removed?.Invoke(this);

        private void OnDestroy()
        {
            if (health != null) health.Died -= NotifyRemoved;
            NotifyRemoved();
        }

        private void OnDisable()
        {
            attackReleaseAt = float.PositiveInfinity;
            attack?.Cancel();
            weaponMotion?.Stop();
            movement?.Reset();
        }

        private void OnDrawGizmosSelected()
        {
            if (Definition == null) return;
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(Eye, Definition.attackRange);
            movement?.DrawRoute();
        }
    }
}
