using UnityEngine;

// A small local spill around the bulb, kept in sync with its main light.
[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public sealed class BasementLampFill : MonoBehaviour
{
    [SerializeField] private Light sourceLight;
    [SerializeField, Min(0.001f)] private float sourceIntensity = 1f;
    [SerializeField, Min(0f)] private float fillIntensity = 0.1f;

    private Light fillLight;

    private void Awake()
    {
        fillLight = GetComponent<Light>();
    }

    private void LateUpdate()
    {
        if (fillLight == null)
            return;

        bool on = sourceLight != null &&
                  sourceLight != fillLight &&
                  sourceLight.isActiveAndEnabled;

        fillLight.enabled = on;
        fillLight.intensity = on
            ? fillIntensity * Mathf.Clamp01(
                sourceLight.intensity / Mathf.Max(0.001f, sourceIntensity))
            : 0f;
    }

    private void OnDisable()
    {
        if (fillLight != null)
            fillLight.enabled = false;
    }
}
