using System;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using SpellMineVoxel.Enemies;
using Object = UnityEngine.Object;

// Run from an isolated batch Editor with -executeMethod EnemyPlayChecks.Run (without -quit).
[InitializeOnLoad]
public static class EnemyPlayChecks
{
    private const string Active = "SpellMineVoxel.EnemyChecks";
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
            deadline = EditorApplication.timeSinceStartup + 100;
            checks = Combat();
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
        Require(settings.FindProperty("maximumEnemies").intValue == 20 &&
            settings.FindProperty("player").objectReferenceValue != null && order.arraySize == 3 &&
            order.GetArrayElementAtIndex(0).objectReferenceValue == Prefab("Swordsman") &&
            order.GetArrayElementAtIndex(1).objectReferenceValue == Prefab("Bomber") &&
            order.GetArrayElementAtIndex(2).objectReferenceValue == Prefab("Archer"), "SampleScene references or limit");
        Debug.Log("PASS SampleScene references and capacity 20");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Active, true);
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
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
            !bomber.GetComponentInChildren<ExplosionDestroyed>(true) &&
            new SerializedObject(nested).FindProperty("manualDetonation").boolValue, "Unsafe bomber components");
        Require(original.GetComponent<ExplosionDestroyed>() && original.GetComponent<Rigidbody>() &&
            original.GetComponent<Collider>() && !new SerializedObject(original.GetComponent<FireBallEffect>())
                .FindProperty("manualDetonation").boolValue, "Player fireball was modified");
        Debug.Log("PASS shared FireBall prefab, separate damage and mining components");
    }

    private static IEnumerator CheckCapacity(EnemyEncounter encounter)
    {
        var factory = encounter.Factory;
        float until = Time.time + 5;
        while (factory.Count < 20 && Time.time < until) yield return null;
        Require(factory.Count == 20, "Expected 20 active automatic spawns");
        until = Time.time + 0.3f;
        while (Time.time < until)
        {
            Require(factory.Count == 20, "Encounter exceeded its limit");
            yield return null;
        }
        encounter.GetComponentInChildren<EnemyHealth>().TakeDamage(new DamageInfo(100, Faction.Player, Vector3.zero));
        Require(factory.Count == 19, "Dead guard still occupies a slot");
        until = Time.time + 2;
        while (factory.Count < 20 && Time.time < until) yield return null;
        Require(factory.Count == 20, "Empty slot was not filled");
        Debug.Log("PASS 20 active guards, 21st blocked, slot refilled after kill");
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

    private static IEnumerator Combat()
    {
        // Run after entering Play Mode so test components receive their real Awake calls.
        EnemyNavigationChecks.Run();
        Debug.Log("PASS navigation and spawning");
        UnityEngine.Random.InitState(517);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = Vector3.down * 0.5f;
        floor.transform.localScale = new Vector3(80, 1, 80);
        var player = new GameObject("Test player") { layer = 11 };
        player.transform.position = Vector3.up * 0.9f;
        var body = player.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = 0.4f;
        var stats = player.AddComponent<PlayerStats>();
        player.AddComponent<AudioListener>();
        var host = new GameObject("Encounter");
        host.SetActive(false);
        var encounter = host.AddComponent<EnemyEncounter>();
        var config = new SerializedObject(encounter);
        config.FindProperty("player").objectReferenceValue = stats;
        config.FindProperty("firstSpawnDelay").floatValue = 0.1f;
        Require(config.FindProperty("maximumEnemies").intValue == 20, "Default encounter capacity");
        // Accelerate the schedule in this temporary fixture only.
        config.FindProperty("spawnInterval").floatValue = 0.04f;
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
        config.FindProperty("spawnInterval").floatValue = 60;
        config.ApplyModifiedPropertiesWithoutUndo();
        stats.Hp = stats.MaxHp;
        host.SetActive(true);
        var factory = encounter.Factory;
        var bomber = Prefab("Bomber");
        var archer = Prefab("Archer");
        CheckFireball(bomber);
        Require(bomber.Definition.moveSpeed > Mathf.Max(archer.Definition.moveSpeed, Prefab("Swordsman").Definition.moveSpeed),
            "Bomber must be faster than both guards");
        float until = Time.time + 2;
        while (factory.Count == 0 && Time.time < until) yield return null;
        Require(factory.Count == 1, "Spawner did not create an enemy");
        var guard = host.GetComponentInChildren<EnemyAgent>();
        float distance = Vector3.Distance(guard.transform.position, encounter.Target.Feet);
        Require(distance >= 8.5f && distance <= 16.1f, "Unexpected spawn distance " + distance);
        until = Time.time + 9;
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
        factory.Clear();
        until = Time.time + 1.2f;
        while (Time.time < until) yield return null;
        Require(stats.Hp == stats.MaxHp, "Defeated bomber damaged player");
        Debug.Log("PASS player fireball collision, multiple colliders and fuse cancellation");

        var pursuit = CheckPursuit(encounter, stats);
        while (pursuit.MoveNext()) yield return null;
        factory.Spawn(archer, At(40));
        factory.RemoveFar(Vector3.zero, 36);
        Require(factory.Count == 0, "Distant enemy was not removed");
        stats.SumCoins = 37;
        player.transform.position += Vector3.right * 2;
        factory.Spawn(archer, At(6));
        stats.Hp = 1;
        Physics.SyncTransforms();
        factory.Spawn(bomber, At(1.7f) + Vector3.right * 2);
        until = Time.time + 2;
        while (stats.Hp < stats.MaxHp && Time.time < until) yield return null;
        yield return null;
        Require(factory.Count == 0 && stats.Hp == stats.MaxHp && stats.SumCoins == 37 &&
            player.transform.position == Vector3.up * 0.9f, "Respawn failed");
        encounter.Target.TakeDamage(new DamageInfo(1, Faction.Enemy, player.transform.position));
        Require(stats.Hp == stats.MaxHp, "No protection after respawn");
        Debug.Log("PASS despawn, fatal bomber hit, restored position, coins and immunity");
    }
}
