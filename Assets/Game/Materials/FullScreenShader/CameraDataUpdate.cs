using UnityEngine;

public class CameraDataUpdate : MonoBehaviour
{
    [SerializeField] Material material;
    Camera cam;
    void Start()
    {
        cam = Camera.main;
        UpdateData(Vector3.zero, 0, 0, 0, 0);
    }
    void UpdateData(Vector3 _Center, float _Radius, float _SpeedAnimation, float _Force, float _KExp)
    {
        float tanHalfFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

        material.SetFloat("_TanHalfFov", tanHalfFov);
        material.SetVector("_Center", _Center);
        material.SetFloat("_SpeedAnimation", _SpeedAnimation);
        material.SetFloat("_KExp", _KExp);
        material.SetFloat("_Force", _Force);
        material.SetFloat("_Radius", _Radius);
        material.SetFloat("_StartTime", Time.time);
    }
    public Vector3 _Center;
    public float _Radius, _SpeedAnimation, _Force, _Kexp;
    [ContextMenu("Test")]
    public void Test() {UpdateData(_Center, _Radius, _SpeedAnimation, _Force, _Kexp); }


    public void AnimationSpawn(Vector3 center)
    {
        UpdateData(center, _Radius, _SpeedAnimation, _Force, _Kexp);
    }
}
