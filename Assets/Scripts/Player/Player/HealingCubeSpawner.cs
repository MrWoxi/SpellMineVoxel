using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public sealed class HealingCubeSpawner : MonoBehaviour
{
    [Header("Healing cube")]
    [SerializeField, Min(0.1f)] private float healingCubeInterval = 45f;
    [SerializeField, Min(0f)] private float healingCubeMinDistance = 15f;
    [SerializeField, Min(0f)] private float healingCubeMaxDistance = 25f;
    [SerializeField, Min(0f)] private float healingCubeDespawnDistance = 35f;
    [SerializeField, Min(0f)] private float healingCubePickupDistance = 1.5f;
    [SerializeField, Min(0f)] private float healingCubeAmount = 25f;
    [SerializeField, Min(0f)] private float healingCubeLightIntensity = 2f;
    [SerializeField, Min(0f)] private float healingCubeLightRange = 5f;

    private PlayerStats player;
    private GameObject healingCube;
    private Material healingCubeMaterial;
    private double nextHealingCubeSpawn;

    private void Awake() => player = GetComponent<PlayerStats>();

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f || !player.isActiveAndEnabled || player.Hp <= 0f) return;

        float maxDistance = Mathf.Max(healingCubeMinDistance, healingCubeMaxDistance);
        if (healingCube != null)
        {
            float distance = Vector3.Distance(transform.position, healingCube.transform.position);
            if (distance <= Mathf.Max(0f, healingCubePickupDistance))
            {
                player.Hp += Mathf.Max(0f, healingCubeAmount);
                RemoveHealingCube();
            }
            else if (distance > Mathf.Max(maxDistance, healingCubeDespawnDistance))
                RemoveHealingCube();
        }

        if (nextHealingCubeSpawn == 0d)
            nextHealingCubeSpawn = Time.timeAsDouble + Mathf.Max(0.1f, healingCubeInterval);
        if (Time.timeAsDouble < nextHealingCubeSpawn) return;
        nextHealingCubeSpawn = Time.timeAsDouble + Mathf.Max(0.1f, healingCubeInterval);

        Vector3 position = transform.position;
        if (healingCube != null || CaveSpawn.Floor(position) <= 0 ||
            !CaveSpawn.TryPoint(position, Mathf.Max(0f, healingCubeMinDistance), maxDistance, out Vector3 point)) return;

        healingCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        healingCube.name = "Healing Cube";
        healingCube.transform.position = point + Vector3.up * 0.35f;
        healingCube.transform.localScale = Vector3.one * 0.7f;
        Destroy(healingCube.GetComponent<Collider>());
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null)
        {
            healingCubeMaterial = new Material(shader);
            Color green = new Color(0.12f, 0.8f, 0.25f);
            healingCubeMaterial.SetColor("_BaseColor", green);
            healingCubeMaterial.EnableKeyword("_EMISSION");
            healingCubeMaterial.SetColor("_EmissionColor", green * 0.5f);
            healingCube.GetComponent<Renderer>().sharedMaterial = healingCubeMaterial;
        }

        Light light = healingCube.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.2f, 1f, 0.3f);
        light.intensity = Mathf.Max(0f, healingCubeLightIntensity);
        light.range = Mathf.Max(0f, healingCubeLightRange);
        light.shadows = LightShadows.None;
    }

    private void OnDisable()
    {
        RemoveHealingCube();
        nextHealingCubeSpawn = 0d;
    }

    private void RemoveHealingCube()
    {
        if (healingCube != null) Destroy(healingCube);
        if (healingCubeMaterial != null) Destroy(healingCubeMaterial);
        healingCube = null;
        healingCubeMaterial = null;
    }
}
