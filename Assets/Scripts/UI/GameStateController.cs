using UnityEngine;
using UnityEngine.InputSystem;

public enum GameState { Menu, Loading, Gameplay, Pause, Trading, Victory, Defeat, Dying }

internal interface IBackHandler
{
    void HandleBack();
}

public sealed class GameStateController : MonoBehaviour
{
    public static GameState Current { get; private set; }

    private static float gameplaySpeed;
    private static IBackHandler trading;
    private static int closedTradeFrame;
    private static PlayerController movement;
    private static Behaviour wand;
    private static bool resumeMovement;
    private static bool resumeWand;
    private IBackHandler back;

    internal static void InitializeMenu(GameObject root, IBackHandler handler)
    {
        root.AddComponent<GameStateController>().back = handler;
        movement = null;
        wand = null;
        Enter(GameState.Menu);
    }

    internal static void InitializeGameplay(GameObject root, IBackHandler handler,
        PlayerController controller, Behaviour wandInput)
    {
        root.AddComponent<GameStateController>().back = handler;
        movement = controller;
        wand = wandInput;
        resumeMovement = resumeWand = false;
        gameplaySpeed = 1f;
        closedTradeFrame = -1;
        Enter(GameState.Gameplay);
    }

    internal static void BeginLoading() => Enter(GameState.Loading);

    internal static bool TryPause()
    {
        if (Current != GameState.Gameplay || (movement != null &&
            (!movement.gameObject.activeInHierarchy || !movement.CanAcceptInput))) return false;
        Enter(GameState.Pause);
        return true;
    }

    internal static void Resume()
    {
        if (Current == GameState.Pause) Enter(GameState.Gameplay);
    }

    internal static bool TryTrade(IBackHandler interaction)
    {
        if (Current != GameState.Gameplay || Time.timeScale <= 0f) return false;
        trading = interaction;
        Enter(GameState.Trading);
        return true;
    }

    internal static void EndTrade(IBackHandler interaction)
    {
        if (Current != GameState.Trading || trading != interaction) return;
        closedTradeFrame = Time.frameCount;
        Enter(GameState.Gameplay);
    }

    internal static void BeginDeath()
    {
        if (Current == GameState.Gameplay) Enter(GameState.Dying);
    }

    internal static void Finish(bool victory) => Enter(victory ? GameState.Victory : GameState.Defeat);

    private static void Enter(GameState state)
    {
        if (Current == GameState.Gameplay && state != GameState.Gameplay)
        {
            gameplaySpeed = Time.timeScale;
            resumeMovement = movement != null && movement.enabled;
            resumeWand = wand != null && wand.enabled;
            if (resumeMovement) movement.enabled = false;
            if (resumeWand) wand.enabled = false;
            if (state == GameState.Trading && resumeMovement &&
                movement.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
                body.linearVelocity = body.useGravity ? Vector3.up * body.linearVelocity.y : Vector3.zero;
        }
        if (state != GameState.Trading) trading = null;
        Current = state;
        Time.timeScale = state switch
        {
            GameState.Gameplay or GameState.Dying => gameplaySpeed,
            GameState.Loading or GameState.Menu => 1f,
            _ => 0f
        };
        if (state == GameState.Gameplay)
        {
            if (resumeMovement && movement != null) movement.enabled = true;
            if (resumeWand && wand != null) wand.enabled = true;
        }
        ApplyCursor();
    }

    private static void ApplyCursor()
    {
        bool playing = Current is GameState.Gameplay or GameState.Dying;
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused) ApplyCursor();
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (Current == GameState.Trading)
            trading.HandleBack();
        else if (Current is GameState.Menu or GameState.Pause ||
            (Current == GameState.Gameplay && closedTradeFrame != Time.frameCount))
            back.HandleBack();
    }
}
