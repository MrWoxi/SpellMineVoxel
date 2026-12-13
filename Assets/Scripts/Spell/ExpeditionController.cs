using UnityEngine;

[RequireComponent(typeof(ExpeditionCore))]
public sealed class ExpeditionController : MonoBehaviour
{
    internal const int RequiredLevel = 9;
    internal bool Won { get; private set; }
    private ExpeditionCore core;
    private float elapsed;
    private float hideHintAt;
    private GameObject hint;
    private GameObject result;

    private void Awake()
    {
        core = GetComponent<ExpeditionCore>();
        core.Shattered += RevealVictory;
    }

    private void OnDestroy() => core.Shattered -= RevealVictory;

    private void Update()
    {
        if (ChunkSpawner.Main != null && ChunkSpawner.Main.IsWorldReady &&
            GameStateController.Current == GameState.Gameplay &&
            PlayerStats.MainPlayerStats != null && PlayerStats.MainPlayerStats.Hp > 0f)
            elapsed += Time.deltaTime;
        if (hint != null && hint.activeSelf && Time.time >= hideHintAt) hint.SetActive(false);
    }

    internal bool TryBreak(PlayerStats caster, Vector3 point, float radius)
    {
        if (Won || GameStateController.Current != GameState.Gameplay || Time.timeScale <= 0f ||
            caster == null || !caster.CanReceiveMiningRewards || !core.InBlast(point, radius)) return false;

        if (caster.DestructionLevel < RequiredLevel)
        {
            if (hint == null) hint = FinaleView.Hint(RequiredLevel);
            hint.SetActive(true);
            hideHintAt = Time.time + 2.5f;
            return false;
        }

        Won = true;
        core.Shatter();
        Finish(caster, true);
        return true;
    }

    private void RevealVictory() => result.SetActive(true);

    internal void Finish(PlayerStats player, bool victory)
    {
        if (hint != null) hint.SetActive(false);
        enabled = false;
        GameStateController.Finish(victory);
        int seconds = Mathf.FloorToInt(elapsed);
        if (victory)
        {
            result = FinaleView.Victory(seconds, player.TotalBlocksMined);
            result.SetActive(false);
        }
        else
            FinaleView.Defeat(seconds, player.TotalBlocksMined, player.DestructionLevel, player.SumCoins);
    }
}
