# MemoryBuild
AI 학습 기반 미로 탈출 게임

## 개발 환경
- Unity **6000.6.3f1** (2D, URP)
- 에디터: VS Code

## 프로젝트 열기
1. 저장소를 클론합니다.
   ```bash
   git clone https://github.com/Gkadudcks/MemoryBuild.git
   ```
2. 아래 **외부 에셋**을 받아 지정된 경로에 넣습니다. (저장소에는 포함되어 있지 않습니다)
3. Unity Hub에서 `Add project from disk`로 폴더를 열고, `Assets/Scenes/MapGenTest.unity` 씬을 실행합니다.

## 외부 에셋
라이선스상 재배포가 금지된 에셋은 저장소에 올리지 않았습니다. 직접 받아서 아래 경로에 넣어 주세요.

| 에셋 | 제작자 | 다운로드 | 넣을 경로 |
|---|---|---|---|
| Dark Dungeon (v1.0) | brullov | https://brullov.itch.io/dark-dungeon | `Assets/Art/dark_dungeon_v1.0/` |

- 압축을 풀면 나오는 `dark_dungeon_v1.0` 폴더를 그대로 `Assets/Art/` 아래에 넣으면 됩니다.
  최종 경로 예: `Assets/Art/dark_dungeon_v1.0/dark_dungeon_v1.0/darkdungeon_tileset_walls.png`
- 경로와 파일 이름이 같아야 씬과 스크립트의 스프라이트 참조가 연결됩니다. 에셋이 없으면 맵 타일이 Missing으로 표시됩니다.

## 폴더 구조
```
Assets/
├─ Art/            외부 아트 에셋 (저장소 미포함)
├─ MapTemplates/   방 템플릿 (RoomTemplate 에셋)
├─ Scenes/         MapGenTest, SampleScene
├─ Scripts/Map/    맵 생성 (MapGenerator, MapData, MapTileRenderer 등)
└─ Settings/       URP / Input System 설정
```

## 크레딧
- Tileset: [Dark Dungeon](https://brullov.itch.io/dark-dungeon) by brullov
