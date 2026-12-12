using UnityEngine;

namespace SpellMineVoxel.Enemies
{
    /// <summary>Camera visibility snapshot reused by spawning and cleanup in the current frame.</summary>
    internal sealed class EnemyPlayerView
    {
        // Enclose the enlarged models, weapons, and their poses at any facing.
        private static readonly Vector3 VisualCenterOffset = Vector3.up * 1.3f;
        private static readonly Vector3 VisualSize = new Vector3(4.4f, 3.8f, 4.4f);
        private readonly Plane[] frustum = new Plane[6];
        public bool HasCamera { get; private set; }

        public void Capture(Camera camera)
        {
            HasCamera = camera != null && camera.isActiveAndEnabled;
            if (HasCamera) GeometryUtility.CalculateFrustumPlanes(camera, frustum);
        }

        public bool Intersects(Vector3 feet) => HasCamera &&
            GeometryUtility.TestPlanesAABB(frustum, new Bounds(feet + VisualCenterOffset, VisualSize));
    }
}
