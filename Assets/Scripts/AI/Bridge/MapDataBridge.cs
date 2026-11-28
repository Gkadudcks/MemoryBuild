using System.Collections.Generic;
using MemoryLabyrinth.Map;
using TeachAI.Core;
using CoreDir = TeachAI.Core.Dir;
using MapDir = MemoryLabyrinth.Map.Dir;
using V = UnityEngine.Vector2Int;

namespace TeachAI.Bridge
{
    /// <summary>
    /// 친구 맵(MapData) → AI 맵(GridMap). 변환 로직(좌표 뒤집기·전제 검사)은 Core의 GridMapFactory.FromBottomUp 에 있고,
    /// 여기서는 MapData를 읽어 넘기기만 한다.
    /// 명세: docs/ai/01-map-input-and-steps.md §2
    /// </summary>
    public static class MapDataBridge
    {
        /// <param name="objects">MapData 좌표(왼쪽 아래 기준)의 오브젝트 배치. 없으면 오브젝트 없는 맵.</param>
        /// <exception cref="System.ArgumentException">얇은 벽 전제가 깨졌거나 배치가 잘못됨 (메시지에 위치).</exception>
        public static GridMap ToGridMap(MapData map, IEnumerable<ObjectPlacement> objects = null)
        {
            if (map == null) throw new System.ArgumentNullException(nameof(map));
            return GridMapFactory.FromBottomUp(map.Width, map.Height,
                (x, y) => map.IsFloor(new V(x, y)),
                (map.Start.x, map.Start.y), (map.Goal.x, map.Goal.y),
                objects,
                (x, y, d) => !map.HasWall(new V(x, y), ToMapDir(d)));
        }

        /// <summary>Core 방향 → MapData 방향 (Up = North = +y).</summary>
        public static MapDir ToMapDir(CoreDir d)
        {
            switch (d)
            {
                case CoreDir.Up: return MapDir.North;
                case CoreDir.Right: return MapDir.East;
                case CoreDir.Down: return MapDir.South;
                default: return MapDir.West;
            }
        }

        /// <summary>MapData 좌표 → GridMap 좌표 (Y 뒤집기).</summary>
        public static Pos ToGridPos(MapData map, V c)
        {
            return new Pos(c.x, map.Height - 1 - c.y);
        }
    }
}
