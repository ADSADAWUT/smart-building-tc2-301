using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// ควบคุมมุมกล้องดูห้อง 3 มิติ (หมุน Orbit, เลื่อน Pan, ซูม Zoom)
/// รองรับทั้งเมาส์และคีย์บอร์ด บน Unity 6 (New Input System) และ WebGL
/// </summary>
public class RoomCameraController : MonoBehaviour
{
    [Header("Target & Framing")]
    public Vector3 target = new Vector3(0f, 1.0f, 0f);
    public float distance = 15.5f;
    public float yaw = -38f;
    public float pitch = 32f;

    [Header("Limits")]
    public float minDistance = 3.5f;
    public float maxDistance = 26f;
    public float minPitch = 8f;
    public float maxPitch = 85f;
    public Vector2 panLimitX = new Vector2(-5f, 5f);
    public Vector2 panLimitZ = new Vector2(-7f, 7f);

    [Header("Speeds")]
    public float orbitSpeed = 0.25f;
    public float panSpeed = 0.015f;
    public float keyPanSpeed = 6f;
    public float zoomSpeed = 1.4f;
    public float smoothTime = 12f;

    private Vector3 defaultTarget;
    private float defaultDistance;
    private float defaultYaw;
    private float defaultPitch;

    private Vector3 currentTarget;
    private float currentDistance;
    private float currentYaw;
    private float currentPitch;

    void Start()
    {
        defaultTarget = target;
        defaultDistance = distance;
        defaultYaw = yaw;
        defaultPitch = pitch;

        currentTarget = target;
        currentDistance = distance;
        currentYaw = yaw;
        currentPitch = pitch;

        ApplyTransformImmediate();
    }

    void LateUpdate()
    {
        HandleInput();

        float t = 1f - Mathf.Exp(-smoothTime * Time.deltaTime);
        currentYaw = Mathf.Lerp(currentYaw, yaw, t);
        currentPitch = Mathf.Lerp(currentPitch, pitch, t);
        currentDistance = Mathf.Lerp(currentDistance, distance, t);
        currentTarget = Vector3.Lerp(currentTarget, target, t);

        Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
        Vector3 pos = currentTarget - (rot * Vector3.forward * currentDistance);

        transform.rotation = rot;
        transform.position = pos;
    }

    public void ApplyTransformImmediate()
    {
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.rotation = rot;
        transform.position = target - (rot * Vector3.forward * distance);
    }

    public void ResetView()
    {
        target = defaultTarget;
        distance = defaultDistance;
        yaw = defaultYaw;
        pitch = defaultPitch;
    }

    private void HandleInput()
    {
        Vector2 mouseDelta = Vector2.zero;
        float scroll = 0f;
        bool orbitHeld = false;
        bool panHeld = false;
        Vector2 keyMove = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;

        if (mouse != null)
        {
            mouseDelta = mouse.delta.ReadValue();
            scroll = mouse.scroll.ReadValue().y * 0.01f;

            bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            panHeld = mouse.middleButton.isPressed || (mouse.leftButton.isPressed && shiftHeld) || mouse.rightButton.isPressed;
            orbitHeld = mouse.leftButton.isPressed && !shiftHeld;
        }

        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyMove.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyMove.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyMove.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyMove.x -= 1f;
        }
#else
        mouseDelta = new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
        scroll = Input.GetAxis("Mouse ScrollWheel") * 10f;
        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        panHeld = Input.GetMouseButton(2) || (Input.GetMouseButton(0) && shiftHeld) || Input.GetMouseButton(1);
        orbitHeld = Input.GetMouseButton(0) && !shiftHeld;
        keyMove = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif

        // หมุนกล้อง (คลิกซ้ายลาก)
        if (orbitHeld)
        {
            yaw += mouseDelta.x * orbitSpeed;
            pitch -= mouseDelta.y * orbitSpeed;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        // เลื่อนกล้อง (คลิกขวาลาก / เมาส์กลาง / Shift+คลิกซ้าย)
        if (panHeld)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float factor = panSpeed * (distance * 0.1f);
            target -= (right * mouseDelta.x + forward * mouseDelta.y) * factor;
        }

        // เลื่อนด้วย WASD / ลูกศร
        if (keyMove.sqrMagnitude > 0.01f)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            target += (right * keyMove.x + forward * keyMove.y).normalized * keyPanSpeed * Time.deltaTime;
        }

        target.x = Mathf.Clamp(target.x, panLimitX.x, panLimitX.y);
        target.z = Mathf.Clamp(target.z, panLimitZ.x, panLimitZ.y);

        // ซูมด้วยลูกกลิ้งเมาส์
        if (Mathf.Abs(scroll) > 0.001f)
        {
            distance -= scroll * zoomSpeed;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }
    }
}
