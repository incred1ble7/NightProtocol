using UnityEngine;
using UnityEngine.InputSystem;

public class SnakeKeyboardInputHandler : MonoBehaviour
{
    [SerializeField]
    private Key _leftKeyCode = Key.LeftArrow;

    [SerializeField]
    private Key _rightKeyCode = Key.RightArrow;

    [SerializeField]
    private Key _downKeyCode = Key.DownArrow;

    [SerializeField]
    private Key _forwardKeyCode = Key.UpArrow;

    [SerializeField]
    private Key _altLeftKeyCode = Key.A;

    [SerializeField]
    private Key _altRightKeyCode = Key.D;

    [SerializeField]
    private Key _altDownKeyCode = Key.S;

    [SerializeField]
    private Key _altForwardKeyCode = Key.W;

    public event System.Action Turned;

    private IObjectMover _objectMover;
    private Vector3 _lastPosition;
    private Vector3 _lastDirection;

    private void Start()
    {
        _objectMover = GetComponent<IObjectMover>();
        _lastPosition = transform.position;
        _lastDirection = transform.right;

        if (_objectMover == null)
            Debug.LogError("Вы забыли добавить компонент ObjectMover! Код не стабилен!");
        else
            _objectMover.MoveForward();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (_objectMover == null || keyboard == null)
            return;

        if (transform.position != _lastPosition)
        {
            _lastPosition = transform.position;
            _lastDirection = transform.right;
        }

        if (Pressed(keyboard, _forwardKeyCode, _altForwardKeyCode))
            TryRotate(90);
        else if (Pressed(keyboard, _downKeyCode, _altDownKeyCode))
            TryRotate(-90);
        else if (Pressed(keyboard, _rightKeyCode, _altRightKeyCode))
            TryRotate(0);
        else if (Pressed(keyboard, _leftKeyCode, _altLeftKeyCode))
            TryRotate(-180);
    }

    private static bool Pressed(Keyboard keyboard, Key main, Key alt)
    {
        return (main != Key.None && keyboard[main].wasPressedThisFrame)
            || (alt != Key.None && keyboard[alt].wasPressedThisFrame);
    }

    private void TryRotate(float angle)
    {
        var rotation = Quaternion.Euler(0, 0, angle);
        Vector3 requestedDirection = rotation * Vector3.right;
        Vector3 previousDirection = transform.right;
        if (Vector3.Dot(requestedDirection, _lastDirection) < -0.5f
            || Vector3.Dot(requestedDirection, previousDirection) > 0.99f)
            return;

        _objectMover.Rotate(rotation);
        if (Vector3.Dot(transform.right, previousDirection) < 0.99f)
            Turned?.Invoke();
    }
}
