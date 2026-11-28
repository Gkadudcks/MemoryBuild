using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 스테이지별 맵 생성 설정 (전부 임시값, 칸 단위).
    /// 맵은 "슬롯" 격자로 나뉘고, 슬롯 하나에 방이 하나 들어가거나 비어 있다.
    /// 맵 크기 = 슬롯 수 × 슬롯 크기.
    /// </summary>
    [System.Serializable]
    public class StageMapSettings
    {
        public string label = "Stage";

        [Header("슬롯 격자")]
        [Min(1)] public int slotCols = 3;
        [Min(1)] public int slotRows = 3;
        [Tooltip("슬롯 하나의 크기(칸)")]
        public Vector2Int slotSize = new Vector2Int(10, 9);
        [Tooltip("슬롯 오른쪽·위쪽에 비워 두는 칸 수 = 이웃 방 사이 최소 거리")]
        [Min(1)] public int roomGap = 3;

        [Header("방 (시작 방 포함)")]
        [Min(1)] public int minRooms = 3;
        [Min(1)] public int maxRooms = 3;
        [Tooltip("방 크기 범위 (가로). 슬롯 가로 - roomGap 을 넘지 않음")]
        public Vector2Int roomWidth = new Vector2Int(4, 6);
        [Tooltip("방 크기 범위 (세로). 슬롯 세로 - roomGap 을 넘지 않음")]
        public Vector2Int roomHeight = new Vector2Int(3, 5);
        [Tooltip("방 템플릿을 쓸 확률. 나머지는 직사각형 방")]
        [Range(0, 1)] public float templateChance = 0.5f;

        [Header("연결")]
        [Tooltip("방을 일렬로 길게 이으려는 정도. 높을수록 갈래가 적고 길쭉한 구조")]
        [Range(0, 1)] public float chainBias = 0.4f;
        [Tooltip("트리 연결 뒤 이웃 방끼리 추가로 이을 통로 수 (길을 여러 개로 만듦)")]
        [Min(0)] public int extraLoops = 0;
        [Tooltip("통로를 일직선이나 한 번 꺾인 단순한 길로 낼 확률. 나머지는 구불구불한 길")]
        [Range(0, 1)] public float straightCorridorChance = 0.2f;
        [Tooltip("통로 경로의 랜덤함. 0 = 항상 같은 모양, 1 = 매번 다양하게")]
        [Range(0, 1)] public float corridorWinding = 0.6f;
        [Tooltip("통로가 꺾일 때 드는 비용. 클수록 꺾임이 적고 직선 구간이 길어짐")]
        [Min(0)] public float corridorTurnPenalty = 4f;
        [Tooltip("통로가 다른 방·통로와 떨어져 있어야 하는 거리 (칸). 1 = 붙지만 않으면 됨")]
        [Min(1)] public int corridorClearance = 2;

        [Header("곁가지 (통로에서 갈라져 막다른 곳으로 끝나는 길)")]
        [Min(0)] public int sideBranches = 1;
        [Tooltip("곁가지 길이 범위 (칸)")]
        public Vector2Int sideBranchLength = new Vector2Int(2, 4);

        public int MapWidth => slotCols * slotSize.x;
        public int MapHeight => slotRows * slotSize.y;

        public StageMapSettings() { }

        public StageMapSettings(string label, int cols, int rows, int minRooms, int maxRooms, int extraLoops, int sideBranches)
        {
            this.label = label;
            slotCols = cols;
            slotRows = rows;
            this.minRooms = minRooms;
            this.maxRooms = maxRooms;
            this.extraLoops = extraLoops;
            this.sideBranches = sideBranches;
        }

        /// <summary>임시 스테이지 표. 슬롯 10×9칸, 방 4~6 × 3~5칸. 스테이지가 오를수록 슬롯 수가 늘어 맵이 커진다.</summary>
        public static StageMapSettings[] Defaults() => new[]
        {
            //                    label     슬롯   방 수    고리 곁가지
            new StageMapSettings("Stage 1", 1, 1,  1,  1,  0, 0),
            new StageMapSettings("Stage 2", 2, 1,  2,  2,  0, 1),
            new StageMapSettings("Stage 3", 2, 2,  3,  3,  0, 1),
            new StageMapSettings("Stage 4", 3, 2,  4,  5,  0, 2),
            new StageMapSettings("Stage 5", 3, 3,  5,  7,  1, 2),
            new StageMapSettings("Stage 6", 4, 3,  7,  9,  1, 3),
            new StageMapSettings("Final",   4, 4, 10, 12,  2, 4),
        };
    }
}
