using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 생성된 맵을 Dark Dungeon 타일로 그린다. 로직 1칸 = 타일 2×2 (타일 16px = 1유닛).
    /// - 바닥 칸: 바닥 타일 4장 (장애물 칸도 바닥을 깔고 그 위에 소품 더미를 올린다)
    /// - 빈 칸 중 바로 아래(남쪽)가 바닥인 칸: 벽 앞면 (윗줄 + 아랫줄, 높이 2타일 = 1칸)
    /// - 나머지 빈 칸: 벽 윗면. 윗면이 아닌 쪽(바닥·앞면)에 테두리가 붙는 16종 중에서 고른다
    /// 맵 바깥으로 padding칸만큼 벽을 더 그려서 테두리를 감싼다.
    /// </summary>
    public class MapTileRenderer : MonoBehaviour
    {
        [Header("벽 윗면 16종 (인덱스 = 테두리 비트: N=1, E=2, S=4, W=8)")]
        public Sprite[] wallTop = new Sprite[16];
        [Tooltip("바닥에서 2타일 이내인 벽 윗면 안쪽 채움 (작은 벽 덩어리가 검은 구멍처럼 보이지 않게). 더 먼 곳은 0번(검은 어둠)")]
        public Sprite wallTopIslandFill;

        [Header("벽 앞면 (같은 인덱스끼리 위·아래 짝, 0번이 기본)")]
        public Sprite[] wallFrontUpper;
        public Sprite[] wallFrontLower;
        [Range(0, 1)] public float plainFrontChance = 0.6f;

        [Header("바닥 (0번이 기본)")]
        public Sprite[] floors;
        [Range(0, 1)] public float plainFloorChance = 0.5f;
        [Tooltip("통로 바닥 (방과 구분되게 어두운 돌). 비우면 방 바닥과 같음")]
        public Sprite[] corridorFloors;

        [Header("방 출입구 (북쪽 출입구는 벽에 뚫린 문틀로 그림)")]
        [Tooltip("문틀 왼쪽 기둥 (위, 아래)")]
        public Sprite doorwayLeftUpper;
        public Sprite doorwayLeftLower;
        [Tooltip("문틀 가운데 열린 문 (위, 아래)")]
        public Sprite doorwayOpenUpper;
        public Sprite doorwayOpenLower;
        [Tooltip("문틀 오른쪽 기둥 (위, 아래)")]
        public Sprite doorwayRightUpper;
        public Sprite doorwayRightLower;

        [Header("방 꾸미기 (그림은 장식 타일셋에서 잘라 씀)")]
        [Tooltip("방 북쪽 벽에 횃불")]
        public bool drawWallTorches = true;

        [Header("방 출입구 문 (모든 출입구에 문을 단다)")]
        public bool drawRoomDoors = true;
        [Tooltip("앞에서 본 문 (북·남 출입구에 두 짝으로). 비우면 장식 타일셋의 나무 문(왼쪽 위 16×32)을 쓴다")]
        public Sprite roomDoorFront;
        [Tooltip("옆에서 본 문 (동·서 출입구). 비우면 장식 타일셋의 문짝 옆면(16×32)을 쓴다")]
        public Sprite roomDoorSide;

        [Header("막다른 방 가운데에 놓을 물건 (나중에 기억의 조각 자리)")]
        public Sprite deadEndMarker;

        [Header("장애물 소품 (상자·통·항아리 등, 피벗은 발밑)")]
        public Sprite[] props;
        [Tooltip("장애물 칸 하나에 놓을 소품 수 범위 (최대 4)")]
        public Vector2Int propsPerObstacle = new Vector2Int(3, 4);

        [Header("도착 문 (위·아래 2타일)")]
        public Sprite doorUpper;
        public Sprite doorLower;

        [Header("기타")]
        [Tooltip("맵 바깥으로 더 그릴 벽 두께 (칸)")]
        [Min(0)] public int padding = 1;

        Grid grid;
        Tilemap floorMap;
        Tilemap wallMap;
        Transform objectRoot;
        readonly Dictionary<Sprite, Tile> tileCache = new Dictionary<Sprite, Tile>();

        enum TileKind { Floor, Front, Top }

        /// <param name="origin">맵 칸 (0,0)의 왼쪽 아래 모서리 월드 좌표.</param>
        public void Render(MapData map, Vector3 origin, int seed)
        {
            EnsureObjects();
            Clear();
            grid.transform.position = origin;
            var rng = new System.Random(seed);

            // 구조물(미로 벽, 포탑 엄폐물) 칸은 바닥이 아니라 벽으로 그린다 → 이웃한 구조물끼리 벽 타일이 이어진다
            var structCells = new HashSet<Vector2Int>();
            foreach (var d in map.Decors)
                if (d.Kind == DecorKind.Pillar || d.Kind == DecorKind.LowWall) structCells.Add(d.Cell);
            bool FloorCell(int cx, int cy) => map.IsGround(new Vector2Int(cx, cy)) && !structCells.Contains(new Vector2Int(cx, cy));
            bool FrontCell(int cx, int cy) => !FloorCell(cx, cy) && FloorCell(cx, cy - 1);

            int minC = -padding, maxCx = map.Width - 1 + padding, maxCy = map.Height - 1 + padding;

            TileKind KindAt(int tx, int ty)
            {
                int cx = FloorDiv(tx, 2), cy = FloorDiv(ty, 2);
                if (cx < minC || cy < minC || cx > maxCx || cy > maxCy) return TileKind.Top;
                if (FloorCell(cx, cy)) return TileKind.Floor;
                if (FrontCell(cx, cy))
                {
                    // 위아래가 모두 바닥인 얇은 벽: 윗줄은 벽 윗면, 아랫줄만 앞면
                    if (FloorCell(cx, cy + 1) && ty == 2 * cy + 1) return TileKind.Top;
                    return TileKind.Front;
                }
                return TileKind.Top;
            }

            // 벽 윗면 테두리: 윗면이 아닌 쪽(바닥·앞면)에 테두리
            int TopMask(int tx, int ty)
            {
                int mask = 0;
                if (KindAt(tx, ty + 1) != TileKind.Top) mask |= 1;
                if (KindAt(tx + 1, ty) != TileKind.Top) mask |= 2;
                if (KindAt(tx, ty - 1) != TileKind.Top) mask |= 4;
                if (KindAt(tx - 1, ty) != TileKind.Top) mask |= 8;
                return mask;
            }

            // 바닥에서 2타일 이내의 벽 윗면은 판석
            bool NearGround(int tx, int ty)
            {
                for (int dx = -2; dx <= 2; dx++)
                    for (int dy = -2; dy <= 2; dy++)
                        if (KindAt(tx + dx, ty + dy) != TileKind.Top) return true;
                return false;
            }

            // 검은 어둠 = 바닥에서 2타일보다 먼 벽 윗면 타일 전부. 방·복도 둘레에만 판석 테두리가 남고,
            // 방 사이 빈 공간은 판석으로 꽉 채우지 않고 어둡게 둔다.
            int tMin = 2 * minC, tMaxX = 2 * maxCx + 1, tMaxY = 2 * maxCy + 1;
            var dark = new HashSet<Vector2Int>();
            for (int tx = tMin; tx <= tMaxX; tx++)
                for (int ty = tMin; ty <= tMaxY; ty++)
                    if (KindAt(tx, ty) == TileKind.Top && !NearGround(tx, ty)) dark.Add(new Vector2Int(tx, ty));

            for (int cx = minC; cx <= maxCx; cx++)
                for (int cy = minC; cy <= maxCy; cy++)
                {
                    if (FloorCell(cx, cy))
                    {
                        bool corridor = map.GetKind(new Vector2Int(cx, cy)) == CellKind.Corridor
                                        && corridorFloors != null && corridorFloors.Length > 0;
                        var set = corridor ? corridorFloors : floors;
                        for (int i = 0; i < 2; i++)
                            for (int j = 0; j < 2; j++)
                                Set(floorMap, 2 * cx + i, 2 * cy + j, Pick(set, plainFloorChance, rng));
                    }
                    else if (FrontCell(cx, cy))
                    {
                        bool thin = FloorCell(cx, cy + 1); // 위쪽도 바닥 → 높이 1칸짜리 얇은 벽
                        for (int i = 0; i < 2; i++)
                        {
                            int v = PickIndex(wallFrontUpper, plainFrontChance, rng);
                            if (thin) Set(wallMap, 2 * cx + i, 2 * cy + 1, At(wallTop, TopMask(2 * cx + i, 2 * cy + 1)));
                            else Set(wallMap, 2 * cx + i, 2 * cy + 1, At(wallFrontUpper, v));
                            Set(wallMap, 2 * cx + i, 2 * cy, At(wallFrontLower, v));
                        }
                    }
                    else
                    {
                        for (int i = 0; i < 2; i++)
                            for (int j = 0; j < 2; j++)
                            {
                                int tx = 2 * cx + i, ty = 2 * cy + j;
                                int mask = TopMask(tx, ty);
                                var sprite = mask == 0 && wallTopIslandFill != null && !dark.Contains(new Vector2Int(tx, ty))
                                    ? wallTopIslandFill
                                    : At(wallTop, mask);
                                Set(wallMap, tx, ty, sprite);
                            }
                    }
                }

            // 북쪽 출입구: 방 북쪽 벽 줄에 열린 문틀을 그린다 (통로 첫 칸 = 벽 줄)
            foreach (var room in map.Rooms)
                foreach (var door in room.Doors)
                {
                    if (door.Dir != Dir.North || doorwayOpenUpper == null) continue;
                    var o = door.Outside;
                    for (int i = 0; i < 2; i++)
                    {
                        Set(wallMap, 2 * o.x + i, 2 * o.y + 1, doorwayOpenUpper);
                        Set(wallMap, 2 * o.x + i, 2 * o.y, doorwayOpenLower);
                    }
                    if (FrontCell(o.x - 1, o.y))
                    {
                        Set(wallMap, 2 * (o.x - 1) + 1, 2 * o.y + 1, doorwayLeftUpper);
                        Set(wallMap, 2 * (o.x - 1) + 1, 2 * o.y, doorwayLeftLower);
                    }
                    if (FrontCell(o.x + 1, o.y))
                    {
                        Set(wallMap, 2 * (o.x + 1), 2 * o.y + 1, doorwayRightUpper);
                        Set(wallMap, 2 * (o.x + 1), 2 * o.y, doorwayRightLower);
                    }
                }

            // (막다른 방 가운데 상자 표시는 없앴다: 이제 그 자리에는 진짜 기억의 조각이 놓인다)

            // 방 꾸미기: 가구(장애물 칸) · 벽 횃불
            DrawRoomDecor(map, origin, rng);

            if (drawRoomDoors) DrawRoomDoors(map, origin);

            // 도착 문: 칸 가운데에 세로 2타일
            var goalCenter = origin + new Vector3(map.Goal.x * 2 + 1f, map.Goal.y * 2 + 1f, 0);
            AddSprite("Goal Door Lower", doorLower, goalCenter + new Vector3(0, -0.5f, 0), 2);
            AddSprite("Goal Door Upper", doorUpper, goalCenter + new Vector3(0, 0.5f, 0), 2);
        }

        public void Clear()
        {
            Doors.Clear();
            if (floorMap != null) floorMap.ClearAllTiles();
            if (wallMap != null) wallMap.ClearAllTiles();
            if (objectRoot != null)
                for (int i = objectRoot.childCount - 1; i >= 0; i--) Destroy(objectRoot.GetChild(i).gameObject);
        }

        public void SetVisible(bool visible)
        {
            if (grid != null) grid.gameObject.SetActive(visible);
        }

        // ───────────── 내부 ─────────────

        void EnsureObjects()
        {
            if (grid != null) { grid.gameObject.SetActive(true); return; }

            var gridGo = new GameObject("Tiles");
            gridGo.transform.SetParent(transform, false);
            grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(1, 1, 0);

            floorMap = CreateTilemap("Floor", 0);
            wallMap = CreateTilemap("Walls", 1);

            objectRoot = new GameObject("Objects").transform;
            objectRoot.SetParent(gridGo.transform, false);
        }

        Tilemap CreateTilemap(string objName, int order)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(grid.transform, false);
            var tm = go.AddComponent<Tilemap>();
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingOrder = order;
            return tm;
        }

        void Set(Tilemap tm, int tx, int ty, Sprite sprite)
        {
            if (sprite == null) return;
            if (!tileCache.TryGetValue(sprite, out var tile))
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprite;
                tileCache[sprite] = tile;
            }
            tm.SetTile(new Vector3Int(tx, ty, 0), tile);
        }

        void AddSprite(string objName, Sprite sprite, Vector3 worldPos, int order, bool flipX = false)
        {
            if (sprite == null) return;
            var go = new GameObject(objName);
            go.transform.SetParent(objectRoot, false);
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.flipX = flipX;
        }

        /// <summary>
        /// 모든 방 출입구에 문을 단다. 플레이어가 지나가면 열린다 (UpdateDoors).
        /// - 북쪽: 벽 문틀 자리에 나무 문 두 짝 (벽에 박힌 문 타일) → 양옆으로 접히며 열림
        /// - 남쪽: 벽 윗면이 끊긴 칸에 앞에서 본 나무 문 두 짝 → 양옆으로 접히며 열림
        /// - 동·서: 출입구 바로 바깥에 옆에서 본 문짝 → 위로 들리며 열림
        /// </summary>
        void DrawRoomDoors(MapData map, Vector3 origin)
        {
            var front = roomDoorFront != null ? roomDoorFront : DecorationSprite(0, 0);
            var side = roomDoorSide != null ? roomDoorSide : DecorationSprite(1, 0);
            var folded = new Vector3(0.15f, 1f, 1f);
            var lifted = new Vector3(1f, 0.15f, 1f);
            foreach (var room in map.Rooms)
                foreach (var door in room.Doors)
                {
                    var o = door.Outside;
                    var obj = map.ObjectAt(o);
                    if (obj.HasValue && obj.Value.Kind == MapObjectKind.Door) continue; // 철창이 이 문 자리를 대신함 (MapObjectView)
                    float x0 = origin.x + o.x * 2, y0 = origin.y + o.y * 2; // 바깥 칸 왼쪽 아래
                    var root = new GameObject($"Room Door {door.Dir} ({o.x},{o.y})");
                    root.transform.SetParent(objectRoot, false);
                    var rd = root.AddComponent<RoomDoor>();
                    rd.Cell = door.Cell;
                    rd.Outside = o;
                    rd.Dir = door.Dir;
                    Doors.Add(rd);

                    switch (door.Dir)
                    {
                        case Dir.North:
                            if (doorUpper == null || doorLower == null) break;
                            for (int i = 0; i < 2; i++)
                            {
                                // 왼쪽 짝은 왼쪽 끝, 오른쪽 짝은 오른쪽 끝이 경첩
                                var hinge = Hinge(root.transform, new Vector3(x0 + i * 2, y0, 0));
                                float lx = i == 0 ? 0.5f : -0.5f;
                                Leaf(hinge, doorLower, new Vector3(lx, 0.5f, 0), i == 1);
                                Leaf(hinge, doorUpper, new Vector3(lx, 1.5f, 0), i == 1);
                                rd.AddLeaf(hinge, folded);
                            }
                            break;
                        case Dir.South:
                            if (front == null) break;
                            for (int i = 0; i < 2; i++)
                            {
                                var hinge = Hinge(root.transform, new Vector3(x0 + i * 2, y0, 0));
                                Leaf(hinge, front, new Vector3(i == 0 ? 0.5f : -0.5f, 0, 0), i == 1);
                                rd.AddLeaf(hinge, folded);
                            }
                            break;
                        case Dir.East:
                        case Dir.West:
                            if (side == null) break;
                            {
                                float x = door.Dir == Dir.East ? x0 + 0.4f : x0 + 1.6f;
                                var hinge = Hinge(root.transform, new Vector3(x, y0 + 2, 0)); // 위쪽이 경첩
                                Leaf(hinge, side, new Vector3(0, -2, 0), door.Dir == Dir.West);
                                rd.AddLeaf(hinge, lifted);
                            }
                            break;
                    }
                }
        }

        /// <summary>방 출입구 문들 (그릴 때마다 새로 만듦).</summary>
        public readonly List<RoomDoor> Doors = new List<RoomDoor>();

        /// <summary>플레이어가 c 칸에 들어왔을 때 호출 → 근처 문을 열고 나머지는 닫는다.</summary>
        public void UpdateDoors(Vector2Int c)
        {
            foreach (var d in Doors) if (d != null) d.OnPlayerCell(c);
        }

        /// <summary>모든 문을 바로 닫힌 상태로.</summary>
        public void CloseAllDoors()
        {
            foreach (var d in Doors) if (d != null) d.ResetClosed();
        }

        static Transform Hinge(Transform parent, Vector3 worldPos)
        {
            var go = new GameObject("Hinge");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            return go.transform;
        }

        static void Leaf(Transform hinge, Sprite sprite, Vector3 localPos, bool flipX)
        {
            var go = new GameObject("Leaf");
            go.transform.SetParent(hinge, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 3;
            sr.flipX = flipX;
        }

        // ───────────── 방 꾸미기 ─────────────

        void DrawRoomDecor(MapData map, Vector3 origin, System.Random rng)
        {
            var decorAt = new Dictionary<Vector2Int, Decor>();
            foreach (var d in map.Decors) decorAt[d.Cell] = d;

            foreach (var room in map.Rooms)
            {
                // 가구
                foreach (var c in room.Obstacles)
                {
                    var b0 = origin + new Vector3(c.x * 2, c.y * 2, 0); // 칸 왼쪽 아래
                    if (decorAt.TryGetValue(c, out var decor)) DrawFurniture(decor.Kind, b0, rng);
                    else DrawFurniture(DecorKind.Crates, b0, rng);
                }

                var b = room.Bounds;
                // (깔개는 없앰: 방 가운데 바닥에 무늬가 있으면 오브젝트처럼 보여서 헷갈림)

                // 벽 횃불: 북쪽 벽 앞면에 고르게, 북쪽 출입구 문틀 근처는 비움
                if (drawWallTorches)
                {
                    var frames = TorchFrames();
                    var skip = new HashSet<int>();
                    foreach (var door in room.Doors)
                        if (door.Dir == Dir.North)
                            for (int t = door.Cell.x * 2 - 1; t <= door.Cell.x * 2 + 2; t++) skip.Add(t);
                    int tiles = b.width * 2;
                    int count = Mathf.Max(1, tiles / 5);
                    for (int k = 0; k < count; k++)
                    {
                        int tx = b.xMin * 2 + Mathf.RoundToInt((k + 0.5f) * tiles / count - 0.5f);
                        if (skip.Contains(tx)) continue;
                        var go = AddSpriteGO("Wall Torch", frames[0], origin + new Vector3(tx + 0.5f, b.yMax * 2 + 0.3f, 0), 3);
                        var fb = go.AddComponent<SpriteFlipbook>();
                        fb.frames = frames;
                    }

                    // 횃불 사이에 창살 창문 (벽 타일셋 6~7줄의 아치 창문). 가끔 불빛이 새는 창문.
                    var winDark = WallSprite("windowDark", 128, 85, 16, 20);
                    var winLit = WallSprite("windowLit", 144, 85, 16, 23);
                    if (winDark != null && count >= 2 && rng.Next(3) > 0)
                        for (int k = 0; k < count - 1; k++)
                        {
                            int tx = b.xMin * 2 + Mathf.RoundToInt((k + 1f) * tiles / count - 0.5f);
                            if (skip.Contains(tx) || skip.Contains(tx + 1)) continue;
                            var w = rng.Next(4) == 0 ? winLit : winDark;
                            // 창문 윗변 = 북쪽 벽 앞면 윗변에서 5픽셀 아래
                            AddSprite("Wall Window", w, origin + new Vector3(tx + 0.5f, b.yMax * 2 + 2f - 5f / 16f, 0), 2);
                        }
                }
            }
        }

        void DrawFurniture(DecorKind kind, Vector3 b0, System.Random rng)
        {
            switch (kind)
            {
                case DecorKind.Bookshelf:
                    AddSprite("Bookshelf", rng.Next(2) == 0 ? Deco("bookA", 0, 128, 32, 32) : Deco("bookB", 32, 128, 32, 32), b0 + new Vector3(1f, 0.05f, 0), 2);
                    break;
                case DecorKind.WeaponRack:
                    AddSprite("Weapon Rack", Deco("rack", 176, 116, 32, 32), b0 + new Vector3(1f, 0.2f, 0), 2);
                    break;
                case DecorKind.Cabinet:
                    AddSprite("Cabinet", Deco("cabinet", 144, 156, 16, 20), b0 + new Vector3(0.6f, 0.6f, 0), 2);
                    AddSprite("Pot", Deco("pot", 192, 156, 16, 20), b0 + new Vector3(1.45f, 0.4f, 0), 3);
                    break;
                case DecorKind.Pillar:
                case DecorKind.LowWall:
                    break; // 구조물은 벽 타일맵에 벽으로 그려짐 (Render 의 structCells)
                case DecorKind.Barrels:
                    // 술통 2~3개를 칸 안에 모아 둠 (뒤쪽 것 먼저)
                    AddSprite("Barrel", Deco("barrel", 160, 156, 16, 20), b0 + new Vector3(0.55f, 0.75f, 0), 2);
                    AddSprite("Barrel", Deco("barrelOpen", 176, 156, 16, 20), b0 + new Vector3(1.45f, 0.7f, 0), 2);
                    if (rng.Next(2) == 0) AddSprite("Barrel", Deco("barrel", 160, 156, 16, 20), b0 + new Vector3(1f, 0.1f, 0), 3);
                    break;
                case DecorKind.Pots:
                    AddSprite("Pot", Deco("pot", 192, 156, 16, 20), b0 + new Vector3(0.6f, 0.7f, 0), 2);
                    AddSprite("Pot", Deco("potGray", 208, 156, 16, 20), b0 + new Vector3(1.4f, 0.55f, 0), 2);
                    if (rng.Next(2) == 0) AddSprite("Pot", Deco("potSmall", 81, 170, 14, 22), b0 + new Vector3(0.9f, 0.05f, 0), 3);
                    break;
                case DecorKind.Chest:
                    AddSprite("Chest", Deco("chest", 94, 93, 20, 19), b0 + new Vector3(1f, 0.3f, 0), 2);
                    break;
                case DecorKind.TorchPillar:
                {
                    // 횃불 기둥 (장식 타일셋 3~5줄, 6프레임 불꽃)
                    var frames = TorchPillarFrames();
                    var go = AddSpriteGO("Torch Pillar", frames[0], b0 + new Vector3(1f, 0.15f, 0), 3);
                    go.AddComponent<SpriteFlipbook>().frames = frames;
                    break;
                }
                default: // Crystal, Crates: 굳은 기억 결정
                    AddSprite("Memory Crystal", CrystalSprite(rng.Next(CrystalLayouts.Length)), b0 + new Vector3(1f, 0.05f, 0), 2, rng.Next(2) == 0);
                    break;
            }
        }

        // ───────────── 굳은 기억 결정 (방 벽가 장식) ─────────────
        // 기억의 조각(주울 것)은 밝은 하늘색으로 떠 있고, 장애물 결정은 어두운 보라색으로 바닥에 박혀 있어 구분된다.

        /// <summary>결정 배치: (가운데 x, 너비, 높이) 픽셀. 칸 하나 = 32×32 픽셀.</summary>
        static readonly Vector3Int[][] CrystalLayouts =
        {
            new[] { new Vector3Int(9, 8, 16), new Vector3Int(24, 8, 19), new Vector3Int(16, 10, 26) },
            new[] { new Vector3Int(27, 6, 12), new Vector3Int(8, 7, 13), new Vector3Int(14, 9, 22), new Vector3Int(21, 9, 27) },
            new[] { new Vector3Int(26, 6, 11), new Vector3Int(20, 9, 18), new Vector3Int(10, 10, 24) },
        };
        static readonly Sprite[] crystalCache = new Sprite[3];

        static Sprite CrystalSprite(int variant)
        {
            if (crystalCache[variant] != null) return crystalCache[variant];
            const int S = 32;
            Color32 outline = new Color32(30, 20, 45, 255), dark = new Color32(70, 50, 120, 255), light = new Color32(120, 95, 190, 255);
            Color32 ridge = new Color32(175, 160, 235, 255), glow = new Color32(150, 225, 255, 255);
            Color32 rock = new Color32(52, 48, 60, 255), rockDark = new Color32(30, 27, 36, 255);
            var px = new Color32[S * S];

            // 바닥에 박힌 돌 받침
            for (int x = 0; x < S; x++)
                for (int y = 0; y < S; y++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float e = Sq((fx - 16) / 14f) + Sq((fy - 3) / 4f);
                    if (e <= 1f) px[y * S + x] = fy < 1.5f || e > 0.75f ? rockDark : rock;
                }

            // 결정: 키 큰 것부터 그려서 작은 것이 앞에 오게
            var layout = (Vector3Int[])CrystalLayouts[variant].Clone();
            System.Array.Sort(layout, (a, b) => b.z.CompareTo(a.z));
            foreach (var sh in layout)
            {
                float cx = sh.x, w = sh.y, h = sh.z;
                for (int x = 0; x < S; x++)
                    for (int y = 0; y < S; y++)
                    {
                        float fx = x + 0.5f, fy = y + 0.5f;
                        if (!InShard(fx, fy, cx, w, h)) continue;
                        bool edge = !InShard(fx + 1, fy, cx, w, h) || !InShard(fx - 1, fy, cx, w, h)
                                 || !InShard(fx, fy + 1, cx, w, h) || !InShard(fx, fy - 1, cx, w, h);
                        Color32 c = edge ? outline : Mathf.Abs(fx - cx) < 0.8f ? ridge : fx < cx ? light : dark;
                        if (!edge && h > 20 && Mathf.Abs(fx - cx) < 0.8f && fy > 3 + h * 0.35f && fy < 3 + h * 0.55f) c = glow; // 안쪽 빛
                        px[y * S + x] = c;
                    }
            }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "MemoryCrystal" + variant };
            tex.SetPixels32(px);
            tex.Apply();
            crystalCache[variant] = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0f), 16f);
            return crystalCache[variant];
        }

        static float Sq(float v) => v * v;

        /// <summary>뾰족한 육각 기둥 모양 결정 안인지 (바닥 y=3).</summary>
        static bool InShard(float x, float y, float cx, float w, float h)
        {
            const float y0 = 3f;
            float hw = w * 0.5f, tip = w * 0.45f;
            if (y < y0 || y > y0 + h || Mathf.Abs(x - cx) > hw) return false;
            float top = y0 + h - tip;
            return y <= top || Mathf.Abs(x - cx) <= hw * (y0 + h - y) / tip;
        }

        Sprite[] torchFrames;
        readonly Dictionary<string, Sprite> wallSprites = new Dictionary<string, Sprite>();

        /// <summary>벽 타일셋에서 (x, 위에서 y, w, h) 영역을 스프라이트로 (피벗: 위 가운데). 벽 스프라이트가 없으면 null.</summary>
        Sprite WallSprite(string key, int x, int yTop, int w, int h)
        {
            if (wallSprites.TryGetValue(key, out var sp)) return sp;
            var tex = wallTop != null && wallTop.Length > 0 && wallTop[0] != null ? wallTop[0].texture : null;
            if (tex == null) return null;
            sp = Sprite.Create(tex, new Rect(x, tex.height - yTop - h, w, h), new Vector2(0.5f, 1f), 16f);
            sp.texture.filterMode = FilterMode.Point;
            wallSprites[key] = sp;
            return sp;
        }

        Sprite[] torchPillarFrames;

        Sprite[] TorchPillarFrames()
        {
            if (torchPillarFrames != null && torchPillarFrames[0] != null) return torchPillarFrames;
            torchPillarFrames = new Sprite[6];
            for (int i = 0; i < 6; i++) torchPillarFrames[i] = Deco("torchPillar" + i, 32 + i * 16, 36, 16, 44);
            return torchPillarFrames;
        }

        Sprite[] TorchFrames()
        {
            if (torchFrames != null && torchFrames.Length > 0 && torchFrames[0] != null) return torchFrames;
            torchFrames = new Sprite[6];
            for (int i = 0; i < 6; i++) torchFrames[i] = Deco("torch" + i, 80 + i * 16, 120, 16, 28);
            return torchFrames;
        }

        readonly Dictionary<string, Sprite> decoSprites = new Dictionary<string, Sprite>();

        /// <summary>장식 타일셋에서 (x, 위에서 y, w, h) 픽셀 영역을 스프라이트로 (기본 피벗: 발밑 가운데).</summary>
        Sprite Deco(string key, int x, int yTop, int w, int h, Vector2? pivot = null)
        {
            if (decoSprites.TryGetValue(key, out var cached) && cached != null) return cached;
            if (props == null || props.Length == 0 || props[0] == null) return null;
            var tex = props[0].texture;
            var sprite = Sprite.Create(tex, new Rect(x, tex.height - yTop - h, w, h), pivot ?? new Vector2(0.5f, 0f), 16f);
            sprite.name = "deco_" + key;
            decoSprites[key] = sprite;
            return sprite;
        }

        GameObject AddSpriteGO(string objName, Sprite sprite, Vector3 worldPos, int order)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(objectRoot, false);
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return go;
        }

        readonly Dictionary<int, Sprite> decoCache = new Dictionary<int, Sprite>();

        /// <summary>장식 타일셋(소품 스프라이트의 텍스처)에서 (col, row) 위치의 16×32 조각을 발밑 피벗 스프라이트로 만든다.</summary>
        Sprite DecorationSprite(int col, int row)
        {
            int key = col * 100 + row;
            if (decoCache.TryGetValue(key, out var cached)) return cached;
            if (props == null || props.Length == 0 || props[0] == null) return null;
            var tex = props[0].texture;
            var rect = new Rect(col * 16, tex.height - (row + 2) * 16, 16, 32);
            var sprite = Sprite.Create(tex, rect, new Vector2(0.5f, 0f), 16f);
            sprite.name = $"deco_door_{col}_{row}";
            decoCache[key] = sprite;
            return sprite;
        }

        static int PickIndex(Sprite[] list, float plainChance, System.Random rng)
        {
            if (list == null || list.Length == 0) return -1;
            if (list.Length == 1 || rng.NextDouble() < plainChance) return 0;
            return 1 + rng.Next(list.Length - 1);
        }

        static Sprite Pick(Sprite[] list, float plainChance, System.Random rng) => At(list, PickIndex(list, plainChance, rng));

        static Sprite At(Sprite[] list, int i) => list != null && i >= 0 && i < list.Length ? list[i] : null;

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;
    }
}
