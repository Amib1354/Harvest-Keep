using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class HarvestFirstPersonController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4.5f;
    [SerializeField] private float sprintSpeed = 7f;
    [SerializeField] private float jumpHeight = 1.1f;
    [SerializeField] private float gravity = -22f;
    [Header("Look")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float lookLimit = 85f;

    private CharacterController characterController;
    private float verticalSpeed;
    private float pitch;
    private bool cursorLocked;
    private bool skipMouseDelta;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        LockCursor();
    }

    private void OnDisable()
    {
        UnlockCursor();
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null) return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
            UnlockCursor();
        else if (!cursorLocked && Mouse.current.leftButton.wasPressedThisFrame)
            LockCursor();

        if (cursorLocked)
        {
            Vector2 rawMouseDelta = Mouse.current.delta.ReadValue();
            if (skipMouseDelta)
            {
                rawMouseDelta = Vector2.zero;
                skipMouseDelta = false;
            }
            Vector2 mouseDelta = rawMouseDelta * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - mouseDelta.y, -lookLimit, lookLimit);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            float horizontal = 0f;
            float vertical = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vertical -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vertical += 1f;

            Vector3 move = transform.right * horizontal + transform.forward * vertical;
            if (move.sqrMagnitude > 1f) move.Normalize();
            bool sprinting = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
            characterController.Move(move * (sprinting ? sprintSpeed : walkSpeed) * Time.deltaTime);

            if (characterController.isGrounded)
            {
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                if (Keyboard.current.spaceKey.wasPressedThisFrame)
                    verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            verticalSpeed += gravity * Time.deltaTime;
            characterController.Move(Vector3.up * verticalSpeed * Time.deltaTime);

            transform.Rotate(Vector3.up * mouseDelta.x, Space.World);
        }
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cursorLocked = true;
        skipMouseDelta = true;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        cursorLocked = false;
    }

    private void OnGUI()
    {
        if (BreedingMenu.IsOpen) return;
        GUI.color = Color.white;
        GUI.Box(new Rect(14f, 14f, 320f, 34f), "WASD move  |  Mouse look  |  Space jump  |  Shift sprint  |  Esc release mouse");
    }
}
