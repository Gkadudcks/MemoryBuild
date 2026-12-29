using System;
using UnityEngine;
using UnityEngine.InputSystem;
using MemoryLabyrinth.Map;
using TeachAI.Bridge;
using Core = TeachAI.Core;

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
        /// <summary>게임 규칙 상태가 바뀜 (턴, 레버, 조각). 오브젝트 그림 갱신용.</summary>
        public event Action<Core.GameState> StateChanged;
        /// <summary>가시·레이저에 맞음. 잠시 뒤 시작 칸에서 다시 시작한다.</summary>
        public event Action Died;
        /// <summary>죽은 뒤 시작 지점에서 다시 시작함.</summary>
        public event Action Respawned;
        /// <summary>막혔을 때 이유 (출구 잠김, 철창, 일방통행).</summary>
        public event Action<string> BlockedReason;

        /// <summary>오브젝트가 있는 맵이면 AI와 같은 진짜 규칙(TrueRules)으로 움직인다.</summary>
        public Core.GridMap Rules { get; private set; }
        public Core.GameState State { get; private set; }
        [Tooltip("막힌 쪽(벽·철창·일방통행 반대)으로 움직이면 제자리에서 1턴이 지나가게.\n" +
                 "기본은 꺼짐: 제자리 움직임(대기)은 없다. 가시·포탑은 3턴(홀수) 주기라 왔다 갔다 걸어서 타이밍을 맞출 수 있다 (AI 엔진 규칙과 같음)")]
        public bool bumpPassesTurn = false;
        public bool Dead { get; private set; }
        float deadTimer;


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
            Dead = false;
            Rules = null;
            if (m.Objects.Count > 0)
            {
                try { Rules = StageMapCheck.ToGridMap(m); }
                catch (ArgumentException e) { Debug.LogWarning("[Play] 규칙 맵 변환 실패, 벽만 보고 움직입니다: " + e.Message); }
            }
            if (Rules != null) State = Core.GameState.Initial(Rules);
            StateChanged?.Invoke(State);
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
            if (Dead)
            {
                deadTimer -= Time.deltaTime;
                if (deadTimer <= 0) Respawn();
                return;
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

        // ───────────── 오브젝트 턴 (오브젝트가 있는 맵) ─────────────
        // 한 칸 움직일 때마다 1턴. 막힘·죽음·레버·조각은 모두 AI 엔진 규칙(TrueRules) 그대로. 대기 없음.

        void Die()
        {
            Dead = true;
            deadTimer = 0.9f;
            Died?.Invoke();
        }

        /// <summary>d 방향으로 한 칸 이동을 시도한다. 벽이면 방향만 바꾼다.</summary>
        public bool TryMove(Dir d)
        {
            if (moving || map == null) return false;
            Facing = d;
            UpdateFacingMark();
            Core.Outcome outcome = Core.Outcome.Moved;
            if (Rules != null)
            {
                // 막힘(벽·철창·일방통행·잠긴 출구), 죽음(올라온 가시·빛줄기), 레버·조각 모두 엔진 규칙 그대로
                outcome = Core.TrueRules.Step(Rules, State, ToCore(d), out var next);
                if (outcome == Core.Outcome.Blocked)
                {
                    BlockedReason?.Invoke(WhyBlocked(Cell + d.Offset()));
                    if (!bumpPassesTurn) return false;
                    // 막힌 쪽으로 움직이면 제자리에서 1턴 (원래 기획: "벽으로 이동하면 제자리에서 턴만 소모").
                    // 가시 앞에서 벽 쪽을 눌러 타이밍을 맞출 수 있다. 서 있는 칸에 가시가 올라오거나 빛줄기가 닿으면 죽음.
                    int t = (State.T + 1) % Core.GameState.Cycle;
                    State = new Core.GameState(State.Pos, t, State.Fragments, State.Levers);
                    Steps++;
                    StateChanged?.Invoke(State);
                    // 키를 누르고 있어도 한 칸 걷는 시간마다 한 턴씩만 지나가게
                    moving = true; moveT = 0f; moveFrom = moveTo = transform.position;
                    var tile = Rules[State.Pos];
                    if ((tile.Type == Core.CellType.Spike && Core.Motion.SpikeUp(t)) || Rules.IsLit(State.Pos, t)) Die();
                    return true;
                }
                State = next;
            }
            else if (!map.CanMove(Cell, d)) return false;

            Cell += d.Offset();
            Steps++;
            moveFrom = transform.position;
            moveTo = toWorld(Cell) + StandOffset;
            moveT = 0;
            moving = true;
            CellChanged?.Invoke(Cell);
            if (Rules != null) StateChanged?.Invoke(State);
            if (outcome == Core.Outcome.Died) { Die(); return true; }
            if (Cell == map.Goal && !ReachedGoal)
            {
                ReachedGoal = true;
                GoalReached?.Invoke();
            }
            return true;
        }

        void Respawn()
        {
            Dead = false;
            Cell = map.Start;
            moving = false;
            transform.position = toWorld(Cell) + StandOffset;
            if (Rules != null) State = Core.GameState.Initial(Rules);
            CellChanged?.Invoke(Cell);
            StateChanged?.Invoke(State);
            Respawned?.Invoke();
        }

        string WhyBlocked(Vector2Int c)
        {
            if (!map.InBounds(c) || !map.CanMove(Cell, Facing)) return "";
            if (c == map.Goal) return "출구가 잠겨 있다 — 기억의 조각을 모두 모아야 한다";
            var o = map.ObjectAt(c);
            if (o.HasValue && o.Value.Kind == MapObjectKind.Door) return "철창이 닫혀 있다 — 레버를 밟아 열자";
            if (o.HasValue && o.Value.Kind == MapObjectKind.OneWay) return "이쪽으로는 지나갈 수 없다 (일방통행)";
            if (o.HasValue && o.Value.Kind == MapObjectKind.Laser) return "포탑에 막혔다";
            return "";
        }

        static Core.Dir ToCore(Dir d)
        {
            switch (d)
            {
                case Dir.North: return Core.Dir.Up;
                case Dir.East: return Core.Dir.Right;
                case Dir.South: return Core.Dir.Down;
                default: return Core.Dir.Left;
            }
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
