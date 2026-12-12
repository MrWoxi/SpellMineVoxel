using System.Collections.Generic;
using UnityEngine;

namespace SpellMineVoxel.Enemies.Navigation
{
    public enum PathStatus { Searching, Complete, Unreachable, BudgetExceeded }

    // Incremental A*: Step expands ONE node. No Unity objects or async worker threads here.
    public sealed class PathSearch
    {
        public const float CellSize = 1f;
        private const float VoxelCenter = CellSize * 0.5f;
        private const int MaxNodes = 768;
        private const int MaxJumpSpan = 3;
        private const float MaxDistance = 45;
        private const float MinPartialProgress = 0.1f;
        private readonly INavigationWorld world;
        private Vector3 goal;
        private Vector3 origin;
        private float goalRadius;
        private float jumpHeight, jumpDistance, speed;
        private readonly Dictionary<Vector3Int, Node> nodes = new Dictionary<Vector3Int, Node>();
        private readonly List<Entry> heap = new List<Entry>();
        private readonly List<Node> pool = new List<Node>();
        private int usedNodes;
        private Node end;
        private Node partialEnd;
        private float partialDistance;
        private float startDistance;
        public PathStatus Status { get; private set; } = PathStatus.Searching;

        private sealed class Node
        {
            public Vector3 Position;
            public float Cost = float.PositiveInfinity;
            public Node Parent;
            public bool Closed;
            public bool Jump;
        }
        private readonly struct Entry
        {
            public readonly Node Node;
            public readonly float Score;
            public Entry(Node node, float score) { Node = node; Score = score; }
        }

        public PathSearch(INavigationWorld world, Vector3 start, Vector3 goal, float goalRadius,
            float jumpHeight = 0, float jumpDistance = 0, float speed = 3)
        {
            this.world = world;
            Reset(start, goal, goalRadius, jumpHeight, jumpDistance, speed);
        }

        // Retain dictionaries, heap capacity and node objects between requests.
        public void Reset(Vector3 start, Vector3 goal, float goalRadius,
            float jumpHeight = 0, float jumpDistance = 0, float speed = 3)
        {
            nodes.Clear(); heap.Clear(); usedNodes = 0; end = null;
            partialEnd = null;
            partialDistance = float.PositiveInfinity;
            Status = PathStatus.Searching;
            this.goal = goal;
            this.goalRadius = Mathf.Max(0.3f, goalRadius);
            this.jumpHeight = jumpHeight; this.jumpDistance = jumpDistance; this.speed = speed;
            origin = start;
            if (!world.TryGround(start, 0.5f, 2, out var feet))
            { Status = PathStatus.Unreachable; return; }
            Node first = Acquire(feet); first.Cost = 0;
            // Small differences near the last waypoint should not start another approach.
            startDistance = Vector3.Distance(feet, goal);
            partialDistance = startDistance - MinPartialProgress;

            if (Heuristic(feet) == 0)
            {
                Push(new Entry(first, 0));
                return;
            }

            // Chunk vertices are at integer coordinates and the air cells share that lattice.
            // Collider-only levels can also have narrow passages centered on integer coordinates.
            if (!TryConnectStart(first, VoxelCenter) && !TryConnectStart(first, 0))
                Status = PathStatus.Unreachable;
        }

        private bool TryConnectStart(Node first, float offset)
        {
            Vector3 feet = first.Position;
            float left = Mathf.Floor(feet.x - offset) + offset;
            float back = Mathf.Floor(feet.z - offset) + offset;
            if (feet.x == left && feet.z == back)
            {
                nodes.Add(Key(feet), first);
                Push(new Entry(first, Heuristic(feet)));
                return true;
            }

            for (int dx = 0; dx <= 1; dx++)
            for (int dz = 0; dz <= 1; dz++)
            {
                Vector3 near = new Vector3(left + dx * CellSize, feet.y, back + dz * CellSize);
                if (world.TryGround(near, PhysicsNavigationWorld.StepHeight, 1.1f, out var next) &&
                    world.CanTraverse(feet, next)) AddEdge(first, next, false);
            }
            return nodes.Count > 0;
        }

        private Node Acquire(Vector3 position)
        {
            if (usedNodes == pool.Count) pool.Add(new Node());
            Node node = pool[usedNodes++];
            node.Position = position; node.Cost = float.PositiveInfinity;
            node.Parent = null; node.Closed = false; node.Jump = false;
            return node;
        }

        private Vector3Int Key(Vector3 p) => new Vector3Int(
            Mathf.FloorToInt(p.x), Mathf.RoundToInt(p.y * 2), Mathf.FloorToInt(p.z));

        private float Heuristic(Vector3 p) => Mathf.Max(0, Vector3.Distance(p, goal) - goalRadius);

        public void Step()
        {
            if (Status != PathStatus.Searching) return;
            Node current = null;
            while (heap.Count > 0 && current == null)
            {
                Node candidate = Pop().Node;
                if (!candidate.Closed) current = candidate;
            }
            if (current == null) { Status = PathStatus.Unreachable; return; }
            current.Closed = true;
            float distance = Vector3.Distance(current.Position, goal);
            if (distance <= goalRadius)
            { end = current; Status = PathStatus.Complete; return; }
            if (TryConnectGoal(current)) return;
            if (current.Parent != null && distance < partialDistance)
            {
                partialEnd = current;
                partialDistance = distance;
            }

            var jumpWorld = world as IJumpNavigationWorld;
            bool canJump = jumpHeight > 0 && jumpWorld != null;
            int jumpSpan = canJump ? Mathf.Clamp(Mathf.FloorToInt(jumpDistance / CellSize), 1, MaxJumpSpan) : 1;
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                bool diagonal = dx != 0 && dz != 0;
                Vector3 offset = new Vector3(dx * CellSize, 0, dz * CellSize);
                Vector3 previous = current.Position;
                bool walkable = true;
                int maxSpan = diagonal ? 1 : jumpSpan;
                for (int span = 1; span <= maxSpan; span++)
                {
                    Vector3 near = current.Position + offset * span;
                    if ((near - origin).sqrMagnitude > MaxDistance * MaxDistance ||
                        !world.TryGround(near, canJump ? jumpHeight : PhysicsNavigationWorld.StepHeight,
                            canJump ? jumpHeight : 1.1f, out var next))
                    {
                        walkable = false;
                        continue;
                    }

                    walkable = walkable && world.CanTraverse(previous, next);
                    previous = next;
                    // A chain of ordinary edges is cheaper than an arc over the same ground.
                    if (walkable && span > 1) continue;
                    if (walkable && diagonal && !CanWalkDiagonal(current.Position, offset)) continue;
                    if (!walkable && (!canJump || !jumpWorld.TryJump(current.Position, next,
                        jumpHeight, jumpDistance, speed, out _))) continue;
                    if (!AddEdge(current, next, !walkable)) return;
                }
            }
        }

        private bool TryConnectGoal(Node current)
        {
            // Small goal radii may not reach a cell center, even on unobstructed ground.
            if ((current.Position - goal).sqrMagnitude > CellSize * CellSize ||
                (goal - origin).sqrMagnitude > MaxDistance * MaxDistance) return false;
            Vector3 near = new Vector3(goal.x, current.Position.y, goal.z);
            if (!world.TryGround(near, PhysicsNavigationWorld.StepHeight, 1.1f, out var feet) ||
                Heuristic(feet) > 0 || !world.CanTraverse(current.Position, feet)) return false;
            end = Acquire(feet);
            end.Parent = current;
            Status = PathStatus.Complete;
            return true;
        }

        private bool CanWalkDiagonal(Vector3 from, Vector3 offset)
        {
            // Both orthogonal neighbors must have a supported walking edge.
            return world.TryGround(from + new Vector3(offset.x, 0, 0),
                    PhysicsNavigationWorld.StepHeight, 1.1f, out var sideA) &&
                world.TryGround(from + new Vector3(0, 0, offset.z),
                    PhysicsNavigationWorld.StepHeight, 1.1f, out var sideB) &&
                world.CanTraverse(from, sideA) && world.CanTraverse(from, sideB);
        }

        private bool AddEdge(Node current, Vector3 next, bool jump)
        {
            Vector3Int key = Key(next);
            if (!nodes.TryGetValue(key, out Node node))
            {
                if (nodes.Count >= MaxNodes)
                { Status = PathStatus.BudgetExceeded; return false; }
                node = Acquire(next);
                nodes.Add(key, node);
            }
            float cost = current.Cost + Vector3.Distance(current.Position, next) + (jump ? 2 : 0);
            if (node.Closed || cost >= node.Cost) return true;
            node.Cost = cost;
            node.Parent = current;
            node.Jump = jump;
            Push(new Entry(node, cost + Heuristic(next)));
            return true;
        }

        public void CopyPath(List<Vector3> destination)
        {
            destination.Clear();
            if (Status != PathStatus.Complete) return;
            for (Node n = end; n != null; n = n.Parent) destination.Add(n.Position);
            destination.Reverse();
        }

        public void CopyRoute(List<NavigationWaypoint> destination)
        {
            destination.Clear();
            if (Status == PathStatus.Complete) CopyRouteFrom(end, destination);
        }

        public bool TryCopyPartialRoute(List<NavigationWaypoint> destination)
        {
            destination.Clear();
            if (partialEnd == null || (Status != PathStatus.Unreachable && Status != PathStatus.BudgetExceeded))
                return false;

            CopyRouteFrom(partialEnd, destination);
            return true;
        }

        internal bool TryCopyProgressRoute(List<NavigationWaypoint> destination)
        {
            if (Status != PathStatus.Searching || partialEnd == null || startDistance - partialDistance < CellSize)
                return false;
            CopyRouteFrom(partialEnd, destination);
            return true;
        }

        private static void CopyRouteFrom(Node last, List<NavigationWaypoint> destination)
        {
            for (Node n = last; n != null; n = n.Parent)
                destination.Add(new NavigationWaypoint(n.Position, n.Jump));
            destination.Reverse();
        }

        private void Push(Entry entry)
        {
            int i = heap.Count;
            heap.Add(entry);
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (heap[parent].Score <= entry.Score) break;
                heap[i] = heap[parent]; i = parent;
            }
            heap[i] = entry;
        }

        private Entry Pop()
        {
            Entry result = heap[0];
            Entry last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return result;
            int i = 0;
            while (i * 2 + 1 < heap.Count)
            {
                int child = i * 2 + 1;
                if (child + 1 < heap.Count && heap[child + 1].Score < heap[child].Score) child++;
                if (last.Score <= heap[child].Score) break;
                heap[i] = heap[child]; i = child;
            }
            heap[i] = last;
            return result;
        }
    }
}
