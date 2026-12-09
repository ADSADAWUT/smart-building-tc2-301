using UnityEngine;
using UnityEngine.InputSystem;

public class CubeController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float dragSpeed = 0.05f;

    private Camera mainCamera;
    private bool isDragging = false;
    private Vector3 offset;
    private float zDistanceToCamera;
    private Vector3 initialPosition;

    private Mouse mouse;
    private Keyboard keyboard;

    void Start()
    {
        mainCamera = Camera.main;
        initialPosition = transform.position;

        if (GetComponent<Collider>() == null)
        {
            gameObject.AddComponent<BoxCollider>();
        }

        mouse = Mouse.current;
        keyboard = Keyboard.current;
    }

    void Update()
    {
        // อัปเดตอุปกรณ์ input
        mouse = Mouse.current;
        keyboard = Keyboard.current;

        HandleKeyboardInput();
        HandleMouseDrag();
    }

    // ===== ขยับด้วยคีย์บอร์ด (WASD / ปุ่มลูกศร) =====
    void HandleKeyboardInput()
    {
        if (keyboard == null) return;

        float h = 0f;
        float v = 0f;

        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)    v += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)  v -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) h += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)  h -= 1f;

        if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
        {
            Vector3 movement = new Vector3(h, v, 0f) * moveSpeed * Time.deltaTime;
            transform.Translate(movement, Space.World);
        }
    }

    // ===== ลากด้วยเมาส์ (Raycast) =====
    void HandleMouseDrag()
    {
        if (mouse == null || mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        Vector2 mousePos = mouse.position.ReadValue();

        // กดเมาส์ซ้าย
        if (mouse.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(new Vector3(mousePos.x, mousePos.y, 0f));
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit))
            {
                if (hit.transform == transform)
                {
                    isDragging = true;
                    zDistanceToCamera = mainCamera.WorldToScreenPoint(transform.position).z;
                    Vector3 worldPos = mainCamera.ScreenToWorldPoint(
                        new Vector3(mousePos.x, mousePos.y, zDistanceToCamera)
                    );
                    offset = transform.position - worldPos;
                }
            }
        }

        // ลากอยู่
        if (mouse.leftButton.isPressed && isDragging)
        {
            Vector3 screenPos = new Vector3(mousePos.x, mousePos.y, zDistanceToCamera);
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(screenPos);
            transform.position = worldPos + offset;
        }

        // ปล่อยเมาส์
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            isDragging = false;
        }
    }

    // ===== รับคำสั่งจากหน้าเว็บ React =====
    public void MoveDirection(string direction)
    {
        float step = 0.5f;
        switch (direction.ToLower())
        {
            case "up":    transform.Translate(Vector3.up * step, Space.World); break;
            case "down":  transform.Translate(Vector3.down * step, Space.World); break;
            case "left":  transform.Translate(Vector3.left * step, Space.World); break;
            case "right": transform.Translate(Vector3.right * step, Space.World); break;
            case "reset": transform.position = initialPosition; break;
        }
    }
}
