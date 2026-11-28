using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 맵 생성 테스트용 화면. 에셋 없이 단색 사각형으로 맵을 그린다.
    /// 색: 초록 방 = 시작 방, 갈색 방 + 노란 문 = 도착, 파란 방 = 막다른 방(조각 후보), 회색 방 = 일반 방
    /// 흐린 선 = 슬롯 격자, 어두운 칸 = 비어 있는 슬롯
    /// 조작: R = 같은 스테이지 새로 생성 / 1~7 = 스테이지 선택 / Space = 같은 시드 다시 그리기
    ///       T = 타일 그림 ↔ 단색 그림 전환 / G = 슬롯 격자 표시
    ///       WASD·방향키 = 카메라 이동 / 마우스 휠 = 확대·축소 / F = 맵 전체 보기
    ///       O = 오브젝트 후보 자리 표시 (빨강 통로 곧은 구간, 보라 방 출입구, 하늘 곁가지 끝)
    /// 1칸 = 2 유닛 = 32px (타일 16px 2×2 기준).
    /// </summary>
    public class MapDebugView : MonoBehaviour
    {
        [Header("생성 설정")]
        public List<StageMapSettings> stages = new List<StageMapSettings>(StageMapSettings.Defaults());
        public int stageIndex = 6;
        [Tooltip("0이면 매번 랜덤 시드")]
        public int fixedSeed = 0;
        [Tooltip("비어 있으면 직사각형 방을 랜덤으로 만든다")]
        public List<RoomTemplate> roomTemplates = new List<RoomTemplate>();
        [Tooltip("항상 같은 모양으로 쓰는 시작 방. 놓이는 슬롯·위치만 랜덤")]
        public RoomTemplate startRoomTemplate;

        [Header("그리기")]
        [Tooltip("있으면 Dark Dungeon 타일로 그린다. T 키로 단색 그림과 전환")]
        public MapTileRenderer tileRenderer;
        public bool useTiles = true;
        public float cellSize = 2f;
        public float wallThickness = 0.25f;
        public Color roomColor = new Color(0.45f, 0.43f, 0.48f);
        public Color startRoomColor = new Color(0.28f, 0.45f, 0.33f);
        [Tooltip("출입구가 1개뿐인 방 (기억의 조각 후보 자리)")]
        public Color deadEndRoomColor = new Color(0.33f, 0.42f, 0.66f);
        public Color corridorColor = new Color(0.30f, 0.29f, 0.32f);
        public Color obstacleColor = new Color(0.42f, 0.30f, 0.20f);

        [Header("카메라")]
        [Tooltip("카메라 이동 속도 (유닛/초)")]
        public float panSpeed = 20f;
        public bool showSlotGrid = false;
        [Tooltip("오브젝트 후보 자리 표시 (O 키). 빨강 = 통로 곧은 구간(가시·턱), 보라 = 방 출입구(철창), 하늘 = 곁가지 끝(조각)")]
        public bool showObjectSlots = true;
        public Color slotGridColor = new Color(1f, 1f, 1f, 0.08f);
        public Color emptySlotColor = new Color(0f, 0f, 0f, 0.25f);
        public Color wallColor = new Color(0.92f, 0.88f, 0.80f);
        public Color startColor = new Color(0.35f, 0.85f, 0.45f);
        [Tooltip("도착 문 색")]
        public Color goalColor = new Color(0.95f, 0.78f, 0.25f);
        public Color goalRoomColor = new Color(0.52f, 0.46f, 0.36f);

        MapData map;
        int zoom = 1; // Pixel Perfect Camera 배율 (1920/zoom × 1080/zoom)
        int lastSeed;
        int lastAttempts;
        Transform drawRoot;
        Sprite square;
        readonly MapGenerator generator = new MapGenerator();

        /// <summary>스테이지 표 기본값이 바뀔 때마다 올린다. 씬에 저장된 값이 이보다 옛날이면 자동으로 기본값으로 되돌린다.</summary>
        const int StagesVersion = 4;
        [SerializeField, HideInInspector] int stagesVersion;

        void Start()
        {
            if (stagesVersion != StagesVersion)
            {
                if (stagesVersion != 0) Debug.Log("[MapGen] 스테이지 표가 예전 값이라 코드 기본값으로 되돌렸습니다.");
                ResetStages();
            }
            Generate(newSeed: true);
        }

        /// <summary>Inspector에서 컴포넌트 오른쪽 위 ⋮ 메뉴 → 이 항목으로 스테이지 표를 코드 기본값으로 되돌린다.</summary>
        [ContextMenu("Reset Stages To Defaults")]
        void ResetStages()
        {
            stages = new List<StageMapSettings>(StageMapSettings.Defaults());
            stagesVersion = StagesVersion;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.rKey.wasPressedThisFrame) Generate(newSeed: true);
            if (kb.spaceKey.wasPressedThisFrame) Generate(newSeed: false);
            if (kb.tKey.wasPressedThisFrame) { useTiles = !useTiles; if (map != null) Draw(); }
            if (kb.gKey.wasPressedThisFrame) { showSlotGrid = !showSlotGrid; if (map != null) Draw(); }
            if (kb.oKey.wasPressedThisFrame) { showObjectSlots = !showObjectSlots; if (map != null) Draw(); }
            if (kb.fKey.wasPressedThisFrame && map != null) FitCamera();
            UpdateCameraControls(kb);

            Key[] digitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < digitKeys.Length && i < stages.Count; i++)
            {
                if (kb[digitKeys[i]].wasPressedThisFrame)
                {
                    stageIndex = i;
                    Generate(newSeed: true);
                }
            }
        }

        public void Generate(bool newSeed)
        {
            if (stages.Count == 0) return;
            stageIndex = Mathf.Clamp(stageIndex, 0, stages.Count - 1);
            var settings = stages[stageIndex];

            if (fixedSeed != 0) lastSeed = fixedSeed;
            else if (newSeed || lastSeed == 0) lastSeed = Random.Range(1, int.MaxValue);

            var shapes = new List<RoomShape>();
            foreach (var t in roomTemplates)
            {
                if (t == null) continue;
                var shape = t.ToShape();
                if (shape != null) shapes.Add(shape);
                else Debug.LogWarning($"[MapGen] 템플릿 '{t.name}' 레이아웃을 읽을 수 없음");
            }

            RoomShape startShape = null;
            if (startRoomTemplate != null)
            {
                startShape = startRoomTemplate.ToShape();
                if (startShape == null) Debug.LogWarning($"[MapGen] 시작 방 템플릿 '{startRoomTemplate.name}' 레이아웃을 읽을 수 없음");
            }

            map = generator.Generate(settings, shapes, lastSeed, startShape);
            lastAttempts = generator.LastAttempts;
            if (map == null)
            {
                Debug.LogWarning($"[MapGen] {settings.label} 생성 실패 (seed {lastSeed}, {lastAttempts}회 시도). " +
                                 $"마지막 원인: {generator.LastFailReason}");
                return;
            }

            Debug.Log($"[MapGen] {settings.label} seed={lastSeed} rooms={map.Rooms.Count} " +
                      $"deadEndRooms={map.Rooms.FindAll(r => r.IsDeadEnd).Count} " +
                      $"shortest={map.ShortestPath} attempts={lastAttempts}");
            Draw();
            FitCamera();
        }

        // ───────────── 그리기 ─────────────

        void Draw()
        {
            if (square == null) square = CreateSquareSprite();
            if (drawRoot != null) Destroy(drawRoot.gameObject);
            drawRoot = new GameObject("MapDraw").transform;
            drawRoot.SetParent(transform, false);

            bool tiles = useTiles && tileRenderer != null;
            if (tiles)
            {
                var origin = new Vector3(-map.Width * cellSize * 0.5f, -map.Height * cellSize * 0.5f, 0);
                tileRenderer.Render(map, origin, lastSeed);
            }
            else if (tileRenderer != null) tileRenderer.SetVisible(false);

            if (!tiles) DrawFlat();

            if (showSlotGrid) DrawSlots();
            if (showObjectSlots) DrawObjectSlots();

            float marker = cellSize * 0.5f;
            DrawRect("Start", CellCenter(map.Start), new Vector2(marker, marker), startColor, 5);
            if (!tiles)
            {
                // 도착 = 문: 세로로 긴 사각형 + 안쪽 어두운 문짝
                DrawRect("Goal Door", CellCenter(map.Goal), new Vector2(cellSize * 0.55f, cellSize * 0.8f), goalColor, 2);
                DrawRect("Goal Door Inner", CellCenter(map.Goal) + new Vector3(0, -cellSize * 0.05f),
                    new Vector2(cellSize * 0.35f, cellSize * 0.6f), new Color(0.25f, 0.18f, 0.10f), 3);
            }
        }

        /// <summary>에셋 없이 단색 사각형과 선으로 그린다.</summary>
        void DrawFlat()
        {
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    var kind = map.GetKind(cell);
                    if (kind == CellKind.Empty) continue;

                    Color color;
                    if (kind == CellKind.Room)
                    {
                        var room = map.Rooms[map.RoomIdAt(cell)];
                        color = room.Id == map.StartRoomId ? startRoomColor
                              : room.Id == map.GoalRoomId ? goalRoomColor
                              : room.IsDeadEnd ? deadEndRoomColor : roomColor;
                    }
                    else if (kind == CellKind.Obstacle) color = obstacleColor;
                    else color = corridorColor;

                    DrawRect($"Cell {x},{y}", CellCenter(cell), new Vector2(cellSize, cellSize), color, 0);
                }

            // 벽: 바닥 칸에 붙어 있는 닫힌 경계만 그린다 (북쪽·동쪽 경계 + 맵 왼쪽·아래 테두리)
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var cell = new Vector2Int(x, y);
                    foreach (var d in DirUtil.All)
                    {
                        var n = cell + d.Offset();
                        bool owner = d == Dir.North || d == Dir.East || !map.InBounds(n);
                        if (!owner || !map.HasWall(cell, d)) continue;
                        if (!map.IsFloor(cell) && !map.IsFloor(n)) continue;
                        DrawWall(cell, d);
                    }
                }
        }

        /// <summary>오브젝트 후보 자리를 작은 색 네모로 표시.</summary>
        void DrawObjectSlots()
        {
            float size = cellSize * 0.3f;
            foreach (var slot in map.ObjectSlots)
            {
                Color c = slot.Type == SlotType.CorridorStraight ? new Color(0.95f, 0.25f, 0.25f, 0.85f)
                        : slot.Type == SlotType.Doorway ? new Color(0.7f, 0.35f, 0.95f, 0.85f)
                        : new Color(0.35f, 0.85f, 0.95f, 0.85f);
                DrawRect("Slot", CellCenter(slot.Cell), new Vector2(size, size), c, 6);
            }
        }

        /// <summary>슬롯 경계선과 비어 있는 슬롯 표시.</summary>
        void DrawSlots()
        {
            if (map.SlotCols <= 0 || map.SlotRows <= 0) return;
            var used = new HashSet<Vector2Int>();
            foreach (var r in map.Rooms) used.Add(r.Slot);

            float w = map.SlotSize.x * cellSize, h = map.SlotSize.y * cellSize;
            float ox = -map.Width * cellSize * 0.5f, oy = -map.Height * cellSize * 0.5f;
            for (int sx = 0; sx < map.SlotCols; sx++)
                for (int sy = 0; sy < map.SlotRows; sy++)
                {
                    var center = new Vector3(ox + (sx + 0.5f) * w, oy + (sy + 0.5f) * h, 0);
                    if (!used.Contains(new Vector2Int(sx, sy)))
                        DrawRect("Empty Slot", center, new Vector2(w * 0.9f, h * 0.9f), emptySlotColor, -1);
                }
            for (int sx = 0; sx <= map.SlotCols; sx++)
                DrawRect("Slot Line", new Vector3(ox + sx * w, 0, 0), new Vector2(0.06f, map.Height * cellSize), slotGridColor, 4);
            for (int sy = 0; sy <= map.SlotRows; sy++)
                DrawRect("Slot Line", new Vector3(0, oy + sy * h, 0), new Vector2(map.Width * cellSize, 0.06f), slotGridColor, 4);
        }

        void DrawWall(Vector2Int cell, Dir d)
        {
            var center = CellCenter(cell);
            float half = cellSize * 0.5f;
            float len = cellSize + wallThickness; // 모서리가 비지 않게 살짝 길게
            switch (d)
            {
                case Dir.North: DrawRect("Wall", center + new Vector3(0, half), new Vector2(len, wallThickness), wallColor, 1); break;
                case Dir.South: DrawRect("Wall", center - new Vector3(0, half), new Vector2(len, wallThickness), wallColor, 1); break;
                case Dir.East: DrawRect("Wall", center + new Vector3(half, 0), new Vector2(wallThickness, len), wallColor, 1); break;
                default: DrawRect("Wall", center - new Vector3(half, 0), new Vector2(wallThickness, len), wallColor, 1); break;
            }
        }

        Vector3 CellCenter(Vector2Int c)
        {
            // 맵 중앙이 (0,0)에 오도록
            float ox = -map.Width * cellSize * 0.5f;
            float oy = -map.Height * cellSize * 0.5f;
            return new Vector3(ox + (c.x + 0.5f) * cellSize, oy + (c.y + 0.5f) * cellSize, 0);
        }

        void DrawRect(string objName, Vector3 pos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(drawRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = color;
            sr.sortingOrder = order;
        }

        static Sprite CreateSquareSprite()
        {
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        /// <summary>
        /// 맵 전체(+ 여백 1칸)가 1920×1080에 들어가는 가장 큰 정수 배율로 맞추고 가운데로 옮긴다.
        /// 큰 맵은 배율 1까지 내려가며, 그보다 크면 WASD로 둘러본다.
        /// </summary>
        void FitCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor = Color.black; // 벽 바깥 어둠과 맞춤
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc == null) return;

            int cellPx = Mathf.RoundToInt(cellSize * ppc.assetsPPU);
            int needW = (map.Width + 2) * cellPx, needH = (map.Height + 2) * cellPx;
            zoom = 1;
            for (int k = 6; k >= 1; k--)
                if (needW * k <= 1920 && needH * k <= 1080) { zoom = k; break; }
            ApplyZoom(ppc);
        }

        void ApplyZoom(PixelPerfectCamera ppc)
        {
            ppc.refResolutionX = 1920 / zoom;
            ppc.refResolutionY = 1080 / zoom;
        }

        /// <summary>WASD·방향키로 이동, 마우스 휠로 정수 배율 확대·축소.</summary>
        void UpdateCameraControls(Keyboard kb)
        {
            var cam = Camera.main;
            if (cam == null) return;

            var move = Vector2.zero;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1;
            if (move != Vector2.zero)
                cam.transform.position += (Vector3)(move.normalized * panSpeed * Time.deltaTime / Mathf.Max(1, zoom));

            var mouse = Mouse.current;
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (mouse == null || ppc == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.01f && zoom < 6) { zoom++; ApplyZoom(ppc); }
            else if (scroll < -0.01f && zoom > 1) { zoom--; ApplyZoom(ppc); }
        }

        // ───────────── 정보 표시 ─────────────

        void OnGUI()
        {
            if (stages.Count == 0) return;
            var s = stages[Mathf.Clamp(stageIndex, 0, stages.Count - 1)];
            var style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            style.normal.textColor = Color.white;

            string info = map == null
                ? $"{s.label}  slots {s.slotCols}x{s.slotRows}  FAILED (seed {lastSeed})\n{generator.LastFailReason}"
                : $"{s.label}  slots {s.slotCols}x{s.slotRows}  ({map.Width}x{map.Height} cells)  seed {lastSeed}\n" +
                  $"rooms {map.Rooms.Count}  dead-end rooms {map.Rooms.FindAll(r => r.IsDeadEnd).Count}  " +
                  $"branch rooms {map.Rooms.FindAll(r => r.Degree >= 3).Count}\n" +
                  $"shortest path {map.ShortestPath}  attempts {lastAttempts}";
            GUI.Label(new UnityEngine.Rect(12, 8, 900, 120), info, style);
            GUI.Label(new UnityEngine.Rect(12, Screen.height - 34, 900, 30),
                "R: regen  Space: redraw  1-7: stage  T: tiles/flat  G: grid  O: object slots  WASD: pan  Wheel: zoom  F: fit", style);
        }
    }
}
