using UnityEngine;

namespace NightProtocol.Mechanics
{
    /// <summary>
    /// Анимация работающего генератора: шестерёнки, стрелка тахометра, «пиптик» (глушитель),
    /// лампы (красная — выключен, зелёная — работает) и лёгкая вибрация корпуса.
    /// Всё процедурное и зацикленное без швов; разгон и выбег плавные.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GeneratorRunAnimation : MonoBehaviour
    {
        [System.Serializable]
        public struct Gear
        {
            public Transform transform;
            [Tooltip("Передаточное отношение к большой шестерне (минус — крутится в обратную сторону).")]
            public float ratio;
        }

        [Tooltip("Рычаг генератора. Если пусто — берётся MechanicalInteractable из дочерних объектов.")]
        public MechanicalInteractable generatorLever;

        [Header("Детали")]
        public Gear[] gears;
        public Transform needle;
        public Transform muffler;
        public Renderer lampGreen;
        public Renderer lampRed;
        public Light lampGreenLight;
        public Light lampRedLight;
        [Tooltip("Что вибрирует целиком (корпус с деталями). Рычаг сюда не входит.")]
        public Transform vibrationRoot;

        [Header("Разгон / выбег")]
        [Min(0.1f)] public float spinUpSeconds = 2.2f;
        [Min(0.1f)] public float spinDownSeconds = 3.5f;
        [Tooltip("Форма запуска: двигатель «схватывает», чуть проседает и выходит на обороты (ось X — секунды).")]
        public AnimationCurve startCurve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 0.45f), new Keyframe(0.6f, 0.28f),
            new Keyframe(1.3f, 0.85f), new Keyframe(1.7f, 1.05f), new Keyframe(2.2f, 1f));

        [Header("Шестерёнки")]
        [Tooltip("Обороты большой шестерни в минуту на полном ходу.")]
        public float bigGearRpm = 40f;

        [Header("Тахометр")]
        [Tooltip("Угол стрелки (по часовой, от смоделированного положения) когда генератор стоит.")]
        public float needleOffAngle = 150f;
        [Tooltip("Угол стрелки на холостых оборотах.")]
        public float needleRunAngle = -35f;
        [Tooltip("Дребезг стрелки, градусы.")]
        public float needleJitter = 5f;
        [Min(0.01f)] public float needleSmooth = 0.12f;

        [Header("Глушитель (пиптик)")]
        public float mufflerShake = 1.6f;
        public float mufflerFrequency = 11f;
        [Tooltip("Иногда глушитель резко дёргается — как при «чихе» мотора.")]
        public float mufflerKick = 4.5f;
        public Vector2 kickInterval = new Vector2(0.35f, 1.3f);

        [Header("Вибрация корпуса")]
        public float bodyShakePosition = 0.0012f;
        public float bodyShakeRotation = 0.25f;
        public float bodyFrequency = 23f;

        [Header("Лампы")]
        [ColorUsage(false, true)] public Color greenOn = new Color(0.2f, 3.2f, 0.35f);
        [ColorUsage(false, true)] public Color redOn = new Color(3.2f, 0.12f, 0.05f);
        [Min(0.01f)] public float lampFade = 0.15f;

        public bool IsRunning { get; private set; }
        /// <summary>0..1 — насколько раскручен двигатель.</summary>
        public float Spin { get; private set; }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        Vector3[] gearAxes; Quaternion[] gearBase; float bigAngle;
        Vector3 needleAxis; Quaternion needleBase; float needleAngle, needleVel;
        Quaternion mufflerBase; Vector3 mufflerBasePos; float kickTimer, kickValue; Vector3 kickDir;
        Vector3 bodyBasePos; Quaternion bodyBaseRot;
        float greenLevel, redLevel = 1f, greenLightBase, redLightBase;
        float startedAt = -10f;
        MaterialPropertyBlock block;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (!generatorLever) generatorLever = GetComponentInChildren<MechanicalInteractable>(true);

            gearAxes = new Vector3[gears != null ? gears.Length : 0];
            gearBase = new Quaternion[gearAxes.Length];
            for (int i = 0; i < gearAxes.Length; i++)
            {
                var t = gears[i].transform; if (!t) continue;
                gearBase[i] = t.localRotation;
                gearAxes[i] = LocalAxis(t, Vector3.right);
            }
            if (needle) { needleBase = needle.localRotation; needleAxis = LocalAxis(needle, Vector3.forward); }
            if (muffler) { mufflerBase = muffler.localRotation; mufflerBasePos = muffler.localPosition; }
            if (vibrationRoot) { bodyBasePos = vibrationRoot.localPosition; bodyBaseRot = vibrationRoot.localRotation; }
            if (lampGreenLight) greenLightBase = lampGreenLight.intensity;
            if (lampRedLight) redLightBase = lampRedLight.intensity;

            IsRunning = generatorLever && generatorLever.IsOn;
            Spin = IsRunning ? 1f : 0f;
            greenLevel = IsRunning ? 1f : 0f; redLevel = 1f - greenLevel;
            needleAngle = IsRunning ? needleRunAngle : needleOffAngle;
            ApplyLamps();
            ApplyNeedle(0f);
        }

        void OnEnable() { if (generatorLever) generatorLever.onStateChanged.AddListener(OnLever); }
        void OnDisable() { if (generatorLever) generatorLever.onStateChanged.RemoveListener(OnLever); }

        [ContextMenu("Debug: Start / Stop")]
        void DebugToggle() => OnLever(!IsRunning);

        void OnLever(bool on)
        {
            if (on && !IsRunning) startedAt = Time.time;
            IsRunning = on;
        }

        /// <summary>Ось вращения детали в пространстве её родителя — по дочернему маркеру «*_Axis» из Blender.</summary>
        static Vector3 LocalAxis(Transform t, Vector3 fallback)
        {
            foreach (Transform c in t)
                if (c.name.EndsWith("_Axis"))
                {
                    var world = (c.position - t.position).normalized;
                    return t.parent ? t.parent.InverseTransformDirection(world) : world;
                }
            return t.parent ? t.parent.InverseTransformDirection(t.TransformDirection(fallback)) : fallback;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            // Обороты: при запуске идём по кривой «схватывания», при остановке — плавный выбег.
            if (IsRunning)
            {
                float t = Time.time - startedAt;
                float curveEnd = startCurve.length > 0 ? startCurve[startCurve.length - 1].time : 0f;
                float target = t < curveEnd ? startCurve.Evaluate(t) : 1f;
                Spin = Mathf.MoveTowards(Spin, target, dt * 3f / spinUpSeconds * 2f);
            }
            else Spin = Mathf.MoveTowards(Spin, 0f, dt / spinDownSeconds);

            float s = Mathf.Clamp01(Spin);
            float time = Time.time;

            // Шестерёнки: угол накапливается, поэтому вращение непрерывное и без рывков.
            bigAngle = Mathf.Repeat(bigAngle + bigGearRpm * 6f * Spin * dt, 360f * 720f);
            for (int i = 0; i < gearAxes.Length; i++)
            {
                var t = gears[i].transform; if (!t) continue;
                t.localRotation = Quaternion.AngleAxis(bigAngle * gears[i].ratio, gearAxes[i]) * gearBase[i];
            }

            // Тахометр: стрелка уходит на обороты и дребезжит.
            float jitter = (Mathf.PerlinNoise(time * 7f, 0.3f) - 0.5f) * 2f * needleJitter
                           + Mathf.Sin(time * 61f) * needleJitter * 0.35f;
            float targetNeedle = Mathf.Lerp(needleOffAngle, needleRunAngle, s) + jitter * s;
            needleAngle = Mathf.SmoothDamp(needleAngle, targetNeedle, ref needleVel, needleSmooth);
            ApplyNeedle(0f);

            // Глушитель: мелкая тряска + редкие резкие «дёрги».
            if (muffler)
            {
                kickTimer -= dt;
                if (kickTimer <= 0f && s > 0.2f)
                {
                    kickTimer = Random.Range(kickInterval.x, kickInterval.y);
                    kickValue = 1f;
                    kickDir = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.3f, 0.3f), Random.Range(-1f, 1f)).normalized;
                }
                kickValue = Mathf.MoveTowards(kickValue, 0f, dt * 7f);
                float k = kickValue * kickValue * Mathf.Sin(kickValue * 30f);
                var shake = new Vector3(
                    (Mathf.PerlinNoise(time * mufflerFrequency, 1.7f) - 0.5f) * 2f,
                    0f,
                    (Mathf.PerlinNoise(2.9f, time * mufflerFrequency) - 0.5f) * 2f) * mufflerShake;
                var euler = (shake + kickDir * (k * mufflerKick)) * s;
                muffler.localRotation = mufflerBase * Quaternion.Euler(euler);
                muffler.localPosition = mufflerBasePos + muffler.parent.InverseTransformDirection(Vector3.up) * (Mathf.Sin(time * mufflerFrequency * 2.1f) * 0.0006f * s);
            }

            // Корпус: высокочастотная вибрация.
            if (vibrationRoot)
            {
                float a = s * s;
                var p = new Vector3(Mathf.PerlinNoise(time * bodyFrequency, 0.1f) - 0.5f,
                                    Mathf.PerlinNoise(0.7f, time * bodyFrequency) - 0.5f,
                                    Mathf.PerlinNoise(time * bodyFrequency, 5.3f) - 0.5f) * (2f * bodyShakePosition * a);
                vibrationRoot.localPosition = bodyBasePos + p;
                vibrationRoot.localRotation = bodyBaseRot * Quaternion.Euler(p / Mathf.Max(bodyShakePosition, 1e-5f) * bodyShakeRotation);
            }

            // Лампы.
            bool greenTarget = IsRunning && s > 0.5f;
            greenLevel = Mathf.MoveTowards(greenLevel, greenTarget ? 1f : 0f, dt / lampFade);
            redLevel = Mathf.MoveTowards(redLevel, greenTarget ? 0f : 1f, dt / lampFade);
            ApplyLamps();
        }

        void ApplyNeedle(float _)
        {
            if (needle) needle.localRotation = Quaternion.AngleAxis(needleAngle, needleAxis) * needleBase;
        }

        void ApplyLamps()
        {
            float flicker = 1f - 0.08f * Mathf.PerlinNoise(Time.time * 17f, 0f);
            SetEmission(lampGreen, greenOn * (greenLevel * flicker));
            SetEmission(lampRed, redOn * redLevel);
            if (lampGreenLight) { lampGreenLight.intensity = greenLightBase * greenLevel * flicker; lampGreenLight.enabled = greenLevel > 0.01f; }
            if (lampRedLight) { lampRedLight.intensity = redLightBase * redLevel; lampRedLight.enabled = redLevel > 0.01f; }
        }

        void SetEmission(Renderer r, Color c)
        {
            if (!r) return;
            if (block == null) block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, c);
            r.SetPropertyBlock(block);
        }
    }
}
