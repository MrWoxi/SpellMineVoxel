using System.Collections.Generic;
using UnityEngine;

namespace SpellMineVoxel.Enemies.Navigation
{
    public sealed class EnemyPathService : MonoBehaviour
    {
        [Min(1)] public int expansionsPerFrame = 24;
        [Min(0.1f)] public float millisecondsPerFrame = 1.5f;
        private readonly LinkedList<EnemyAgent> queue = new LinkedList<EnemyAgent>();
        private readonly Dictionary<EnemyAgent, LinkedListNode<EnemyAgent>> pending =
            new Dictionary<EnemyAgent, LinkedListNode<EnemyAgent>>();
        public PhysicsNavigationWorld World { get; private set; }
        public int PendingRequests => pending.Count;
        public void Initialize(int mask) => World = new PhysicsNavigationWorld(mask);

        public void Request(EnemyAgent agent)
        {
            if (!pending.ContainsKey(agent)) pending.Add(agent, queue.AddLast(agent));
        }

        public void Cancel(EnemyAgent agent)
        {
            if (!pending.TryGetValue(agent, out var node)) return;
            queue.Remove(node); pending.Remove(agent);
        }

        private void Update()
        {
            if (Time.timeScale <= 0) return;
            double deadline = Time.realtimeSinceStartupAsDouble + millisecondsPerFrame * 0.001;
            for (int i = 0; i < expansionsPerFrame && queue.Count > 0; i++)
            {
                var node = queue.First;
                EnemyAgent agent = node.Value;
                queue.RemoveFirst();
                if (agent == null || !agent.isActiveAndEnabled)
                { pending.Remove(agent); continue; }
                bool finished = agent.StepPathSearch();
                if (finished) pending.Remove(agent);
                else queue.AddLast(node);
                if (Time.realtimeSinceStartupAsDouble >= deadline) break;
            }
        }
    }
}
