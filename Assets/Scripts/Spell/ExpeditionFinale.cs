using UnityEngine;
using UnityEngine.SceneManagement;

public static class ExpeditionFinale
{
    public const int RequiredLevel = ExpeditionController.RequiredLevel;
    private static ExpeditionController current;
    public static bool Won => current != null && current.Won;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Listen()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneLoader.GameScene || current != null || TerrainGenerator.Main == null) return;
        var core = new GameObject("Expedition Core");
        core.transform.position = TerrainGenerator.Main.CorePosition;
        current = core.AddComponent<ExpeditionController>();
    }

    internal static bool TryBreak(PlayerStats caster, Vector3 point, float radius) =>
        current != null && current.TryBreak(caster, point, radius);

    internal static void ShowDefeat(PlayerStats player)
    {
        if (Won || GameStateController.Current == GameState.Defeat) return;
        if (current != null)
            current.Finish(player, false);
        else
        {
            GameStateController.Finish(false);
            FinaleView.Defeat(0, player.TotalBlocksMined, player.DestructionLevel, player.SumCoins);
        }
    }
}
