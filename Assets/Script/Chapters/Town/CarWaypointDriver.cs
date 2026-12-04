using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class CarWaypointDriver : MonoBehaviour
{
    [Header("Tuyến đường")]
    public Transform[] waypoints;
    public bool autoStart;
    public bool loop;

    [Header("Di chuyển")]
    public float maxSpeed = 20f;
    public float acceleration = 6f;
    public float braking = 20f;
    public float turnSpeed = 60f;
    public float arrivalDistance = 4f;
    public float departureDelay = 1.5f;

    [Header("Cảm biến")]
    public Transform frontSensor;
    public LayerMask obstacleLayers;
    public float sensorRadius = 7.5f;
    public float minimumLookAhead = 12f;

    private Rigidbody body;
    private int pointIndex;
    private float currentSpeed;
    public float CurrentSpeed => currentSpeed;
    private float departureTime;
    private bool started;
    private bool driving;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        var progress = Chapter1Objectives.Instance;

        // Quay lại Town sau khi lấy hành lý:
        // coi như taxi đã rời khỏi khu vực.
        if (progress != null && progress.HasPickedUpSuitcase)
        {
            gameObject.SetActive(false);
            return;
        }

        if (autoStart)
            StartDriving();
    }
    public void StartDriving()
    {
        if (started) return;

        if (waypoints == null || waypoints.Length == 0 ||
            frontSensor == null)
        {
            Debug.LogWarning(
                "Chưa gắn tuyến đường hoặc Front Sensor!", this);
            return;
        }

        foreach (Transform point in waypoints)
        {
            if (point == null || point.IsChildOf(transform))
            {
                Debug.LogWarning(
                    "Điểm đường bị thiếu hoặc nằm trong xe!", this);
                return;
            }
        }

        started = true;
        driving = true;
        departureTime = Time.time + departureDelay;
    }

    private void FixedUpdate()
    {
        if (!driving || Time.time < departureTime)
            return;

        Vector3 direction =
            waypoints[pointIndex].position - body.position;
        direction.y = 0f;

        if (direction.magnitude <= arrivalDistance)
        {
            pointIndex++;

            if (pointIndex >= waypoints.Length)
            {
                if (loop)
                    pointIndex = 0;
                else
                {
                    currentSpeed = 0f;
                    driving = false;
                    return;
                }
            }

            direction =
                waypoints[pointIndex].position - body.position;
            direction.y = 0f;
        }

        if (direction.sqrMagnitude < 0.001f)
            return;

        Vector3 forward = body.rotation * Vector3.forward;

        float angle = Vector3.Angle(forward, direction);
        float desiredSpeed = maxSpeed *
            Mathf.Clamp(1f - angle / 120f, 0.15f, 1f);

        if (!loop)
        {
            float distanceLeft = RemainingDistance();
            float endSpeed = Mathf.Sqrt(
                2f * Mathf.Max(braking, 0.1f) *
                Mathf.Max(0f, distanceLeft - arrivalDistance));

            desiredSpeed = Mathf.Min(desiredSpeed, endSpeed);
        }

        if (IsBlocked(forward))
            desiredSpeed = 0f;

        float rate = desiredSpeed < currentSpeed
            ? braking : acceleration;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed, desiredSpeed,
            Mathf.Max(rate, 0.1f) * Time.fixedDeltaTime);

        // Xe đứng yên thì không xoay tại chỗ.
        if (currentSpeed <= 0.01f)
            return;

        Quaternion desiredRotation =
            Quaternion.LookRotation(direction);

        Quaternion nextRotation = Quaternion.RotateTowards(
            body.rotation,
            desiredRotation,
            turnSpeed * Time.fixedDeltaTime *
            Mathf.Clamp01(currentSpeed / 3f));

        body.MoveRotation(nextRotation);
        body.MovePosition(
            body.position +
            nextRotation * Vector3.forward *
            currentSpeed * Time.fixedDeltaTime);
    }

    private bool IsBlocked(Vector3 forward)
    {
        Vector3 origin = frontSensor.position;

        // Nhận cả vật đang rất gần cảm biến.
        foreach (Collider col in Physics.OverlapSphere(
            origin, sensorRadius, obstacleLayers,
            QueryTriggerInteraction.Ignore))
        {
            if (!col.transform.IsChildOf(transform))
                return true;
        }

        float lookAhead = minimumLookAhead +
            currentSpeed * currentSpeed /
            (2f * Mathf.Max(braking, 0.1f));

        foreach (RaycastHit hit in Physics.SphereCastAll(
            origin, sensorRadius, forward,
            lookAhead, obstacleLayers,
            QueryTriggerInteraction.Ignore))
        {
            // Không coi thân xe của chính mình là vật cản.
            if (!hit.collider.transform.IsChildOf(transform))
                return true;
        }

        return false;
    }

    private float RemainingDistance()
    {
        float distance = 0f;
        Vector3 previous = body.position;

        for (int i = pointIndex; i < waypoints.Length; i++)
        {
            Vector3 segment = waypoints[i].position - previous;
            segment.y = 0f;
            distance += segment.magnitude;
            previous = waypoints[i].position;
        }

        return distance;
    }
}