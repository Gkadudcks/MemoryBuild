using System;
using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 스테이지별 맵 생성 설정 (전부 임시값, 칸 단위).
    /// 격자 틀 없이 시작 방에서 복도를 뻗어 나가며 맵을 키운다.
    /// 복도 끝은 방 또는 갈림길(ㅏ자 / T자 / 다갈래)이 되고, 갈림길에서 나간 갈래도 결국 모두 방으로 끝난다.
    /// maxWidth × maxHeight는 자라날 수 있는 최대 범위이고, 다 만든 뒤 실제 쓴 영역만 잘라낸다.
    /// </summary>
    /// <summary>오브젝트 하나의 생성 규칙: 맵에 최소~최대 개, 최소를 넘는 것은 하나씩 chance 확률로.</summary>
    [System.Serializable]
    public class ObjectRule
    {
        public RoomFeature feature;
        [Min(0)] public int min;
        [Min(0)] public int max;
        [Range(0, 1)] public float chance = 0.5f;

        public ObjectRule() { }
        public ObjectRule(RoomFeature f, int min, int max, float chance) { feature = f; this.min = min; this.max = max; this.chance = chance; }

        /// <summary>이번에 놓을 개수를 굴린다. required = 그중 꼭 놓아야 하는 수 (= min).</summary>
        public int Count(System.Random rng, out int required)
        {
            required = Mathf.Min(min, max);
            int n = required;
            for (int i = required; i < max; i++) if (rng.NextDouble() < chance) n++;
            return n;
        }
    }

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
        [Tooltip("새 방을 \"지나가는 방\"(출입구 2개, 반대편으로 복도가 계속)으로 만들 확률. 장애물 방은 이런 방에 들어간다")]
        [Range(0, 1)] public float passRoomChance = 0.4f;
        [Tooltip("다 만든 뒤 가까운 복도·방끼리 추가로 이어 만드는 고리 수 (길이 다시 합쳐지는 곳)")]
        [Min(0)] public int extraLoops = 0;

        [Header("장애물 방 (방 안 구조와 장애물이 정해진 방)")]
        [Tooltip("기억의 조각 방 수 (막다른 방 가운데에 조각, 갈림길부터 흔적). AI 엔진은 조각이 정확히 3개여야 검사를 통과함")]
        [Min(0)] public int fragmentRooms = 0;
        [Tooltip("막다른 방이 모자라면 도착 방 구석에도 조각을 둔다 (방이 적은 스테이지용)")]
        public bool fragmentInGoalRoom = false;
        [Tooltip("오브젝트 생성 규칙. 오브젝트마다 맵에 최소~최대 몇 개, 최소를 넘는 것은 하나씩 확률로 생김.\n" +
                 "놓을 수 있는 방 조건(크기·문 방향 등)은 생성기가 확인하고, 최소 개수만 못 맞추면 맵을 다시 만든다.\n" +
                 "Spike = 가시 줄 방, Turret = 가운데 포탑 방, Lever = 출구 문 자리 철창 + 레버, OneWay = 조각 방을 일방통행 미로로")]
        public ObjectRule[] objectRules = new ObjectRule[0];
        [Tooltip("장애물 방 둘을 한 방으로 합칠 확률 (합칠 때마다 다시 굴림). 난이도가 높을수록 크게")]
        [Range(0, 1)] public float comboChance = 0f;
        [Tooltip("한 방에 합칠 수 있는 장애물 최대 수")]
        [Range(1, 3)] public int maxFeaturesPerRoom = 1;
        [Tooltip("(지금은 안 씀: 방을 먼저 같은 규격으로 만들고 오브젝트를 방 크기에 맞춰 넣음) 장애물 방 크기 (가로)")]
        public Vector2Int bigRoomWidth = new Vector2Int(8, 9);
        [Tooltip("(지금은 안 씀) 장애물 방 크기 (세로)")]
        public Vector2Int bigRoomHeight = new Vector2Int(7, 9);

        [Header("통로 오브젝트")]
        [Tooltip("곧은 복도에 놓는 가시 칸 묶음: 최소~최대 개수, 최소를 넘는 것은 하나씩 확률로")]
        public ObjectRule corridorSpikes = new ObjectRule { feature = RoomFeature.Spike };
        [Tooltip("일방통행 통로: 막다른 구역에서 본 길로 돌아오는 복도를 하나 더 뚫고 그 복도를 일방통행으로 (입구·출구가 정해진 통로)")]
        public ObjectRule oneWayCorridors = new ObjectRule { feature = RoomFeature.OneWay };

        /// <summary>이번 맵에 넣을 장애물 방 하나 (합친 방이면 여러 기능). Required = 최소 개수 몫이라 꼭 놓아야 함.</summary>
        public struct PlannedRoom
        {
            public RoomFeature Features;
            public bool Required;
        }

        /// <summary>
        /// 규칙대로 이번 맵의 장애물 방 구성을 굴린다 (맵을 다시 만들 때마다 새로).
        /// 1) 오브젝트마다 개수 = 최소 + (최대-최소 번 중 확률로 성공한 수)
        /// 2) comboChance 로 지나가는 방 둘을 하나로 합침 (서로 다른 기능, maxFeaturesPerRoom 까지)
        /// 3) 일방통행 미로 방도 comboChance 로 가시·포탑 하나를 미로 안에 넣음 (그 스테이지에 있는 것만)
        /// </summary>
        public void Roll(System.Random rng, System.Collections.Generic.List<PlannedRoom> pass, System.Collections.Generic.List<PlannedRoom> mazes)
        {
            pass.Clear();
            mazes.Clear();
            var allowed = RoomFeature.None;
            foreach (var rule in objectRules ?? new ObjectRule[0])
            {
                if (rule == null || rule.max <= 0) continue;
                allowed |= rule.feature;
                int n = rule.Count(rng, out int required);
                for (int i = 0; i < n; i++)
                {
                    var room = new PlannedRoom { Features = rule.feature, Required = i < required };
                    if ((rule.feature & RoomFeature.OneWay) != 0) mazes.Add(room); else pass.Add(room);
                }
            }

            // 지나가는 방 합치기 (순서를 섞어서 어떤 조합이 나올지 매번 다르게)
            for (int i = pass.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); var tmp = pass[i]; pass[i] = pass[k]; pass[k] = tmp; }
            bool merged = true;
            while (merged && pass.Count >= 2 && maxFeaturesPerRoom >= 2)
            {
                merged = false;
                if (rng.NextDouble() >= comboChance) break;
                for (int a = 0; a < pass.Count && !merged; a++)
                    for (int b = a + 1; b < pass.Count && !merged; b++)
                    {
                        var fa = pass[a].Features; var fb = pass[b].Features;
                        if ((fa & fb) != 0 || Bits(fa | fb) > maxFeaturesPerRoom) continue;
                        pass[a] = new PlannedRoom { Features = fa | fb, Required = pass[a].Required || pass[b].Required };
                        pass.RemoveAt(b);
                        merged = true;
                    }
            }

            // 미로 안에 함께 넣을 장애물
            var extras = new System.Collections.Generic.List<RoomFeature>();
            if ((allowed & RoomFeature.Spike) != 0) extras.Add(RoomFeature.Spike);
            if ((allowed & RoomFeature.Turret) != 0) extras.Add(RoomFeature.Turret);
            for (int i = 0; i < mazes.Count; i++)
                if (extras.Count > 0 && maxFeaturesPerRoom >= 2 && rng.NextDouble() < comboChance)
                    mazes[i] = new PlannedRoom { Features = mazes[i].Features | extras[rng.Next(extras.Count)], Required = mazes[i].Required };
        }

        static int Bits(RoomFeature f) { int n = 0; for (int v = (int)f; v != 0; v &= v - 1) n++; return n; }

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

        /// <summary>방 규격: 모든 방(장애물 방 포함)의 최대 크기. 최소는 최대보다 2칸 작게.</summary>
        StageMapSettings Rooms(int count, int maxW, int maxH, int junctions)
        {
            minRooms = maxRooms = count;
            roomWidth = new Vector2Int(Math.Max(5, maxW - 2), maxW);
            roomHeight = new Vector2Int(Math.Max(4, maxH - 2), maxH);
            bigRoomWidth = new Vector2Int(maxW, maxW);   // 장애물 방은 최대 크기로
            bigRoomHeight = new Vector2Int(maxH, maxH);
            minJunctions = junctions;
            return this;
        }

        /// <summary>
        /// 스테이지 표 (12/29 규격). 스테이지마다 새 오브젝트 하나 + 앞에서 배운 오브젝트는 낮은 확률로 다시.
        ///  1 조각만 · 2 가시 · 3 레버·문 · 4 일방통행 · 5 금 간 바닥(아직 없음) · 6 레이저(포탑) · 7 얼음(아직 없음)
        /// 방 수는 고정, 방 크기는 최대값까지, 복도 갈림길은 최소 개수.
        /// 조각: AI 엔진 규칙대로 항상 3개. 방이 적은 1·2스테이지는 막다른 방이 2개뿐이라 하나는 도착 방 구석에.
        /// </summary>
        public static StageMapSettings[] Defaults() => new[]
        {
            //                    label     범위     방 수  갈림확률 ㅏ    T     다갈래 최소갈림 고리 최소다갈래
            new StageMapSettings("Stage 1", 36, 30, 4, 4, 0.9f, 0f, 0f, 1f, 1, 0, 1) { fragmentRooms = 3, fragmentInGoalRoom = true }
                .Rooms(4, 7, 6, 1), // 시작 방 → 다갈래(세 갈래) → 방 3개
            new StageMapSettings("Stage 2", 40, 32, 5, 5, 0.8f, 1f, 1f, 1f, 1, 0)
            {
                fragmentRooms = 3, fragmentInGoalRoom = true,
                objectRules = new[] { new ObjectRule(RoomFeature.Spike, 1, 1, 0f) },
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 0, 2, 0.5f),
            }.Rooms(5, 7, 6, 1),
            new StageMapSettings("Stage 3", 48, 36, 6, 6, 0.8f, 1f, 1f, 1f, 1, 0)
            {
                fragmentRooms = 3,
                objectRules = new[] { new ObjectRule(RoomFeature.Lever, 1, 1, 0f), new ObjectRule(RoomFeature.Spike, 0, 1, 0.3f) },
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 0, 1, 0.4f),
            }.Rooms(6, 8, 7, 1),
            new StageMapSettings("Stage 4", 52, 40, 7, 7, 0.85f, 1f, 1f, 2f, 2, 0)
            {
                fragmentRooms = 3,
                objectRules = new[] { new ObjectRule(RoomFeature.OneWay, 1, 1, 0f), new ObjectRule(RoomFeature.Spike, 0, 1, 0.3f), new ObjectRule(RoomFeature.Lever, 0, 1, 0.3f) },
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 0, 1, 0.4f),
                oneWayCorridors = new ObjectRule(RoomFeature.OneWay, 1, 1, 0f),
            }.Rooms(7, 8, 7, 2),
            // 5: 금 간 바닥 (오브젝트 미구현) — 지금은 앞 오브젝트만 섞어서
            new StageMapSettings("Stage 5", 60, 46, 8, 8, 0.85f, 1f, 1f, 2f, 2, 0)
            {
                fragmentRooms = 3,
                objectRules = new[] { new ObjectRule(RoomFeature.Spike, 0, 1, 0.5f), new ObjectRule(RoomFeature.Lever, 0, 1, 0.5f), new ObjectRule(RoomFeature.OneWay, 0, 1, 0.5f) },
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 0, 2, 0.4f),
                oneWayCorridors = new ObjectRule(RoomFeature.OneWay, 0, 1, 0.3f),
            }.Rooms(8, 9, 7, 2),
            new StageMapSettings("Stage 6", 68, 52, 9, 9, 0.85f, 1f, 1f, 3f, 3, 0)
            {
                fragmentRooms = 3,
                // 레이저 + 가시 섞인 방이 자주 나오게: 가시 확률을 높이고 합칠 확률 70%
                objectRules = new[] { new ObjectRule(RoomFeature.Turret, 1, 2, 0.4f), new ObjectRule(RoomFeature.Spike, 0, 1, 0.7f), new ObjectRule(RoomFeature.Lever, 0, 1, 0.3f), new ObjectRule(RoomFeature.OneWay, 0, 1, 0.3f) },
                comboChance = 0.7f,
                maxFeaturesPerRoom = 2,
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 0, 2, 0.4f),
                oneWayCorridors = new ObjectRule(RoomFeature.OneWay, 0, 1, 0.3f),
            }.Rooms(9, 9, 8, 3),
            // 7: 얼음 (오브젝트 미구현) — 지금은 앞 오브젝트 전부 + 합친 방 (마지막 스테이지 난이도)
            new StageMapSettings("Stage 7", 72, 56, 10, 10, 0.85f, 1f, 1f, 3f, 3, 0)
            {
                fragmentRooms = 3,
                objectRules = new[]
                {
                    new ObjectRule(RoomFeature.Spike, 1, 2, 0.6f),
                    new ObjectRule(RoomFeature.Turret, 1, 2, 0.5f),
                    new ObjectRule(RoomFeature.Lever, 1, 1, 0f),
                    new ObjectRule(RoomFeature.OneWay, 1, 1, 0f),
                },
                comboChance = 0.8f,
                maxFeaturesPerRoom = 2,
                corridorSpikes = new ObjectRule(RoomFeature.Spike, 1, 3, 0.5f),
                oneWayCorridors = new ObjectRule(RoomFeature.OneWay, 0, 1, 0.5f),
            }.Rooms(10, 9, 8, 3),
        };
    }
}
