using UnityEngine;

[RequireComponent(typeof(PlayerStats))]
public sealed class HealingCubeSpawner : MonoBehaviour
{
    private const string HeartResourcePath = "Pickups/HealingHeart";

    [Header("Healing pickup")]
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

        SpawnPickup(point);
    }

    private void SpawnPickup(Vector3 point)
    {
        Vector3 position = point + Vector3.up * 0.35f;
        GameObject prefab = Resources.Load<GameObject>(HeartResourcePath);
        Color glowColor;
        if (prefab != null)
        {
            Vector3 towardPlayer = Vector3.ProjectOnPlane(transform.position - position, Vector3.up);
            Quaternion facing = towardPlayer.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(towardPlayer)
                : Quaternion.identity;
            healingCube = Instantiate(prefab, position, facing);
            healingCube.name = "Healing Heart";
            glowColor = new Color(1f, 0.34f, 0.43f);
        }
        else
        {
            healingCube = CreateFallbackCube(position);
            glowColor = new Color(0.2f, 1f, 0.3f);
        }

        Light light = healingCube.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = glowColor;
        light.intensity = Mathf.Max(0f, healingCubeLightIntensity);
        light.range = Mathf.Max(0f, healingCubeLightRange);
        light.shadows = LightShadows.None;
    }

    private GameObject CreateFallbackCube(Vector3 position)
    {
        var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fallback.name = "Healing Cube";
        fallback.transform.position = position;
        fallback.transform.localScale = Vector3.one * 0.7f;
        Collider collider = fallback.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null)
        {
            healingCubeMaterial = new Material(shader);
            Color green = new Color(0.12f, 0.8f, 0.25f);
            healingCubeMaterial.SetColor("_BaseColor", green);
            healingCubeMaterial.EnableKeyword("_EMISSION");
            healingCubeMaterial.SetColor("_EmissionColor", green * 0.5f);
            fallback.GetComponent<Renderer>().sharedMaterial = healingCubeMaterial;
        }

        return fallback;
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
