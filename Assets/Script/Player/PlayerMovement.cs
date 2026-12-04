using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    public CharacterController controller;

    [Header("Movement")]
    public float walkSpeed = 2.5f;
    public float runSpeed = 5f;

    [Header("Gravity")]
    public float gravity = -9.81f;

    [Header("Visual Model")]
    [Tooltip("Position of the model's lowest point relative to the CharacterController base while grounded.")]
    [SerializeField] private float groundedFootOffset = -0.04f;

    private Vector3 verticalVelocity;
    private Animator animator;
    private SkinnedMeshRenderer modelRenderer;
    private Mesh sampledMesh;
    private readonly List<Vector3> sampledVertices = new List<Vector3>(1024);

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    void Awake()
    {
        if (controller == null)
            controller = GetComponent<CharacterController>();

        animator = GetComponentInChildren<Animator>();

        if (animator != null)
            modelRenderer = animator.GetComponentInChildren<SkinnedMeshRenderer>();

        if (modelRenderer != null)
            sampledMesh = new Mesh();
    }

    void Update()
    {
        if (PauseMenuController.InputBlocked)
            return;
        MovePlayer();
        ApplyGravity();
    }

    void LateUpdate()
    {
        KeepModelFeetOnGround();
    }

    void OnDisable()
    {
        // Dialogue/story locks movement before another Update can stop the walk.
        if (animator != null)
            animator.SetFloat(SpeedHash, 0f);
    }

    void OnDestroy()
    {
        if (sampledMesh != null)
            Destroy(sampledMesh);
    }

    void KeepModelFeetOnGround()
    {
        if (controller == null || !controller.isGrounded ||
            animator == null || modelRenderer == null || sampledMesh == null)
            return;

        modelRenderer.BakeMesh(sampledMesh, true);        sampledVertices.Clear();
        sampledMesh.GetVertices(sampledVertices);

        float lowestPoint = float.PositiveInfinity;
        Vector3 meshOrigin = modelRenderer.transform.position;
        Quaternion meshRotation = modelRenderer.transform.rotation;

        foreach (Vector3 vertex in sampledVertices)
        {
            float worldY = (meshOrigin + meshRotation * vertex).y;
            lowestPoint = Mathf.Min(lowestPoint, worldY);
        }

        if (float.IsPositiveInfinity(lowestPoint))
            return;

        float targetY = transform.position.y + groundedFootOffset;
        animator.transform.position += Vector3.up * (targetY - lowestPoint);
    }

    void MovePlayer()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 input =
            new Vector3(horizontal, 0f, vertical).normalized;

        bool hasMovement = input.sqrMagnitude > 0.01f;
        bool isRunning =
            hasMovement && Input.GetKey(KeyCode.LeftShift);

        float currentSpeed = isRunning ? runSpeed : walkSpeed;

        Vector3 moveDirection =
            transform.right * input.x +
            transform.forward * input.z;

        controller.Move(
            moveDirection.normalized *
            currentSpeed *
            Time.deltaTime
        );

        UpdateAnimation(hasMovement, isRunning);
    }

    void ApplyGravity()
    {
        if (controller.isGrounded && verticalVelocity.y < 0f)
            verticalVelocity.y = -2f;

        verticalVelocity.y += gravity * Time.deltaTime;

        controller.Move(verticalVelocity * Time.deltaTime);
    }

    void UpdateAnimation(bool hasMovement, bool isRunning)
    {
        if (animator == null)
            return;

        float targetSpeed = 0f;

        if (hasMovement)
            targetSpeed = isRunning ? 1f : 0.5f;

        animator.SetFloat(
            SpeedHash,
            targetSpeed,
            0.1f,
            Time.deltaTime
        );
    }
}
