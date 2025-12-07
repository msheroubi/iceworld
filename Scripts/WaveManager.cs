using UnityEngine;

public class WaveManager : MonoBehaviour
{
    public static WaveManager Instance;

    [Header("Wave Settings")]
    public float wavelength = 10f;
    public float steepness = 0.2f; // 0 to 1
    public float speed = 1f;
    public Vector2 direction = new Vector2(1, 0);

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(this);
    }

    private void Update()
    {
        // Send these values to the Shader globally so the water updates visually
        Shader.SetGlobalFloat("_WaterWavelength", wavelength);
        Shader.SetGlobalFloat("_WaterSteepness", steepness);
        Shader.SetGlobalFloat("_WaterSpeed", speed);
        Shader.SetGlobalVector("_WaterDirection", direction);
    }

    public float GetWaveHeight(Vector3 position)
    {
        // This math MUST match the Shader Graph math exactly
        // Using a simplified Gerstner-like sine approximation for stability

        float k = 2 * Mathf.PI / wavelength;
        float c = Mathf.Sqrt(9.8f / k);
        Vector2 d = direction.normalized;

        // Calculate the phase of the wave at this position and time
        float f = k * (Vector2.Dot(d, new Vector2(position.x, position.z)) - c * Time.time * speed);

        // Calculate vertical displacement (Y)
        // Note: Real Gerstner waves move X/Z too, but for gameplay physics, 
        // calculating just Y is usually sufficient and much cheaper.
        return steepness * Mathf.Sin(f);
    }
}