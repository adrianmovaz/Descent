using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Descent.Presentation
{
    /// <summary>Art-directed local time, independent of flight time; not an astronomical model.</summary>
    public sealed class TimeOfDayController : MonoBehaviour
    {
        [SerializeField] private Light sun, moon;
        [SerializeField] private ReflectionProbe[] probes;
        [SerializeField] private Light[] apronLights;
        [SerializeField] private Renderer[] nightEmitters;
        [SerializeField, Range(0, 24)] private float hour = 12;
        private Material originalSky, sky;
        private MaterialPropertyBlock emission;
        private float lastReflectionTime = -100, lastReflectionHour = -100;
        private int lastMinute = -1;
        private bool previousRealtimeReflections, initialized;
        private int[] renderIds;
        public float Hour => hour;
        public bool CycleEnabled { get; private set; }
        public float CycleMinutes { get; private set; } = 5;
        public event Action LightingChanged;

        private void Awake()
        {
            previousRealtimeReflections = QualitySettings.realtimeReflectionProbes;
            QualitySettings.realtimeReflectionProbes = true; initialized = true;
            emission = new MaterialPropertyBlock();
            originalSky = RenderSettings.skybox;
            if (originalSky != null)
            {
                sky = new Material(originalSky) { hideFlags = HideFlags.DontSave };
                RenderSettings.skybox = sky;
            }
            renderIds = new int[probes?.Length ?? 0];
            for (int i = 0; i < renderIds.Length; i++) renderIds[i] = -1;
            Apply();
        }

        public void SetHour(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
            hour = Mathf.Repeat(value, 24); Apply();
        }

        public void SetCycle(bool enabled, float minutes)
        {
            if (float.IsNaN(minutes) || float.IsInfinity(minutes) || minutes < 1 || minutes > 30)
                throw new ArgumentOutOfRangeException(nameof(minutes));
            CycleEnabled = enabled; CycleMinutes = minutes; LightingChanged?.Invoke();
        }

        public void AdvanceCycle(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (CycleEnabled) SetHour((float)(hour + seconds * 24 / (CycleMinutes * 60)));
        }

        private void Update()
        {
            AdvanceCycle(Time.unscaledDeltaTime);
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || probes == null) return;
            float delta = Mathf.Abs(Mathf.DeltaAngle(hour * 15, lastReflectionHour * 15)) / 15;
            if (Time.unscaledTime - lastReflectionTime < 2 || (lastReflectionHour >= 0 && delta < .25f)) return;
            for (int i = 0; i < probes.Length; i++)
            {
                if (probes[i] == null) continue;
                if (renderIds[i] >= 0 && !probes[i].IsFinishedRendering(renderIds[i])) return;
            }
            for (int i = 0; i < probes.Length; i++) if (probes[i] != null) renderIds[i] = probes[i].RenderProbe();
            lastReflectionTime = Time.unscaledTime; lastReflectionHour = hour;
        }

        private void Apply()
        {
            float altitude = Mathf.Sin((hour - 6) * Mathf.PI / 12);
            float daylight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.08f, .30f, altitude));
            float warm = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .65f, altitude));
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(altitude * 65, (hour - 12) * 15 - 28, 0);
                sun.color = Color.Lerp(new Color(1, .96f, .90f), new Color(1, .48f, .23f), warm);
                sun.intensity = 1.3f * daylight;
            }
            if (moon != null)
            {
                moon.transform.rotation = Quaternion.Euler(40, 145, 0);
                moon.color = new Color(.48f, .65f, 1); moon.intensity = .45f * (1 - daylight);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.12f, .17f, .26f), new Color(.55f, .65f, .75f), daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.08f, .11f, .16f), new Color(.36f, .40f, .42f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.05f, .07f, .09f), new Color(.25f, .23f, .20f), daylight);
            RenderSettings.fogColor = Color.Lerp(new Color(.045f, .065f, .11f), Color.Lerp(new Color(.70f, .81f, .87f), new Color(.78f, .49f, .32f), warm * .5f), daylight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(.35f, 1, daylight);
            if (sky != null)
            {
                sky.SetFloat("_Exposure", Mathf.Lerp(.12f, 1.1f, daylight));
                sky.SetColor("_SkyTint", Color.Lerp(new Color(.12f, .17f, .28f), new Color(.48f, .58f, .68f), daylight));
                sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(1.25f, .85f, daylight));
            }
            if (apronLights != null) foreach (Light lamp in apronLights) if (lamp != null) lamp.intensity = (1 - daylight) * 1200;
            emission.SetColor("_EmissionColor", new Color(1, .63f, .22f) * Mathf.Lerp(.08f, 3, 1 - daylight));
            if (nightEmitters != null) foreach (Renderer item in nightEmitters) if (item != null) item.SetPropertyBlock(emission);
            int minute = Mathf.FloorToInt(hour * 60);
            if (minute != lastMinute) { lastMinute = minute; LightingChanged?.Invoke(); }
        }

        private void OnDestroy()
        {
            if (initialized) QualitySettings.realtimeReflectionProbes = previousRealtimeReflections;
            if (sky != null && RenderSettings.skybox == sky) RenderSettings.skybox = originalSky;
            if (sky != null) Destroy(sky);
        }
    }
}
