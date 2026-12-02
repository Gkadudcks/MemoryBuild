using UnityEngine;
using MemoryLabyrinth.Map;

namespace MemoryLabyrinth.Play
{
    /// <summary>
    /// 시야 가림막. 맵 위에 검은 반투명 텍스처를 덮는다 (칸마다 투명도).
    /// - 플레이어를 가운데에 둔 size×size칸: 밝게 (짝수면 바깥 줄 칸은 반만 밝음 → 4×4도 가운데 정렬)
    /// - 지금 있는 방: 방 전체(벽 포함)를 어둡게 보여 줌 (roomDim)
    /// - 그 밖: 완전히 어둠
    /// 텍스처를 부드럽게(bilinear) 늘려 그려서 경계가 살짝 흐려지고, 칸이 바뀔 때 서서히 변한다.
    /// </summary>
    public class VisionFog : MonoBehaviour
    {
        [Tooltip("밝게 보이는 범위 (칸). 3 = 3×3, 4 = 4×4 (가운데 정렬, 바깥 칸은 반만)")]
        [Min(1)] public int size = 4;
        [Tooltip("지금 있는 방에서 시야 밖 부분의 어둡기 (0 = 다 보임, 1 = 완전 어둠)")]
        [Range(0, 1)] public float roomDim = 0.75f;
        [Tooltip("시야 밖 어둡기")]
        [Range(0, 1)] public float outsideDim = 1f;
        [Tooltip("밝기가 바뀌는 속도 (클수록 빠름)")]
        public float fadeSpeed = 10f;
        [Tooltip("칸 하나를 몇 픽셀로 나눌지 (짝수여야 짝수 시야가 가운데 정렬됨, 작을수록 경계가 더 흐림)")]
        [Range(2, 8)] public int pixelsPerCell = 2;
        public int sortingOrder = 100;

        const int Margin = 4; // 맵 바깥 여백 칸 (테두리 벽까지 덮기)

        MapData map;
        Texture2D tex;
        Color32[] pixels;
        float[] current, target;
        int cw, ch;
        bool dirty;

        /// <param name="origin">맵 칸 (0,0)의 왼쪽 아래 모서리 월드 좌표</param>
        public void Init(MapData m, Vector3 origin, float cellSize)
        {
            map = m;
            cw = (m.Width + Margin * 2) * pixelsPerCell;
            ch = (m.Height + Margin * 2) * pixelsPerCell;
            current = new float[cw * ch];
            target = new float[cw * ch];
            for (int i = 0; i < current.Length; i++) current[i] = target[i] = outsideDim;

            int w = cw, h = ch;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            pixels = new Color32[w * h];

            var sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, pixelsPerCell / cellSize);
            sr.sortingOrder = sortingOrder;
            transform.position = origin - new Vector3(Margin * cellSize, Margin * cellSize, 0);
            dirty = true;
            WritePixels();
        }

        /// <summary>플레이어가 c 칸에 있을 때의 목표 밝기를 정한다.</summary>
        public void SetPlayerCell(Vector2Int c)
        {
            if (map == null) return;
            for (int i = 0; i < target.Length; i++) target[i] = outsideDim;

            var room = map.RoomAt(c);
            if (room != null)
            {
                var b = room.Bounds;
                // 방 + 둘레 벽 1칸 (북쪽 벽은 그림이 높아서 2칸)
                for (int x = b.xMin - 1; x <= b.xMax; x++)
                    for (int y = b.yMin - 1; y <= b.yMax + 1; y++)
                        SetCell(x, y, roomDim);
            }

            // 플레이어 칸 가운데에서 가로·세로 size/2칸 안쪽 픽셀을 밝게
            float half = size * 0.5f;
            float pcx = (c.x + Margin + 0.5f) * pixelsPerCell, pcy = (c.y + Margin + 0.5f) * pixelsPerCell;
            float hp = half * pixelsPerCell;
            for (int py = Mathf.FloorToInt(pcy - hp); py < Mathf.CeilToInt(pcy + hp); py++)
                for (int px = Mathf.FloorToInt(pcx - hp); px < Mathf.CeilToInt(pcx + hp); px++)
                {
                    if (px < 0 || py < 0 || px >= cw || py >= ch) continue;
                    if (Mathf.Abs(px + 0.5f - pcx) <= hp && Mathf.Abs(py + 0.5f - pcy) <= hp)
                        target[py * cw + px] = 0f;
                }
            dirty = true;
        }

        void SetCell(int x, int y, float v)
        {
            int bx = (x + Margin) * pixelsPerCell, by = (y + Margin) * pixelsPerCell;
            for (int py = by; py < by + pixelsPerCell; py++)
                for (int px = bx; px < bx + pixelsPerCell; px++)
                {
                    if (px < 0 || py < 0 || px >= cw || py >= ch) continue;
                    int i = py * cw + px;
                    target[i] = Mathf.Min(target[i], v);
                }
        }

        void Update()
        {
            if (map == null || !dirty) return;
            bool moving = false;
            float step = fadeSpeed * Time.deltaTime;
            for (int i = 0; i < current.Length; i++)
            {
                if (Mathf.Approximately(current[i], target[i])) continue;
                current[i] = Mathf.MoveTowards(current[i], target[i], step);
                moving = true;
            }
            WritePixels();
            dirty = moving;
        }

        void WritePixels()
        {
            for (int i = 0; i < current.Length; i++)
                pixels[i] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(current[i] * 255f));
            tex.SetPixels32(pixels);
            tex.Apply();
        }
    }
}
