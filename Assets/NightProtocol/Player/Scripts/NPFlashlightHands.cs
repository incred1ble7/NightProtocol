using UnityEngine;
using UnityEngine.InputSystem;
using NightProtocol.Mechanics;

/// <summary>
/// Фонарь в руке. По F рука поднимается снизу, подкидывает фонарь (он крутится в воздухе),
/// ловит его, пальцы сжимаются — и фонарь включается. Повторное F — гасит и убирает руку.
/// По умолчанию руки не видно.
/// </summary>
public sealed class NPFlashlightHands : MonoBehaviour
{
    enum State { Hidden, Drawing, Holding, Holstering }

    [Header("Ссылки")]
    [SerializeField] GreyboxFirstPerson playerController;
    [SerializeField] Light flashlight;
    [SerializeField] Transform armRoot;
    [SerializeField] Transform flashlightModel;
    [SerializeField] Transform gripBone;
    [SerializeField] Transform beam;
    [SerializeField] Renderer[] renderers;

    [Header("Пальцы (заполняется сетапом)")]
    [SerializeField] Transform[] fingerBones;
    [SerializeField] Quaternion[] openPose;
    [SerializeField] Quaternion[] gripPose;

    [Header("Поза в камере")]
    [SerializeField] Vector3 holdPosition;
    [SerializeField] Quaternion holdRotation = Quaternion.identity;
    [Tooltip("Насколько ниже/дальше рука в спрятанном состоянии.")]
    [SerializeField] Vector3 hiddenOffset = new Vector3(0.05f, -0.42f, -0.12f);
    [SerializeField] Vector3 hiddenEuler = new Vector3(35f, 0f, 20f);

    [Header("Тайминги")]
    [SerializeField, Min(0.05f)] float raiseTime = 0.28f;
    [SerializeField, Min(0.1f)] float flightTime = 0.55f;
    [Tooltip("Через сколько секунд после нажатия фонарь подлетает (рука в это время ещё поднимается).")]
    [SerializeField, Min(0f)] float tossDelay = 0.12f;
    [SerializeField] float tossHeight = 0.2f;
    [Tooltip("Сколько оборотов делает фонарь в воздухе.")]
    [SerializeField] float flips = 1f;
    [SerializeField, Min(0.05f)] float holsterTime = 0.3f;

    [Header("Покачивание")]
    [SerializeField] float idleBob = 0.004f;
    [SerializeField] float walkBob = 0.012f;
    [SerializeField] float swayAmount = 0.6f;

    State state = State.Hidden;
    float stateTime;
    Vector3 flashLocalPos; Quaternion flashLocalRot;
    float grip; // 0 — открыта, 1 — сжата
    Vector3 swayVel, sway;
    Vector3 lastPlayerPos;
    float walkPhase;
    float lightFlickerUntil;
    bool launched; Vector3 launchPos; Quaternion launchRot;

    public bool IsHeld => state == State.Holding;

    void Awake()
    {
        if (!playerController) playerController = GetComponentInParent<GreyboxFirstPerson>();
        if (flashlightModel) { flashLocalPos = flashlightModel.localPosition; flashLocalRot = flashlightModel.localRotation; }
        if (flashlight) flashlight.enabled = false;
        SetVisible(false);
        if (armRoot) { armRoot.localPosition = holdPosition + hiddenOffset; armRoot.localRotation = holdRotation * Quaternion.Euler(hiddenEuler); }
        if (playerController) lastPlayerPos = playerController.transform.position;
    }

    void Update()
    {
        if (!armRoot) return;
        bool input = playerController == null || playerController.GameplayInputEnabled;
        if (input && Cursor.lockState == CursorLockMode.Locked && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        if (state == State.Hidden || state == State.Holstering) Begin(State.Drawing);
        else Begin(State.Holstering);
    }

    void Begin(State s)
    {
        state = s; stateTime = 0f;
        if (s == State.Drawing) { SetVisible(true); grip = 0.15f; }
        if (s == State.Holstering && flashlight) { flashlight.enabled = false; lightFlickerUntil = 0f; }
    }

    void LateUpdate()
    {
        if (!armRoot) return;
        stateTime += Time.deltaTime;
        UpdateSway();

        Vector3 pos = holdPosition; Quaternion rot = holdRotation;
        Vector3 hiddenPos = holdPosition + hiddenOffset; Quaternion hiddenRot = holdRotation * Quaternion.Euler(hiddenEuler);
        float flightT = -1f; // >=0 — фонарь в воздухе (0..1)

        switch (state)
        {
            case State.Hidden:
                return;

            case State.Drawing:
            {
                // одно непрерывное движение с момента нажатия: рука едет вверх,
                // фонарь подлетает ещё на подъёме и ложится в хват, когда рука приходит в позу
                float t = stateTime;
                float k = EaseOutCubic(t / raiseTime);
                pos = Vector3.LerpUnclamped(hiddenPos, holdPosition, k);
                rot = Quaternion.Slerp(hiddenRot, holdRotation, k);

                if (t < tossDelay)
                    grip = 0.7f;
                else if (t < tossDelay + flightTime)
                {
                    float f = (t - tossDelay) / flightTime;
                    flightT = f;
                    float flick = f < 0.18f ? Mathf.Sin(f / 0.18f * Mathf.PI) : 0f;
                    pos += Vector3.up * (0.03f * flick);
                    rot *= Quaternion.Euler(-12f * flick, 0f, 0f);
                    grip = f < 0.12f ? Mathf.Lerp(0.7f, 0f, f / 0.12f) : f < 0.82f ? 0f : Mathf.InverseLerp(0.82f, 1f, f);
                }
                else
                {
                    // поймал: короткий «провал» от удара и возврат
                    float c = t - tossDelay - flightTime;
                    float dip = Mathf.Exp(-c * 9f) * Mathf.Sin(c * 22f);
                    pos += new Vector3(0f, -0.02f, 0.008f) * dip;
                    rot *= Quaternion.Euler(7f * dip, 0f, 0f);
                    grip = 1f;
                    if (flashlight && lightFlickerUntil <= 0f && !flashlight.enabled && c > 0.06f) { flashlight.enabled = true; lightFlickerUntil = Time.time + 0.25f; }
                    if (c > 0.4f && t >= raiseTime) { state = State.Holding; stateTime = 0f; }
                }
                break;
            }

            case State.Holding:
                grip = Mathf.MoveTowards(grip, 1f, Time.deltaTime * 6f);
                break;

            case State.Holstering:
            {
                float k = Mathf.SmoothStep(0f, 1f, stateTime / holsterTime);
                pos = Vector3.Lerp(holdPosition, hiddenPos, k);
                rot = Quaternion.Slerp(holdRotation, hiddenRot, k);
                if (k >= 1f) { state = State.Hidden; SetVisible(false); }
                break;
            }
        }

        armRoot.localPosition = pos + sway;
        armRoot.localRotation = rot * Quaternion.Euler(sway.y * -200f * swayAmount, sway.x * 200f * swayAmount, 0f);
        ApplyFingers(grip);
        ApplyFlashlight(flightT);

        // мигание при включении, затем свет горит ровно
        if (flashlight && lightFlickerUntil > 0f && (state == State.Drawing || state == State.Holding))
        {
            if (Time.time < lightFlickerUntil) flashlight.enabled = Random.value > 0.3f;
            else { flashlight.enabled = true; lightFlickerUntil = 0f; }
        }
    }

    void ApplyFlashlight(float flight)
    {
        if (!flashlightModel) return;
        flashlightModel.localPosition = flashLocalPos;
        flashlightModel.localRotation = flashLocalRot;
        if (flight < 0f) { launched = false; return; }

        // баллистика в пространстве камеры: вверх и обратно в руку, с переворотом через «голову»
        Transform space = armRoot.parent ? armRoot.parent : armRoot;
        float h = 4f * tossHeight * flight * (1f - flight);
        Vector3 beamDir = beam ? (beam.position - flashlightModel.position).normalized : flashlightModel.forward;
        Vector3 flipAxis = Vector3.Cross(beamDir, space.up);
        if (flipAxis.sqrMagnitude < 1e-4f) flipAxis = space.right;
        float spin = Mathf.SmoothStep(0f, 1f, flight) * 360f * flips;
        // траектория — из точки броска в текущий хват (рука при этом продолжает подниматься)
        if (!launched)
        {
            launched = true;
            launchPos = space.InverseTransformPoint(flashlightModel.position);
            launchRot = Quaternion.Inverse(space.rotation) * flashlightModel.rotation;
        }
        Vector3 target = flashlightModel.position; Quaternion targetRot = flashlightModel.rotation;
        float m = Mathf.SmoothStep(0f, 1f, flight);
        Vector3 center = Vector3.Lerp(space.TransformPoint(launchPos), target, m);
        Quaternion baseRot = Quaternion.Slerp(space.rotation * launchRot, targetRot, m);
        flashlightModel.position = center + space.up * h + space.forward * (0.03f * Mathf.Sin(flight * Mathf.PI));
        flashlightModel.rotation = Quaternion.AngleAxis(spin, flipAxis.normalized) * Quaternion.AngleAxis(spin, beamDir) * baseRot;
    }

    void ApplyFingers(float g)
    {
        if (fingerBones == null || openPose == null || gripPose == null) return;
        int n = Mathf.Min(fingerBones.Length, Mathf.Min(openPose.Length, gripPose.Length));
        for (int i = 0; i < n; i++)
            if (fingerBones[i]) fingerBones[i].localRotation = Quaternion.Slerp(openPose[i], gripPose[i], g);
    }

    void UpdateSway()
    {
        Vector3 target = Vector3.zero;
        float speed = 0f;
        if (playerController)
        {
            var p = playerController.transform.position;
            var v = (p - lastPlayerPos) / Mathf.Max(Time.deltaTime, 1e-4f); v.y = 0f;
            lastPlayerPos = p;
            speed = Mathf.Clamp01(v.magnitude / 4f);
        }
        walkPhase += Time.deltaTime * Mathf.Lerp(1.2f, 9f, speed);
        float bob = Mathf.Lerp(idleBob, walkBob, speed);
        target.x = Mathf.Cos(walkPhase) * bob;
        target.y = Mathf.Abs(Mathf.Sin(walkPhase)) * bob - bob * 0.5f;
        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            var d = Mouse.current.delta.ReadValue();
            target.x -= Mathf.Clamp(d.x * 0.00025f, -0.02f, 0.02f) * swayAmount;
            target.y -= Mathf.Clamp(d.y * 0.00025f, -0.02f, 0.02f) * swayAmount;
        }
        sway = Vector3.SmoothDamp(sway, target, ref swayVel, 0.08f);
    }

    void SetVisible(bool v)
    {
        if (renderers == null) return;
        foreach (var r in renderers) if (r) r.enabled = v;
    }

    static float EaseOutCubic(float x) { x = Mathf.Clamp01(x); return 1f - Mathf.Pow(1f - x, 3f); }

    static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.4f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

#if UNITY_EDITOR
    public void EditorAssign(GreyboxFirstPerson player, Light light, Transform root, Transform flash, Transform grip, Transform beamMarker,
                             Renderer[] rends, Transform[] bones, Quaternion[] open, Quaternion[] closed, Vector3 holdPos, Quaternion holdRot)
    {
        playerController = player; flashlight = light; armRoot = root; flashlightModel = flash; gripBone = grip; beam = beamMarker;
        renderers = rends; fingerBones = bones; openPose = open; gripPose = closed; holdPosition = holdPos; holdRotation = holdRot;
        hiddenOffset = new Vector3(0.04f, -0.32f, -0.06f); hiddenEuler = new Vector3(55f, 0f, -10f);
        raiseTime = 0.7f; flightTime = 0.58f; tossDelay = 0.12f; tossHeight = 0.17f; holsterTime = 0.35f;
    }
#endif
}
