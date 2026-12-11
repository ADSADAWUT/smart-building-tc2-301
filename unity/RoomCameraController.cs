using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// ควบคุมมุมกล้องดูห้อง 3 มิติ TC2-301
/// คลิกซ้ายลาก = หมุนกล้อง | คลิกขวาลาก / WASD = เลื่อนกล้อง | ลูกกลิ้งเมาส์ = ซูมเร็วทันใจ
/// </summary>
public class RoomCameraController : MonoBehaviour
{
    [Header("Target & Framing")]
    public Vector3 target = new Vector3(0f, 1.1f, 0f);
    public float distance = 22.5f;
    public float yaw = -90f;
    public float pitch = 36f;

    [Header("Limits")]
    public float minDistance = 1.8f;
    public float maxDistance = 36f;
    public float minPitch = 6f;
    public float maxPitch = 85f;
    public Vector2 panLimitX = new Vector2(-5.5f, 5.5f);
    public Vector2 panLimitZ = new Vector2(-11.5f, 11.5f);

    [Header("Speeds")]
    public float orbitSpeed = 0.25f;
    public float panSpeed = 0.016f;
    public float keyPanSpeed = 8.0f;
    [Tooltip("ความเร็วในการซูมด้วยลูกกลิ้งเมาส์ (ปรับให้ซูมไวทันใจ)")]
    public float zoomSpeed = 2.8f;
    public float smoothTime = 14f;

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
        float scrollNotches = 0f;
        bool orbitHeld = false;
        bool panHeld = false;
        Vector2 keyMove = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;

        if (mouse != null)
        {
            mouseDelta = mouse.delta.ReadValue();
            float rawScroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(rawScroll) > 0.0001f)
            {
                // รองรับทั้งค่าแบบ 1.0 ต่อแก๊ก (Unity 6) และแบบ 120 ต่อแก๊ก (Browser/OS บางรุ่น)
                float normalized = Mathf.Abs(rawScroll) > 20f ? (rawScroll / 120f) : rawScroll;
                scrollNotches = Mathf.Clamp(normalized, -5f, 5f);
            }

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
        scrollNotches = Input.GetAxis("Mouse ScrollWheel") * 10f;
        bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        panHeld = Input.GetMouseButton(2) || (Input.GetMouseButton(0) && shiftHeld) || Input.GetMouseButton(1);
        orbitHeld = Input.GetMouseButton(0) && !shiftHeld;
        keyMove = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif

        if (orbitHeld)
        {
            yaw += mouseDelta.x * orbitSpeed;
            pitch -= mouseDelta.y * orbitSpeed;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        if (panHeld)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float factor = panSpeed * (distance * 0.1f);
            target -= (right * mouseDelta.x + forward * mouseDelta.y) * factor;
        }

        if (keyMove.sqrMagnitude > 0.01f)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            target += (right * keyMove.x + forward * keyMove.y).normalized * keyPanSpeed * Time.deltaTime;
        }

        target.x = Mathf.Clamp(target.x, panLimitX.x, panLimitX.y);
        target.z = Mathf.Clamp(target.z, panLimitZ.x, panLimitZ.y);

        // ซูมด้วย Scroll เมาส์แบบเร็วและแปรผันตามระยะห่างอย่างเป็นธรรมชาติ
        if (Mathf.Abs(scrollNotches) > 0.001f)
        {
            float distanceFactor = Mathf.Max(0.75f, distance * 0.10f);
            distance -= scrollNotches * zoomSpeed * distanceFactor;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }
    }
}
