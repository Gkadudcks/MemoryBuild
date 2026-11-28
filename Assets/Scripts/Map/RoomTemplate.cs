using UnityEngine;

namespace MemoryLabyrinth.Map
{
    /// <summary>
    /// 방 템플릿 에셋. Project 창 우클릭 → Create → Memory Labyrinth → Room Template 으로 만든다.
    /// 레이아웃 규칙 (첫 줄이 방의 맨 위, 1글자 = 1칸):
    ///   '.' 바닥 / 'D' 출입구 후보 바닥 / '#' 방이 아님
    /// 'D'를 하나도 안 쓰면 테두리 바닥 칸 전부가 출입구 후보가 된다.
    /// 나중에 Tilemap 기반 템플릿으로 바꿔도 RoomShape만 만들어 주면 생성기는 그대로 쓸 수 있다.
    /// </summary>
    [CreateAssetMenu(menuName = "Memory Labyrinth/Room Template", fileName = "Room_")]
    public class RoomTemplate : ScriptableObject
    {
        [TextArea(3, 10)]
        public string layout = "...\n...\n...";

        public RoomShape ToShape() => RoomShape.Parse(name, layout);
    }
}
