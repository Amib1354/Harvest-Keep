using UnityEngine;

public sealed class CaterpillarProlegCycle : MonoBehaviour
{
    public Transform[] legs = new Transform[16];
    private Quaternion[] restRotations;
    private GardenBugMotion motion;

    private void Awake()
    {
        motion = GetComponent<GardenBugMotion>();
        restRotations = new Quaternion[legs.Length];
        for (int i = 0; i < legs.Length; i++)
            if (legs[i] != null) restRotations[i] = legs[i].localRotation;
    }

    private void Update()
    {
        float phase = motion != null ? motion.CrawlPhase : Time.time * 5f;
        float amount = motion == null || motion.IsMoving ? 3f : 0f;
        for (int i = 0; i < legs.Length; i++)
        {
            if (legs[i] == null) continue;
            float wave = Mathf.Sin(phase - (i / 2) * 0.65f);
            legs[i].localRotation = restRotations[i] * Quaternion.Euler(0f, 0f, wave * amount);
        }
    }
}
