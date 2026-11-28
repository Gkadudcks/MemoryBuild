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

        [Header("곁가지 끝에 놓을 물건 (나중에 기억의 조각 자리)")]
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

            bool FloorCell(int cx, int cy) => map.IsGround(new Vector2Int(cx, cy));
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

            // 검은 어둠 = 바닥에서 먼 벽 윗면 타일 중, 맵 바깥 테두리에서 "먼 타일끼리만" 이어서 닿는 것.
            // 방 사이에 갇힌 벽 덩어리 안쪽은 바깥과 이어져 있어도 판석으로 채워져 구멍처럼 보이지 않는다.
            int tMin = 2 * minC, tMaxX = 2 * maxCx + 1, tMaxY = 2 * maxCy + 1;
            var dark = new HashSet<Vector2Int>();
            var stack = new Stack<Vector2Int>();
            bool DarkCandidate(int tx, int ty) => KindAt(tx, ty) == TileKind.Top && !NearGround(tx, ty);
            for (int tx = tMin; tx <= tMaxX; tx++)
                for (int ty = tMin; ty <= tMaxY; ty++)
                    if ((tx == tMin || ty == tMin || tx == tMaxX || ty == tMaxY) && DarkCandidate(tx, ty))
                    {
                        var t0 = new Vector2Int(tx, ty);
                        if (dark.Add(t0)) stack.Push(t0);
                    }
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                foreach (var d in DirUtil.All)
                {
                    var n = t + d.Offset();
                    if (n.x < tMin || n.y < tMin || n.x > tMaxX || n.y > tMaxY) continue;
                    if (dark.Contains(n) || !DarkCandidate(n.x, n.y)) continue;
                    dark.Add(n);
                    stack.Push(n);
                }
            }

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

            // 곁가지 끝 표시 물건
            foreach (var e in map.BranchEnds)
                AddSprite("Dead End Marker", deadEndMarker, origin + new Vector3(e.x * 2 + 1f, e.y * 2 + 0.5f, 0), 2);

            // 장애물: 칸의 타일 4자리 중 몇 곳에 소품을 놓는다
            if (props != null && props.Length > 0)
            {
                foreach (var room in map.Rooms)
                    foreach (var c in room.Obstacles)
                    {
                        var spots = new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) };
                        int n = Mathf.Clamp(rng.Next(propsPerObstacle.x, propsPerObstacle.y + 1), 1, 4);
                        for (int k = 0; k < n; k++)
                        {
                            int pick = rng.Next(spots.Count);
                            var spot = spots[pick];
                            spots.RemoveAt(pick);
                            // 피벗이 발밑이므로 타일 아래쪽 가운데에 놓는다. 위쪽 줄이 뒤에 그려지도록 정렬
                            var pos = origin + new Vector3(c.x * 2 + spot.x + 0.5f, c.y * 2 + spot.y + 0.1f, 0);
                            AddSprite("Prop", props[rng.Next(props.Length)], pos, 2 + (1 - spot.y));
                        }
                    }
            }

            // 도착 문: 칸 가운데에 세로 2타일
            var goalCenter = origin + new Vector3(map.Goal.x * 2 + 1f, map.Goal.y * 2 + 1f, 0);
            AddSprite("Goal Door Lower", doorLower, goalCenter + new Vector3(0, -0.5f, 0), 2);
            AddSprite("Goal Door Upper", doorUpper, goalCenter + new Vector3(0, 0.5f, 0), 2);
        }

        public void Clear()
        {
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

        void AddSprite(string objName, Sprite sprite, Vector3 worldPos, int order)
        {
            if (sprite == null) return;
            var go = new GameObject(objName);
            go.transform.SetParent(objectRoot, false);
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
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
