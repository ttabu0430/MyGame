using UnityEngine;

// 분수대 주위를 뛰어다니는 마을 아이.
// 주인공이 길을 막으면 바깥쪽으로 돌아서 피해 가고, 계속 분수대를 돈다.
// 대화 중일 때만 멈춰서 주인공을 바라본다.
public class VillageKid : MonoBehaviour
{
    public Vector3 center;          // 돌아다니는 중심 (분수대)
    public float radius = 3.4f;
    public float speed = 0.9f;      // 초당 회전 각도(라디안)
    public float phase;             // 시작 위치
    public float stopDistance = 2.2f;
    public float avoidDistance = 1.5f;  // 주인공과 이만큼 가까우면 피한다

    float angle;
    float baseY;
    float detour;                   // 피할 때 바깥쪽으로 벌리는 거리

    void Start()
    {
        angle = phase;
        baseY = transform.position.y;
    }

    void Update()
    {
        var player = PlayerStats.Instance ? PlayerStats.Instance.transform : null;
        var sd = StoryDirector.Instance;

        // 대화 중이면 (가까운 아이만) 멈춰서 주인공을 바라본다
        if (player && sd && sd.InDialogue)
        {
            var toPlayer = player.position - transform.position;
            toPlayer.y = 0;
            if (toPlayer.magnitude < stopDistance)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), Time.deltaTime * 8f);
                var p0 = transform.position; p0.y = baseY; transform.position = p0;
                return;
            }
        }

        // 빨랐다 느렸다 하며 술래잡기하듯 돈다
        angle += speed * (0.75f + 0.35f * Mathf.Sin(Time.time * 1.3f + phase)) * Time.deltaTime;
        float r = radius + 0.4f * Mathf.Sin(Time.time * 0.8f + phase * 2f);

        // 주인공이 지금 자리나 조금 앞 경로에 서 있으면, 주인공보다 바깥쪽으로 돌아간다
        float want = 0f;
        if (player)
        {
            var pp = player.position - center; pp.y = 0;
            float pr = pp.magnitude;
            for (int i = 0; i <= 3; i++)
            {
                float a = angle + Mathf.Sign(speed) * i * 0.25f;
                var pathPoint = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                if (Vector3.Distance(pathPoint, pp) < avoidDistance)
                {
                    want = Mathf.Clamp(pr - r + avoidDistance, 0.8f, 3.5f);
                    break;
                }
            }
        }
        detour = Mathf.MoveTowards(detour, want, (want > detour ? 4f : 1.5f) * Time.deltaTime);

        var pos = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (r + detour);
        pos.y = baseY + Mathf.Abs(Mathf.Sin(Time.time * 9f + phase)) * 0.18f;
        var dir = pos - transform.position; dir.y = 0;
        transform.position = pos;
        if (dir.sqrMagnitude > 0.00001f) transform.rotation = Quaternion.LookRotation(dir);
    }
}
