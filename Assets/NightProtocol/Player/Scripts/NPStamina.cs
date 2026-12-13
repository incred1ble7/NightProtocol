using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Выносливость для бега на Shift и полоска её запаса внизу экрана.
/// Тратится во время бега, восстанавливается после короткой паузы.
/// Если выдохся до нуля — бежать нельзя, пока шкала не восстановится до порога.
/// </summary>
[DisallowMultipleComponent]
public sealed class NPStamina : MonoBehaviour
{
    [Header("Запас")]
    [Min(1f)] public float maxStamina = 100f;
    [Tooltip("Расход в секунду во время бега.")]
    [Min(0f)] public float drainPerSecond = 20f;
    [Tooltip("Восстановление в секунду.")]
    [Min(0f)] public float regenPerSecond = 16f;
    [Tooltip("Пауза перед восстановлением после бега, сек.")]
    [Min(0f)] public float regenDelay = 1.1f;
    [Tooltip("Если выдохся — до какой доли нужно восстановиться, чтобы снова бежать.")]
    [Range(0f, 1f)] public float recoverThreshold = 0.35f;

    [Header("Полоска")]
    public bool showBar = true;
    public Vector2 barSize = new Vector2(260f, 7f);
    public float barBottomOffset = 46f;
    public Color barColor = new Color(0.92f, 0.92f, 0.88f, 0.9f);
    public Color exhaustedColor = new Color(0.85f, 0.22f, 0.18f, 0.95f);
    [Tooltip("Через сколько секунд полной шкалы полоска прячется.")]
    public float hideWhenFullAfter = 1.2f;

    public float Current { get; private set; }
    public float Normalized => Current / maxStamina;
    public bool Exhausted { get; private set; }
    public bool CanSprint => !Exhausted && Current > 0.5f;
    public bool IsSprinting { get; private set; }

    float lastSprintTime = -100f, fullSince;
    CanvasGroup group; RectTransform fill; Image fillImage;

    void Awake()
    {
        Current = maxStamina;
        if (showBar) BuildBar();
    }

    /// <summary>Вызывается контроллером каждый кадр.</summary>
    public void Tick(bool sprinting, float dt)
    {
        IsSprinting = sprinting && CanSprint;
        if (IsSprinting)
        {
            Current = Mathf.Max(0f, Current - drainPerSecond * dt);
            lastSprintTime = Time.time;
            if (Current <= 0f) Exhausted = true;
        }
        else if (Time.time - lastSprintTime >= regenDelay)
        {
            Current = Mathf.Min(maxStamina, Current + regenPerSecond * (Exhausted ? 0.8f : 1f) * dt);
        }
        if (Exhausted && Normalized >= recoverThreshold) Exhausted = false;
    }

    void LateUpdate()
    {
        if (!group) return;
        if (Normalized < 0.999f) fullSince = Time.time;
        bool visible = Time.time - fullSince < hideWhenFullAfter;
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, Time.deltaTime * (visible ? 6f : 2f));
        fill.anchorMax = new Vector2(Normalized, 1f);
        var c = Exhausted ? exhaustedColor : barColor;
        if (Exhausted) c.a *= 0.65f + 0.35f * Mathf.Sin(Time.time * 10f);
        fillImage.color = c;
    }

    void BuildBar()
    {
        var canvasGo = new GameObject("Stamina UI", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
        group = canvasGo.GetComponent<CanvasGroup>(); group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        bg.SetParent(canvasGo.transform, false);
        bg.anchorMin = bg.anchorMax = new Vector2(0.5f, 0f); bg.pivot = new Vector2(0.5f, 0f);
        bg.sizeDelta = barSize; bg.anchoredPosition = new Vector2(0f, barBottomOffset);
        var bgImg = bg.GetComponent<Image>(); bgImg.color = new Color(0f, 0f, 0f, 0.45f); bgImg.raycastTarget = false;

        fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        fill.SetParent(bg, false);
        fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = new Vector2(1f, 1f); fill.offsetMax = new Vector2(-1f, -1f);
        fillImage = fill.GetComponent<Image>(); fillImage.color = barColor; fillImage.raycastTarget = false;
    }
}
