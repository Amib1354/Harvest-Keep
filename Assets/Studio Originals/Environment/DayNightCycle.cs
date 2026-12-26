using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// A full day and night in five minutes. Moves the sun and moon, blends sky, fog and light colours,
/// and tells the rest of the garden when night starts. Hold T in Play mode to fast-forward.
/// </summary>
[ExecuteAlways]
public sealed class DayNightCycle : MonoBehaviour
{
    [Header("Time")]
    [Tooltip("Real seconds for one full day and night. 300 = five minutes.")]
    public float dayLengthSeconds = 300f;
    [Range(0f, 24f)] public float timeOfDay = 8f;
    public float fastForward = 25f;
    public bool showClock = true;

    [Header("Scene links")]
    public Light sun;
    public ParticleSystem fireflies;
    public float sunHeading = -32f;

    public int Day { get; private set; } = 1;
    /// <summary>0 at night, 1 in full daylight.</summary>
    public static float Daylight { get; private set; } = 1f;
    public static bool IsNight => Daylight < 0.12f;
    public static event Action<bool> NightChanged;

    // Key times and the colours the sky blends between.
    private static readonly float[] Hours = { 0f, 4.6f, 6.1f, 7.8f, 12f, 16.2f, 18.0f, 19.3f, 24f };
    private static readonly Color[] Top = Hex("0A1030", "121A44", "5272B8", "3E8BDC", "2F80DE", "3F86D6", "5A5AA6", "161C48", "0A1030");
    private static readonly Color[] Horizon = Hex("1B2750", "3B3F70", "FFB27A", "CFE6F2", "C4E4F6", "F6E0B4", "FF8A55", "3C3767", "1B2750");
    private static readonly Color[] SunTint = Hex("8FA8E8", "8FA8E8", "FF9A5C", "FFE3B8", "FFF6E6", "FFE0A8", "FF7A42", "8FA8E8", "8FA8E8");
    private static readonly Color[] Ambient = Hex("2A3768", "343E70", "8C7F98", "A9BCC4", "B4C6CC", "BDB49C", "B898A4", "39406F", "2A3768");

    private static readonly int TopId = Shader.PropertyToID("_HarvestSkyTop"), HorizonId = Shader.PropertyToID("_HarvestSkyHorizon"),
        SunColorId = Shader.PropertyToID("_HarvestSunColor"), SunDirId = Shader.PropertyToID("_HarvestSunDir"),
        MoonDirId = Shader.PropertyToID("_HarvestMoonDir"), NightId = Shader.PropertyToID("_HarvestNight"),
        LightId = Shader.PropertyToID("_HarvestLight");

    private bool wasNight;
    private GUIStyle clockStyle;

    private void OnEnable() { Apply(); wasNight = IsNight; }
    private void OnValidate() { dayLengthSeconds = Mathf.Max(10f, dayLengthSeconds); if (isActiveAndEnabled) Apply(); }

    private void Update()
    {
        if (Application.isPlaying)
        {
            bool fast = Keyboard.current != null && Keyboard.current.tKey.isPressed;
            timeOfDay += Time.deltaTime * 24f / dayLengthSeconds * (fast ? fastForward : 1f);
            while (timeOfDay >= 24f) { timeOfDay -= 24f; Day++; }
        }
        Apply();
        if (IsNight != wasNight)
        {
            wasNight = IsNight;
            NightChanged?.Invoke(wasNight);
        }
    }

    public void Apply()
    {
        // The sun is on the horizon at 6:00 and 18:00 and highest at noon.
        float angle = (timeOfDay - 6f) / 24f * 360f;
        Quaternion heading = Quaternion.Euler(0f, sunHeading, 0f);
        Vector3 sunDir = heading * Quaternion.Euler(angle, 0f, 0f) * Vector3.back;
        sunDir = Vector3.Normalize(sunDir + heading * Vector3.right * 0.35f);   // a slightly slanted arc
        Vector3 moonDir = Vector3.Normalize(new Vector3(-sunDir.x, -sunDir.y, -sunDir.z) + Vector3.up * 0.12f);

        Daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.22f, sunDir.y));
        float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.22f, 0.02f, sunDir.y));
        Color top = Blend(Top), horizon = Blend(Horizon), tint = Blend(SunTint), ambient = Blend(Ambient);

        if (sun != null)
        {
            // One light plays both parts. It is dark at the moment it swaps from sun to moon.
            bool useSun = sunDir.y > -0.04f;
            Vector3 from = useSun ? sunDir : moonDir;
            from.y = Mathf.Max(from.y, 0.10f);
            sun.transform.rotation = Quaternion.LookRotation(-from.normalized, Vector3.up);
            sun.color = tint;
            sun.intensity = useSun ? 1.45f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.04f, 0.30f, sunDir.y))
                                   : 0.42f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.40f, moonDir.y));
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambient;
        RenderSettings.ambientEquatorColor = Color.Lerp(ambient, horizon, 0.35f) * 0.82f;
        RenderSettings.ambientGroundColor = ambient * new Color(0.46f, 0.50f, 0.38f);
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.25f, 1f, Daylight);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(horizon, top, 0.4f);
        RenderSettings.fogDensity = Mathf.Lerp(0.0125f, 0.0085f, Daylight);

        Shader.SetGlobalColor(TopId, top);
        Shader.SetGlobalColor(HorizonId, horizon);
        Shader.SetGlobalColor(SunColorId, tint);
        Shader.SetGlobalVector(SunDirId, sunDir);
        Shader.SetGlobalVector(MoonDirId, moonDir);
        Shader.SetGlobalFloat(NightId, night);
        // For the bug shader, which does its own simple lighting. Alpha 1 means "day cycle is running".
        Color bug = Color.Lerp(new Color(0.20f, 0.25f, 0.42f), Color.Lerp(Color.white, tint, 0.45f), Daylight);
        Shader.SetGlobalVector(LightId, new Vector4(bug.r, bug.g, bug.b, 1f));

        if (fireflies != null && Application.isPlaying)
        {
            ParticleSystem.EmissionModule emission = fireflies.emission;
            emission.rateOverTime = 9f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, night));
        }
    }

    private Color Blend(Color[] colours)
    {
        for (int i = 1; i < Hours.Length; i++)
            if (timeOfDay <= Hours[i])
                return Color.Lerp(colours[i - 1], colours[i], Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Hours[i - 1], Hours[i], timeOfDay)));
        return colours[colours.Length - 1];
    }

    private static Color[] Hex(params string[] codes)
    {
        var result = new Color[codes.Length];
        for (int i = 0; i < codes.Length; i++)
        {
            int v = Convert.ToInt32(codes[i], 16);
            result[i] = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        }
        return result;
    }

    private void OnGUI()
    {
        if (!Application.isPlaying || !showClock || BreedingMenu.IsOpen) return;
        if (clockStyle == null) clockStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
        // Same readable size on every screen.
        float scale = Mathf.Max(1f, Screen.height / 900f), width = Screen.width / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        int hour = Mathf.FloorToInt(timeOfDay), minute = Mathf.FloorToInt((timeOfDay - hour) * 60f);
        string part = IsNight ? "Night" : timeOfDay < 12f ? "Morning" : timeOfDay < 16f ? "Afternoon" : "Evening";
        GUI.Box(new Rect(width - 224f, 14f, 210f, 34f), $"Day {Day}   {hour:00}:{minute:00}   {part}", clockStyle);
    }
}
