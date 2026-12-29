using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using MemoryLabyrinth.Play;
using TeachAI.Bridge;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 맵 생성 테스트용 화면. 에셋 없이 단색 사각형으로 맵을 그린다.
    /// 색: 초록 방 = 시작 방, 갈색 방 + 노란 문 = 도착, 파란 방 = 막다른 방(조각 후보), 회색 방 = 일반 방
    /// 흐린 선 = 슬롯 격자, 어두운 칸 = 비어 있는 슬롯
    /// 조작: R = 같은 스테이지 새로 생성 / 1~7 = 스테이지 선택 / Space = 같은 시드 다시 그리기
    ///       T = 타일 그림 ↔ 단색 그림 전환 / G = 슬롯 격자 표시
    ///       WASD·방향키 = 카메라 이동 / 마우스 휠 = 확대·축소 / F = 맵 전체 보기
    ///       O = 오브젝트 후보·갈림길 표시
    ///       P = 플레이 테스트 켜기/끄기 (임시 캐릭터를 시작 칸에 놓고 WASD로 칸 이동, 3×3 시야, 방/복도 카메라)
    /// 1칸 = 2 유닛 = 32px (타일 16px 2×2 기준).
    /// </summary>
    public class MapDebugView : MonoBehaviour
    {
        [Header("생성 설정")]
        public List<StageMapSettings> stages = new List<StageMapSettings>(StageMapSettings.Defaults());
        public int stageIndex = 6;
        [Tooltip("0이면 매번 랜덤 시드")]
        public int fixedSeed = 0;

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
        [Tooltip("오브젝트 후보·갈림길 표시 (O 키). 빨간 점 = 방 바닥(가시·턱·레버), 보라 = 방 출입구(철창), 하늘 = 막다른 방(조각), 주황 = 복도 갈림길")]
        public bool showObjectSlots = true;
        public Color slotGridColor = new Color(1f, 1f, 1f, 0.08f);
        public Color emptySlotColor = new Color(0f, 0f, 0f, 0.25f);
        public Color wallColor = new Color(0.92f, 0.88f, 0.80f);
        public Color startColor = new Color(0.35f, 0.85f, 0.45f);
        [Tooltip("도착 문 색")]
        public Color goalColor = new Color(0.95f, 0.78f, 0.25f);
        public Color goalRoomColor = new Color(0.52f, 0.46f, 0.36f);

        [Header("플레이 테스트 (P 키)")]
        public bool playMode = false;
        [Tooltip("맵 보기(플레이 아님)에서 가시·포탑을 미리 보여줄 때 한 턴 간격 (초). 플레이 중에는 한 칸 = 1턴")]
        [Range(0.2f, 2f)] public float previewTurnSeconds = 0.6f;
        [Tooltip("방 안: 방(벽 포함) 둘레에 남길 여백 (칸)")]
        public float playRoomMargin = 1f;
        [Tooltip("복도: 화면 세로에 보이는 칸 수")]
        public float playCorridorCells = 9f;
        [Tooltip("확대·축소가 따라가는 시간 (작을수록 빠름)")]
        public float zoomSmoothTime = 0.25f;
        [Tooltip("카메라가 목표를 따라가는 시간 (작을수록 빠름)")]
        public float cameraSmoothTime = 0.18f;
        [Tooltip("시야 가림막 사용")]
        public bool useVisionFog = true;
        [Tooltip("밝게 보이는 범위 (칸). 3 = 3×3, 4 = 4×4 (가운데 정렬, 바깥 칸은 반만 보임). [ / ] 키로 플레이 중 조절")]
        [Range(1, 13)] public int visionSize = 4;
        [Tooltip("지금 있는 방에서 시야 밖 부분의 어둡기 (0 = 다 보임, 1 = 완전 어둠)")]
        [Range(0, 1)] public float roomDarkness = 0.75f;

        GridPlayer player;
        VisionFog fog;
        Vector3 camVelocity;
        string playMessage = "";

        MapData map;
        // 확대 단계. 1 이상은 Pixel Perfect Camera 정수 배율(화면 픽셀 = 그림 픽셀 × 배율),
        // 1 미만은 큰 맵 전체를 보기 위한 축소 (그때는 Pixel Perfect 를 끄고 직교 크기로 맞춤).
        static readonly float[] ZoomLevels = { 0.25f, 0.5f, 1f, 2f, 3f, 4f, 5f, 6f };
        int zoomIndex = 2;
        float zoom => ZoomLevels[zoomIndex];
        Vector2Int lastScreen;
        int lastSeed;
        long lastGenMs;
        int lastAttempts;
        Transform drawRoot;
        Sprite square;
        readonly MapGenerator generator = new MapGenerator();
        MapObjectView objectView;

        [Header("오브젝트")]
        [Tooltip("AI 쪽 맵 검사기(MapValidator)로 풀 수 있는 맵인지 확인하고, 통과 못 하면 다시 만든다")]
        public bool validateWithAI = true;

        /// <summary>스테이지 표 기본값이 바뀔 때마다 올린다. 씬에 저장된 값이 이보다 옛날이면 자동으로 기본값으로 되돌린다.</summary>
        const int StagesVersion = 17;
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
            if (kb.fKey.wasPressedThisFrame && map != null && !playMode) FitCamera();
            if (kb.pKey.wasPressedThisFrame) SetPlayMode(!playMode);
            if (playMode && kb.leftBracketKey.wasPressedThisFrame && visionSize > 1) { visionSize--; ApplyVision(); }
            if (playMode && kb.rightBracketKey.wasPressedThisFrame && visionSize < 13) { visionSize++; ApplyVision(); }
            if (kb.vKey.wasPressedThisFrame && playMode) { useVisionFog = !useVisionFog; if (fog != null) fog.gameObject.SetActive(useVisionFog); }
            UpdateCameraControls(kb);
            if (playMode) UpdatePlayCamera();
            else if (objectView != null && map != null) // 맵 보기에서도 턴을 자동으로 넘기며 가시·포탑을 보여줌
                objectView.ApplyTurn(Mathf.FloorToInt(Time.time / previewTurnSeconds) % 12);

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

            generator.Validator = validateWithAI ? StageMapCheck.Validate : (System.Func<MapData, string>)null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            map = generator.Generate(settings, lastSeed);
            lastGenMs = sw.ElapsedMilliseconds;
            lastAttempts = generator.LastAttempts;
            if (map == null)
            {
                Debug.LogWarning($"[MapGen] {settings.label} 생성 실패 (seed {lastSeed}, {lastAttempts}회 시도). " +
                                 $"마지막 원인: {generator.LastFailReason}");
                return;
            }

            Debug.Log($"[MapGen] {settings.label} seed={lastSeed} rooms={map.Rooms.Count} " +
                      $"deadEndRooms={map.Rooms.FindAll(r => r.IsDeadEnd).Count} junctions={map.Junctions.Count} " +
                      $"shortest={map.ShortestPath} attempts={lastAttempts} objects={map.Objects.Count} time={lastGenMs}ms");
            Draw();
            if (playMode) SpawnPlayer(); else FitCamera();
        }

        // ───────────── 플레이 테스트 ─────────────

        void SetPlayMode(bool on)
        {
            playMode = on;
            if (on && map != null) SpawnPlayer();
            else
            {
                DespawnPlayer();
                if (map != null) FitCamera();
            }
        }

        void SpawnPlayer()
        {
            DespawnPlayer();
            if (map == null) return;
            var origin = new Vector3(-map.Width * cellSize * 0.5f, -map.Height * cellSize * 0.5f, 0);

            fog = new GameObject("VisionFog").AddComponent<VisionFog>();
            fog.transform.SetParent(transform, false);
            fog.size = visionSize;
            fog.roomDim = roomDarkness;
            fog.Init(map, origin, cellSize);
            fog.gameObject.SetActive(useVisionFog);

            player = new GameObject("Player (임시)").AddComponent<GridPlayer>();
            player.transform.SetParent(transform, false);
            player.CellChanged += c =>
            {
                if (fog != null) fog.SetPlayerCell(c);
                if (tileRenderer != null) tileRenderer.UpdateDoors(c); // 지나가는 출입구 문 열기
            };
            player.GoalReached += () => playMessage = $"GOAL!  steps {player.Steps}  (shortest {map.ShortestPath})   R: new map";
            player.StateChanged += st =>
            {
                if (objectView == null) return;
                objectView.ApplyState(st.Levers, st.Fragments);
                // 화면에는 "지금 한 칸 움직이면 도착하는 턴(T+1)"의 상태를 보여준다.
                // 엔진은 도착한 턴의 가시·빛줄기로 죽음을 판정하므로, 가시가 내려가 보일 때 들어가면 안전하다.
                objectView.ApplyTurn((st.T + 1) % 12, player.Cell);
            };
            player.Died += () => playMessage = "죽었다! 시작 지점에서 다시...";
            player.Respawned += () => playMessage = "";
            player.BlockedReason += why => { if (!string.IsNullOrEmpty(why)) playMessage = why; };
            playMessage = "";
            player.Init(map, CellCenter);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = Color.black;
                var target = PlayCameraTarget();
                cam.transform.position = new Vector3(target.x, target.y, -10);
                // 플레이 중에는 Pixel Perfect 를 끄고 직교 크기로 방·복도에 맞춰 확대한다.
                // (예전 정수 배율 방식은 Game 창이 작으면 배율이 1로 떨어져 확대가 안 됐다)
                var ppc = cam.GetComponent<PixelPerfectCamera>();
                if (ppc != null) ppc.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = PlayCameraSize(cam);
                sizeVelocity = 0f;
            }
            camVelocity = Vector3.zero;
        }

        void ApplyVision()
        {
            if (fog == null || player == null) return;
            fog.size = visionSize;
            fog.roomDim = roomDarkness;
            fog.SetPlayerCell(player.Cell);
        }

        void DespawnPlayer()
        {
            if (tileRenderer != null) tileRenderer.CloseAllDoors();
            if (player != null) Destroy(player.gameObject);
            if (fog != null) Destroy(fog.gameObject);
            if (objectView != null && map != null) objectView.ApplyState(0, 0);
            player = null;
            fog = null;
            playMessage = "";
        }

        /// <summary>방 안이면 방 가운데(벽 포함), 복도면 플레이어를 따라간다.</summary>
        Vector3 PlayCameraTarget()
        {
            var room = map.RoomAt(player.Cell);
            if (room == null) return player.transform.position;
            var b = room.Bounds;
            float ox = -map.Width * cellSize * 0.5f, oy = -map.Height * cellSize * 0.5f;
            // 북쪽 벽 그림이 높아서 반 칸 위로
            return new Vector3(ox + b.center.x * cellSize, oy + (b.center.y + 0.5f) * cellSize, 0);
        }

        float sizeVelocity;

        /// <summary>방 안이면 방 전체(벽 + 여백)가 화면에 꽉 차게, 복도면 세로 playCorridorCells 칸이 보이게.</summary>
        float PlayCameraSize(Camera cam)
        {
            float aspect = Mathf.Max(0.1f, cam.aspect);
            float size;
            var room = map.RoomAt(player.Cell);
            if (room != null)
            {
                var b = room.Bounds;
                float w = (b.width + 2 + playRoomMargin * 2) * cellSize;   // 좌우 벽 포함
                float h = (b.height + 3 + playRoomMargin * 2) * cellSize;  // 위 벽이 높아서 한 칸 더
                size = Mathf.Max(h * 0.5f, w * 0.5f / aspect);
            }
            else size = playCorridorCells * cellSize * 0.5f;
            return size;
        }

        void UpdatePlayCamera()
        {
            var cam = Camera.main;
            if (cam == null || player == null) return;
            var target = PlayCameraTarget();
            target.z = -10;
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, target, ref camVelocity, cameraSmoothTime);
            cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, PlayCameraSize(cam), ref sizeVelocity, zoomSmoothTime);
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

            // 게임 오브젝트 (가시·포탑·일방통행·레버·철창·조각·흔적)
            if (objectView == null) objectView = GetComponent<MapObjectView>();
            if (objectView == null) objectView = gameObject.AddComponent<MapObjectView>();
            {
                var origin = new Vector3(-map.Width * cellSize * 0.5f, -map.Height * cellSize * 0.5f, 0);
                Texture2D floorTex = tileRenderer != null && tileRenderer.floors != null && tileRenderer.floors.Length > 0 && tileRenderer.floors[0] != null ? tileRenderer.floors[0].texture : null;
                Texture2D decoTex = tileRenderer != null && tileRenderer.props != null && tileRenderer.props.Length > 0 && tileRenderer.props[0] != null ? tileRenderer.props[0].texture : null;
                Texture2D wallTex = tileRenderer != null && tileRenderer.wallTop != null && tileRenderer.wallTop.Length > 0 && tileRenderer.wallTop[0] != null ? tileRenderer.wallTop[0].texture : null;
                objectView.Build(map, origin, floorTex, decoTex, wallTex);
            }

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

        /// <summary>오브젝트 후보 자리와 복도 갈림길을 작은 색 표시로 그린다.</summary>
        void DrawObjectSlots()
        {
            foreach (var slot in map.ObjectSlots)
            {
                if (slot.Type == SlotType.RoomFloor)
                    DrawRect("Slot Floor", CellCenter(slot.Cell), new Vector2(cellSize * 0.12f, cellSize * 0.12f), new Color(0.95f, 0.3f, 0.3f, 0.7f), 6);
                else
                {
                    var c = slot.Type == SlotType.Doorway ? new Color(0.7f, 0.35f, 0.95f, 0.85f) : new Color(0.35f, 0.85f, 0.95f, 0.85f);
                    DrawRect("Slot", CellCenter(slot.Cell), new Vector2(cellSize * 0.3f, cellSize * 0.3f), c, 6);
                }
            }
            // 갈림길: 주황 마름모 크기로 종류 구분 (ㅏ자 작게, T자 중간, 다갈래 크게)
            foreach (var j in map.Junctions)
            {
                float size = j.Type == JunctionType.Side ? 0.3f : j.Type == JunctionType.T ? 0.42f : 0.55f;
                var go = DrawRect("Junction " + j.Type, CellCenter(j.Cell), new Vector2(cellSize * size, cellSize * size), new Color(1f, 0.6f, 0.15f, 0.9f), 7);
                go.transform.localRotation = Quaternion.Euler(0, 0, 45);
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

        GameObject DrawRect(string objName, Vector3 pos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(drawRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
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
            int ppu = ppc != null ? ppc.assetsPPU : 16;

            // 지금 Game 화면 크기에 맵 전체가 들어가는 가장 큰 단계
            int cellPx = Mathf.RoundToInt(cellSize * ppu);
            int needW = (map.Width + 2) * cellPx, needH = (map.Height + 2) * cellPx;
            zoomIndex = 0;
            for (int i = ZoomLevels.Length - 1; i >= 0; i--)
                if (needW * ZoomLevels[i] <= Screen.width && needH * ZoomLevels[i] <= Screen.height) { zoomIndex = i; break; }
            ApplyZoom();
        }

        /// <summary>
        /// 확대 단계 적용. 예전에는 기준 해상도를 1920×1080 으로 고정해서, Game 창이 작으면
        /// 배율을 바꿔도 화면이 그대로였다 (휠 확대가 안 되는 것처럼 보임). 이제 실제 화면 크기 기준.
        /// </summary>
        void ApplyZoom()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            int ppu = ppc != null ? ppc.assetsPPU : 16;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (zoom >= 1f && ppc != null)
            {
                ppc.enabled = true;
                ppc.refResolutionX = Mathf.Max(2, Mathf.FloorToInt(Screen.width / zoom) & ~1);
                ppc.refResolutionY = Mathf.Max(2, Mathf.FloorToInt(Screen.height / zoom) & ~1);
            }
            else
            {
                if (ppc != null) ppc.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = Screen.height / (2f * ppu * zoom);
            }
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
            if (move != Vector2.zero && !playMode)
                cam.transform.position += (Vector3)(move.normalized * panSpeed * Time.deltaTime / Mathf.Max(1, zoom));

            // Game 창 크기가 바뀌면 같은 배율로 다시 맞춤 (맵 보기에서만)
            if (!playMode && (Screen.width != lastScreen.x || Screen.height != lastScreen.y)) ApplyZoom();

            var mouse = Mouse.current;
            if (mouse == null) return;
            float scroll = mouse.scroll.ReadValue().y;
            if (playMode) return; // 플레이 중에는 카메라가 방·복도에 맞춰 알아서 확대한다 (휠 없음)
            if (scroll > 0.01f && zoomIndex < ZoomLevels.Length - 1) { zoomIndex++; ApplyZoom(); }
            else if (scroll < -0.01f && zoomIndex > 0) { zoomIndex--; ApplyZoom(); }
        }

        // ───────────── 정보 표시 ─────────────

        static int Bits(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }

        void OnGUI()
        {
            if (stages.Count == 0) return;
            var s = stages[Mathf.Clamp(stageIndex, 0, stages.Count - 1)];
            var style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
            style.normal.textColor = Color.white;

            string info = map == null
                ? $"{s.label}  max {s.maxWidth}x{s.maxHeight}  FAILED (seed {lastSeed})\n{generator.LastFailReason}"
                : $"{s.label}  rooms {s.minRooms}-{s.maxRooms}  ({map.Width}x{map.Height} cells)  seed {lastSeed}\n" +
                  $"rooms {map.Rooms.Count}  dead-end rooms {map.Rooms.FindAll(r => r.IsDeadEnd).Count}  " +
                  $"junctions side {map.Junctions.FindAll(j => j.Type == JunctionType.Side).Count} " +
                  $"/ T {map.Junctions.FindAll(j => j.Type == JunctionType.T).Count} " +
                  $"/ multi {map.Junctions.FindAll(j => j.Type == JunctionType.Multi).Count}\n" +
                  $"shortest path {map.ShortestPath}  attempts {lastAttempts}  ({lastGenMs}ms)  " +
                  $"objects: spike {map.Objects.FindAll(o => o.Kind == MapObjectKind.Spike).Count} / turret {map.Objects.FindAll(o => o.Kind == MapObjectKind.Laser).Count} " +
                  $"/ one-way {map.Objects.FindAll(o => o.Kind == MapObjectKind.OneWay).Count} / lever {map.Objects.FindAll(o => o.Kind == MapObjectKind.Lever).Count} " +
                  $"/ fragment {map.Objects.FindAll(o => o.Kind == MapObjectKind.Fragment).Count}";
            GUI.Label(new UnityEngine.Rect(12, 8, 900, 120), info, style);
            if (playMode)
            {
                if (player != null)
                    GUI.Label(new UnityEngine.Rect(12, 96, 900, 30), $"PLAY  vision {visionSize}x{visionSize}  steps {player.Steps}" +
                        (player.Rules != null ? $"  turn {player.State.T}  fragments {Bits(player.State.Fragments)}/{player.Rules.Fragments.Count}" : "") +
                        $"   {playMessage}", style);
                GUI.Label(new UnityEngine.Rect(12, Screen.height - 34, 1200, 30),
                    "PLAY  WASD/Arrows: move  [ ]: vision size  V: vision on/off  R: new map  P: back to map view", style);
            }
            else
                GUI.Label(new UnityEngine.Rect(12, Screen.height - 34, 1200, 30),
                    "R: regen  Space: redraw  1-7: stage  T: tiles/flat  G: grid  O: object slots  WASD: pan  Wheel: zoom  F: fit  P: play", style);
        }
    }
}
