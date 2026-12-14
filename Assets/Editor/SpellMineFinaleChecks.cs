using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Start in Play Mode on Menu. Only the two temporary runs use the reduced chunk radii.
public static class SpellMineFinaleChecks
{
    public static string Status { get; private set; } = "Idle";
    private static IEnumerator checks;
    private static double deadline;
    private static int frame;

    [MenuItem("Tools/SpellMine/Check recovery and finales")]
    public static void Run()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != SceneLoader.MenuScene || checks != null)
            throw new InvalidOperationException("Start the check in Play Mode on Menu.");

        Status = "Running";
        checks = Check();
        deadline = EditorApplication.timeSinceStartup + 120;
        frame = -1;
        SceneManager.sceneLoaded += LimitWorld;
        EditorApplication.update += Tick;
    }

    private static void LimitWorld(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneLoader.GameScene || ChunkSpawner.Main == null) return;
        var config = new SerializedObject(ChunkSpawner.Main);
        config.FindProperty("ChunkViewRadiusXZ").intValue = 3;
        config.FindProperty("ChunkViewRadiusY").intValue = 2;
        config.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Tick()
    {
        try
        {
            Require(Application.isPlaying, "Play Mode stopped");
            Require(EditorApplication.timeSinceStartup < deadline, "Timeout");
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (checks.MoveNext()) return;
            Status = "PASS";
            Debug.Log("PASS recovery, defeat, restart, core level gate and victory");
        }
        catch (Exception exception)
        {
            Status = "FAIL " + exception.Message;
            Debug.LogException(exception);
        }
        EditorApplication.update -= Tick;
        SceneManager.sceneLoaded -= LimitWorld;
        checks = null;
    }

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    private static bool Ready => ChunkSpawner.Main != null && ChunkSpawner.Main.IsWorldReady &&
        PlayerStats.MainPlayerStats != null && PlayerStats.MainPlayerStats.isActiveAndEnabled &&
        GameStateController.Current == GameState.Gameplay;

    private static IEnumerator Check()
    {
        SceneLoader.LoadGame();
        while (!Ready) yield return null;
        var player = PlayerStats.MainPlayerStats;
        // Supply a nearby pickup without waiting for a random cave spawn. LateUpdate handles consumption.
        var healer = player.GetComponent<HealingCubeSpawner>();
        player.Hp = 50;
        var cube = new GameObject("Test healing cube");
        cube.transform.position = player.transform.position;
        typeof(HealingCubeSpawner).GetField("healingCube", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(healer, cube);
        float until = Time.time + 2;
        while (cube != null && Time.time < until) yield return null;
        Require(cube == null && player.Hp == 75, "The cube must disappear and heal exactly 25 HP");

        float delay = new SerializedObject(player).FindProperty("manaRegenDelay").floatValue;
        Require(player.TrySpendMana(20), "Cannot spend mana");
        float low = player.Mana;
        double start = Time.timeAsDouble;
        while (Time.timeAsDouble - start < delay)
        {
            Require(player.Mana == low, "Mana recovered before the delay");
            yield return null;
        }
        until = Time.time + 5;
        while (player.Mana < player.MaxMana && Time.time < until) yield return null;
        Require(player.Mana == player.MaxMana, "Automatic mana recovery did not refill the bar");

        player.Hp = 0;
        until = Time.unscaledTime + 5;
        while (GameStateController.Current != GameState.Defeat && Time.unscaledTime < until) yield return null;
        var defeat = GameObject.Find("Expedition Defeat");
        Require(defeat != null && GameStateController.Current == GameState.Defeat &&
            Time.timeScale == 0 && !ExpeditionFinale.Won, "Invalid defeat state");
        defeat.GetComponentInChildren<Button>().onClick.Invoke();
        while (player != null || !Ready) yield return null;
        player = PlayerStats.MainPlayerStats;
        Require(player.Hp == player.MaxHp && player.Mana == player.MaxMana &&
            player.DestructionLevel == 0 && Time.timeScale == 1, "New run did not reset the player");

        Vector3 position = TerrainGenerator.Main.CorePosition;
        player.CommitAstralRank(SkillId.Core, 8);
        Require(!ExpeditionFinale.TryBreak(player, position, 2f) && !ExpeditionFinale.Won &&
            GameStateController.Current == GameState.Gameplay, "Level 8 destroyed the core");
        player.CommitAstralRank(SkillId.Core, 9);
        Require(ExpeditionFinale.TryBreak(player, position, 2f) && ExpeditionFinale.Won &&
            GameStateController.Current == GameState.Victory && Time.timeScale == 0, "Level 9 failed to win");
        Require(!ExpeditionFinale.TryBreak(player, position, 2f), "Duplicate victory");
        until = Time.unscaledTime + 4;
        while (GameObject.Find("Gold rim/Victory") == null && Time.unscaledTime < until) yield return null;
        Require(GameObject.Find("Gold rim/Victory") != null, "Missing victory panel");
    }
}
