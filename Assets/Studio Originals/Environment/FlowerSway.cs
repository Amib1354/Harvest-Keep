using UnityEngine;

/// <summary>
/// Gentle wind sway for garden flowers. The tilt is applied in world space around the stem base
/// (every flower model has its pivot at the bottom of the stem), so it works for all twelve species
/// regardless of how the FBX files were rotated on import.
/// </summary>
public sealed class FlowerSway : MonoBehaviour
{
    public float degrees = 1.6f;
    public float speed = 0.9f;

    private Quaternion baseRotation;
    private float phase;

    private void OnEnable()
    {
        baseRotation = transform.rotation;
        phase = transform.position.x * 1.7f + transform.position.z * 0.9f;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return;
        float t = Time.time * speed + phase;
        float gust = 0.7f + 0.3f * Mathf.Sin(Time.time * 0.23f + phase * 0.3f);
        Quaternion tilt = Quaternion.Euler(
            Mathf.Sin(t) * degrees * gust,
            0f,
            Mathf.Sin(t * 0.83f + 1.3f) * degrees * gust);
        transform.rotation = tilt * baseRotation;
    }
}
