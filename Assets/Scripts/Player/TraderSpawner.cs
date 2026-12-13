using System.Collections.Generic;
using UnityEngine;

internal sealed class TraderSpawner
{
    private readonly List<Trader> traders = new();
    private float nextTraderSpawnTime;
    private readonly float traderSpawnInterval;
    private readonly float traderMinSpawnDistance;
    private readonly float traderMaxSpawnDistance;
    private readonly float traderNearbyDistance;
    private readonly float traderDespawnDistance;
    private readonly float traderInteractionDistance;
    private readonly float traderLightIntensity;
    private readonly float traderLightRange;

    internal float InteractionDistance => traderInteractionDistance;

    internal TraderSpawner(float traderSpawnInterval,
        float traderMinSpawnDistance,
        float traderMaxSpawnDistance,
        float traderNearbyDistance,
        float traderDespawnDistance,
        float traderInteractionDistance,
        float traderLightIntensity,
        float traderLightRange)
    {
        this.traderSpawnInterval = traderSpawnInterval;
        this.traderMinSpawnDistance = traderMinSpawnDistance;
        this.traderMaxSpawnDistance = traderMaxSpawnDistance;
        this.traderNearbyDistance = traderNearbyDistance;
        this.traderDespawnDistance = traderDespawnDistance;
        this.traderInteractionDistance = traderInteractionDistance;
        this.traderLightIntensity = traderLightIntensity;
        this.traderLightRange = traderLightRange;
    }

    internal void Tick(Vector3 position, bool alive)
    {
        float maxSpawnDistance = Mathf.Max(traderMinSpawnDistance, traderMaxSpawnDistance);
        float nearbyDistance = Mathf.Max(traderNearbyDistance, Mathf.Max(maxSpawnDistance, traderInteractionDistance));
        float despawnDistance = Mathf.Max(traderDespawnDistance, nearbyDistance);
        bool hasNearbyTrader = false;
        for (int i = traders.Count - 1; i >= 0; i--)
        {
            Trader trader = traders[i];
            if (trader == null)
            {
                traders.RemoveAt(i);
                continue;
            }

            float distanceSquared = trader.DistanceSquared(position);
            if (distanceSquared > despawnDistance * despawnDistance || !trader.HasGround())
            {
                trader.gameObject.SetActive(false);
                Object.Destroy(trader.gameObject);
                traders.RemoveAt(i);
            }
            else if (distanceSquared <= nearbyDistance * nearbyDistance)
            {
                hasNearbyTrader = true;
            }
        }

        if (!alive || Time.timeScale <= 0f || Time.time < nextTraderSpawnTime) return;
        ScheduleTraderSpawn();

        if (!hasNearbyTrader && CaveSpawn.Floor(position) > 0 &&
            CaveSpawn.TryPoint(position, traderMinSpawnDistance, maxSpawnDistance, out Vector3 point))
            traders.Add(Trader.Create(point, traderLightIntensity, traderLightRange));
    }

    internal void ScheduleTraderSpawn() => nextTraderSpawnTime = Time.time + Mathf.Max(0.1f, traderSpawnInterval);

    internal Trader FindNearbyTrader(Vector3 position)
    {
        Trader nearest = null;
        float closestDistance = traderInteractionDistance * traderInteractionDistance;
        foreach (Trader trader in traders)
        {
            if (trader == null || !trader.isActiveAndEnabled) continue;
            float distance = trader.DistanceSquared(position);
            if (distance > closestDistance || !trader.HasGround()) continue;
            nearest = trader;
            closestDistance = distance;
        }
        return nearest;
    }

    internal void Dispose()
    {
        foreach (Trader trader in traders)
            if (trader != null) Object.Destroy(trader.gameObject);
        traders.Clear();
    }
}
