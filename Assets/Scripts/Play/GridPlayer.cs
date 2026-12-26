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
        /// <summary>오브젝트 타이머 (가시·포탑). 플레이어 움직임과 상관없이 실제 시간(초)으로 돈다.</summary>
        public ObjectTimers timers = new ObjectTimers();
        /// <summary>플레이 시작부터 흐른 시간 (초). 오브젝트 상태는 이것만 보고 정해진다.</summary>
        public float WorldTime { get; private set; }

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
        /// <summary>막혔을 때 이유 (출구 잠김, 철창, 일방통행).</summary>
        public event Action<string> BlockedReason;

        /// <summary>오브젝트가 있는 맵이면 AI와 같은 진짜 규칙(TrueRules)으로 움직인다.</summary>
        public Core.GridMap Rules { get; private set; }
        public Core.GameState State { get; private set; }
        public bool Dead { get; private set; }
        float deadTimer;
        bool lastSpikeUp;
        int lastLaserTurns = -1;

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
            WorldTime = 0f;
            lastLaserTurns = -1;
            Rules = null;
            if (m.Objects.Count > 0)
            {
                try { Rules = StageMapCheck.ToGridMap(m); }
                catch (ArgumentException e) { Debug.LogWarning("[Play] 규칙 맵 변환 실패, 벽만 보고 움직입니다: " + e.Message); }
            }
            if (Rules != null) State = Core.GameState.Initial(Rules);
            StateChanged?.Invoke(State);
            NotifyObjects(true);
            transform.position = toWorld(Cell) + StandOffset;
            BuildVisual();
            UpdateFacingMark();
            CellChanged?.Invoke(Cell);
        }

        void Update()
        {
            if (map == null) return;

            // 세상 시계: 플레이어가 뭘 하든 계속 흐른다
            if (Rules != null)
            {
                WorldTime += Time.deltaTime;
                NotifyObjects(false);
                if (!Dead && !ReachedGoal && InDanger(Cell)) Die();
            }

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

        // ───────────── 오브젝트 타이머 (오브젝트가 있는 맵) ─────────────
        // 플레이어는 자기 속도(moveTime)로 자유롭게 움직이고, 가시·포탑은 실제 시간으로 돈다.
        // 칸에 들어가는 순간과 서 있는 동안 계속: 올라온 가시·빛줄기에 닿으면 죽는다.

        /// <summary>오브젝트 상태(가시 올라옴, 포탑 회전 수)가 바뀌었으면 알린다. 그림은 이 이벤트로 갱신.</summary>
        public event Action<float> TimeChanged;

        void NotifyObjects(bool force)
        {
            if (Rules == null) return;
            bool up = timers.SpikeUp(WorldTime);
            int turns = timers.LaserTurns(WorldTime);  // (대표값: 바뀐 것만 알리는 용도)
            if (force || up != lastSpikeUp || turns != lastLaserTurns)
            {
                lastSpikeUp = up;
                lastLaserTurns = turns;
            }
            TimeChanged?.Invoke(WorldTime); // 회전 예고 깜빡임 등은 매 프레임 필요
        }

        /// <summary>지금 시각에 c 칸이 위험한지: 올라온 가시(줄마다 박자 다름), 포탑 빛줄기(포탑마다 박자 다름).</summary>
        bool InDanger(Vector2Int c)
        {
            if (Rules == null) return false;
            var o = map.ObjectAt(c);
            if (o.HasValue && o.Value.Kind == MapObjectKind.Spike && timers.SpikeUp(WorldTime, o.Value.Param)) return true;
            return timers.InBeam(map, c, WorldTime);
        }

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
                // 막힘(벽·철창·일방통행·잠긴 출구)과 레버·조각은 엔진 규칙 그대로. 위험은 타이머로 따로 본다.
                outcome = Core.TrueRules.Step(Rules, State, ToCore(d), out var next);
                if (outcome == Core.Outcome.Blocked)
                {
                    BlockedReason?.Invoke(WhyBlocked(Cell + d.Offset()));
                    return false;
                }
                State = next;
                outcome = Core.Outcome.Moved;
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
            if (Rules != null && InDanger(Cell)) { Die(); return true; }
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
