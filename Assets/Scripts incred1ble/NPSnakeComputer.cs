using System.Collections;
using FMODUnity;
using NightProtocol.Mechanics;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class NPSnakeComputer : NPInteractable
{
    [SerializeField] private GreyboxFirstPerson playerController;
    [SerializeField] private NPShiftProgress shiftProgress;
    [SerializeField] private SnakeGameSession session;
    [SerializeField] private GameObject gameWindow;
    [SerializeField] private Renderer screenRenderer;
    [SerializeField, Min(0)] private int screenMaterialIndex = 1;
    [SerializeField] private Material gameScreenMaterial;
    [SerializeField, Min(0f)] private float closeDelayAfterWin = 2f;
    [SerializeField] private EventReference openSound;
    [SerializeField] private EventReference winSound;

    private bool playing;
    private bool screenOn;

    public override string Prompt => "E - Play Snake";
    public override bool IsAvailable => shiftProgress && shiftProgress.CanPlaySnake && session && !playing;

    private void Awake()
    {
        if (gameWindow)
            gameWindow.SetActive(false);

        if (session)
            session.TargetScore = NPShiftProgress.SnakeTargetScore;
    }

    private void OnEnable()
    {
        if (!session)
            return;

        session.ScoreChanged += OnScoreChanged;
        session.Won += OnWon;
    }

    private void OnDisable()
    {
        if (session)
        {
            session.ScoreChanged -= OnScoreChanged;
            session.Won -= OnWon;
        }

        if (playing)
            Close();
    }

    private void Update()
    {
        if (!screenOn && session && shiftProgress && shiftProgress.CurrentStep >= NPShiftProgress.Step.SnakeGame)
            TurnScreenOn();

        if (playing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            StartCoroutine(CloseNextFrame());
    }

    public override void Interact()
    {
        if (!IsAvailable || !playerController)
            return;

        TurnScreenOn();
        playing = true;

        if (gameWindow)
            gameWindow.SetActive(true);

        playerController.SetGameplayInput(false);
        Cursor.visible = false;
        session.Begin();

        if (!openSound.IsNull)
            RuntimeManager.PlayOneShot(openSound, transform.position);
    }

    public void Close()
    {
        if (!playing)
            return;

        playing = false;

        if (session)
            session.End();

        if (gameWindow)
            gameWindow.SetActive(false);

        if (playerController && playerController.isActiveAndEnabled)
            playerController.SetGameplayInput(true);
    }

    private IEnumerator CloseNextFrame()
    {
        yield return null;
        Close();
    }

    private IEnumerator CloseAfterWin()
    {
        yield return new WaitForSecondsRealtime(closeDelayAfterWin);
        Close();
    }

    private void TurnScreenOn()
    {
        if (screenOn || !session)
            return;

        screenOn = true;
        session.SetDisplayActive(true);

        if (!screenRenderer || !gameScreenMaterial)
            return;

        var materials = screenRenderer.sharedMaterials;
        if (screenMaterialIndex >= materials.Length)
            return;

        materials[screenMaterialIndex] = gameScreenMaterial;
        screenRenderer.sharedMaterials = materials;
    }

    private void OnScoreChanged(int score)
    {
        if (shiftProgress)
            shiftProgress.ReportSnakeScore(score);
    }

    private void OnWon()
    {
        if (shiftProgress)
            shiftProgress.CompleteSnakeGame();

        if (!winSound.IsNull)
            RuntimeManager.PlayOneShot(winSound, transform.position);

        StartCoroutine(CloseAfterWin());
    }
}
