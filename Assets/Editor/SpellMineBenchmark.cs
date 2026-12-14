using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SpellMineVoxel.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Process = System.Diagnostics.Process;

// Run in a disposable Play Mode session. Scene overrides never touch the saved assets.
public static class SpellMineBenchmark
{
    const string Folder = "Temp/SpellMineBenchmark";
    const string Menu = "Tools/SpellMine/Benchmark/";
    static readonly int[] Counts = { 0, 10, 30, 50, 100 };
    static bool running, soak;
    static double started, deadline;
    static Camera playerCamera;
    static int rendered;
    static double Now => Time.realtimeSinceStartupAsDouble;

    [MenuItem(Menu + "Quick")]
    public static void Run() => Start(false);

    [MenuItem(Menu + "Quick and 30 minute soak")]
    public static void RunLong() => Start(true);

    static void Start(bool longRun)
    {
        if (running || !EditorApplication.isPlaying || EditorApplication.isPaused ||
            SceneManager.GetActiveScene().name != "Menu")
            throw new InvalidOperationException("Start Play Mode in Menu before running the benchmark.");

        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/summary.csv",
            "stage,target,actual_min,actual_max,frames,seconds,avg_fps,low_1pct_fps,peak_frame_ms,camera_renders\n");
        File.WriteAllText(Folder + "/memory.csv",
            "elapsed_s,stage,enemies,working_set_mib,unity_allocated_mib,managed_heap_used_mib\n");
        File.WriteAllText(Folder + "/mining.csv", "trial,blocks,elapsed_ms\n");
        File.WriteAllText(Folder + "/environment.txt",
            $"UTC {DateTime.UtcNow:O}\nUnity Editor {Application.unityVersion}\n{SystemInfo.operatingSystem}\n" +
            $"{SystemInfo.processorType}, {SystemInfo.processorCount} threads, RAM {SystemInfo.systemMemorySize} MiB\n" +
            $"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, VRAM {SystemInfo.graphicsMemorySize} MiB\n" +
            "Chunk radii XZ=3, Y=2. Swordsmen in pursuit, fixed player. Process memory includes the Editor.\n" +
            "1% low = reciprocal of mean duration of slowest ceil(1% of frames).\n");
        soak = longRun;
        running = true;
        SceneManager.sceneLoaded += Loaded;
        EditorApplication.update += Watch;
        started = Now;
        deadline = started + 120;
        try { SceneManager.LoadScene(SceneLoader.GameScene); }
        catch (Exception e) { Finish(e); }
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneLoader.GameScene) return;
        SceneManager.sceneLoaded -= Loaded;
        try
        {
            var spawner = ChunkSpawner.Main;
            using var config = new SerializedObject(spawner);
            config.FindProperty("ChunkViewRadiusXZ").intValue = 3;
            config.FindProperty("ChunkViewRadiusY").intValue = 2;
            config.ApplyModifiedPropertiesWithoutUndo();
            spawner.StartCoroutine(Drive(Measure(spawner)));
        }
        catch (Exception e) { Finish(e); }
    }

    static void Watch()
    {
        if (!Application.isPlaying || Now > deadline)
            Finish(new TimeoutException("Play Mode stopped or benchmark stage timed out."));
    }

    static void Finish(Exception error)
    {
        running = false;
        EditorApplication.update -= Watch;
        SceneManager.sceneLoaded -= Loaded;
        RenderPipelineManager.endCameraRendering -= CountRender;
        playerCamera = null;
        string status = error == null ? "PASS" : "FAIL " + error;
        File.AppendAllText(Folder + "/environment.txt", status + "\n");
        if (error == null) Debug.Log("SPELLMINE_BENCHMARK PASS " + Folder);
        else Debug.LogError("SPELLMINE_BENCHMARK " + status);
    }

    static void CountRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera == playerCamera) rendered++;
    }

    static IEnumerator Drive(IEnumerator routine)
    {
        while (running)
        {
            bool more;
            try { more = routine.MoveNext(); }
            catch (Exception e) { Finish(e); yield break; }
            if (!more) { Finish(null); yield break; }
            yield return null;
        }
    }

    static IEnumerator Measure(ChunkSpawner spawner)
    {
        while (!spawner.IsWorldReady) yield return null;
        double ready = Now - started;
        var world = ChunkManager.Main;
        var player = PlayerStats.MainPlayerStats;
        var encounter = UnityEngine.Object.FindAnyObjectByType<EnemyEncounter>();
        var factory = encounter.Factory;
        encounter.enabled = false; // No scheduling or distance removal. Agent, path and combat updates remain enabled.
        player.MaxHp = 1000000f;
        player.Hp = player.MaxHp;
        player.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        player.GetComponent<PlayerWandInput>().enabled = false;
        playerCamera = player.GetComponentInChildren<Camera>();
        RenderPipelineManager.endCameraRendering += CountRender;
        var center = encounter.Target.Feet;
        File.AppendAllText(Folder + "/environment.txt",
            $"Quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, {Screen.width}x{Screen.height}, " +
            $"vSync={QualitySettings.vSyncCount}, targetFPS={Application.targetFrameRate}\n" +
            $"Seed={TerrainGenerator.Main.WorldSeed}, chunk_objects={world.ChunkObjectCount}\n" +
            FormattableString.Invariant($"Scene load to world ready (s)={ready:F4}\n"));
        Memory("ready", 0);

        // Include async worker completion, inventory credit and mesh/collider refresh in latency.
        deadline = Now + 90;
        for (int i = 0; i < 8; i++)
        {
            var hit = center + new Vector3((i % 4 - 1.5f) * 10, -7, i < 4 ? -12 : 12);
            long before = player.TotalBlocksMined;
            double start = Now;
            var task = world.DestroyBlocksInChunks(4, hit, 1);
            while (!task.IsCompleted) yield return null;
            task.GetAwaiter().GetResult();
            double elapsed = Now - start;
            File.AppendAllText(Folder + "/mining.csv",
                FormattableString.Invariant($"{i + 1},{player.TotalBlocksMined - before},{elapsed * 1000:F3}\n"));
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Enemies/Prefabs/Swordsman.prefab")
            .GetComponent<EnemyAgent>();
        var times = new List<double>(8192);
        foreach (int count in Counts)
        {
            deadline = Now + 90;
            factory.Clear();
            yield return null;
            Physics.SyncTransforms();
            Spawn(factory, prefab, center, count);
            double warmup = Now + 2;
            while (Now < warmup) yield return null;
            var stage = Sample("load", factory, count, 8, times);
            while (stage.MoveNext()) yield return null;
        }
        if (!soak) yield break;

        // Keep the last group alive for 30 minutes. Aggregate individual minutes separately.
        for (int i = 1; i <= 30; i++)
        {
            deadline = Now + 90;
            player.Hp = player.MaxHp;
            var stage = Sample("minute_" + i, factory, 100, 60, times);
            while (stage.MoveNext()) yield return null;
        }
    }

    static void Spawn(EnemyFactory factory, EnemyAgent prefab, Vector3 center, int count)
    {
        // Radial grid with over two metres between candidates. Skip steep ground or blocked headroom.
        for (int radius = 8; radius <= 40 && factory.Count < count; radius += 3)
        {
            int slots = radius * 2;
            for (int i = 0; i < slots && factory.Count < count; i++)
            {
                float angle = 2 * Mathf.PI * i / slots;
                var top = center + new Vector3(radius * Mathf.Cos(angle), 24, radius * Mathf.Sin(angle));
                if (!Physics.Raycast(top, Vector3.down, out var hit, 40, 1, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < .8f || !hit.collider.TryGetComponent<ChunkRendererAsync>(out _)) continue;
                var feet = hit.point + .06f * Vector3.up;
                if (Physics.CheckCapsule(feet + .45f * Vector3.up, feet + 1.55f * Vector3.up, .4f, 1,
                    QueryTriggerInteraction.Ignore)) continue;
                if (factory.Spawn(prefab, feet) == null)
                    throw new InvalidOperationException("Swordsman spawn failed at " + factory.Count);
            }
        }
        if (factory.Count != count) throw new InvalidOperationException("Insufficient surface for " + count);
    }

    static IEnumerator Sample(string stage, EnemyFactory factory, int target, int seconds, List<double> frames)
    {
        frames.Clear();
        int min = factory.Count, max = factory.Count;
        Memory(stage, min);
        rendered = 0;
        double start = Now, last = start;
        while (last - start < seconds)
        {
            yield return null;
            double now = Now;
            frames.Add(now - last);
            last = now;
            min = Math.Min(min, factory.Count);
            max = Math.Max(max, factory.Count);
            if (GameStateController.Current != GameState.Gameplay || Time.timeScale != 1)
                throw new InvalidOperationException("Gameplay was interrupted.");
        }
        Memory(stage, factory.Count);
        frames.Sort();
        double slow = 0;
        int n = (int)Math.Ceiling(frames.Count * .01);
        for (int i = 1; i <= n; i++) slow += frames[frames.Count - i];
        double elapsed = last - start;
        string row = FormattableString.Invariant($"{stage},{target},{min},{max},{frames.Count},{elapsed:F3},{frames.Count / elapsed:F2},{n / slow:F2},{frames[frames.Count - 1] * 1000:F2},{rendered}");
        File.AppendAllText(Folder + "/summary.csv", row + "\n");
        Debug.Log("SPELLMINE_BENCHMARK " + row);
        if (rendered == 0) throw new InvalidOperationException("Keep Game View visible to render the player camera.");
        if (min != target || max != target) throw new InvalidOperationException("Enemy count changed during sampling.");
    }

#if UNITY_EDITOR_WIN
    // Unity's Mono can return zero for Process.WorkingSet64 on Windows.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct ProcessCounters
    {
        public uint Size, PageFaultCount;
        public UIntPtr PeakWorkingSet, WorkingSet, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile;
    }

    [System.Runtime.InteropServices.DllImport("psapi.dll", SetLastError = true)]
    static extern bool GetProcessMemoryInfo(IntPtr process, out ProcessCounters counters, uint size);
#endif

    static double WorkingSetMiB()
    {
        using var process = Process.GetCurrentProcess();
#if UNITY_EDITOR_WIN
        if (GetProcessMemoryInfo(process.Handle, out var counters,
            (uint)System.Runtime.InteropServices.Marshal.SizeOf<ProcessCounters>()))
            return counters.WorkingSet.ToUInt64() / 1048576d;
#endif
        long bytes = process.WorkingSet64;
        return bytes > 0 ? bytes / 1048576d : double.NaN;
    }

    static void Memory(string stage, int count)
    {
        const double MiB = 1048576;
        var row = FormattableString.Invariant($"{Now - started:F2},{stage},{count},{WorkingSetMiB():F1},{Profiler.GetTotalAllocatedMemoryLong() / MiB:F1},{GC.GetTotalMemory(false) / MiB:F1}");
        File.AppendAllText(Folder + "/memory.csv", row + "\n");
    }
}
