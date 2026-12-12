using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadingSceneController : MonoBehaviour
{
    private const float SceneActivationProgress = .9f;
    private const float GameSceneLoadShare = .15f;
    private const float FinalizingProgress = .99f;

    [SerializeField] private RectTransform wheel;
    [SerializeField] private UnityEngine.UI.Image progress;
    [SerializeField, Min(.1f)] private float minimumDisplayTime = 0.7f;
    [SerializeField, Min(0f)] private float degreesPerSecond = 85f;

    private void Update()
    {
        wheel.Rotate(0f, 0f, -degreesPerSecond * Mathf.Min(Time.unscaledDeltaTime, .05f));
    }

    private IEnumerator Start()
    {
        string targetScene = SceneLoader.TargetScene;
        bool enteringGame = targetScene == SceneLoader.GameScene;
        GameObject loadingRoot = transform.root.gameObject;
        if (enteringGame)
        {
            DontDestroyOnLoad(loadingRoot);
            GetComponentInParent<Canvas>().sortingOrder = short.MaxValue;
        }

        progress.fillAmount = 0f;
        float displayUntil = Time.unscaledTime + minimumDisplayTime;
        float fillRate = 1f / Mathf.Max(.1f, minimumDisplayTime);
        float sceneLoadShare = enteringGame ? GameSceneLoadShare : 1f;

        // Draw the loading screen before starting the next scene load.
        yield return null;
        AsyncOperation operation = SceneManager.LoadSceneAsync(targetScene);
        operation.allowSceneActivation = enteringGame;

        while (!operation.isDone)
        {
            float loadProgress = Mathf.Clamp01(operation.progress / SceneActivationProgress);
            AdvanceProgress(sceneLoadShare * loadProgress, fillRate);

            if (!enteringGame && operation.progress >= SceneActivationProgress && Time.unscaledTime >= displayUntil)
            {
                progress.fillAmount = 1f;
                yield return null;
                operation.allowSceneActivation = true;
                yield break;
            }

            yield return null;
        }

        while (SceneManager.GetActiveScene().name == targetScene)
        {
            ChunkSpawner spawner = ChunkSpawner.Main;
            if (spawner != null && spawner.IsWorldReady && Time.unscaledTime >= displayUntil)
            {
                progress.fillAmount = 1f;
                yield return null;
                break;
            }

            float worldProgress = spawner != null ? spawner.InitialLoadProgress : 0f;
            AdvanceProgress(Mathf.Lerp(sceneLoadShare, FinalizingProgress, worldProgress), fillRate);
            yield return null;
        }

        Destroy(loadingRoot);
    }

    private void AdvanceProgress(float target, float fillRate)
    {
        // Limit the visual step after a stalled frame.
        float step = fillRate * Mathf.Min(Time.unscaledDeltaTime, .05f);
        progress.fillAmount = Mathf.MoveTowards(progress.fillAmount, target, step);
    }
}
