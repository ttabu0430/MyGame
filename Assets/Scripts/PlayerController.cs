using UnityEngine;
using UnityEngine.InputSystem;

// 탑뷰 WASD 이동. 카메라가 고정 각도라 월드 축 = 화면 축.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float runMultiplier = 1.7f;   // Shift 달리기 배율
    public float turnSpeed = 720f;
    public float gravity = -20f;
    public float dashSpeed = 22f;        // Space 대시
    public float dashTime = 0.15f;
    public float dashCooldown = 0.6f;
    public bool canMove = true;

    CharacterController cc;
    float vy;
    float dashLeft, dashCd;

    void Awake() => cc = GetComponent<CharacterController>();

    void Update()
    {
        Vector2 input = Vector2.zero;
        var kb = Keyboard.current;
        if (canMove && kb != null)
        {
            if (kb.wKey.isPressed) input.y += 1;
            if (kb.sKey.isPressed) input.y -= 1;
            if (kb.dKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed) input.x -= 1;
        }

        var move = new Vector3(input.x, 0, input.y);
        if (move.sqrMagnitude > 1f) move.Normalize();
        if (move.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(move), turnSpeed * Time.deltaTime);

        // Shift: 달리기
        float speed = moveSpeed * (canMove && kb != null && kb.shiftKey.isPressed ? runMultiplier : 1f);
        // Space: 입력 방향(없으면 바라보는 방향)으로 대시
        dashCd -= Time.deltaTime;
        if (canMove && kb != null && kb.spaceKey.wasPressedThisFrame && dashCd <= 0f)
        {
            if (move.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(move);
            dashLeft = dashTime;
            dashCd = dashCooldown;
        }
        if (dashLeft > 0f)
        {
            dashLeft -= Time.deltaTime;
            move = transform.forward;
            speed = dashSpeed;
        }

        vy = cc.isGrounded ? -1f : vy + gravity * Time.deltaTime;
        cc.Move((move * speed + Vector3.up * vy) * Time.deltaTime);
    }
}
