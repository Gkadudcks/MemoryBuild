using System.Collections.Generic;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 게임 오브젝트(가시·포탑·일방통행·레버·철창·조각)와 흔적을 그리고, 턴 상태에 맞춰 모습을 바꾼다.
    /// 그림: 가시·발판은 Dark Dungeon 바닥 타일셋, 철창은 장식 타일셋, 나머지(포탑·화살표·조각·발자국)는 임시로 코드로 만든 그림.
    /// 상태 규칙은 AI 쪽과 같다: 가시는 t % 3 == 2 일 때만 내려감, 포탑은 3턴마다 시계 방향 90°, 레버는 밟을 때마다 켜짐/꺼짐.
    /// </summary>
    public class MapObjectView : MonoBehaviour
    {
        [Tooltip("바닥 타일셋 (가시·발판 그림). 비우면 타일 렌더러의 바닥 스프라이트 텍스처를 쓴다")]
        public Texture2D floorTexture;
        [Tooltip("장식 타일셋 (철창 그림). 비우면 타일 렌더러의 소품 스프라이트 텍스처를 쓴다")]
        public Texture2D decorationTexture;
        public Color beamColor = new Color(1f, 0.25f, 0.2f, 0.6f);
        [Tooltip("포탑 사거리(지금은 안 쏘는 방향) 표시 색")]
        public Color rangeColor = new Color(1f, 0.35f, 0.3f, 0.12f);
        [Tooltip("다음 턴에 돌아갈 방향 경고 색 (깜빡임)")]
        public Color warnColor = new Color(1f, 0.75f, 0.2f, 0.45f);

        class SpikeView
        {
            public int Group; public Vector2Int Cell; public List<SpriteRenderer> Parts = new List<SpriteRenderer>();
            /// <summary>밟을 수 있을 때까지 남은 걸음 표시 점 2개</summary>
            public SpriteRenderer[] Pips = new SpriteRenderer[2];
        }
        class LaserView
        {
            public Vector2Int Cell; public int Dir; public int Index; public Transform Eye;
            /// <summary>방향별 사거리 칸 (북·동·남·서)</summary>
            public List<SpriteRenderer>[] Range = new List<SpriteRenderer>[4];
            /// <summary>회전까지 남은 턴 표시 점 3개</summary>
            public SpriteRenderer[] Pips = new SpriteRenderer[3];
        }
        class PairView { public int Pair; public SpriteRenderer Sr; public Vector3 Closed; public List<SpriteRenderer> Parts; }

        readonly List<SpikeView> spikes = new List<SpikeView>();
        readonly List<LaserView> lasers = new List<LaserView>();
        readonly List<PairView> levers = new List<PairView>();
        readonly List<PairView> doors = new List<PairView>();
        readonly List<(Vector2Int cell, GameObject go)> fragments = new List<(Vector2Int, GameObject)>();
        Transform root;
        MapData map;
        Vector3 origin;
        Sprite spikeDown, spikeUp, plateOff, plateOn, gate, gateSide, gateClosed, gateBars, glow, arrow, diamond, footprints, square, orb;

        /// <summary>맵의 오브젝트를 새로 그린다. origin = 칸 (0,0)의 왼쪽 아래 월드 좌표 (칸 하나 = 2유닛).</summary>
        [Tooltip("벽 타일셋 (출입구용 닫힌 철창 그림). 비우면 타일 렌더러의 벽 스프라이트 텍스처를 쓴다")]
        public Texture2D wallTexture;

        public void Build(MapData m, Vector3 worldOrigin, Texture2D floorTex, Texture2D decoTex, Texture2D wallTex = null)
        {
            if (wallTexture == null) wallTexture = wallTex;
            Clear();
            map = m;
            origin = worldOrigin;
            if (floorTexture == null) floorTexture = floorTex;
            if (decorationTexture == null) decorationTexture = decoTex;
            MakeSprites();
            root = new GameObject("Map Objects").transform;
            root.SetParent(transform, false);

            foreach (var t in m.Trail)
                Add("Trail", footprints, Center(t), 1).transform.localRotation = Quaternion.Euler(0, 0, (t.x * 7 + t.y * 13) % 30 - 15);

            foreach (var o in m.Objects)
            {
                var c = o.Cell;
                switch (o.Kind)
                {
                    case MapObjectKind.Spike:
                        var sv = new SpikeView { Group = o.Param, Cell = c }; // Param = 가시 줄 번호 (지금은 모든 가시가 같은 턴에 움직임)
                        for (int i = 0; i < 2; i++)
                            for (int j = 0; j < 2; j++)
                                sv.Parts.Add(Add("Spike", spikeDown, Corner(c) + new Vector3(i + 0.5f, j + 0.5f, 0), 1).GetComponent<SpriteRenderer>());
                        for (int i = 0; i < 2; i++)
                        {
                            var pip = Add("Spike Timer", square, Center(c) + new Vector3(-0.3f + i * 0.6f, 0.75f, 0), 6);
                            pip.transform.localScale = new Vector3(0.28f, 0.28f, 1);
                            sv.Pips[i] = pip.GetComponent<SpriteRenderer>();
                        }
                        spikes.Add(sv);
                        break;
                    case MapObjectKind.Laser:
                        var lv = new LaserView { Cell = c, Dir = o.Param, Index = lasers.Count };
                        Add("Turret", orb, Center(c) + new Vector3(0, 0.2f, 0), 3);
                        lv.Eye = Add("Turret Eye", square, Center(c) + new Vector3(0, 0.2f, 0), 4).transform;
                        lv.Eye.localScale = new Vector3(0.35f, 0.35f, 1);
                        lv.Eye.GetComponent<SpriteRenderer>().color = new Color(1f, 0.3f, 0.3f);
                        BuildRange(lv);
                        lasers.Add(lv);
                        break;
                    case MapObjectKind.OneWay:
                        var a = Add("One Way", arrow, Center(c), 1);
                        a.transform.localRotation = Quaternion.Euler(0, 0, -90 * o.Param); // 그림은 위(북)쪽 화살표
                        break;
                    case MapObjectKind.Lever:
                        var lp = Add("Lever Plate", plateOff, Center(c), 1);
                        lp.transform.localScale = new Vector3(1.5f, 1.5f, 1);
                        levers.Add(new PairView { Pair = o.Param, Sr = lp.GetComponent<SpriteRenderer>() });
                        break;
                    case MapObjectKind.Door:
                        {
                            // 철창은 방 출입구 자리(복도 첫 칸)에 있다 → 그 출입구의 문 그림 자리에 그린다 (타일 렌더러는 그 문을 안 그림)
                            var dir = GateDir(c);
                            bool side = dir == Dir.East || dir == Dir.West;
                            var pos = side
                                ? Corner(c) + new Vector3(dir == Dir.East ? 0.4f : 1.6f, 0f, 0)
                                : Corner(c) + new Vector3(1f, 0f, 0);
                            if (!side && gateClosed != null)
                            {
                                // 위·아래 출입구: 벽 타일셋의 닫힌 철창 (문틀 안을 꽉 채움). 출입구 한 칸 = 타일 2×2.
                                // 아랫줄 = 바닥 받침까지 있는 철창 타일, 윗줄 = 창살만 있는 띠를 3번 쌓음. 열리면 전부 숨김.
                                var parts = new List<SpriteRenderer>();
                                var c0 = Corner(c);
                                for (int i = 0; i < 2; i++)
                                {
                                    parts.Add(Add("Gate", gateClosed, c0 + new Vector3(i + 0.5f, 0.5f, 0), 6).GetComponent<SpriteRenderer>());
                                    for (int k = 0; k < 3; k++)
                                        parts.Add(Add("Gate", gateBars, c0 + new Vector3(i + 0.5f, 1f + 0.15625f + k * 0.3125f, 0), 6).GetComponent<SpriteRenderer>());
                                }
                                doors.Add(new PairView { Pair = o.Param, Parts = parts });
                            }
                            else
                            {
                                var g = Add("Gate", side ? gateSide : (gate ?? square), pos, 6);
                                doors.Add(new PairView { Pair = o.Param, Sr = g.GetComponent<SpriteRenderer>(), Closed = pos });
                            }
                        }
                        break;
                    case MapObjectKind.Fragment:
                        // 바닥에 은은한 빛 (조각이 놓인 자리를 돋보이게)
                        var glowGo = Add("Fragment Glow", glow, Center(c) + new Vector3(0, -0.1f, 0), 1);
                        glowGo.transform.localScale = new Vector3(2.2f, 1.4f, 1);
                        var f = Add("Memory Fragment", diamond, Center(c) + new Vector3(0, 0.3f, 0), 4);
                        f.AddComponent<FragmentBob>();
                        f.transform.SetParent(glowGo.transform, true); // 주우면 빛도 같이 사라지게
                        fragments.Add((c, glowGo));
                        break;
                }
            }
            ApplyState(0, 0);
            ApplyTurn(0);
        }

        public void Clear()
        {
            if (root != null) Destroy(root.gameObject);
            root = null;
            spikes.Clear(); lasers.Clear(); levers.Clear(); doors.Clear(); fragments.Clear();
        }

        /// <summary>레버·철창·조각 상태 (플레이어가 움직일 때 바뀜). 조각 번호 = MapData.Objects 순서 = AI GridMap.Fragments 순서.</summary>
        public void ApplyState(int leverBits, int fragmentBits)
        {
            foreach (var l in levers) l.Sr.sprite = (leverBits & (1 << l.Pair)) != 0 ? plateOn : plateOff;
            foreach (var d in doors)
            {
                bool open = (leverBits & (1 << d.Pair)) != 0;
                // 열리면 창살이 위로 올라가며 흐려짐
                if (d.Parts != null)
                {
                    foreach (var sr in d.Parts) sr.enabled = !open; // 열리면 출입구가 비어 보임
                    continue;
                }
                d.Sr.transform.position = d.Closed + (open ? new Vector3(0, 1.3f, 0) : Vector3.zero);
                d.Sr.color = open ? new Color(1, 1, 1, 0.25f) : Color.white;
            }
            for (int i = 0; i < fragments.Count; i++)
                fragments[i].go.SetActive((fragmentBits & (1 << i)) == 0);
        }

        int curTurn;
        Vector2Int? curStanding;
        [Tooltip("가시 타이머: 지금 밟아도 되는 색")]
        public Color spikeSafeColor = new Color(0.4f, 1f, 0.45f);
        [Tooltip("가시 타이머: 밟을 수 있을 때까지 남은 걸음 색")]
        public Color spikeWaitColor = new Color(1f, 0.6f, 0.2f);

        /// <summary>
        /// 턴 t 에 맞춰 가시·포탑 그림을 바꾼다 (AI 엔진 규칙과 같음: ObjectTurns).
        /// 플레이어가 한 칸 움직일 때마다 1턴. 대기 없음.
        /// </summary>
        /// <param name="standing">플레이어가 서 있는 칸. 그 칸의 가시는 내려간 채로 보여준다
        /// (내려갔을 때 밟고 들어와 서 있는 중이니까. 다음 걸음에 비켜야 함)</param>
        public void ApplyTurn(int t, Vector2Int? standing = null)
        {
            curTurn = t;
            curStanding = standing;
            bool up = ObjectTurns.SpikeUp(t);
            int wait = ObjectTurns.StepsUntilSpikeSafe(t);
            foreach (var sv in spikes)
            {
                bool onIt = standing.HasValue && standing.Value == sv.Cell;
                bool show = up && !onIt;
                foreach (var sr in sv.Parts) { sr.sprite = show ? spikeUp : spikeDown; sr.color = Color.white; }
                for (int i = 0; i < 2; i++)
                {
                    var pip = sv.Pips[i];
                    pip.enabled = !onIt;
                    // 초록 2개 = 지금 밟아도 됨, 주황 = 밟을 수 있을 때까지 남은 걸음 수
                    pip.color = wait == 0 ? spikeSafeColor : i < wait ? spikeWaitColor : new Color(0.25f, 0.2f, 0.2f, 0.8f);
                }
            }

            int left = ObjectTurns.TurnsUntilRotate(t); // 회전까지 남은 걸음 (점 3개)
            foreach (var lv in lasers)
            {
                int dir = (lv.Dir + ObjectTurns.LaserTurns(t)) % 4;
                var off = ((Dir)dir).Offset();
                lv.Eye.position = Center(lv.Cell) + new Vector3(off.x * 0.45f, 0.2f + off.y * 0.45f, 0);
                for (int i = 0; i < 3; i++)
                    lv.Pips[i].color = i < left ? new Color(1f, 0.85f, 0.3f) : new Color(0.25f, 0.2f, 0.2f, 0.8f);
            }
            RefreshBeams();
        }

        void Update()
        {
            // 다음 걸음에 포탑이 돌면 그 방향을 깜빡여 경고
            if (lasers.Count > 0 && ObjectTurns.TurnsUntilRotate(curTurn) == 1) RefreshBeams();

            // 다음 걸음 뒤에 가시가 내려가면(1걸음 남음) 가시를 깜빡여 예고
            if (spikes.Count > 0 && ObjectTurns.StepsUntilSpikeSafe(curTurn) == 1)
            {
                float a = 0.6f + 0.4f * Mathf.Sin(Time.time * 10f);
                foreach (var sv in spikes)
                {
                    if (curStanding.HasValue && curStanding.Value == sv.Cell) continue;
                    foreach (var sr in sv.Parts) sr.color = new Color(1f, 1f, 1f, a);
                }
            }
        }

        /// <summary>
        /// 포탑 사거리 그리기: 지금 쏘는 방향 = 진한 빨강, 나머지 세 방향 = 옅은 빨강(사거리),
        /// 다음 걸음에 돌아갈 방향 = 노랑 깜빡임 (그 칸으로 들어가면 죽는다).
        /// </summary>
        void RefreshBeams()
        {
            float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 10f);
            foreach (var lv in lasers)
            {
                int now = (lv.Dir + ObjectTurns.LaserTurns(curTurn)) % 4;
                int next = (now + 1) % 4;
                bool soon = ObjectTurns.TurnsUntilRotate(curTurn) == 1; // 다음 걸음에 돌아감 → 다음 방향 경고
                for (int d = 0; d < 4; d++)
                {
                    Color c; Vector2 thick;
                    if (d == now) { c = beamColor; thick = new Vector2(2f, 0.4f); }
                    else if (d == next && soon) { c = warnColor; c.a *= blink; thick = new Vector2(2f, 0.3f); }
                    else { c = rangeColor; thick = new Vector2(2f, 2f); }
                    foreach (var sr in lv.Range[d])
                    {
                        sr.color = c;
                        sr.transform.localScale = d % 2 == 1 ? new Vector3(thick.x, thick.y, 1) : new Vector3(thick.y, thick.x, 1);
                    }
                }
            }
        }

        void BuildRange(LaserView lv)
        {
            for (int d = 0; d < 4; d++)
            {
                lv.Range[d] = new List<SpriteRenderer>();
                var off = ((Dir)d).Offset();
                var p = lv.Cell + off;
                while (map.InBounds(p) && map.IsFloor(p) && !IsLaserCell(p))
                {
                    var sr = Add("Turret Range", square, Center(p), 5).GetComponent<SpriteRenderer>();
                    lv.Range[d].Add(sr);
                    p += off;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                var pip = Add("Turret Timer", square, Center(lv.Cell) + new Vector3(-0.5f + i * 0.5f, 1.25f, 0), 6);
                pip.transform.localScale = new Vector3(0.3f, 0.3f, 1);
                lv.Pips[i] = pip.GetComponent<SpriteRenderer>();
            }
        }

        /// <summary>오브젝트 목록에서 포탑 칸인지 (빛줄기는 다른 포탑 몸체에서 멈춘다).</summary>
        /// <summary>철창 칸(복도 첫 칸)이 어느 방의 어느 쪽 출입구 바깥인지.</summary>
        Dir GateDir(Vector2Int c)
        {
            foreach (var r in map.Rooms)
                foreach (var d in r.Doors)
                    if (d.Outside == c) return d.Dir;
            return Dir.North;
        }

        bool IsLaserCell(Vector2Int c)
        {
            foreach (var o in map.Objects) if (o.Kind == MapObjectKind.Laser && o.Cell == c) return true;
            return false;
        }

        Vector3 Corner(Vector2Int c) => origin + new Vector3(c.x * 2, c.y * 2, 0);
        Vector3 Center(Vector2Int c) => origin + new Vector3(c.x * 2 + 1, c.y * 2 + 1, 0);

        GameObject Add(string name, Sprite sprite, Vector3 pos, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go;
        }

        // ───────────── 그림 ─────────────

        void MakeSprites()
        {
            if (floorTexture != null)
            {
                spikeDown = Cut(floorTexture, 6 * 16, 0, 16, 16, new Vector2(0.5f, 0.5f));
                spikeUp = Cut(floorTexture, 8 * 16, 0, 16, 16, new Vector2(0.5f, 0.5f));
                plateOff = Cut(floorTexture, 11 * 16, 2 * 16, 16, 16, new Vector2(0.5f, 0.5f));
                plateOn = Cut(floorTexture, 12 * 16, 2 * 16, 16, 16, new Vector2(0.5f, 0.5f));
            }
            if (decorationTexture != null)
            {
                gate = Cut(decorationTexture, 32, 0, 32, 32, new Vector2(0.5f, 0f));
            }
            if (wallTexture != null)
            {
                // 벽 타일셋 3~4줄의 "철창 닫힌 출입구"에서 문틀 안쪽만 잘라 씀 (x 208~224)
                gateClosed = Cut(wallTexture, 208, 64, 16, 16, new Vector2(0.5f, 0.5f)); // 창살 + 가로대 + 받침
                gateBars = Cut(wallTexture, 208, 66, 16, 5, new Vector2(0.5f, 0.5f));    // 창살만 (윗부분 쌓기용)
            }
            // 옆(동·서) 출입구용 철창: 옆에서 본 세로 창살 (폭 6px, 높이 32px)
            gateSide = ProceduralRect("gateSide", 6, 32, (x, y) =>
            {
                bool frame = y < 2 || y > 29 || x == 0 || x == 5;
                bool bar = x == 2 || x == 3;
                bool rail = y % 8 == 4;
                if (frame) return new Color(0.22f, 0.22f, 0.26f);
                if (bar || rail) return new Color(0.62f, 0.64f, 0.7f);
                return Color.clear;
            }, new Vector2(0.5f, 0f));
            glow = Procedural("glow", 16, (x, y, n) =>
            {
                float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f)) / 8f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(0.5f, 0.9f, 1f, a * a * 0.55f);
            });
            square = Procedural("square", 16, (x, y, n) => Color.white);
            arrow = Procedural("arrow", 16, (x, y, n) =>
            {
                // 위쪽 화살표
                float cx = x - 7.5f;
                bool head = y >= 8 && Mathf.Abs(cx) <= (15 - y) * 0.9f;
                bool shaft = y < 9 && y >= 2 && Mathf.Abs(cx) <= 1.6f;
                return head || shaft ? new Color(0.98f, 0.82f, 0.25f, 0.95f) : Color.clear;
            });
            diamond = Procedural("diamond", 14, (x, y, n) =>
            {
                float d = Mathf.Abs(x - 6.5f) + Mathf.Abs(y - 6.5f);
                return d <= 6.5f ? (d > 5.2f ? new Color(1, 1, 1, 1) : new Color(0.45f, 0.9f, 1f, 1)) : Color.clear;
            });
            orb = Procedural("orb", 16, (x, y, n) =>
            {
                float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                return d <= 7.5f ? (d > 6.3f ? new Color(0.95f, 0.8f, 1f) : new Color(0.55f, 0.22f, 0.65f)) : Color.clear;
            });
            footprints = Procedural("footprints", 16, (x, y, n) =>
            {
                bool l = Ellipse(x, y, 5, 10, 1.6f, 2.6f), r = Ellipse(x, y, 11, 5, 1.6f, 2.6f);
                return l || r ? new Color(0.86f, 0.8f, 0.62f, 0.85f) : Color.clear;
            });
        }

        static bool Ellipse(int x, int y, float cx, float cy, float rx, float ry)
        {
            float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        /// <summary>텍스처에서 (x, 위에서 y, w, h) 픽셀 영역을 스프라이트로 (16px = 1유닛).</summary>
        static Sprite Cut(Texture2D tex, int x, int yTop, int w, int h, Vector2 pivot)
        {
            return Sprite.Create(tex, new Rect(x, tex.height - yTop - h, w, h), pivot, 16f);
        }

        static Sprite ProceduralRect(string name, int w, int h, System.Func<int, int, Color> pixel, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = name };
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) tex.SetPixel(x, y, pixel(x, y));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 16f);
        }

        static Sprite Procedural(string name, int size, System.Func<int, int, int, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = name };
            for (int x = 0; x < size; x++) for (int y = 0; y < size; y++) tex.SetPixel(x, y, pixel(x, y, size));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
        }
    }

    /// <summary>
    /// 오브젝트 턴 규칙 (AI 엔진 TrueRules 와 똑같이). 플레이어가 한 칸 움직일 때마다 1턴, 대기 없음.
    ///  - 가시: 3턴 주기. t % 3 == 2 인 턴에만 내려감 (그때만 지나갈 수 있음)
    ///  - 포탑: 3턴마다 시계 방향 90°. 방향 = 처음 방향 + t / 3
    /// 턴 t 는 엔진처럼 0~11 을 돈다 (GameState.Cycle).
    /// </summary>
    public static class ObjectTurns
    {
        public static bool SpikeUp(int t) => t % 3 != 2;

        public static int LaserTurns(int t) => t / 3;

        /// <summary>포탑이 다음에 돌기까지 남은 걸음 수 (1이면 다음 걸음에 돈다).</summary>
        public static int TurnsUntilRotate(int t) => 3 - t % 3;

        /// <summary>
        /// t = 다음 걸음이 도착하는 턴. 가시 칸에 안전하게 들어가려면 몇 걸음을 먼저 다른 데서 써야 하는지
        /// (0 = 지금 밟아도 됨, 1 = 한 걸음 뒤, 2 = 두 걸음 뒤). 가시는 t % 3 == 2 일 때만 내려감.
        /// </summary>
        public static int StepsUntilSpikeSafe(int t) => (2 - t % 3 + 3) % 3;
    }

    /// <summary>조각이 살짝 위아래로 떠다니는 움직임.</summary>
    public class FragmentBob : MonoBehaviour
    {
        Vector3 basePos;
        float phase;
        void Start() { basePos = transform.position; phase = Random.value * 6.28f; }
        void Update() { transform.position = basePos + new Vector3(0, Mathf.Sin(Time.time * 2.5f + phase) * 0.12f, 0); }
    }
}
