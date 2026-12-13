using UnityEngine;
using UnityEngine.SceneManagement;

public static class SceneLoader
{
    public const string MenuScene = "Menu";
    public const string LoadingScene = "Loading";
    public const string GameScene = "SampleScene";

    public static string TargetScene { get; private set; } = MenuScene;

    public static void Load(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName) || sceneName == LoadingScene)
            return;

        GameStateController.BeginLoading();
        TargetScene = sceneName;
        SceneManager.LoadScene(LoadingScene);
    }

    public static void LoadGame() => Load(GameScene);
    public static void LoadMenu() => Load(MenuScene);

    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
