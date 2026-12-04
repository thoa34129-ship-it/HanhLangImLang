using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Light))]
public class BasementLampFlicker : MonoBehaviour
{
    [Header("Khoảng nghỉ giữa các đợt chớp")]
    [SerializeField]
    private Vector2 quietTime =
        new Vector2(7f, 13f);

    [Header("Thời gian hụt sáng mỗi nhịp")]
    [SerializeField]
    private Vector2 dimTime =
        new Vector2(0.15f, 0.25f);

    [Header("Thời gian sáng lại giữa các nhịp")]
    [SerializeField]
    private Vector2 recoveryTime =
        new Vector2(0.2f, 0.4f);

    [Header("Độ sáng còn lại khi hụt điện")]
    [Range(0f, 1f)]
    [SerializeField] private float dimMultiplier = 0.03f;

    private Light lamp;
    private float normalIntensity;

    private void OnEnable()
    {
        lamp = GetComponent<Light>();
        normalIntensity = lamp.intensity;

        StartCoroutine(FlickerLoop());
    }

    private IEnumerator FlickerLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(
                RandomDuration(quietTime));

            // Đèn đang được hệ thống khác tắt thì không chớp.
            if (!lamp.enabled)
                continue;

            int pulseCount = Random.Range(2, 4);

            for (int i = 0; i < pulseCount; i++)
            {
                if (!lamp.enabled)
                    break;

                lamp.intensity =
                    normalIntensity * dimMultiplier;

                yield return new WaitForSeconds(
                    RandomDuration(dimTime));

                lamp.intensity = normalIntensity;

                yield return new WaitForSeconds(
                    RandomDuration(recoveryTime));
            }

            lamp.intensity = normalIntensity;
        }
    }

    private float RandomDuration(Vector2 duration)
    {
        float minimum = Mathf.Max(0.05f, duration.x);
        float maximum = Mathf.Max(minimum, duration.y);

        return Random.Range(minimum, maximum);
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        if (lamp != null)
            lamp.intensity = normalIntensity;
    }
}