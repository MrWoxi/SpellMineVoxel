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
        if (AudioManager.Instance != null)
        {
            // Проверяем, куда мы грузимся: в игру или в меню
            if (SceneLoader.TargetScene == SceneLoader.GameScene)
            {
                AudioManager.Instance.PlayGameMusic();
            }
            else
            {
                AudioManager.Instance.PlayMenuMusic();
            }
        }

        progress.fillAmount = 0f;
        float fillRate = 1f / Mathf.Max(.1f, minimumDisplayTime);
        AsyncOperation operation = SceneManager.LoadSceneAsync(SceneLoader.TargetScene);
        operation.allowSceneActivation = false;

        while (true)
        {
            float loadProgress = Mathf.Clamp01(operation.progress / .9f);
            float step = fillRate * Mathf.Min(Time.unscaledDeltaTime, .05f);
            progress.fillAmount = Mathf.MoveTowards(progress.fillAmount, loadProgress, step);

            yield return null;
            if (progress.fillAmount >= 1f)
                break;
        }

        operation.allowSceneActivation = true;
        yield return operation;
    }
}