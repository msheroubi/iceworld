using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class SimplePlayerController : MonoBehaviour
{
    [Header("Settings")]
    public float movementSpeed = 12f;
    public float mouseSensitivity = 300f;
    public float jumpHeight = 1.5f;

    [Header("References")]
    public Transform playerCamera; // Drag Main Camera here

    // Internal physics
    private CharacterController controller;
    private float xRotation = 0f;
    private float gravity = -19.62f; // Stronger gravity feels better in games
    private Vector3 velocity;
    private bool isGrounded;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        // Find camera automatically if not assigned
        if (playerCamera == null)
            playerCamera = Camera.main.transform;

        // Lock cursor to center of screen
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // 1. Mouse Look Logic
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f); // Prevent breaking neck looking up/down

        // Rotate Camera up/down
        playerCamera.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        // Rotate Player Body left/right
        transform.Rotate(Vector3.up * mouseX);

        // 2. Movement Logic
        // Check if on ground to reset gravity velocity
        isGrounded = controller.isGrounded;
        if (isGrounded && velocity.y < 0)
        {
            velocity.y = -2f; // Small downward force to keep snapped to ground
        }

        float x = Input.GetAxis("Horizontal"); // A/D keys
        float z = Input.GetAxis("Vertical");   // W/S keys

        // Calculate move direction relative to where we are looking
        Vector3 move = transform.right * x + transform.forward * z;

        // Apply Movement
        controller.Move(move * movementSpeed * Time.deltaTime);

        // 3. Jump Logic
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        // Apply Gravity
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }
}