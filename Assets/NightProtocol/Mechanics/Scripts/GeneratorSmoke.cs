using UnityEngine;

namespace NightProtocol.Mechanics
{
    /// <summary>
    /// Дым из генераторной. Слушает рычаг генератора (MechanicalInteractable):
    /// при запуске — плотный выброс «на прогреве», затем ровный столб дыма;
    /// при остановке — эмиссия плавно затухает, уже выпущенные клубы досматриваются.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GeneratorSmoke : MonoBehaviour
    {
        [Tooltip("Рычаг генератора. Если пусто — берётся из NPShiftProgress в сцене.")]
        public MechanicalInteractable generatorLever;

        [Tooltip("Системы частиц дыма. Если пусто — берутся все ParticleSystem в дочерних объектах.")]
        public ParticleSystem[] smoke;

        [Header("Ровный дым при работе")]
        [Min(0f)] public float runningRate = 14f;

        [Header("Запуск генератора")]
        [Tooltip("Задержка между щелчком рычага и первым дымом (двигатель «схватывает»).")]
        [Min(0f)] public float startDelay = 0.6f;
        [Tooltip("Сколько секунд идёт густой дым после запуска.")]
        [Min(0f)] public float startupDuration = 2.5f;
        [Tooltip("Во сколько раз гуще дым на прогреве.")]
        [Min(1f)] public float startupMultiplier = 3.5f;
        [Tooltip("Количество клубов, выброшенных разом в момент запуска.")]
        [Min(0)] public int startupBurst = 12;

        [Header("Остановка")]
        [Min(0.05f)] public float fadeOutSeconds = 2f;

        float currentRate;
        float runningSince = -1f;
        bool isOn;

        void Awake()
        {
            if (smoke == null || smoke.Length == 0)
                smoke = GetComponentsInChildren<ParticleSystem>(true);

            if (!generatorLever)
            {
                var progress = FindAnyObjectByType<NPShiftProgress>();
                if (progress)
                    generatorLever = ReadLever(progress);
            }

            SetRate(0f);
            foreach (var ps in smoke)
                if (ps) ps.Play(true); // система «живёт», а количество дыма регулируем эмиссией
        }

        void OnEnable()
        {
            if (generatorLever)
            {
                generatorLever.onStateChanged.AddListener(OnGeneratorChanged);
                if (generatorLever.IsOn) OnGeneratorChanged(true, skipStartup: true);
            }
        }

        void OnDisable()
        {
            if (generatorLever) generatorLever.onStateChanged.RemoveListener(OnGeneratorChanged);
        }

        void OnGeneratorChanged(bool on) => OnGeneratorChanged(on, false);

        void OnGeneratorChanged(bool on, bool skipStartup)
        {
            isOn = on;
            if (!on) { runningSince = -1f; return; }

            runningSince = Time.time + (skipStartup ? -startupDuration - startDelay : startDelay);
            if (!skipStartup && startupBurst > 0)
                Invoke(nameof(EmitStartupBurst), startDelay);
        }

        void EmitStartupBurst()
        {
            if (!isOn) return;
            foreach (var ps in smoke)
                if (ps) ps.Emit(startupBurst);
        }

        void Update()
        {
            float target = 0f;
            if (isOn && runningSince >= 0f && Time.time >= runningSince)
            {
                float t = Time.time - runningSince;
                float startup = startupDuration > 0f ? Mathf.Clamp01(1f - t / startupDuration) : 0f;
                target = runningRate * Mathf.Lerp(1f, startupMultiplier, startup);
            }

            // На запуске дым появляется быстро, на остановке — тает дольше.
            float speed = target > currentRate ? runningRate * startupMultiplier * 2f : runningRate / fadeOutSeconds;
            currentRate = Mathf.MoveTowards(currentRate, target, speed * Time.deltaTime);
            SetRate(currentRate);
        }

        void SetRate(float rate)
        {
            if (smoke == null) return;
            foreach (var ps in smoke)
            {
                if (!ps) continue;
                var emission = ps.emission;
                emission.rateOverTime = rate;
            }
        }

        public static MechanicalInteractable ReadLever(NPShiftProgress progress)
        {
            var field = typeof(NPShiftProgress).GetField("generatorLever",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return field != null ? field.GetValue(progress) as MechanicalInteractable : null;
        }
    }
}
