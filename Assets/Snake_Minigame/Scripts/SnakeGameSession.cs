using System;
using TMPro;
using UnityEngine;

public class SnakeGameSession : MonoBehaviour
{
    [SerializeField] private GameObject _snakePrefab;
    [SerializeField] private Transform _snakeSpawn;
    [SerializeField] private Transform _leftUpBound;
    [SerializeField] private Transform _rightDownBound;
    [SerializeField] private Transform _eat;
    [SerializeField] private Transform _eatSpawn;
    [SerializeField] private Camera _camera;
    [SerializeField] private TMP_Text _scoreLabel;
    [SerializeField] private TMP_Text _messageLabel;
    [SerializeField, Min(1)] private int _pointsPerEat = 10;
    [SerializeField, Min(0f)] private float _restartDelay = 1.2f;

    public event Action<int> ScoreChanged;
    public event Action Won;
    public event Action Eaten;
    public event Action Lost;
    public event Action Restarted;
    public event Action Turned;

    public int Score { get; private set; }
    public int TargetScore { get; set; } = 100;
    public bool IsRunning { get; private set; }
    public bool IsWon { get; private set; }

    private GameObject _snake;
    private Transform _head;
    private EatTaleIncrementer _eater;
    private SnakeKeyboardInputHandler _input;
    private float _restartAt = -1f;

    private void Awake()
    {
        if (_camera)
            _camera.enabled = false;

        RefreshScore();
        SetMessage("PRESS E TO PLAY");
    }

    public void SetDisplayActive(bool active)
    {
        if (_camera)
            _camera.enabled = active;
    }

    public void Begin()
    {
        SetDisplayActive(true);

        if (IsWon)
        {
            SetMessage("YOU WIN!");
            return;
        }

        IsRunning = true;
        Restart(afterLoss: false);
    }

    public void End()
    {
        IsRunning = false;
        _restartAt = -1f;

        if (!IsWon)
        {
            DestroySnake();
            Score = 0;
            RefreshScore();
            ScoreChanged?.Invoke(Score);
            SetMessage("PRESS E TO PLAY");
        }
    }

    private void Update()
    {
        if (!IsRunning || IsWon)
            return;

        if (_restartAt >= 0f)
        {
            if (Time.unscaledTime >= _restartAt)
                Restart(afterLoss: true);
            return;
        }

        if (!_snake || !_head)
        {
            Lose();
            return;
        }

        if (!InBounds(_head.position))
        {
            Destroy(_snake);
            Lose();
        }
    }

    private void Restart(bool afterLoss)
    {
        DestroySnake();
        _restartAt = -1f;
        Score = 0;
        RefreshScore();
        ScoreChanged?.Invoke(Score);
        SetMessage(string.Empty);

        if (_eat && _eatSpawn)
            _eat.position = _eatSpawn.position;

        _snake = Instantiate(_snakePrefab, _snakeSpawn.position, Quaternion.identity, transform);
        _eater = _snake.GetComponentInChildren<EatTaleIncrementer>();
        _head = _eater ? _eater.transform : null;
        _input = _snake.GetComponentInChildren<SnakeKeyboardInputHandler>();

        if (_eater)
            _eater.Eaten += OnEaten;
        if (_input)
            _input.Turned += OnTurned;

        if (afterLoss)
            Restarted?.Invoke();
    }

    private void Lose()
    {
        DetachSnakeEvents();
        _snake = null;
        _head = null;
        _restartAt = Time.unscaledTime + _restartDelay;
        SetMessage("GAME OVER");
        Lost?.Invoke();
    }

    private void OnTurned() => Turned?.Invoke();

    private void OnEaten()
    {
        if (!IsRunning || IsWon)
            return;

        Score += _pointsPerEat;
        RefreshScore();
        ScoreChanged?.Invoke(Score);
        Eaten?.Invoke();

        if (Score >= TargetScore)
            Win();
    }

    private void Win()
    {
        IsWon = true;
        IsRunning = false;

        if (_head)
        {
            var mover = _head.GetComponent<IncrementObjectMover>();
            if (mover)
                mover.Stop();
        }
        if (_input)
            _input.enabled = false;

        SetMessage("YOU WIN!");
        Won?.Invoke();
    }

    private bool InBounds(Vector3 position)
    {
        float xMin = Mathf.Min(_leftUpBound.position.x, _rightDownBound.position.x);
        float xMax = Mathf.Max(_leftUpBound.position.x, _rightDownBound.position.x) - 1f;
        float yMin = Mathf.Min(_leftUpBound.position.y, _rightDownBound.position.y);
        float yMax = Mathf.Max(_leftUpBound.position.y, _rightDownBound.position.y) - 1f;

        return position.x > xMin - 0.1f && position.x < xMax + 0.1f
            && position.y > yMin - 0.1f && position.y < yMax + 0.1f;
    }

    private void DestroySnake()
    {
        DetachSnakeEvents();

        if (_snake)
            Destroy(_snake);

        _snake = null;
        _head = null;
    }

    private void DetachSnakeEvents()
    {
        if (_eater)
            _eater.Eaten -= OnEaten;
        if (_input)
            _input.Turned -= OnTurned;

        _eater = null;
        _input = null;
    }

    private void RefreshScore()
    {
        if (_scoreLabel)
            _scoreLabel.text = $"SCORE {Score:000} / {TargetScore:000}";
    }

    private void SetMessage(string message)
    {
        if (_messageLabel)
            _messageLabel.text = message;
    }
}
