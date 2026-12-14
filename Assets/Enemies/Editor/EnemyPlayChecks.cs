using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using SpellMineVoxel.Enemies;
using SpellMineVoxel.Enemies.Navigation;
using Object = UnityEngine.Object;

// Run from an isolated batch Editor with -executeMethod EnemyPlayChecks.Run (without -quit).
[InitializeOnLoad]
public static class EnemyPlayChecks
{
    private const string Active = "SpellMineVoxel.EnemyChecks";
    private const string MineCheck = "SpellMineVoxel.EnemyChecks.Mine";
    private const string Prefabs = "Assets/Enemies/Prefabs/";
    private static double deadline;
    private static IEnumerator checks;
    private static int frame;

    static EnemyPlayChecks()
    {
        if (!Application.isBatchMode) return;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            SessionState.SetBool(Active, false);
            deadline = EditorApplication.timeSinceStartup + (SessionState.GetBool(MineCheck, false) ? 300 : 120);
            checks = SessionState.GetBool(MineCheck, false) ? CheckGeneratedMine() : Combat();
            SessionState.SetBool(MineCheck, false);
            frame = -1;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode only.");
        EditorSceneManager.OpenScene("Assets/Game/Scenes/SampleScene.unity");
        var encounter = Object.FindAnyObjectByType<EnemyEncounter>();
        Require(encounter != null, "Missing encounter in SampleScene");
        var settings = new SerializedObject(encounter);
        var order = settings.FindProperty("spawnOrder");
        Require(settings.FindProperty("maximumEnemies").intValue == 1000 &&
            settings.FindProperty("playerCamera").objectReferenceValue is Camera &&
            settings.FindProperty("minimumRadius").floatValue == 15 &&
            settings.FindProperty("maximumRadius").floatValue == 96 &&
            settings.FindProperty("offscreenDespawnRadius").floatValue >= 96 &&
            settings.FindProperty("spawnInterval").floatValue == 10 &&
            settings.FindProperty("player").objectReferenceValue is PlayerStats player &&
            player.GetComponent<PlayerCombatTarget>() != null && player.GetComponent<PlayerCombat>() != null &&
            order.arraySize == 3 &&
            order.GetArrayElementAtIndex(0).objectReferenceValue == Prefab("Swordsman") &&
            order.GetArrayElementAtIndex(1).objectReferenceValue == Prefab("Bomber") &&
            order.GetArrayElementAtIndex(2).objectReferenceValue == Prefab("Archer"), "SampleScene references or limit");
        Require(encounter.PopulationLimit(0) == 0 && encounter.PopulationLimit(99) == 0 &&
            encounter.PopulationLimit(100) == 2 && encounter.PopulationLimit(199) == 2 &&
            encounter.PopulationLimit(5100) == 51 && encounter.PopulationLimit(10000) == 100 &&
            encounter.PopulationLimit(505000) == 550 && encounter.PopulationLimit(1000000) == 1000 &&
            encounter.PopulationLimit(long.MaxValue) == 1000, "Mining thresholds");
        float[] rates = { 0, 0.5f, 1, 2, 3.5f, 5, 5 };
        for (int i = 0; i < rates.Length; i++)
            Require(encounter.RateMultiplier(i) == rates[i], "Spawn rate on floor " + i);
        Require(encounter.FloorLimit(0) == 0 && encounter.FloorLimit(1) == 15 &&
            encounter.FloorLimit(2) == 30 && encounter.FloorLimit(20) == 120 && encounter.FloorLimit(30) == 120 &&
            encounter.RateMultiplier(20) == 5 && encounter.RateMultiplier(30) == 5, "Cave population bounds");
        Debug.Log("PASS SampleScene camera, depth pacing and mining limits");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        StartChecks(false);
    }

    public static void RunMine()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode only.");
        EditorSceneManager.OpenScene("Assets/Game/Scenes/SampleScene.unity");
        StartChecks(true);
    }

    public static Vector3 CheckLowerFloor(Vector3 playerFeet)
    {
        int floor = CaveSpawn.Floor(playerFeet);
        Require(floor > 0, "Start the probe underground");
        var planner = new EnemySpawnPlanner(new PhysicsNavigationWorld(1), 1);
        for (int i = 0; i < 12; ++i)
        {
            if (!planner.TryFindGuard(playerFeet, floor + 1, 15, 96, null, out var feet)) continue;
            float distance = Vector3.Distance(feet, playerFeet);
            Require(CaveSpawn.Floor(feet) == floor + 1 && feet.y < playerFeet.y &&
                distance >= 15 && distance <= 96, "Guard landed outside the next depth band");
            return feet;
        }
        throw new InvalidOperationException("No loaded, free lower-floor support in range of " + playerFeet);
    }

    private static void StartChecks(bool mine)
    {
        SessionState.SetBool(MineCheck, mine);
        SessionState.SetBool(Active, true);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }

    // Both fixtures start on the surface. Earn the population allowance through normal mining rewards.
    private static void ConfigureSurfaceTest(SerializedObject config, PlayerStats stats)
    {
        const System.Reflection.BindingFlags methods =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(PlayerStats).GetMethod("AddMinedBlocks", methods)
            .Invoke(stats, new object[] { new Dictionary<BlockType, int> { [BlockType.Stone] = 10000 }, 0f });
        Require(stats.TotalBlocksMined >= 10000, "Surface encounter mining setup failed");
        config.FindProperty("floorMultipliers").GetArrayElementAtIndex(0).floatValue = 1;
    }

    private static IEnumerator CheckGeneratedMine()
    {
        // Keep both world loads within the test budget. Only the local surface is used.
        LimitTestWorld();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, _) =>
        {
            if (scene.name == SceneLoader.GameScene) LimitTestWorld();
        };
        while (ChunkSpawner.Main == null || !ChunkSpawner.Main.IsWorldReady) yield return null;
        var encounter = Object.FindAnyObjectByType<EnemyEncounter>();
        Require(encounter != null && encounter.Factory != null, "SampleScene encounter failed to initialize");
        var stats = encounter.Target.GetComponent<PlayerStats>();
        var testConfig = new SerializedObject(encounter);
        ConfigureSurfaceTest(testConfig, stats);
        testConfig.FindProperty("spawnInterval").floatValue = 0.5f;
        testConfig.FindProperty("minimumRadius").floatValue = 7f;
        testConfig.FindProperty("maximumRadius").floatValue = 20f;
        testConfig.ApplyModifiedPropertiesWithoutUndo();
        stats.MaxHp = 10000;
        stats.Hp = stats.MaxHp;
        var types = new HashSet<EnemyKind>();
        var firstPositions = new Dictionary<EnemyAgent, Vector3>();
        float largestApproach = 0;
        int peak = 0;
        float spawnDeadline = Time.time + 45;
        while (types.Count < 3 || largestApproach < 3f || peak < 6)
        {
            Require(Time.time < spawnDeadline,
                $"Surface spawn stalled: {types.Count} kinds, peak {peak}, approach {largestApproach:F1} m");
            peak = Mathf.Max(peak, encounter.Factory.Count);
            foreach (var enemy in encounter.GetComponentsInChildren<EnemyAgent>())
            {
                if (!firstPositions.TryGetValue(enemy, out Vector3 initial))
                {
                    firstPositions.Add(enemy, enemy.transform.position);
                    types.Add(enemy.Definition.kind);
                    continue;
                }

                largestApproach = Mathf.Max(largestApproach,
                    Vector3.Distance(initial, encounter.Target.Feet) -
                    Vector3.Distance(enemy.transform.position, encounter.Target.Feet));
            }
            yield return null;
        }

        Require(ChunkManager.Main != null && ChunkManager.Main.ChunkObjectCount > 0,
            "The mine did not generate any chunks");
        Debug.Log($"PASS generated SampleScene: {types.Count} enemy types, peak {peak}, approach {largestApproach:F1} m");

        // Isolate a downward shot from incoming attacks in the actual player rig.
        encounter.enabled = false;
        yield return null;
        var wand = stats.GetComponentInChildren<DestructionWandEffect>();
        var playerCamera = stats.GetComponentInChildren<Camera>();
        var combat = stats.GetComponent<PlayerCombat>();
        var oldWorld = ChunkManager.Main;
        var oldSeed = TerrainGenerator.Main.WorldSeed;
        bool fixedSeed = new SerializedObject(TerrainGenerator.Main.GetComponent<OreGenerator>())
            .FindProperty("useFixedWorldSeed").boolValue;
        stats.MoveSpeedMultiplier = 1.2f;
        stats.AddMinedBlocks(new Dictionary<BlockType, int> { [BlockType.Stone] = 5, [BlockType.Coal] = 2 }, 0f);
        Require(stats.GetBlockCount(BlockType.Stone) > 0 && stats.GetBlockCount(BlockType.Coal) > 0,
            "Missing blocks in death fixture");
        stats.CommitAstralRank(SkillId.Core, 1);
        Require(stats.DestructionLevel == 1, "Missing mining upgrade in death fixture");
        var settings = new SerializedObject(combat);
        Require(settings.FindProperty("hurtSound").objectReferenceValue is AudioClip &&
            settings.FindProperty("deathSound").objectReferenceValue is AudioClip, "Player feedback audio missing");
        Require(wand != null && playerCamera != null && wand.CanUseLeft(), "Player wand is not ready");
        using (var actions = new InputSystem_Actions())
            foreach (var binding in actions.Player.Get().bindings)
                Require(binding.path != "<Mouse>/rightButton", "Unexpected right mouse gameplay binding");
        foreach (var animator in stats.GetComponentsInChildren<Animator>(true))
            if (animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    Require(clip.name != "RightAnimation", "Unexpected secondary attack clip");
        stats.SumCoins = 19;
        stats.Hp = 1;
        // A bomber may have just removed the ground. Wait for the player to land.
        float landBy = Time.time + 6;
        while (!Physics.Raycast(encounter.Target.AimPoint, Vector3.down, 1.1f, 1, QueryTriggerInteraction.Ignore) &&
            Time.time < landBy) yield return null;
        playerCamera.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        Physics.SyncTransforms();
        var aim = wand.mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        Require(Physics.Raycast(aim, out var floor, 2.5f, 1, QueryTriggerInteraction.Ignore),
            $"Expected ground under the player at {encounter.Target.Feet}, aiming {aim}");
        int hits = encounter.Target.HitCount;
        Vector3 launch = wand.muzzle.position;
        Vector3 feet = encounter.Target.Feet;
        Require(wand.TryEffectLeft(), "Failed to fire the wand at the player's feet");
        float until = Time.time + 0.9f;
        while (stats.Hp > 0 && Time.time < until) yield return null;
        Require(stats.Hp == 0 && combat.IsDying && !wand.CanUseLeft(),
            $"Downward shot: {feet} to {floor.point} from {launch}, hits {encounter.Target.HitCount - hits}, " +
            $"HP {stats.Hp}, dying {combat.IsDying}");
        float showBy = Time.unscaledTime + 5f;
        GameObject defeat;
        while ((defeat = GameObject.Find("Expedition Defeat")) == null && stats != null &&
            Time.unscaledTime < showBy) yield return null;
        Require(defeat != null, "Missing expedition defeat screen after the death animation");
        float holdUntil = Time.unscaledTime + 2f;
        while (Time.unscaledTime < holdUntil) yield return null;
        Require(defeat != null && defeat.activeInHierarchy && stats != null && oldWorld != null &&
            Time.timeScale == 0f && !wand.CanUseLeft(), "Defeat must pause the run until the restart click");

        var values = new HashSet<string>();
        foreach (var label in defeat.GetComponentsInChildren<TMPro.TMP_Text>())
            values.Add(label.text.Replace(" ", "").Replace("\u00A0", "").Replace("\u202F", ""));
        Require(values.Contains("19") && values.Contains("1") && values.Contains(stats.TotalBlocksMined.ToString()),
            "Missing coins, mining level or block count on the defeat screen");
        var buttons = defeat.GetComponentsInChildren<UnityEngine.UI.Button>();
        Require(buttons.Length == 1 && buttons[0].IsInteractable() && EventSystem.current != null,
            "Expected one accessible restart button and an EventSystem");
        var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        Require(ExecuteEvents.Execute(buttons[0].gameObject, click, ExecuteEvents.pointerClickHandler),
            "Restart click was not handled");
        Debug.Log("PASS defeat screen, paused run, statistics and restart click");
        while (stats != null || ChunkSpawner.Main == null || !ChunkSpawner.Main.IsWorldReady) yield return null;
        yield return null;
        var fresh = PlayerStats.MainPlayerStats;
        Require(defeat == null && Time.timeScale == 1f && oldWorld == null && wand == null &&
            (fixedSeed || TerrainGenerator.Main.WorldSeed != oldSeed),
            "The previous world survived the restart");
        Require(fresh != null && fresh.Hp == fresh.MaxHp && fresh.MaxHp < 10000 &&
            fresh.Mana == fresh.MaxMana && fresh.TotalBlocksMined == 0 && fresh.SumCoins == 0 &&
            fresh.DestructionLevel == 0 && Mathf.Approximately(fresh.MoveSpeedMultiplier, 1f),
            "Run progression survived death");
        foreach (BlockType type in Enum.GetValues(typeof(BlockType)))
            Require(fresh.GetBlockCount(type) == 0, "Inventory survived death: " + type);
        Require(fresh.GetComponent<PlayerController>().isActiveAndEnabled &&
            fresh.GetComponent<PlayerWandInput>().isActiveAndEnabled &&
            fresh.GetComponentInChildren<DestructionWandEffect>().CanUseLeft(), "New player input is blocked");
        Debug.Log("PASS self-kill, fresh world, reset inventory, upgrades, health, mana and controls");
    }

    private static void LimitTestWorld()
    {
        if (ChunkSpawner.Main == null) return;
        var spawner = new SerializedObject(ChunkSpawner.Main);
        spawner.FindProperty("ChunkViewRadiusXZ").intValue = 3;
        spawner.FindProperty("ChunkViewRadiusY").intValue = 2;
        spawner.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Combat test timed out");
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (checks.MoveNext()) return;
            Debug.Log("PASS enemy integration");
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }

    private static EnemyAgent Prefab(string name) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab").GetComponent<EnemyAgent>();

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private static void CheckFireball(EnemyAgent bomber)
    {
        var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Spells/FireBall.prefab");
        var nested = bomber.GetComponentInChildren<FireBallEffect>();
        Require(nested != null && PrefabUtility.GetCorrespondingObjectFromSource(nested) == original.GetComponent<FireBallEffect>(),
            "The fuse must use the shared FireBall prefab");
        Require(nested.GetComponent<MeshFilter>().sharedMesh != original.GetComponent<MeshFilter>().sharedMesh,
            "Bomber must use its own ember mesh without replacing the player fireball");
        Require(nested.GetComponent<BomberExplosion>() && nested.GetComponent<ExplosionParticles>() &&
            nested.GetComponent<FireBallData>() && !nested.GetComponent<Rigidbody>() && !nested.GetComponent<Collider>() &&
            !bomber.GetComponentInChildren<DestructionExplosion>(true) &&
            new SerializedObject(nested).FindProperty("manualDetonation").boolValue, "Unsafe bomber components");
        Require(original.GetComponent<DestructionExplosion>() && original.GetComponent<Rigidbody>() &&
            original.GetComponent<Collider>() && !new SerializedObject(original.GetComponent<FireBallEffect>())
                .FindProperty("manualDetonation").boolValue, "Player fireball was modified");
        Debug.Log("PASS shared FireBall prefab, separate damage and mining components");
    }

    private static IEnumerator CheckCapacity(EnemyEncounter encounter)
    {
        var factory = encounter.Factory;
        float until = Time.time + 10;
        while (factory.Count < 50 && Time.time < until) yield return null;
        Require(factory.Count == 50, "Expected 50 active automatic spawns, got " + factory.Count);
        Require(factory.Spawn(Prefab("Swordsman"), new Vector3(8, 0, 0)) == null,
            "Factory direct spawn bypassed the encounter cap");
        until = Time.time + 0.3f;
        while (Time.time < until)
        {
            Require(factory.Count == 50, "Encounter exceeded its limit");
            yield return null;
        }
        encounter.GetComponentInChildren<EnemyHealth>().TakeDamage(new DamageInfo(100, Faction.Player, Vector3.zero));
        Require(factory.Count == 49, "Dead guard still occupies a slot");
        until = Time.time + 2;
        while (factory.Count < 50 && Time.time < until) yield return null;
        Require(factory.Count == 50, "Empty slot was not filled");
        Debug.Log("PASS 50 active guards, 51st blocked, slot refilled after kill");
    }

    private static void CheckPresentation()
    {
        foreach (string name in new[] { "Swordsman", "Archer", "Bomber" })
        {
            EnemyAgent prefab = Prefab(name);
            Transform visual = prefab.transform.Find(name == "Archer" ? "HoverRoot" : "VisualRoot");
            Require(visual != null && visual.localScale == Vector3.one * 1.5f &&
                Mathf.Approximately(prefab.GetComponent<CharacterController>().height, 1.8f),
                name + " must scale the model while preserving the game capsule");
            var cue = prefab.GetComponent<EnemyAudioCue>();
            Require(cue != null, name + " is missing positional audio");
            var audio = new SerializedObject(cue);
            Require(audio.FindProperty("presenceClip").objectReferenceValue is AudioClip &&
                audio.FindProperty("hitClip").objectReferenceValue is AudioClip &&
                audio.FindProperty("deathClip").objectReferenceValue is AudioClip &&
                (name == "Bomber" || audio.FindProperty("attackClip").objectReferenceValue is AudioClip),
                name + " is missing an audio clip");
        }

        Debug.Log("PASS 1.5x visual roots, original capsules and enemy audio assignments");
    }

    private static IEnumerator CheckDamageReactions(EnemyEncounter encounter, PlayerStats stats, Camera camera)
    {
        var guard = encounter.Factory.Spawn(Prefab("Swordsman"), new Vector3(0, 0.06f, 7));
        var health = guard.GetComponent<EnemyHealth>();
        var visual = guard.transform.Find("VisualRoot");
        var initial = visual.localRotation;
        health.TakeDamage(new DamageInfo(1, Faction.Player, encounter.Target.AimPoint));
        float until = Time.time + 0.09f;
        while (Time.time < until) yield return null;
        Require(Quaternion.Angle(visual.localRotation, initial) > 1f && health.Current > 0,
            "A nonlethal hit must move the enemy model");
        health.TakeDamage(new DamageInfo(10, Faction.Player, encounter.Target.AimPoint));
        Require(encounter.Factory.Count == 0 && !guard.gameObject.activeSelf && visual.gameObject.activeInHierarchy,
            "The enemy should leave combat immediately and keep the death pose visible");
        var rotation = visual.rotation;
        until = Time.time + 0.34f;
        while (Time.time < until) yield return null;
        Require(visual != null && Quaternion.Angle(visual.rotation, rotation) > 5f, "Enemy death pose was static");
        until = Time.time + 1.2f;
        while (visual != null && Time.time < until) yield return null;
        Require(visual == null, "Enemy death visual leaked");

        var ball = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Spells/FireBall.prefab");
        void Detonate(Vector3 point, float radius = 3)
        {
            var shot = Object.Instantiate(ball, point, Quaternion.identity);
            shot.GetComponent<FireBallData>().Radius = radius;
            var effect = shot.GetComponent<FireBallEffect>();
            effect.ExplodeAndDestroy(point, false);
            effect.ExplodeAndDestroy(point, false);
        }

        Vector3 center = encounter.Target.AimPoint;
        Vector3 rest = camera.transform.localPosition;
        var vignette = GameObject.Find("HealthHud/HitVignette").GetComponent<UnityEngine.UI.Image>();
        var peaks = new float[4];
        for (int i = 0; i < peaks.Length; i++)
        {
            var point = center + Vector3.right * (i == 0 ? 30 : 7);
            Detonate(point, i == 2 ? 6 : 3);
            if (i == 3) Detonate(point);
            until = Time.time + 0.4f;
            while (Time.time < until)
            {
                yield return null;
                peaks[i] = Mathf.Max(peaks[i], Vector3.Distance(rest, camera.transform.localPosition));
                Require(!vignette.enabled && stats.Hp == stats.MaxHp, "Harmless blast applied hit feedback");
            }
            Require(camera.transform.localPosition == rest, "Shake left a camera offset");
        }
        Require(peaks[0] == 0 && peaks[1] > 0 && peaks[2] > peaks[1] && peaks[3] > peaks[1],
            "Unexpected shake amplitudes: " + string.Join(", ", peaks));
        Debug.Log("PASS shake peaks (far, normal, large, double) " + string.Join(", ", peaks));
        var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.transform.position = center + Vector3.right;
        cover.transform.localScale = new Vector3(0.2f, 2, 2);
        Physics.SyncTransforms();
        Detonate(center + Vector3.right * 2);
        Require(stats.Hp == stats.MaxHp, "Distant or covered explosions dealt self-damage");
        cover.SetActive(false);
        Object.Destroy(cover);
        Physics.SyncTransforms();
        Detonate(center + Vector3.right * 2);
        float splash = stats.MaxHp - stats.Hp;
        Require(splash > 0 && splash < 20, "Self-damage did not fall off with distance");
        stats.Hp = stats.MaxHp;
        var originalRotation = camera.transform.localRotation;
        Detonate(center);
        Require(Mathf.Approximately(stats.Hp, stats.MaxHp - 20), "Point-blank damage must apply exactly once");
        until = Time.time + 0.08f;
        while (Time.time < until) yield return null;
        Require(Quaternion.Angle(camera.transform.localRotation, originalRotation) > 0.1f && vignette.enabled,
            "Missing first-person hit reaction");
        until = Time.time + 0.6f;
        while (Time.time < until) yield return null;
        Require(Quaternion.Angle(camera.transform.localRotation, originalRotation) < 0.1f && !vignette.enabled,
            "Hit reaction left the camera tilted or tinted");
        stats.Hp = stats.MaxHp;
        Debug.Log("PASS enemy flinch and death, player recoil, manual detonation, falloff, cover and no duplicate hit");
    }

    private static IEnumerator CheckDespawn(EnemyEncounter encounter, Camera camera)
    {
        var config = new SerializedObject(encounter);
        config.FindProperty("despawnDelay").floatValue = 0.9f;
        config.FindProperty("offscreenDespawnRadius").floatValue = 7;
        config.FindProperty("despawnRadius").floatValue = 42;
        config.ApplyModifiedPropertiesWithoutUndo();
        var enemy = encounter.Factory.Spawn(Prefab("Archer"), new Vector3(0, 0.06f, 18));
        camera.transform.localRotation = Quaternion.Euler(0, 180, 0);
        float until = Time.time + 0.57f;
        while (Time.time < until) yield return null;
        Require(enemy != null, "Turning away removed the enemy immediately");

        camera.transform.localRotation = Quaternion.identity;
        until = Time.time + 0.52f;
        while (Time.time < until) yield return null;
        Require(enemy != null, "Seeing the enemy again did not reset the timer");

        camera.transform.localRotation = Quaternion.Euler(0, 180, 0);
        until = Time.time + 0.58f;
        while (Time.time < until) yield return null;
        Require(enemy != null, "The second countdown inherited elapsed time from the first");
        until = Time.time + 1;
        while (enemy != null && Time.time < until) yield return null;
        Require(enemy == null, "An offscreen enemy did not despawn after the grace period");

        camera.transform.localRotation = Quaternion.identity;
        enemy = encounter.Factory.Spawn(Prefab("Archer"), new Vector3(0, 0.06f, 54));
        yield return null;
        Require(enemy != null, "A distant enemy despawned immediately");
        until = Time.time + 1.6f;
        while (enemy != null && Time.time < until) yield return null;
        Require(enemy == null, "Distant enemy did not despawn after the grace period");
        Debug.Log("PASS offscreen countdown, camera return reset and delayed distance removal");
    }

    private static IEnumerator CheckBomberTerrain(EnemyEncounter encounter, PlayerStats stats)
    {
        var world = new GameObject("Blast chunks").AddComponent<ChunkManager>();
        // Edited chunks are refreshed through the spawner, even in this two-chunk fixture.
        var spawner = world.gameObject.AddComponent<ChunkSpawner>();
        spawner.enabled = false;
        var spawnerSettings = new SerializedObject(spawner);
        spawnerSettings.FindProperty("chunkManager").objectReferenceValue = world;
        spawnerSettings.ApplyModifiedPropertiesWithoutUndo();
        ChunkRendererAsync Chunk(int x, params int[] localX)
        {
            var root = new GameObject("Blast chunk " + x);
            root.transform.SetParent(world.transform);
            var origin = new Vector3Int(x, 0, 0);
            root.transform.position = origin;
            var blocks = new BlockType[ChunkData.BlockCount];
            foreach (int blockX in localX) blocks[VoxelIndex.GetIndex(new Vector3Int(blockX, 0, 4))] = BlockType.Stone;
            var chunk = root.AddComponent<ChunkRendererAsync>();
            chunk.chunkData = new ChunkData(blocks, origin);
            world.RegisterChunk(chunk);
            return chunk;
        }

        var left = Chunk(0, 31);
        var right = Chunk(32, 0, 3);
        Task ready = Task.WhenAll(left.RenderingMeshAsync(), right.RenderingMeshAsync());
        while (!ready.IsCompleted) yield return null;
        ready.GetAwaiter().GetResult();
        Require(left.GetComponent<MeshCollider>().enabled && right.GetComponent<MeshCollider>().enabled,
            "Fixture chunks must have collision before the blast");

        int miningEvents = 0;
        world.BlocksMined += _ => miningEvents++;
        world.BlocksDestroyed += _ => miningEvents++;
        Transform player = stats.transform;
        Vector3 start = player.position;
        player.position = new Vector3(31.5f, 0.9f, 0.8f);
        Physics.SyncTransforms();
        EnemyAgent bomb = encounter.Factory.Spawn(Prefab("Bomber"), new Vector3(31.5f, 0.06f, 2.5f));
        Require(Mathf.Approximately(bomb.Definition.bomberTerrainRadius, 3f) &&
            Mathf.Approximately(bomb.Definition.bomberBlastRadius, 3.5f), "Blast radii changed unexpectedly");
        float until = Time.time + 5;
        while (left.GetComponent<MeshCollider>().enabled && Time.time < until) yield return null;
        Require(bomb == null && !left.GetComponent<MeshCollider>().enabled &&
            right.chunkData.Blocks[VoxelIndex.GetIndex(new Vector3Int(0, 0, 4))] == BlockType.Air &&
            right.chunkData.Blocks[VoxelIndex.GetIndex(new Vector3Int(3, 0, 4))] == BlockType.Stone,
            "The blast should remove nearby voxels across the chunk boundary and spare distant voxels");
        Require(stats.Hp < stats.MaxHp && miningEvents == 0 && world.ChunkObjectCount == 2,
            "The explosion must still hit the player without paying for ore or loading chunks");
        int stoneBefore = stats.GetBlockCount(BlockType.Stone);
        var deposit = right.chunkData;
        deposit.Blocks[VoxelIndex.GetIndex(8, 8, 8)] = BlockType.Copper;
        deposit.Blocks[VoxelIndex.GetIndex(9, 8, 8)] = BlockType.Gold;
        deposit.Blocks[VoxelIndex.GetIndex(8, 9, 8)] = BlockType.Stone;
        deposit.ActiveBlockCount += 3;
        var mining = world.DestroyBlocksInChunks(2f, new Vector3(40.5f, 8.5f, 8.5f), 0);
        while (!mining.IsCompleted) yield return null;
        mining.GetAwaiter().GetResult();
        Require(stats.GetBlockCount(BlockType.Copper) == 1 && stats.GetBlockCount(BlockType.Gold) == 1 &&
            stats.GetBlockCount(BlockType.Stone) == stoneBefore + 1, "Mining did not populate the inventory before death");
        Object.Destroy(world.gameObject);
        player.position = start;
        stats.Hp = stats.MaxHp;
        Physics.SyncTransforms();
        yield return null;
        Debug.Log("PASS real voxel destruction across chunk boundary, rebuilt collider and no mining rewards");
    }

    private static IEnumerator CheckPursuit(EnemyEncounter encounter, PlayerStats stats)
    {
        // A sealed corridor makes the player unreachable for longer than the old memory timer.
        var corridor = new GameObject("Pursuit corridor");
        GameObject Wall(float x, float z, float width, float depth)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(corridor.transform);
            wall.transform.position = new Vector3(x, 2, z);
            wall.transform.localScale = new Vector3(width, 4, depth);
            return wall;
        }

        Wall(-1.5f, -3, 1, 10);
        Wall(2.5f, -3, 1, 10);
        Wall(0.5f, 2.5f, 5, 1);
        var barrier = Wall(0.5f, -7.5f, 5, 1);
        var player = stats.transform;
        Vector3 start = player.position;
        player.position = new Vector3(0.5f, 0.9f, 10.5f);
        Physics.SyncTransforms();
        var guard = encounter.Factory.Spawn(Prefab("Swordsman"), new Vector3(0.5f, 0.06f, 0.5f));

        // Move behind the guard, out of sight and beyond its former 28 m vision range.
        player.position = new Vector3(0.5f, 0.9f, -30.5f);
        Physics.SyncTransforms();
        float until = Time.time + 4.8f;
        while (Time.time < until)
        {
            Require(guard != null && guard.State == EnemyState.Chase, "Lost hidden player");
            yield return null;
        }
        Require(guard.transform.position.z < -5 && guard.transform.position.z > -7 &&
            stats.Hp == stats.MaxHp, "Guard failed to approach closed passage safely");

        // Change target again and open the passage without reinitializing the enemy.
        player.position = new Vector3(0.5f, 0.9f, -14.5f);
        barrier.SetActive(false);
        Physics.SyncTransforms();
        until = Time.time + 6;
        while (stats.Hp == stats.MaxHp && Time.time < until) yield return null;
        Require(stats.Hp == stats.MaxHp - guard.Definition.damage, "Did not resume pursuit after mining");
        encounter.Factory.Clear();
        corridor.SetActive(false);
        Object.Destroy(corridor);
        player.position = start;
        stats.Hp = stats.MaxHp;
        Physics.SyncTransforms();
        Debug.Log("PASS hidden player behind guard, approach blocked passage and resume after opening");
    }

    private static IEnumerator CheckAirbornePursuit(EnemyEncounter encounter, PlayerStats stats)
    {
        Transform player = stats.transform;
        Vector3 start = player.position;
        player.position = start + Vector3.up * 5;
        Physics.SyncTransforms();
        var guard = encounter.Factory.Spawn(Prefab("Swordsman"), new Vector3(0, 0.06f, 9));
        float until = Time.time + 4;
        while (guard.transform.position.z > 3 && Time.time < until) yield return null;
        Require(guard.transform.position.z <= 3 && stats.Hp == stats.MaxHp,
            "The swordsman must approach underneath the airborne player without striking through the air");
        player.position = start;
        Physics.SyncTransforms();
        until = Time.time + 3;
        while (stats.Hp == stats.MaxHp && Time.time < until) yield return null;
        Require(stats.Hp == stats.MaxHp - guard.Definition.damage, "The swordsman must strike after the player lands");
        encounter.Factory.Clear();
        stats.Hp = stats.MaxHp;
        Debug.Log("PASS pursue underneath an airborne player and strike after landing");
    }

    private static IEnumerator Combat()
    {
        // Run after entering Play Mode so test components receive their real Awake calls.
        EnemyNavigationChecks.Run();
        Debug.Log("PASS navigation and spawning");
        UnityEngine.Random.InitState(517);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = Vector3.down * 0.5f;
        floor.transform.localScale = new Vector3(160, 1, 160);
        var player = new GameObject("Test player") { layer = 11 };
        player.transform.position = Vector3.up * 0.9f;
        var body = player.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = 0.4f;
        var stats = player.AddComponent<PlayerStats>();
        float maxHp = stats.MaxHp;
        stats.MaxHp = 10000;
        stats.Hp = stats.MaxHp;
        player.AddComponent<AudioListener>();
        var cameraObject = new GameObject("Test camera");
        cameraObject.transform.SetParent(player.transform, false);
        cameraObject.transform.localPosition = Vector3.up * 0.7f;
        Vector3 eye = cameraObject.transform.localPosition;
        cameraObject.transform.localRotation = Quaternion.Euler(0, 90, 0);
        var camera = cameraObject.AddComponent<Camera>();
        player.AddComponent<PlayerCombatTarget>();
        player.AddComponent<PlayerCombat>();
        var host = new GameObject("Encounter");
        host.SetActive(false);
        var encounter = host.AddComponent<EnemyEncounter>();
        var config = new SerializedObject(encounter);
        config.FindProperty("player").objectReferenceValue = stats;
        config.FindProperty("playerCamera").objectReferenceValue = camera;
        config.FindProperty("maximumRadius").floatValue = 25;
        ConfigureSurfaceTest(config, stats);
        Require(config.FindProperty("maximumEnemies").intValue == 1000, "Default encounter capacity");
        config.FindProperty("maximumEnemies").intValue = 50;
        // Accelerate the schedule in this temporary fixture only.
        config.FindProperty("spawnInterval").floatValue = 0.04f;
        config.FindProperty("spawnRetryDelay").floatValue = 0.08f;
        var order = config.FindProperty("spawnOrder");
        order.arraySize = 1;
        order.GetArrayElementAtIndex(0).objectReferenceValue = Prefab("Swordsman");
        config.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
        host.SetActive(true);
        var capacity = CheckCapacity(encounter);
        while (capacity.MoveNext()) yield return null;
        host.SetActive(false);
        config.Update();
        config.FindProperty("spawnInterval").floatValue = 0.1f;
        config.ApplyModifiedPropertiesWithoutUndo();
        stats.MaxHp = maxHp;
        stats.Hp = stats.MaxHp;
        host.SetActive(true);
        var factory = encounter.Factory;
        var bomber = Prefab("Bomber");
        var archer = Prefab("Archer");
        CheckFireball(bomber);
        CheckPresentation();
        Require(bomber.Definition.moveSpeed > Mathf.Max(archer.Definition.moveSpeed, Prefab("Swordsman").Definition.moveSpeed),
            "Bomber must be faster than both guards");
        float until = Time.time + 2;
        while (factory.Count == 0 && Time.time < until) yield return null;
        Require(factory.Count == 1, "Spawner did not create an enemy");
        config.Update();
        config.FindProperty("floorMultipliers").GetArrayElementAtIndex(0).floatValue = 0;
        config.ApplyModifiedPropertiesWithoutUndo();
        var guard = host.GetComponentInChildren<EnemyAgent>();
        float distance = Vector3.Distance(guard.transform.position, encounter.Target.Feet);
        Require(distance >= 14.5f && distance <= 25.1f, "Unexpected spawn distance " + distance);
        until = Time.time + 10;
        while (stats.Hp == stats.MaxHp && Time.time < until) yield return null;
        Require(stats.Hp == stats.MaxHp - guard.Definition.damage, "Swordsman did not reach player and hit once");
        Debug.Log($"PASS natural spawn at {distance:F2} m, chase and melee hit");
        factory.Clear();
        stats.Hp = stats.MaxHp;
        // A guard descending from a ledge can land directly on the player's capsule.
        var raised = factory.Spawn(Prefab("Swordsman"), new Vector3(0, 1.82f, 0));
        until = Time.time + 1.5f;
        while (stats.Hp == stats.MaxHp && Time.time < until) yield return null;
        Require(raised.transform.position.y > 1.5f && stats.Hp == stats.MaxHp - raised.Definition.damage,
            "Melee lost a reachable player directly below the guard");
        factory.Clear();
        stats.Hp = stats.MaxHp;
        Debug.Log("PASS melee on landing above player");
        Vector3 At(float metres) => new Vector3(0, 0.06f, metres);
        var shooter = factory.Spawn(archer, At(5));
        var hover = shooter.transform.Find("HoverRoot");
        Require(hover && hover.Find("Body") && hover.Find("Left leg") && hover.Find("Right leg") &&
            hover.Find("WeaponPivot/Bow_01/ArrowLaunchPoint"), "Ghost body, shroud and bow must share their pivot");
        var shroud = hover.Find("Left leg");
        var localPose = shroud.localRotation;
        float startHover = hover.localPosition.y;
        until = Time.time + 5;
        while (stats.Hp == stats.MaxHp && Time.time < until) yield return null;
        Require(stats.Hp == stats.MaxHp - archer.Definition.damage, "Archer did not deal damage");
        until = Time.time + 1.5f;
        while (shooter.transform.position.z > 4f && Time.time < until) yield return null;
        Require(shooter.transform.position.z <= 4f, "Archer did not advance between shots");
        float beforePause = hover.localPosition.y;
        Require(beforePause > startHover + .005f && Quaternion.Angle(shroud.localRotation, localPose) < .1f,
            "The shroud should hover without taking steps");
        Time.timeScale = 0;
        yield return null;
        float pausedHeight = hover.localPosition.y;
        double pauseEnd = EditorApplication.timeSinceStartup + 0.3;
        while (EditorApplication.timeSinceStartup < pauseEnd) yield return null;
        Require(Mathf.Approximately(hover.localPosition.y, pausedHeight), "Ghost drifted while paused");
        Time.timeScale = 1;
        Debug.Log("PASS ghost motion, shroud, launch point and pause");
        factory.Clear();
        Debug.Log("PASS ranged hit and advance between shots");
        stats.Hp = stats.MaxHp;
        var bomb = factory.Spawn(bomber, At(7));
        // A carried fireball must only detonate when the fuse tells it to.
        bomb.GetComponentInChildren<FireBallEffect>().Lifetime = 0;
        until = Time.time + 5;
        while (!bomb.IsArmed && Time.time < until) yield return null;
        Require(bomb.IsArmed && stats.Hp == stats.MaxHp, "Bomber must approach and warn before damage");
        var ember = bomb.GetComponentInChildren<FireBallEffect>();
        Require(ember.GetComponent<MeshFilter>().sharedMesh != null && ember.GetComponent<Light>().enabled,
            "No visible ember during countdown");
        Require(bomb.GetComponent<AudioSource>().clip != null, "No warning assigned");
        Debug.Log("PASS Crypt ember and fuse light");
        Time.timeScale = 0;
        double resume = EditorApplication.timeSinceStartup + 1.1;
        while (EditorApplication.timeSinceStartup < resume) yield return null;
        Require(bomb != null && bomb.IsArmed && stats.Hp == stats.MaxHp, "Fuse ran while paused");
        Time.timeScale = 1;
        until = Time.time + 1.5f;
        while (Time.time < until) yield return null;
        Require(factory.Count == 0 && stats.Hp == stats.MaxHp - bomber.Definition.damage,
            "Detonation must apply exactly one hit then remove the bomber");
        Debug.Log("PASS pursuit, warning, pause and single detonation");

        stats.Hp = stats.MaxHp;
        bomb = factory.Spawn(bomber, At(1.7f));
        until = Time.time + 0.5f;
        while (!bomb.IsArmed && Time.time < until) yield return null;
        Require(bomb.IsArmed, "Second bomber failed to arm");
        player.transform.position += Vector3.right * 7;
        until = Time.time + 1.2f;
        while (Time.time < until) yield return null;
        Require(factory.Count == 0 && stats.Hp == stats.MaxHp, "Moving away should avoid damage");
        player.transform.position = Vector3.up * 0.9f;
        Physics.SyncTransforms();

        bomb = factory.Spawn(bomber, At(1.7f));
        until = Time.time + 0.5f;
        while (!bomb.IsArmed && Time.time < until) yield return null;
        Require(bomb.IsArmed, "Third bomber failed to arm");
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(0, 1, 0.8f);
        wall.transform.localScale = new Vector3(3, 2, 0.2f);
        Physics.SyncTransforms();
        until = Time.time + 1.2f;
        while (Time.time < until) yield return null;
        Require(factory.Count == 0 && stats.Hp == stats.MaxHp, "Solid cover should stop blast damage");
        var blocked = factory.Spawn(Prefab("Swordsman"), At(1.5f));
        var melee = new MeleeEnemyAttack();
        Require(!melee.TryAttack(blocked, encounter.Target) && stats.Hp == stats.MaxHp,
            "Melee passed through cover");
        wall.SetActive(false);
        Require(melee.CanAttack(blocked, encounter.Target), "Unobstructed melee was blocked");
        factory.Clear();
        Debug.Log("PASS dodging, blast and melee cover");

        bomb = factory.Spawn(bomber, At(2f));
        until = Time.time + 0.5f;
        while (!bomb.IsArmed && Time.time < until) yield return null;
        Require(bomb.IsArmed, "Fourth bomber failed to arm");
        var nearby = factory.Spawn(Prefab("Swordsman"), At(3));
        nearby.gameObject.AddComponent<BoxCollider>();
        Physics.SyncTransforms();
        var ball = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Spells/FireBall.prefab");
        var shot = Object.Instantiate(ball, bomb.Eye - Vector3.forward * 1.15f, Quaternion.identity);
        shot.GetComponent<FireBallData>().Radius = 3;
        shot.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * stats.SpeedBulletInSecond;
        until = Time.time + 0.4f;
        while (shot != null && Time.time < until) yield return null;
        Require(shot == null, "Player fireball did not collide with the enemy layer");
        Require(nearby.GetComponent<EnemyHealth>().Current == nearby.Definition.health - 1, "Duplicate blast damage");
        Require(factory.Count == 1 && bomb == null, "Killing an armed bomber did not cancel its fuse");
        float afterShot = stats.Hp;
        Require(afterShot < stats.MaxHp && afterShot >= stats.MaxHp - 20, "Close fireball failed to hit its caster");
        factory.Clear();
        until = Time.time + 1.2f;
        while (Time.time < until) yield return null;
        Require(stats.Hp == afterShot, "Defeated bomber damaged player");
        stats.Hp = stats.MaxHp;
        Debug.Log("PASS player fireball collision, multiple colliders and fuse cancellation");

        var reactions = CheckDamageReactions(encounter, stats, camera);
        while (reactions.MoveNext()) yield return null;
        var pursuit = CheckPursuit(encounter, stats);
        while (pursuit.MoveNext()) yield return null;
        var airborne = CheckAirbornePursuit(encounter, stats);
        while (airborne.MoveNext()) yield return null;
        var despawn = CheckDespawn(encounter, camera);
        while (despawn.MoveNext()) yield return null;
        stats.Hp = stats.MaxHp;
        var terrain = CheckBomberTerrain(encounter, stats);
        while (terrain.MoveNext()) yield return null;
        stats.SumCoins = 37;
        stats.MoveSpeedMultiplier = 1.2f;
        int deaths = 0;
        stats.Died += () => deaths++;
        player.transform.position += Vector3.right * 2;
        factory.Spawn(archer, At(6));
        stats.Hp = 1;
        Physics.SyncTransforms();
        factory.Spawn(bomber, At(1.7f) + Vector3.right * 2);
        until = Time.time + 2;
        while (stats.Hp > 0 && Time.time < until) yield return null;
        Require(stats.Hp == 0 && deaths == 1, "Enemy damage should trigger death exactly once");
        until = Time.time + 0.6f;
        while (Time.time < until) yield return null;
        var fade = GameObject.Find("HealthHud/DeathFade").GetComponent<UnityEngine.UI.Image>();
        Require(stats.Hp == 0 && camera.transform.localPosition.y < eye.y - 0.05f && fade.enabled,
            "Death should lower the first-person camera before loading");
        Debug.Log("PASS lethal enemy hit and death animation. RunMine checks the complete restart.");
    }
}
