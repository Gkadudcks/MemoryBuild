# 01. 맵 입력과 걸음 수

## 1. AI 쪽 맵 표현 (`GridMap`)

- 칸 단위 격자. 좌표는 **왼쪽 위가 (0,0), 오른쪽이 +X, 아래쪽이 +Y** (문자 맵과 같은 방향).
- 칸 종류 `CellType`: `Floor, Wall, Exit, Fragment, Lever, Door, Laser, Spike, OneWay` (포탈 없음).
- `Tile.Param` 뜻: 레버·문 = 짝 번호(0~2) / 일방통행 = 지나갈 수 있는 방향 / 레이저 = 0턴일 때 빛줄기 방향.
- 맵 한 변은 최대 255칸 (상태 키에 좌표를 8비트로 넣기 때문). 친구 생성기의 Final(4×4 슬롯 × 10×9칸) = 40×36칸.
- 맵 바깥은 벽으로 본다.

### 문자 맵 (테스트용)

`#` 벽 `.` 바닥 `S` 시작(바닥) `E` 출구 `*` 조각 `a b c` 레버(짝 0~2) `A B C` 문(짝 0~2)
`^ > v <` 일방통행(지나갈 수 있는 방향) `x` 가시 `K L J H` 레이저(0턴 방향: 위, 오른쪽, 아래, 왼쪽)

## 2. 친구 맵(`MapData`) → `GridMap` 변환

`MapData` 좌표는 **왼쪽 아래가 (0,0), 위쪽이 +y**이고, 벽은 칸 사이 경계(`hWalls`, `vWalls`)에 있다.

| MapData | GridMap |
| --- | --- |
| `CellKind.Room`, `CellKind.Corridor` | `Floor` |
| `CellKind.Empty`, `CellKind.Obstacle` | `Wall` |
| 좌표 (x, y) | (x, H − 1 − y) |
| `Dir.North / East / South / West` | `Dir.Up / Right / Down / Left` |
| `map.Start` | `GridMap.Start` |
| `map.Goal` (도착 문) | `GridMap.Exit` (`CellType.Exit`) |

**경계 벽을 칸 벽으로 바꿔도 되는 근거**: 친구 생성기는 출입구가 아닌 곳에서 바닥끼리 붙지 않게 만든다 (통로 `IsIsolated`, 곁가지 `TouchesGround`). 그래서 "이웃한 두 바닥 칸 사이는 항상 열려 있다". 변환기는 이 전제를 **검사**하고, 어긋나면 오류를 낸다 (전제가 깨지면 변환하면 길이 새로 생기기 때문).

- Core: `GridMapFactory.FromBottomUp(w, h, isFloor, start, exit, objects)` — 좌표 뒤집기와 전제 검사는 여기서.
- Core는 경계 벽 정보를 직접 받지 않으므로, 전제 검사용으로 `isOpen(x, y, dir)` 콜백을 선택 인자로 받는다.
- Bridge: `MapDataBridge.ToGridMap(MapData, IEnumerable<ObjectPlacement>)` — `MapData`를 읽어 위 함수에 넘기기만 한다.

## 3. 오브젝트 배치 입력 (`ObjectPlacement`) — 임시 형식 (친구 쪽 형식을 따름)

```csharp
public struct ObjectPlacement
{
    public int X, Y;          // MapData 좌표 (왼쪽 아래 기준)
    public ObjectKind Kind;   // Lever, Door, OneWay, Spike, Laser, Fragment
    public int Param;         // 레버·문: 짝 0~2 / 일방통행·레이저: MapData Dir (North=0, East=1, South=2, West=3)
}
```

- 방향 값도 변환한다 (North↔Up 순서가 같아서 숫자는 그대로지만, **Y가 뒤집혀도 "위"는 화면 위**이므로 North → Up이 맞다).
- 사용자 맵(플레이어 설치)과 테스트 맵(친구 배치기) 모두 같은 형식을 쓴다.

## 4. 걸음 수 (`StepCounter`)

| 함수 | 정의 |
| --- | --- |
| `BaseTurns(map)` | 오브젝트를 모두 바닥으로 보고(벽만 있다고 보고) 시작 → 출구 최단 이동 횟수. 출구는 열려 있다고 본다. 갈 수 없으면 `-1` |
| `MaxDemoTurns(userMap)` | `BaseTurns + K × 8 + 10`, K = 사용자 맵에 놓인 학습 대상 오브젝트의 **종류** 수 (레버·문·레이저·가시·일방통행 중 있는 것) |

- `BaseTurns`가 `-1`이면 `MaxDemoTurns`는 예외를 던진다 (풀 수 없는 맵).
- 레이저 본체는 오브젝트지만 "벽만 있다고 보고"이므로 바닥으로 본다.

## 테스트

| ID | 주어진 것 | 할 일 | 기대 |
| --- | --- | --- | --- |
| MAP-01 | 문자 맵 `"#####","#S.E#","#####"` | `Parse` | 5×3, Start (1,1), Exit (3,1), (2,1) 바닥 |
| MAP-02 | 길이가 다른 줄 / 모르는 기호 / S·E 없음 / 조각 4개 | `Parse` | 각각 `ArgumentException` |
| MAP-03 | 포탈 기호 `1` | `Parse` | `ArgumentException` (포탈 제외) |
| MAP-04 | 3×2 바닥-위 격자, 아랫줄 (0,0)(1,0)만 바닥 | `FromBottomUp` | GridMap 아랫줄 (0,1)(1,1)이 바닥·출구, 윗줄은 벽 (Y 뒤집기) |
| MAP-05 | 바닥-위 시작 (1,0), 출구 (2,1), 높이 2 | `FromBottomUp` | Start (1,1), Exit (2,0) |
| MAP-06 | 이웃한 두 바닥 칸 사이 경계가 닫혀 있음 (`isOpen` false) | `FromBottomUp` | 오류 "얇은 벽" + 위치 |
| MAP-07 | `ObjectPlacement` 일방통행 Param=North, 바닥-위 (1,0) | `FromBottomUp` | 해당 칸 `OneWay`, Param = `Dir.Up` |
| MAP-08 | 오브젝트가 벽 칸 / 맵 밖 / 시작·출구 칸에 있음 / 한 칸에 두 개 / 시작·출구가 바닥이 아님 | `FromBottomUp` | 각각 오류 |
| MAP-09 | 256칸 너비 | `new GridMap` | `ArgumentException` |
| STEP-01 | `"#####","#S.E#","#####"` | `BaseTurns` | 2 |
| STEP-02 | 가운데가 닫힌 문 `#S.A.E#` (레버 없음) | `BaseTurns` | 4 (오브젝트는 바닥 취급) |
| STEP-03 | 시작과 출구가 벽으로 끊김 | `BaseTurns` | -1 |
| STEP-04 | 레버·문·가시가 놓인 사용자 맵, BaseTurns = 10 | `MaxDemoTurns` | 10 + 3×8 + 10 = 44 |
| STEP-05 | 오브젝트 없는 사용자 맵, BaseTurns = 6 | `MaxDemoTurns` | 16 |
| STEP-06 | 같은 종류 오브젝트 여러 개 (가시 3개) | `MaxDemoTurns` | 종류는 1로 셈 |
| STEP-07 | 친구 생성기 맵 (Bridge 통합, Unity 안에서) | `BaseTurns(변환 맵)` | `MapData.ShortestPath`와 같음 |
