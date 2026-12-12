using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoadingSceneController : MonoBehaviour
{
    [SerializeField] private RectTransform wheel;
    [SerializeField] private Image progress;
    [SerializeField, Min(.1f)] private float minimumDisplayTime = 0.7f;
    [SerializeField, Min(0f)] private float degreesPerSecond = 85f;

    private void Update()
    {
        wheel.Rotate(0f, 0f, -degreesPerSecond * Mathf.Min(Time.unscaledDeltaTime, .05f));
    }

    private IEnumerator Start()
    {
        bool enteringGame = SceneLoader.TargetScene == SceneLoader.GameScene;
        if (enteringGame)
        {
            DontDestroyOnLoad(transform.root.gameObject);
            GetComponentInParent<Canvas>().sortingOrder = short.MaxValue;
        }
        progress.fillAmount = 0f;
        float fillRate = 1f / Mathf.Max(.1f, minimumDisplayTime);
        AsyncOperation operation = SceneManager.LoadSceneAsync(SceneLoader.TargetScene);
        operation.allowSceneActivation = false;

        while (true)
        {
            float loadProgress = Mathf.Clamp01(operation.progress / .9f);
            // Scene loading can stall a frame. Keep the visual fill from jumping after that stall.
            float step = fillRate * Mathf.Min(Time.unscaledDeltaTime, .05f);
            progress.fillAmount = Mathf.MoveTowards(progress.fillAmount, loadProgress, step);

            // Display the completed ring for a frame before activating the next scene.
            yield return null;
            if (progress.fillAmount >= 1f)
                break;
        }

        operation.allowSceneActivation = true;
        yield return operation;
        if (enteringGame)
        {
            while (SceneManager.GetActiveScene().name == SceneLoader.GameScene &&
                   (ChunkSpawner.Main == null || !ChunkSpawner.Main.IsWorldReady))
                yield return null;
            Destroy(transform.root.gameObject);
        }
    }
}
