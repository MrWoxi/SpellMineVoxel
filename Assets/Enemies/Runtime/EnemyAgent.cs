using System.Collections.Generic;
using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    public enum EnemyState { Chase, Attack, Guard }

    [RequireComponent(typeof(CharacterController), typeof(EnemyHealth))]
    public sealed class EnemyAgent : MonoBehaviour
    {
        private const float WaypointToleranceSquared = 0.0064f;
        private const float ArcherStandOffDistanceSquared = 2.8f * 2.8f;
        private const float RepathDistanceSquared = PathSearch.CellSize * PathSearch.CellSize;
        private const float ThinkInterval = 0.16f;
        private const int ProgressSteps = 12;
        [SerializeField] private EnemyDefinition definition;
        [SerializeField] private EnemyArrow arrowPrefab;
        [SerializeField] private EnemyWeaponMotion weaponMotion;
        [SerializeField] private Transform arrowLaunchPoint;
        public EnemyDefinition Definition => definition;
        public EnemyArrow ArrowPrefab => arrowPrefab;
        public Vector3 ArrowLaunchPosition => arrowLaunchPoint != null ? arrowLaunchPoint.position : Eye;
        public bool IsInitialized { get; private set; }
        public bool IsArmed => bomberAttack?.IsArmed == true;
        public EnemyState State { get; private set; }
        public int WorldMask { get; private set; }
        public Vector3 Eye => Definition != null && Definition.kind == EnemyKind.Bomber && motor != null
            ? motor.bounds.center
            : transform.position + Vector3.up * 1.4f;
        public bool LastAttackSucceeded { get; internal set; }
        internal event System.Action<EnemyAgent> Removed;
        private PlayerCombatTarget target;
        private CharacterController motor;
        private EnemyHealth health;
        private EnemyPathService paths;
        private IEnemyAttack attack;
        private BomberAttack bomberAttack;
        private List<NavigationWaypoint> route = new();
        private List<NavigationWaypoint> candidateRoute = new();
        private int waypoint;
        private Vector3 routeDestination;
        private Vector3 directDestination;
        private bool directPursuit;
        private float retryDirectAt;
        private float blockedFor;
        private float sidestepUntil;
        private int sidestepSide;
        private float nextThink, nextPath, nextAttack, verticalSpeed;
        private float attackReleaseAt = float.PositiveInfinity;
        private bool archerCanAttack;
        private bool pathPending;
        private PathSearch search;
        private Vector3 searchDestination;
        private int searchSteps;
        private bool searchRunning;
        private bool jumping;
        private JumpArc jump;
        private float jumpTime, nextJump;
        public bool IsJumping => jumping;
        public bool IsGrounded => motor != null && motor.isGrounded;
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
                    CancelRoute();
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
            this.paths = paths;
            this.attack = attack;
            bomberAttack = attack as BomberAttack;
            WorldMask = worldMask;
            motor = GetComponent<CharacterController>();
            health = GetComponent<EnemyHealth>();
            health.Initialize(definition.health);
            health.Died += NotifyRemoved;
            State = EnemyState.Chase;
            int phase = Mathf.Abs(GetEntityId().GetHashCode() % 13);
            nextThink = Time.time + phase * 0.01f;
            sidestepSide = phase % 2 == 0 ? 1 : -1;
            IsInitialized = true;
        }

        private void FixedUpdate()
        {
            if (!IsInitialized) return;
            if (IsArmed)
            {
                if (!bomberAttack.TryDetonate(this, target)) MoveWithGravity(Vector3.zero);
                return;
            }
            if (!HasLiveTarget)
            {
                attackReleaseAt = float.PositiveInfinity;
                weaponMotion?.Stop();
                jumping = false;
                CancelRoute();
                return;
            }
            if (jumping)
            {
                jumpTime = Mathf.Min(jump.Duration, jumpTime + Time.fixedDeltaTime);
                Vector3 delta = jump.PositionAt(jumpTime) - transform.position;
                CollisionFlags collision = motor.Move(delta);
                Face(jump.End - jump.Start);
                if ((collision & (CollisionFlags.Above | CollisionFlags.Sides)) != 0)
                {
                    // World may change in flight. Collision stops the jump; never teleport through it.
                    jumping = false;
                    verticalSpeed = 0;
                    CancelRoute();
                }
                else if (jumpTime >= jump.Duration)
                {
                    jumping = false; waypoint++; verticalSpeed = -2;
                    nextJump = Time.time + Definition.jumpCooldown;
                }
                return;
            }
            if (alertDistanceSquared > 0 && IsStandingGuard())
            {
                MoveWithGravity(Vector3.zero);
                return;
            }
            if (bomberAttack != null && bomberAttack.TryAttack(this, target)) return;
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
            Vector3 movement = Vector3.zero;
            bool holdingPosition = State == EnemyState.Attack || ArcherHoldsPosition();
            if (!holdingPosition && directPursuit)
            {
                movement = AdvanceToward(directDestination);
            }
            else if (!holdingPosition && waypoint < route.Count)
            {
                NavigationWaypoint point = route[waypoint];
                Vector3 next = point.Position;
                Vector3 delta = next - transform.position;
                delta.y = 0;
                if (point.RequiresJump)
                {
                    if (motor.isGrounded && Time.time >= nextJump)
                    {
                        // Recheck both support and the complete arc against live geometry.
                        if (paths.World.TryGround(next, 0.2f, 0.3f, out var landing) &&
                            paths.World.TryJump(transform.position, landing, Definition.jumpHeight,
                                Definition.jumpDistance, Definition.moveSpeed, out jump))
                        { jumping = true; jumpTime = 0; return; }
                        CancelRoute();
                    }
                }
                else if (delta.sqrMagnitude < WaypointToleranceSquared) waypoint++;
                else
                {
                    movement = AdvanceToward(next);
                }
            }
            if (holdingPosition) Face(target.AimPoint - Eye);
            MoveWithGravity(movement);
        }

        private Vector3 AdvanceToward(Vector3 destination)
        {
            Vector3 from = transform.position;
            Vector3 direction = destination - from;
            direction.y = 0;
            float distance = direction.magnitude;
            if (distance * distance <= WaypointToleranceSquared) return Vector3.zero;

            Face(direction);
            float step = Mathf.Min(Definition.moveSpeed * Time.fixedDeltaTime, distance);
            Vector3 advance = direction / distance * step;
            if (Time.time < sidestepUntil)
            {
                // A short supported detour lets a following guard move around a stalled ally.
                Vector3 side = Vector3.Cross(Vector3.up, advance) * sidestepSide;
                Vector3 detour = (side + advance * 0.2f) * 0.75f;
                if (paths.World.CanAdvance(from, from + detour)) return detour;
            }

            // Validate support against live terrain. CharacterController provides the wall sweep.
            if (paths.World.CanAdvance(from, from + advance)) return advance;

            CancelRoute();
            retryDirectAt = Time.time + 0.45f;
            nextThink = Time.time;
            return Vector3.zero;
        }

        private void MoveWithGravity(Vector3 movement)
        {
            verticalSpeed = motor.isGrounded ? -2 : Mathf.Max(-25, verticalSpeed + Physics.gravity.y * Time.fixedDeltaTime);
            Vector3 before = transform.position;
            motor.Move(movement + Vector3.up * (verticalSpeed * Time.fixedDeltaTime));
            Vector3 displacement = transform.position - before;
            displacement.y = 0;
            bool blocked = movement.sqrMagnitude > 0.0001f &&
                Vector3.Dot(movement, displacement) < movement.sqrMagnitude * 0.3f;
            blockedFor = blocked ? blockedFor + Time.fixedDeltaTime : 0f;
            if (blockedFor >= 0.24f && Time.time >= sidestepUntil)
            {
                blockedFor = 0;
                sidestepUntil = Time.time + 0.28f;
                sidestepSide = -sidestepSide;
            }
        }

        private void Think()
        {
            LastAttackSucceeded = false;
            bool canAttack = bomberAttack == null && attack.CanAttack(this, target);
            bool isArcher = Definition.kind == EnemyKind.Archer;
            archerCanAttack = isArcher && canAttack;
            bool attackReady = Time.time >= nextAttack;
            if (canAttack && (!isArcher || attackReady))
            {
                if (isArcher) State = EnemyState.Attack;
                else if (State != EnemyState.Attack) HoldPositionForAttack();
                if (attackReady) BeginAttack();
                return;
            }

            Vector3 destination = paths.GetPursuitDestination(target);
            bool targetMoved = (routeDestination - destination).sqrMagnitude > RepathDistanceSquared;
            if (State == EnemyState.Attack && waypoint < route.Count && targetMoved) CancelRoute();
            State = EnemyState.Chase;
            if (ArcherHoldsPosition())
            {
                if (directPursuit || pathPending || waypoint < route.Count) CancelRoute();
                return;
            }

            if (motor.isGrounded && Time.time >= retryDirectAt &&
                !Physics.Linecast(Eye, destination + Vector3.up * 0.9f, WorldMask, QueryTriggerInteraction.Ignore) &&
                paths.World.CanWalkToward(transform.position, destination))
            {
                if (!directPursuit) CancelRoute();
                directPursuit = true;
                directDestination = destination;
                return;
            }
            directPursuit = false;

            if (motor.isGrounded && !pathPending && Time.time >= nextPath && (waypoint >= route.Count || targetMoved) &&
                (destination - transform.position).sqrMagnitude > WaypointToleranceSquared)
            {
                pathPending = true;
                nextPath = Time.time + (waypoint >= route.Count ? 0.45f : 0.8f) + Random.Range(0, 0.12f);
                paths.Request(this);
            }
        }

        private bool ArcherHoldsPosition() => archerCanAttack &&
            (target.Feet - transform.position).sqrMagnitude <= ArcherStandOffDistanceSquared;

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
            CancelRoute();
        }

        public bool StepPathSearch()
        {
            if (jumping || !HasLiveTarget) { searchRunning = false; pathPending = false; return true; }
            if (!searchRunning)
            {
                searchDestination = paths.GetPursuitDestination(target);
                if (search == null) search = new PathSearch(paths.World, transform.position, searchDestination,
                    PathSearch.CellSize, Definition.jumpHeight, Definition.jumpDistance, Definition.moveSpeed);
                else search.Reset(transform.position, searchDestination, PathSearch.CellSize,
                    Definition.jumpHeight, Definition.jumpDistance, Definition.moveSpeed);
                searchRunning = true;
                searchSteps = 0;
            }
            search.Step();
            if (search.Status == PathStatus.Searching)
            {
                searchSteps++;
                if (waypoint >= route.Count && searchSteps % ProgressSteps == 0 &&
                    search.TryCopyProgressRoute(candidateRoute)) AcceptCandidateRoute();
                return false;
            }
            if (search.Status == PathStatus.Complete)
            {
                search.CopyRoute(candidateRoute);
                AcceptCandidateRoute();
            }
            else if (search.TryCopyPartialRoute(candidateRoute))
            {
                // Reach the closest available approach while the passage is blocked.
                AcceptCandidateRoute();
            }
            else
            {
                nextPath = Mathf.Max(nextPath, Time.time + 0.4f);
            }
            searchRunning = pathPending = false;
            return true;
        }

        private void AcceptCandidateRoute()
        {
            Vector3 current = transform.position;
            Vector3 destination = paths.GetPursuitDestination(target);
            float currentDistance = (current - destination).sqrMagnitude;
            if (candidateRoute.Count == 1 && currentDistance > RepathDistanceSquared)
                return;

            if ((searchDestination - destination).sqrMagnitude > RepathDistanceSquared)
            {
                float candidateDistance = (candidateRoute[^1].Position - destination).sqrMagnitude;
                if (candidateDistance >= currentDistance ||
                    (waypoint < route.Count && (route[^1].Position - destination).sqrMagnitude <= candidateDistance)) return;
            }

            int entry = 1;
            // The first point records where we were when the search began.
            if (candidateRoute.Count > 1)
            {
                if ((candidateRoute[0].Position - current).sqrMagnitude > RepathDistanceSquared * 0.25f)
                {
                    entry = -1;
                    // Rejoin a walkable segment without skipping any required jumps.
                    for (int i = 1; i < candidateRoute.Count && !candidateRoute[i].RequiresJump; i++)
                    {
                        Vector3 point = candidateRoute[i].Position;
                        if ((point - current).sqrMagnitude <= RepathDistanceSquared && paths.World.CanTraverse(current, point))
                            entry = i;
                    }
                    if (entry < 0) return;
                }
                else if (!candidateRoute[entry].RequiresJump && !paths.World.CanTraverse(current, candidateRoute[entry].Position))
                    return;
            }

            (route, candidateRoute) = (candidateRoute, route);
            waypoint = entry;
            routeDestination = searchDestination;
        }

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
            bomberAttack?.Cancel();
            weaponMotion?.Stop();
            jumping = false;
            verticalSpeed = 0;
            CancelRoute();
        }

        private void CancelRoute()
        {
            if (pathPending && paths != null) paths.Cancel(this);
            searchRunning = pathPending = false;
            directPursuit = false;
            route.Clear();
            waypoint = 0;
            nextPath = 0;
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 360 * Time.fixedDeltaTime);
        }

        private void OnDrawGizmosSelected()
        {
            if (Definition == null) return;
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(Eye, Definition.attackRange);
            Gizmos.color = Color.green;
            for (int i = waypoint; i + 1 < route.Count; i++)
                Gizmos.DrawLine(route[i].Position, route[i + 1].Position);
        }
    }
}
