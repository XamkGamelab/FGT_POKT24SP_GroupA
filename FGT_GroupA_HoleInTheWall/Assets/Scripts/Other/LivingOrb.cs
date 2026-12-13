using UnityEngine;

public class LivingOrb : MonoBehaviour
{
    [Header("Floating & Drift")]
    [Tooltip("How far up and down the orb floats.")]
    public float bobHeight = 0.25f;
    [Tooltip("Speed of the vertical floating wave.")]
    public float bobSpeed = 1.8f;

    [Tooltip("Max distance the orb wanders sideways/depthwise from its start spot.")]
    public float driftRadius = 0.35f;
    [Tooltip("How fast the orb changes its wander direction.")]
    public float driftSpeed = 0.6f;

    [Tooltip("How smoothly the orb follows its target position.")]
    public float followSmoothness = 3.0f;

    [Header("Optional Light Pulse")]
    public Light orbLight;
    public bool pulseLight = true;
    public float pulseAmount = 0.4f;
    public float pulseSpeed = 3.2f;

    private Vector3 _startPosition;
    private float _seedX;
    private float _seedY;
    private float _seedZ;
    private float _baseIntensity;

    private void Awake()
    {
        _startPosition = transform.position;

        // Unique seeds so multiple orbs in the room don't move in sync
        _seedX = Random.Range(0f, 100f);
        _seedY = Random.Range(0f, 100f);
        _seedZ = Random.Range(0f, 100f);

        if (orbLight == null)
        {
            orbLight = GetComponentInChildren<Light>();
        }

        if (orbLight != null)
        {
            _baseIntensity = orbLight.intensity;
        }
    }

    private void Update()
    {
        float time = Time.time;

        // Smooth organic wander using Perlin noise (-1 to 1 range)
        float offsetX = (Mathf.PerlinNoise(time * driftSpeed + _seedX, 0f) - 0.5f) * 2f * driftRadius;
        float offsetZ = (Mathf.PerlinNoise(0f, time * driftSpeed + _seedZ) - 0.5f) * 2f * driftRadius;

        // Vertical bobbing combined with a subtle Perlin nudge
        float bobY = Mathf.Sin(time * bobSpeed + _seedY) * bobHeight;
        float noiseY = (Mathf.PerlinNoise(time * (driftSpeed * 0.8f) + _seedY, 10f) - 0.5f) * 0.15f;

        Vector3 targetPosition = _startPosition + new Vector3(offsetX, bobY + noiseY, offsetZ);

        // Smoothly interpolate toward target position
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            1f - Mathf.Exp(-followSmoothness * Time.deltaTime)
        );

        // Subtle "breathing" light pulse
        if (pulseLight && orbLight != null)
        {
            float wave = Mathf.Sin(time * pulseSpeed + _seedY);
            orbLight.intensity = Mathf.Max(0f, _baseIntensity + wave * pulseAmount);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.35f);
        Vector3 center = Application.isPlaying ? _startPosition : transform.position;
        Gizmos.DrawWireSphere(center, driftRadius);
    }
}