using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 스테이지별 맵 생성 설정 (전부 임시값, 칸 단위).
    /// 격자 틀 없이 시작 방에서 복도를 뻗어 나가며 맵을 키운다.
    /// 복도 끝은 방 또는 갈림길(ㅏ자 / T자 / 다갈래)이 되고, 갈림길에서 나간 갈래도 결국 모두 방으로 끝난다.
    /// maxWidth × maxHeight는 자라날 수 있는 최대 범위이고, 다 만든 뒤 실제 쓴 영역만 잘라낸다.
    /// </summary>
    [System.Serializable]
    public class StageMapSettings
    {
        public string label = "Stage";

        [Header("맵 범위 (최대, 칸)")]
        [Min(5)] public int maxWidth = 30;
        [Min(5)] public int maxHeight = 22;

        [Header("방 (시작 방 포함, 모두 직사각형)")]
        [Min(1)] public int minRooms = 3;
        [Min(1)] public int maxRooms = 3;
        public Vector2Int roomWidth = new Vector2Int(5, 7);
        public Vector2Int roomHeight = new Vector2Int(4, 6);

        [Header("방 꾸미기 (가구는 벽가에, 지나갈 수 없음)")]
        [Tooltip("방 바닥 칸 중 가구로 채울 비율")]
        [Range(0, 0.3f)] public float furnitureDensity = 0.12f;
        [Tooltip("방 하나에 놓는 가구 최대 개수")]
        [Min(0)] public int maxFurniturePerRoom = 5;

        [Header("복도 (폭 1칸)")]
        [Tooltip("복도 한 갈래의 길이 범위 (칸)")]
        public Vector2Int corridorLength = new Vector2Int(4, 8);
        [Tooltip("ㄱ자로 한 번 꺾일 확률")]
        [Range(0, 1)] public float turnChance = 0.45f;
        [Tooltip("ㄹ자로 두 번 꺾일 확률")]
        [Range(0, 1)] public float zigzagChance = 0.25f;

        [Header("갈림길 (갈라진 길은 모두 방으로 이어짐)")]
        [Tooltip("복도 끝을 방 대신 갈림길로 만들 확률")]
        [Range(0, 1)] public float junctionChance = 0.5f;
        [Tooltip("ㅏ자: 복도가 계속되고 옆으로 한 갈래")]
        [Min(0)] public float sideWeight = 1f;
        [Tooltip("T자: 들어온 복도가 양옆으로 갈라짐")]
        [Min(0)] public float tWeight = 1f;
        [Tooltip("다갈래: 한 지점에서 세 방향으로 (네 갈래)")]
        [Min(0)] public float multiWeight = 1f;
        [Tooltip("갈림길이 최소 몇 개는 있어야 하는지 (못 맞추면 다시 생성)")]
        [Min(0)] public int minJunctions = 0;
        [Tooltip("다갈래(한 길로 들어와 세 갈래로 나뉨)가 최소 몇 개는 있어야 하는지")]
        [Min(0)] public int minMultiJunctions = 0;
        [Tooltip("다 만든 뒤 가까운 복도·방끼리 추가로 이어 만드는 고리 수 (길이 다시 합쳐지는 곳)")]
        [Min(0)] public int extraLoops = 0;

        [Header("장애물 방 (방 안 구조와 장애물이 정해진 방)")]
        [Tooltip("기억의 조각 방 수 (막다른 방 가운데에 조각, 갈림길부터 흔적). AI 엔진은 조각이 정확히 3개여야 검사를 통과함")]
        [Min(0)] public int fragmentRooms = 0;
        [Tooltip("장애물 방 구성. 한 줄 = 방 하나, 여러 개를 고르면 한 방에 합쳐짐.\n" +
                 "Spike = 가시 줄 2~3개, Turret = 가운데 포탑 + 엄폐 벽, Lever = 출구 문 자리 철창 + 방 안 레버,\n" +
                 "OneWay = 조각 방 하나를 일방통행 미로로 (함께 고른 것은 미로 안에 넣음)")]
        public RoomFeature[] rooms = new RoomFeature[0];
        [Tooltip("장애물 방 크기 (가로)")]
        public Vector2Int bigRoomWidth = new Vector2Int(8, 9);
        [Tooltip("장애물 방 크기 (세로)")]
        public Vector2Int bigRoomHeight = new Vector2Int(7, 9);

        /// <summary>지나가는 장애물 방 구성 (일방통행 미로 방 제외).</summary>
        public System.Collections.Generic.List<RoomFeature> PassRooms =>
            new System.Collections.Generic.List<RoomFeature>(System.Array.FindAll(rooms ?? new RoomFeature[0], r => r != RoomFeature.None && (r & RoomFeature.OneWay) == 0));
        /// <summary>일방통행 미로 방 구성.</summary>
        public System.Collections.Generic.List<RoomFeature> MazeRooms =>
            new System.Collections.Generic.List<RoomFeature>(System.Array.FindAll(rooms ?? new RoomFeature[0], r => (r & RoomFeature.OneWay) != 0));
        /// <summary>지나가는 장애물 방 수.</summary>
        public int ObstacleRooms => PassRooms.Count;
        /// <summary>큰 방이 필요 없는 지나가는 방 수 (레버만 있는 방).</summary>
        public int SmallPassRooms => PassRooms.FindAll(r => r == RoomFeature.Lever).Count;

        public int MapWidth => maxWidth;
        public int MapHeight => maxHeight;

        public StageMapSettings() { }

        public StageMapSettings(string label, int w, int h, int minRooms, int maxRooms,
            float junctionChance, float side, float t, float multi, int minJunctions, int extraLoops, int minMulti = 0)
        {
            this.label = label;
            maxWidth = w;
            maxHeight = h;
            this.minRooms = minRooms;
            this.maxRooms = maxRooms;
            this.junctionChance = junctionChance;
            sideWeight = side;
            tWeight = t;
            multiWeight = multi;
            this.minJunctions = minJunctions;
            this.extraLoops = extraLoops;
            minMultiJunctions = minMulti;
        }

        /// <summary>
        /// 임시 스테이지 표. 고리 없음(갈래는 한 길로 들어와 끝에서 나뉨).
        /// 오브젝트를 하나씩 소개: 2 조각 → 3 가시 → 4 일방통행 미로 → 5 포탑 → 6 레버·철창,
        /// 최종은 합친 장애물 방들 (가시+포탑, 포탑+레버, 미로+가시)로 어려운 난이도.
        /// AI 엔진 조건: 조각은 정확히 3개 (스테이지 2부터).
        /// </summary>
        public static StageMapSettings[] Defaults() => new[]
        {
            //                    label     범위     방 수  갈림확률 ㅏ    T     다갈래 최소갈림 고리
            new StageMapSettings("Stage 1", 16, 14, 1, 1, 0.0f, 0f, 0f, 0f, 0, 0),
            new StageMapSettings("Stage 2", 48, 36, 5, 6, 0.8f, 1f, 1f, 1f, 1, 0) { fragmentRooms = 3 },
            new StageMapSettings("Stage 3", 56, 40, 6, 7, 0.8f, 1f, 1f, 2f, 1, 0) { fragmentRooms = 3, rooms = new[] { RoomFeature.Spike } },
            new StageMapSettings("Stage 4", 56, 40, 6, 7, 0.8f, 1f, 1f, 2f, 1, 0) { fragmentRooms = 3, rooms = new[] { RoomFeature.OneWay } },
            new StageMapSettings("Stage 5", 56, 40, 6, 7, 0.85f, 1f, 1f, 3f, 1, 0) { fragmentRooms = 3, rooms = new[] { RoomFeature.Turret } },
            new StageMapSettings("Stage 6", 56, 40, 6, 7, 0.85f, 1f, 1f, 3f, 1, 0) { fragmentRooms = 3, rooms = new[] { RoomFeature.Lever } },
            new StageMapSettings("Final",   64, 48, 9, 10, 0.85f, 1f, 1f, 3f, 2, 0, 1)
            {
                fragmentRooms = 3,
                rooms = new[]
                {
                    RoomFeature.Spike | RoomFeature.Turret,
                    RoomFeature.Turret | RoomFeature.Lever,
                    RoomFeature.OneWay | RoomFeature.Spike,
                },
            },
        };
    }
}
