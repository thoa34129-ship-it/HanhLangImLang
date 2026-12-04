using UnityEngine;

public class LampBulbVisual : MonoBehaviour
{
    [SerializeField] private Light sourceLight;

    private Renderer bulbRenderer;
    private MaterialPropertyBlock properties;

    private Color onEmission;
    private float normalIntensity;

    private static readonly int EmissionColor =
        Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        bulbRenderer = GetComponent<Renderer>();
        properties = new MaterialPropertyBlock();

        if (sourceLight != null)
        {
            normalIntensity = Mathf.Max(
                0.001f, sourceLight.intensity);
        }

        if (bulbRenderer != null &&
            bulbRenderer.sharedMaterial != null &&
            bulbRenderer.sharedMaterial.HasProperty(EmissionColor))
        {
            onEmission = bulbRenderer.sharedMaterial.GetColor(
                EmissionColor);
        }
    }

    private void LateUpdate()
    {
        if (bulbRenderer == null || sourceLight == null)
            return;

        float brightness = 0f;

        if (sourceLight.isActiveAndEnabled)
        {
            brightness = Mathf.Clamp01(
                sourceLight.intensity / normalIntensity);
        }

        bulbRenderer.GetPropertyBlock(properties);

        properties.SetColor(
            EmissionColor,
            onEmission * brightness);

        bulbRenderer.SetPropertyBlock(properties);
    }
}