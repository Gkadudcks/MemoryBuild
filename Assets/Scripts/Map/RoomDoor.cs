using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 방 출입구 문 하나 (그림 + 여닫는 움직임).
    /// 플레이어가 출입구 칸이나 바로 바깥 칸에 들어오면 열리고, 벗어나면 잠깐 뒤 닫힌다.
    /// 문짝은 경첩 위치를 기준으로 납작해지며 열린다 (북·남: 양옆으로 접힘, 동·서: 위로 들림).
    /// </summary>
    public class RoomDoor : MonoBehaviour
    {
        [Tooltip("여닫는 데 걸리는 시간 (초)")]
        public float openTime = 0.2f;
        [Tooltip("플레이어가 벗어난 뒤 닫히기까지 기다리는 시간 (초)")]
        public float closeDelay = 0.35f;

        public Vector2Int Cell;     // 방 안 출입구 칸
        public Vector2Int Outside;  // 출입구 바로 바깥 칸
        public Dir Dir;

        public bool WantOpen { get; private set; }

        struct Leaf { public Transform Hinge; public Vector3 OpenScale; }
        readonly List<Leaf> leaves = new List<Leaf>();
        float t;          // 0 = 닫힘, 1 = 열림
        float closeTimer; // > 0 이면 닫히기 기다리는 중

        /// <summary>문짝 하나 추가. hinge의 localScale이 1 → openScale로 바뀌며 열린다.</summary>
        public void AddLeaf(Transform hinge, Vector3 openScale)
        {
            leaves.Add(new Leaf { Hinge = hinge, OpenScale = openScale });
        }

        /// <summary>플레이어가 c 칸에 들어왔을 때 호출.</summary>
        public void OnPlayerCell(Vector2Int c)
        {
            bool near = c == Cell || c == Outside;
            if (near) { WantOpen = true; closeTimer = 0; }
            else if (WantOpen && closeTimer <= 0) closeTimer = closeDelay;
        }

        /// <summary>바로 닫힌 상태로 되돌린다.</summary>
        public void ResetClosed()
        {
            WantOpen = false;
            closeTimer = 0;
            t = 0;
            Apply();
        }

        void Update()
        {
            if (closeTimer > 0)
            {
                closeTimer -= Time.deltaTime;
                if (closeTimer <= 0) WantOpen = false;
            }
            float goal = WantOpen ? 1f : 0f;
            if (Mathf.Approximately(t, goal)) return;
            t = Mathf.MoveTowards(t, goal, Time.deltaTime / Mathf.Max(0.01f, openTime));
            Apply();
        }

        void Apply()
        {
            float e = t * t * (3f - 2f * t); // smoothstep
            foreach (var leaf in leaves)
                if (leaf.Hinge != null) leaf.Hinge.localScale = Vector3.Lerp(Vector3.one, leaf.OpenScale, e);
        }
    }
}
