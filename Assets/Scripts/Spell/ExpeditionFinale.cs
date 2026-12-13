using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ExpeditionFinale : MonoBehaviour
{
    private const float Radius = 1.5f;
    public const int RequiredLevel = 9;
    private static ExpeditionFinale current;
    public static bool Won => current != null && current.won;

    private bool won;
    private float elapsed;
    private float shatteredAt;
    private float hideHintAt;
    private GameObject hint;
    private GameObject result;
    private Transform crystal;
    private Light glow;
    private Mesh mesh;
    private Material violet, cyan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneLoader.GameScene || current != null || TerrainGenerator.Main == null) return;
        current = new GameObject("Expedition Core").AddComponent<ExpeditionFinale>();
        current.transform.position = TerrainGenerator.Main.CorePosition;
        current.BuildCrystal();
    }

    internal static bool TryBreak(PlayerStats caster, Vector3 point, float radius)
    {
        if (current == null || Won || Time.timeScale <= 0f || caster == null ||
            !caster.CanReceiveMiningRewards) return false;

        Vector3 center = current.transform.position;
        Vector3 delta = point - center;
        float distance = delta.magnitude;
        if (distance > radius + Radius) return false;

        // Start inside the chamber. A blast on the far face of a wall must hit
        // the near face first, even if the projectile stopped inside the wall.
        if (distance > Radius)
            foreach (var hit in Physics.RaycastAll(center, delta, distance, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.TryGetComponent<ChunkRendererAsync>(out _)) return false;

        if (caster.DestructionLevel < RequiredLevel)
        {
            if (current.hint == null) current.hint = FinaleView.Hint(RequiredLevel);
            current.hint.SetActive(true);
            current.hideHintAt = Time.time + 2.5f;
            return false;
        }

        current.Win(caster);
        return true;
    }

    private void Win(PlayerStats player)
    {
        won = true;
        shatteredAt = Time.unscaledTime;
        GetComponent<SphereCollider>().enabled = false;
        PrepareResults(player);
        result = FinaleView.Victory(Mathf.FloorToInt(elapsed), player.TotalBlocksMined);
        result.SetActive(false);
    }

    internal static void ShowDefeat(PlayerStats player)
    {
        if (Won) return;
        PrepareResults(player);
        int seconds = current != null ? Mathf.FloorToInt(current.elapsed) : 0;
        FinaleView.Defeat(seconds, player.TotalBlocksMined, player.DestructionLevel, player.SumCoins);
    }

    private static void PrepareResults(PlayerStats player)
    {
        if (current != null && current.hint != null) current.hint.SetActive(false);
        foreach (var pause in FindObjectsByType<PauseMenuController>(FindObjectsSortMode.None))
            pause.enabled = false;
        if (player.TryGetComponent<PlayerWandInput>(out var input)) input.enabled = false;
        if (player.TryGetComponent<PlayerController>(out var controller)) controller.enabled = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (!won)
        {
            // Stop the clock at the lethal hit, before the death animation plays.
            if (ChunkSpawner.Main != null && ChunkSpawner.Main.IsWorldReady &&
                PlayerStats.MainPlayerStats != null && PlayerStats.MainPlayerStats.Hp > 0f)
                elapsed += Time.deltaTime;
            if (hint != null && hint.activeSelf && Time.time >= hideHintAt) hint.SetActive(false);
            crystal.localPosition = Vector3.up * (0.13f * Mathf.Sin(Time.time * 2f));
            crystal.localRotation = Quaternion.Euler(0, Time.time * 32f, 0);
            glow.intensity = 5f + Mathf.Sin(Time.time * 3f);
            return;
        }

        float t = Mathf.Clamp01((Time.unscaledTime - shatteredAt) / 0.85f);
        glow.intensity = 24f * (1f - t);
        crystal.localScale = Vector3.one * (1f - t * t);
        for (int i = 0; i < crystal.childCount; i++)
        {
            var shard = crystal.GetChild(i);
            shard.localPosition += shard.localPosition.normalized * (8f * Time.unscaledDeltaTime);
            shard.Rotate(220f * Time.unscaledDeltaTime, 0f, 0f);
        }
        if (t < 1f) return;
        crystal.gameObject.SetActive(false);
        result.SetActive(true);
        enabled = false;
    }

    private void BuildCrystal()
    {
        gameObject.AddComponent<SphereCollider>().radius = Radius;
        glow = gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 8f;
        glow.color = new Color(0.38f, 0.65f, 1f);
        crystal = new GameObject("Facets").transform;
        crystal.SetParent(transform, false);

        mesh = new Mesh { name = "Crystal facet mesh" };
        var vertices = new Vector3[24];
        var indices = new int[24];
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = Quaternion.Euler(0, 90 * i, 0) * Vector3.right;
            Vector3 b = Quaternion.Euler(0, 90 * (i + 1), 0) * Vector3.right;
            int k = i * 6;
            vertices[k] = Vector3.up;
            vertices[k + 1] = vertices[k + 5] = a;
            vertices[k + 2] = vertices[k + 4] = b;
            vertices[k + 3] = Vector3.down;
        }
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        mesh.vertices = vertices;
        mesh.triangles = indices;
        mesh.RecalculateNormals();
        violet = Gem(new Color(0.45f, 0.11f, 0.95f));
        cyan = Gem(new Color(0.12f, 0.87f, 1f));
        Shard(Vector3.zero, new Vector3(0.82f, 1.35f, 0.82f), violet);
        for (int i = 0; i < 8; i++)
        {
            Vector3 offset = Quaternion.Euler(0, 45 * i, 0) * new Vector3(1.09f, i % 2 == 0 ? 0.32f : -0.32f, 0);
            Shard(offset, new Vector3(0.17f, 0.44f, 0.17f), cyan);
        }
    }

    private static Material Gem(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 1.35f);
        return material;
    }

    private void Shard(Vector3 offset, Vector3 scale, Material material)
    {
        var shard = new GameObject("Shard", typeof(MeshFilter), typeof(MeshRenderer));
        shard.transform.SetParent(crystal, false);
        shard.transform.localPosition = offset;
        shard.transform.localScale = scale;
        shard.GetComponent<MeshFilter>().sharedMesh = mesh;
        shard.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void OnDestroy()
    {
        Destroy(mesh);
        Destroy(violet);
        Destroy(cyan);
        if (current == this) current = null;
    }
}
