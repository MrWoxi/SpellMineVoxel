using UnityEngine;
using UnityEngine.VFX;

public class ParticleManager : MonoBehaviour
{
    public VisualEffect vfx;
    GraphicsBuffer colorBuffer;
    GraphicsBuffer positionBuffer;
    public void SpawnParicle(Vector3[] positions, Vector4[] colors, Vector3 PointExplosion, float Radius, float Forse)
    {
        int particleCount = positions.Length;
        if (particleCount == 0) return;

        positionBuffer?.Release();
        colorBuffer?.Release();

        positionBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured,
            particleCount,
            sizeof(float) * 3
        );
        colorBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured,
            particleCount,
            sizeof(float) * 4
        );

        positionBuffer.SetData(positions);
        colorBuffer.SetData(colors);
        vfx.SetGraphicsBuffer("PositionBuffer", positionBuffer);
        vfx.SetGraphicsBuffer("ColorBuffer", colorBuffer);
        vfx.SetInt("SpawnCount", particleCount);
        vfx.SetVector3("PointExplosion", PointExplosion);
        vfx.SetFloat("Radius", Radius);
        vfx.SetFloat("Forse", Forse);
        vfx.SendEvent("OnPlay");
    }
    void OnDestroy()
    {
        positionBuffer?.Release();
        colorBuffer?.Release();
    }
}
