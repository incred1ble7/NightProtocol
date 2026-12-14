using System.Collections;
using FMOD.Studio;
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

    [Header("FMOD - Computer")]
    [SerializeField] private EventReference screenOnSound;
    [SerializeField] private EventReference openSound;
    [SerializeField] private EventReference startSound;
    [SerializeField] private EventReference exitSound;

    [Header("FMOD - Snake")]
    [SerializeField] private EventReference turnSound;
    [SerializeField] private EventReference eatSound;
    [SerializeField] private EventReference gameOverSound;
    [SerializeField] private EventReference restartSound;
    [SerializeField] private EventReference winSound;
    [SerializeField] private EventReference musicSound;

    private EventInstance musicInstance;
    private bool musicStarted;
    private bool playing;
    private bool screenOn;

    public override string Prompt => "E - Play Snake";
    public override bool IsAvailable => shiftProgress && shiftProgress.CanPlaySnake && session && !playing;

    private GameObject AudioAnchor => playerController && playerController.viewCamera
        ? playerController.viewCamera.gameObject
        : gameObject;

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

        session.Eaten += OnEaten;
        session.Lost += OnLost;
        session.Restarted += OnRestarted;
        session.Turned += OnTurned;
        session.ScoreChanged += OnScoreChanged;
        session.Won += OnWon;
    }

    private void OnDisable()
    {
        if (session)
        {
            session.Eaten -= OnEaten;
            session.Lost -= OnLost;
            session.Restarted -= OnRestarted;
            session.Turned -= OnTurned;
            session.ScoreChanged -= OnScoreChanged;
            session.Won -= OnWon;
        }

        CloseInternal(playExitSound: false);
        if (musicInstance.isValid())
            musicInstance.release();
        musicInstance = default;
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
        PlaySound(openSound);
        session.Begin();

        if (session.IsRunning)
        {
            PlaySound(startSound);
            StartMusic();
        }
    }

    public void Close() => CloseInternal(playExitSound: true);

    private void CloseInternal(bool playExitSound)
    {
        if (!playing)
            return;

        bool exitedBeforeWin = playExitSound && session && !session.IsWon;
        playing = false;
        StopMusic();


        if (session)
            session.End();

        if (gameWindow)
            gameWindow.SetActive(false);

        if (playerController && playerController.isActiveAndEnabled)
            playerController.SetGameplayInput(true);

        if (exitedBeforeWin)
            PlaySound(exitSound);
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
        PlaySound(screenOnSound);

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

    private void OnEaten() => PlaySound(eatSound);
    private void OnLost() => PlaySound(gameOverSound);
    private void OnRestarted() => PlaySound(restartSound);
    private void OnTurned() => PlaySound(turnSound);

    private void OnWon()
    {
        if (shiftProgress)
            shiftProgress.CompleteSnakeGame();

        StopMusic();
        PlaySound(winSound);
        StartCoroutine(CloseAfterWin());
    }

    private void StartMusic()
    {
        if (musicSound.IsNull || musicStarted)
            return;

        if (!musicInstance.isValid())
        {
            try
            {
                musicInstance = RuntimeManager.CreateInstance(musicSound);
            }
            catch (EventNotFoundException exception)
            {
                Debug.LogWarning(exception.Message, this);
                return;
            }
        }

        if (!musicInstance.isValid())
            return;

        RuntimeManager.AttachInstanceToGameObject(musicInstance, AudioAnchor);
        musicStarted = musicInstance.start() == FMOD.RESULT.OK;
    }

    private void StopMusic()
    {
        if (!musicStarted)
            return;

        musicStarted = false;
        if (musicInstance.isValid())
            musicInstance.stop(STOP_MODE.ALLOWFADEOUT);
    }

    private void PlaySound(EventReference sound)
    {
        if (!sound.IsNull)
            RuntimeManager.PlayOneShotAttached(sound, AudioAnchor);
    }
}
