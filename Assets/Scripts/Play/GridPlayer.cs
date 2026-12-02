using System;
using UnityEngine;
using UnityEngine.InputSystem;
using MemoryLabyrinth.Map;

namespace MemoryLabyrinth.Play
{
    /// <summary>
    /// 임시 플레이어 캐릭터. 칸 단위로 움직인다 (WASD·방향키, 누르고 있으면 계속 이동).
    /// 그림은 코드로 만든 원 + 바라보는 방향 표시. 나중에 진짜 스프라이트로 바꾼다.
    /// </summary>
    public class GridPlayer : MonoBehaviour
    {
        [Tooltip("한 칸 이동에 걸리는 시간 (초)")]
        public float moveTime = 0.14f;
        public Color bodyColor = new Color(0.95f, 0.82f, 0.35f);
        public Color outlineColor = new Color(0.15f, 0.1f, 0.05f);
        public int sortingOrder = 20;

        public Vector2Int Cell { get; private set; }
        public Dir Facing { get; private set; } = Dir.South;
        public int Steps { get; private set; }
        public bool ReachedGoal { get; private set; }

        /// <summary>새 칸에 도착했을 때 (처음 놓일 때 포함).</summary>
        public event Action<Vector2Int> CellChanged;
        public event Action GoalReached;

        MapData map;
        Func<Vector2Int, Vector3> toWorld;
        bool moving;
        Vector3 moveFrom, moveTo;
        float moveT;
        Transform facingMark;

        static readonly Vector3 StandOffset = new Vector3(0, -0.15f, 0);

        public void Init(MapData m, Func<Vector2Int, Vector3> cellToWorld)
        {
            map = m;
            toWorld = cellToWorld;
            Cell = m.Start;
            Steps = 0;
            ReachedGoal = false;
            moving = false;
            transform.position = toWorld(Cell) + StandOffset;
            BuildVisual();
            UpdateFacingMark();
            CellChanged?.Invoke(Cell);
        }

        void Update()
        {
            if (map == null) return;

            if (moving)
            {
                moveT += Time.deltaTime / Mathf.Max(0.01f, moveTime);
                transform.position = Vector3.Lerp(moveFrom, moveTo, Mathf.SmoothStep(0, 1, moveT));
                if (moveT < 1f) return;
                transform.position = moveTo;
                moving = false;
            }

            var kb = Keyboard.current;
            if (kb == null || ReachedGoal) return;
            Dir? want = null;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) want = Dir.North;
            else if (kb.sKey.isPressed || kb.downArrowKey.isPressed) want = Dir.South;
            else if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) want = Dir.West;
            else if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) want = Dir.East;
            if (want.HasValue) TryMove(want.Value);
        }

        /// <summary>d 방향으로 한 칸 이동을 시도한다. 벽이면 방향만 바꾼다.</summary>
        public bool TryMove(Dir d)
        {
            if (moving || map == null) return false;
            Facing = d;
            UpdateFacingMark();
            if (!map.CanMove(Cell, d)) return false;

            Cell += d.Offset();
            Steps++;
            moveFrom = transform.position;
            moveTo = toWorld(Cell) + StandOffset;
            moveT = 0;
            moving = true;
            CellChanged?.Invoke(Cell);
            if (Cell == map.Goal && !ReachedGoal)
            {
                ReachedGoal = true;
                GoalReached?.Invoke();
            }
            return true;
        }

        // ───────────── 임시 그림 ─────────────

        void BuildVisual()
        {
            foreach (Transform child in transform) Destroy(child.gameObject);

            var body = new GameObject("Body").AddComponent<SpriteRenderer>();
            body.transform.SetParent(transform, false);
            body.sprite = CircleSprite(20, bodyColor, outlineColor);
            body.sortingOrder = sortingOrder;

            var mark = new GameObject("Facing").AddComponent<SpriteRenderer>();
            mark.transform.SetParent(transform, false);
            mark.sprite = CircleSprite(6, outlineColor, outlineColor);
            mark.sortingOrder = sortingOrder + 1;
            facingMark = mark.transform;
        }

        void UpdateFacingMark()
        {
            if (facingMark == null) return;
            var o = Facing.Offset();
            facingMark.localPosition = new Vector3(o.x * 0.38f, o.y * 0.38f, 0);
        }

        /// <summary>지름 size 픽셀 원 스프라이트 (16px = 1유닛, 테두리 1px).</summary>
        static Sprite CircleSprite(int size, Color fill, Color outline)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            float r = size * 0.5f;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = dist > r ? Color.clear : dist > r - 1.2f ? outline : fill;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }
    }
}
