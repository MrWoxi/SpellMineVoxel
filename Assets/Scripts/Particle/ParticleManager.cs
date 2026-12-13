using UnityEngine;
using UnityEngine.VFX;

public class ParticleManager : MonoBehaviour
{
    public VisualEffect vfx;
    GraphicsBuffer materialBuffer;
    GraphicsBuffer positionBuffer;
    public void SpawnParicle(Vector3[] positions, Vector4[] materialData, Vector3 PointExplosion, float Radius, float Forse)
    {
        int particleCount = positions.Length;
        if (particleCount == 0) return;

        positionBuffer?.Release();
        materialBuffer?.Release();

        positionBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured,
            particleCount,
            sizeof(float) * 3
        );
        materialBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured,
            particleCount,
            sizeof(float) * 4
        );

        positionBuffer.SetData(positions);
        materialBuffer.SetData(materialData);
        vfx.SetGraphicsBuffer("PositionBuffer", positionBuffer);
        vfx.SetGraphicsBuffer("MaterialBuffer", materialBuffer);
        vfx.SetInt("SpawnCount", particleCount);
        vfx.SetVector3("PointExplosion", PointExplosion);
        vfx.SetFloat("Radius", Radius);
        vfx.SetFloat("Forse", Forse);
        vfx.SendEvent("OnPlay");
    }
    void OnDestroy()
    {
        positionBuffer?.Release();
        materialBuffer?.Release();
    }
}
