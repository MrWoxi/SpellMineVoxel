using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

public sealed class LeaderboardSender : MonoBehaviour
{
    public const int MaxNameLength = 24;
    private string endpoint = "https://leaderboardspell.up.railway.app/submit_score.php";
    private UnityWebRequest pending;
    private bool submitted;

    public static string ScoreLabel(long blocks) => $"Добыто блоков: {blocks}";

    public void Send(string name, long blocks, Action<bool, string> done)
    {
        if (pending != null || submitted)
            return;

        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name == "0" || name.Length > MaxNameLength)
        {
            done(false, "Введите имя от 1 до 24 символов, кроме «0».");
            return;
        }

        var form = new WWWForm();
        form.AddField("name", name);
        form.AddField("score", blocks.ToString(CultureInfo.InvariantCulture));
        StartCoroutine(Submit(form, done));
    }

    private IEnumerator Submit(WWWForm form, Action<bool, string> done)
    {
        UnityWebRequestAsyncOperation operation;
        try
        {
            pending = UnityWebRequest.Post(endpoint, form);
            pending.timeout = 10;
            operation = pending.SendWebRequest();
        }
        catch (Exception)
        {
            ReleaseRequest();
            done(false, "Не удалось подключиться к серверу.");
            yield break;
        }

        yield return operation;
        submitted = pending.result == UnityWebRequest.Result.Success &&
                    pending.downloadHandler.text.Trim() == "Success";
        ReleaseRequest();
        done(submitted, submitted ? "Результат отправлен!" : "Сервер не подтвердил отправку. Попробуйте ещё раз.");
    }

    private void OnDestroy() => ReleaseRequest();

    private void ReleaseRequest()
    {
        pending?.Dispose();
        pending = null;
    }
}
