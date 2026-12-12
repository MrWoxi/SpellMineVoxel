using UnityEngine;

namespace SpellMineVoxel.Enemies.Navigation
{
    // All positions are FEET positions. Physics access is confined to the adapter.
    public interface INavigationWorld
    {
        bool TryGround(Vector3 near, float up, float down, out Vector3 feet);
        bool CanTraverse(Vector3 from, Vector3 to);
    }
}
