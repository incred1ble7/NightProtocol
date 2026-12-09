using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using UnityEngine;

namespace NightProtocol.Mechanics
{
    /// <summary>
    /// Фонарь, который гаснет, когда игрок подходит к нему во время осмотра территории,
    /// и загорается снова, когда игрок отходит. Плюс ручное включение/выключение по E.
    /// Гасит источники Light и свечение (Emission) линз/плафонов.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InspectionLamp : NPInteractable
    {
        [Header("Что гасим")]
        [Tooltip("Источники света фонаря. Если пусто — все Light в дочерних объектах.")]
        public Light[] lights;
        [Tooltip("Рендереры со светящимся материалом (линза, плафон). Если пусто — ищутся автоматически.")]
        public Renderer[] emissiveRenderers;

        [Header("Подход игрока")]
        public bool autoOffOnApproach = true;
        [Tooltip("На каком расстоянии фонарь гаснет.")]
        [Min(0.5f)] public float approachRadius = 6f;
        public bool relightWhenPlayerLeaves = true;
        [Tooltip("На каком расстоянии фонарь снова загорается (должно быть больше approachRadius).")]
        [Min(0.5f)] public float relightRadius = 10f;
        [Min(0f)] public float relightDelay = 1.5f;

        [Header("Когда работает")]
        [Tooltip("Гаснуть только на этапе обхода территории (Patrol the territory).")]
        public bool onlyDuringPatrol;
        public NPShiftProgress shiftProgress;
        [Tooltip("Необязательно: фонарь горит только когда этот рычаг/рубильник включён.")]
        public MechanicalInteractable powerSource;

        [Header("Ручное управление")]
        public bool allowManualToggle = true;
        public string lampName = "lamp";

        [Header("Эффект")]
        public bool startOn = true;
        [Min(0f)] public float flickerSeconds = 0.9f;
        [SerializeField] EventReference flickerSound;
        [SerializeField] EventReference offSound;

        public bool IsOn { get; private set; }

        public override string Prompt => "E - Turn " + (IsOn ? "off " : "on ") + lampName;
        public override bool IsAvailable => allowManualToggle && IsPowered && routine == null;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        struct EmissiveSlot { public Renderer renderer; public int index; public Color color; }

        readonly List<EmissiveSlot> slots = new List<EmissiveSlot>();
        float[] baseIntensity;
        MaterialPropertyBlock block;
        Transform player;
        Coroutine routine;
        bool manualOverride;
        bool playerNear;
        float leftAt = -1f;

        bool IsPowered => !powerSource || powerSource.IsOn;
        bool PatrolActive => !onlyDuringPatrol || !shiftProgress || shiftProgress.CurrentStep == NPShiftProgress.Step.Checkpoints;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (lights == null || lights.Length == 0) lights = GetComponentsInChildren<Light>(true);
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i] ? lights[i].intensity : 0f;

            if (emissiveRenderers == null || emissiveRenderers.Length == 0)
                emissiveRenderers = GetComponentsInChildren<Renderer>(true);
            CacheEmission();

            if (!shiftProgress) shiftProgress = FindAnyObjectByType<NPShiftProgress>();
            var fp = FindAnyObjectByType<GreyboxFirstPerson>();
            if (fp) player = fp.transform;
            else if (Camera.main) player = Camera.main.transform;

            IsOn = startOn && IsPowered;
            Apply(IsOn ? 1f : 0f);
        }

        void OnEnable() { if (powerSource) powerSource.onStateChanged.AddListener(OnPowerChanged); }
        void OnDisable() { if (powerSource) powerSource.onStateChanged.RemoveListener(OnPowerChanged); }

        void OnPowerChanged(bool on) => SetState(on && startOn, true);

        void CacheEmission()
        {
            slots.Clear();
            foreach (var r in emissiveRenderers)
            {
                if (!r || r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m || !m.HasProperty(EmissionId) || !m.IsKeywordEnabled("_EMISSION")) continue;
                    var c = m.GetColor(EmissionId);
                    if (c.maxColorComponent < 0.01f) continue;
                    slots.Add(new EmissiveSlot { renderer = r, index = i, color = c });
                }
            }
        }

        void Update()
        {
            if (!player || !IsPowered) return;

            float d = Vector3.Distance(Flat(player.position), Flat(transform.position));
            if (!playerNear && d <= approachRadius)
            {
                playerNear = true;
                if (autoOffOnApproach && !manualOverride && PatrolActive && IsOn) SetState(false, true);
            }
            else if (playerNear && d >= relightRadius)
            {
                playerNear = false;
                manualOverride = false;
                leftAt = Time.time;
            }

            if (!playerNear && leftAt >= 0f && Time.time - leftAt >= relightDelay)
            {
                leftAt = -1f;
                if (relightWhenPlayerLeaves && !IsOn && startOn) SetState(true, true);
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        public override void Interact()
        {
            if (!IsAvailable) return;
            manualOverride = true; // пока игрок рядом, автоматика не спорит с его выбором
            leftAt = -1f;
            SetState(!IsOn, false);
        }

        public void SetState(bool on, bool flicker)
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            IsOn = on;
            if (flicker && flickerSeconds > 0f && isActiveAndEnabled)
                routine = StartCoroutine(Flicker(on));
            else
                Finish(on);
        }

        IEnumerator Flicker(bool endOn)
        {
            if (!flickerSound.IsNull) RuntimeManager.PlayOneShot(flickerSound, transform.position);
            float end = Time.time + flickerSeconds;
            bool lit = !endOn;
            while (Time.time < end)
            {
                lit = !lit;
                float k = Mathf.Clamp01((end - Time.time) / flickerSeconds); // к концу мерцание «устает»
                float level = lit ? Random.Range(0.55f, 1f) * (endOn ? 1f : Mathf.Lerp(0.4f, 1f, k)) : Random.Range(0f, 0.15f);
                Apply(level);
                yield return new WaitForSeconds(Random.Range(0.03f, lit ? 0.14f : 0.09f));
            }
            routine = null;
            Finish(endOn);
        }

        void Finish(bool on)
        {
            Apply(on ? 1f : 0f);
            if (!on && !offSound.IsNull) RuntimeManager.PlayOneShot(offSound, transform.position);
        }

        void Apply(float level)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                var l = lights[i];
                if (!l) continue;
                l.intensity = baseIntensity[i] * level;
                l.enabled = level > 0.001f;
            }
            foreach (var s in slots)
            {
                if (!s.renderer) continue;
                s.renderer.GetPropertyBlock(block, s.index);
                block.SetColor(EmissionId, s.color * level);
                s.renderer.SetPropertyBlock(block, s.index);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, approachRadius);
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, relightRadius);
        }
    }
}
