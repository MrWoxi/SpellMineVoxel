using System.Collections.Generic;
using SpellMineVoxel.Enemies.Navigation;
using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    internal sealed class EnemyMovement
    {
        private const float WaypointToleranceSquared = 0.0064f;
        private const float RepathDistanceSquared = PathSearch.CellSize * PathSearch.CellSize;
        private const int ProgressSteps = 12;

        private readonly EnemyAgent owner;
        private readonly Transform transform;
        private readonly CharacterController motor;
        private readonly EnemyPathService paths;
        private readonly PlayerCombatTarget target;
        private EnemyDefinition Definition => owner.Definition;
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
        private float nextPath, verticalSpeed;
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
        public bool NeedsReplan { get; private set; }

        public EnemyMovement(EnemyAgent owner, CharacterController motor, EnemyPathService paths,
            PlayerCombatTarget target, int phase)
        {
            this.owner = owner;
            transform = owner.transform;
            this.motor = motor;
            this.paths = paths;
            this.target = target;
            sidestepSide = phase % 2 == 0 ? 1 : -1;
        }

        public void StepJump()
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
        }

        public void Follow()
        {
            Vector3 movement = Vector3.zero;
            if (directPursuit)
            {
                movement = AdvanceToward(directDestination);
            }
            else if (waypoint < route.Count)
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
            MoveWithGravity(movement);
        }

        public void Stay(bool faceTarget = false)
        {
            if (faceTarget) Face(target.AimPoint - owner.Eye);
            MoveWithGravity(Vector3.zero);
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
            NeedsReplan = true;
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

        public void Pursue(bool leavingAttack)
        {
            NeedsReplan = false;
            Vector3 destination = paths.GetPursuitDestination(target);
            bool targetMoved = (routeDestination - destination).sqrMagnitude > RepathDistanceSquared;
            if (leavingAttack && waypoint < route.Count && targetMoved) CancelRoute();

            if (motor.isGrounded && Time.time >= retryDirectAt &&
                !Physics.Linecast(owner.Eye, destination + Vector3.up * 0.9f, owner.WorldMask, QueryTriggerInteraction.Ignore) &&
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
                paths.Request(owner);
            }
        }

        public bool StepPathSearch()
        {
            if (jumping || target == null || !target.CanBeAttacked) { searchRunning = false; pathPending = false; return true; }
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
            if (candidateRoute.Count == 0) return;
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

        public void Reset()
        {
            verticalSpeed = 0;
            Stop();
        }

        public void Stop()
        {
            jumping = false;
            CancelRoute();
        }

        private void CancelRoute()
        {
            if (pathPending && paths != null) paths.Cancel(owner);
            searchRunning = pathPending = false;
            directPursuit = false;
            route.Clear();
            waypoint = 0;
            NeedsReplan = false;
            nextPath = 0;
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 360 * Time.fixedDeltaTime);
        }

        public void DrawRoute()
        {
            Gizmos.color = Color.green;
            for (int i = waypoint; i + 1 < route.Count; i++)
                Gizmos.DrawLine(route[i].Position, route[i + 1].Position);
        }
    }
}
