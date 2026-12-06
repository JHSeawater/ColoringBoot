# AgentScripts — 빌더 · QA · 도구

`Assets/` 밖에 두는 작업 스크립트다. C#은 MCP `run_script`(또는 CLI `unity command run_script`)로 **한 파일씩** 메모리에서 컴파일해 실행한다 — 임포트 · 도메인 리로드가 없다. 경로는 모두 프로젝트 루트 기준이다.

```
run_script(file=AgentScripts/Build/FontBuilder.cs, entry=FontBuilder.Build)
unity command run_script --file AgentScripts/QA/QaScene.cs --entry QaScene.Check
python AgentScripts/Build/ArtCheck.py ArtSource/Chapter1
```

## 규칙

- **스크립트끼리 서로 참조할 수 없다**(한 파일씩 컴파일). 공통 코드가 필요하면 각 파일에 둔다.
- **이 빌더들이 정본이다** — 보드 씬 · 레벨 에디터 씬 · 프리팹 · 스프라이트 · 폰트 · 팔레트 · 챕터 그림 에셋. 에디터나 MCP로 직접 고친 값은 다음 빌드 때 사라진다 → 빌더를 고쳐 다시 실행한다(급히 직접 고쳤다면 빌더에도 같은 수정).
- **에셋을 옮기거나 이름을 바꾸면 빌더의 경로 상수도 함께 바꾼다.** `UiTheme` · `MotionSettings` · 파스텔 · 정원 · 봄볕 팔레트는 없으면 기본값으로 새로 만들므로(사람이 고친 값 유지용), 경로가 어긋나면 기본값 에셋이 조용히 하나 더 생긴다.
- **폰트 빌더는 `Assets/Scripts/Game` · `Assets/Data`(모든 스테이지 JSON)를 하위 폴더까지 읽고 챕터 에셋(`Chapter`)의 제목 · 부제도 모으며, 로그 · 예외 메시지 · `[Tooltip]` · `[Header]` 줄은 뺀다**(2026-10-05). 화면 글자가 폰트에 없으면 게임에 □로 나온다 — `QaScene`이 씬 글자 · 스테이지 이름을 점검한다.
- Python: `pip install -r AgentScripts/requirements.txt`. Windows 표준 출력은 cp949라 스크립트가 `sys.stdout.reconfigure(encoding='utf-8')`를 부른다.

## Build/ — 다시 돌리는 빌더

| 파일 | 만드는 것 | 언제 다시 실행 | entry |
|---|---|---|---|
| `BoardSceneBuilder.cs` | 칸 · 방향 버튼 프리팹, 보드 씬(`Board.unity`), 레벨 에디터 씬, 디자인 · 연출 값 에셋(없을 때만) | 화면 구성 · `UiTheme` 값을 바꿨을 때, 폰트를 다시 만든 뒤 | `BuildPrefabs` → `BuildScene` · `BuildEditorScene`(args=`[챕터 번호]` — 레벨 에디터가 여는 · 저장하는 챕터 목록, 생략하면 1. 새 챕터를 만들 때 그 번호로 만들고 끝나면 1로 되돌린다 — 2026-11-15) (목록 순서는 `StageOrder` — 옛 `BuildCatalog`는 챕터 1 다시 짝짓기 때 지움, 2026-10-11) |
| `SpriteBuilder.cs` | `Assets/Art/Sprites` 흰색 스프라이트(색은 코드가 입힘 — `Finger`만 사용자 그림 색 그대로, 코드는 흐려짐만) | 모양을 바꿀 때 | `Build`(칸 · 테두리 · 원 · 화살표) · `BuildIcons`(자물쇠 · 별) · `BuildRound`(버튼 · 그림 테두리 · 육각 외곽선) · `BuildFinger`(따라 하기 · 힌트 손가락 — 사용자 그림 `ArtSource/UI/finger2.png`를 높이 256px로 줄이고 손끝을 pivot으로, 색 그대로. 2026-11-13) · `BuildBrush`(붓 표시 `Brush` · `BrushTip` — 미리보기 출발 끝 · 붓질 연출, 붓끝이 pivot. 2026-11-30) |
| `FontBuilder.cs` | `Dongle SDF` 고정 아틀라스(쓰는 글자만 — 동글 Bold, 2026-11-23까지 Pretendard) | 화면 문구 · 스테이지 이름을 바꿨을 때 → 뒤에 `BuildPrefabs` → `BuildScene` | `Build` · `Preview`(읽기 전용 — 모을 글자만 보여 줌) |
| `PaletteBuilder.cs` | 기본 팔레트 이름 · 파스텔 · 챕터 2~5 팔레트(정원 · 봄볕 · 바닷가 · 물가 · 단풍 · 노을 · 밤 · 눈마을) · `PaletteCatalog` | 팔레트 색 · 목록을 바꾸거나 더할 때(뒤에 `QaScene`으로 색 구분 검사)(기본 팔레트 색은 `Setup/Phase1Assets.CreatePalette`) | `Build` |
| `StageOrder.cs` | 챕터 N의 `StageCatalog` 순서 · 시험 목록 `LabCatalog`(`?lab`) · 따라 하기 `TutorialCatalog`(레슨 i ↔ `TutorialLessons`) — 시험 · 따라 하기 목록 에셋은 없으면 만듦 | 순서를 바꾸거나 스테이지를 더할 때 — 파일 안의 목록을 고친 뒤 | `SetOrder`(args=[챕터 번호]) · `SetLabOrder` · `SetTutorialOrder` |
| `EndlessPoolBuilder.cs` | 무한 모드 퍼즐 묶음 `Assets/Data/Endless/{Easy,Normal,Hard}.txt`(한 줄에 스테이지 코드, 같은 시드면 같은 묶음) — 난이도별 기준은 파일 안(2026-11-27 확정 — 난이도마다 1,000개). 줄마다 `palette`를 적는다 — 팔레트 목록(`PaletteCatalog`) 전부를 5판마다 목록 순서대로(기본은 적지 않음, 2026-11-27). 난이도마다 다른 시드(쉬움 1 · 보통 2 · 어려움 3), 다른 묶음과 거의 같은 퍼즐(모양 같고 목표 80% 이상 — 돌리거나 뒤집어서 · 기본색을 서로 바꿔서 겹쳐도, 2026-11-27)은 거름 | **출시 전에만** 다시 만든다(출시 뒤에는 파일 끝에 덧붙이기만 — `Docs/TDD.md` §4). 뒤에 `BuildScene`은 필요 없다(묶음 연결은 그대로) → EditMode `EndlessTests`로 확인 | `Build`(args=["Easy", 1000, 1] · ["Normal", 1000, 2] · ["Hard", 1000, 3] — 난이도 · 개수 · 시드, 이 순서로. 지금 묶음은 보통 · 어려움 파일 내용을 비운 뒤 만들었다 — 다른 난이도 파일과 비교해 거르므로 남은 파일에 따라 결과가 달라진다) |
| `AppIcon.py` | 앱 아이콘 · 스토어 그림(색 바퀴 — 2026-11-30 사용자 선택) — `Assets/Art/Icon/AppIconForeground.png` · `AppIconBackground.png`(Android Adaptive, 432px) · `Builds/Store/icon_512.png`(원스토어 대표 아이콘) · `Builds/Store/graphic_1024x578.png`(그래픽 이미지 — 글자는 `Dongle-Bold.ttf`) · `Builds/Store/AppsInToss/`(앱인토스 로고 600 · 썸네일 1932 × 828 — `AppsInToss/src/`의 게임 화면 캡처(2160 × 3840) 합성 · 스크린샷 636 × 1048 — 원스토어 스크린샷에 좌우 여백) | 아이콘 그림을 바꿀 때(색 · 크기는 파일 안) — 에셋 이름이 같으면 `Phase9AndroidIcon`은 다시 안 해도 된다 | `python … `(인자 없음) |
| `ArtSplit.py` | 완성 그림 한 장 → `ArtSource/ChapterN/`의 선화 · 단계 레이어 · `reference.png` · `steps.md`(+ 사람이 볼 색칠 과정 `Builds/ArtSplit/ChapterN_progress.png`). 진한 픽셀 = 선, 선으로 닫힌 영역은 색을 하나로 평탄화하고 `_source/split.json`의 기준 색 + 위치 규칙으로 단계를 정한다. 결과 레이어는 손으로 고치지 않고 `split.json`을 고쳐 다시 실행(2026-11-13). 규칙 옵션(2026-11-15): `"step": null` = 종이로 남김(넓은 흰 바탕 — 어느 단계에도 안 넣음) · `"keep": true` = 평탄화하지 않고 원래 색 그대로(그라데이션 · 선 없이 색이 둘 이상인 영역). `"rgb": [r, g, b]`(2026-11-24) = 원본에 없는 색으로 칠함(원본의 진한 색은 선이 되므로 — 챕터 1 벌 몸통 가운데 칸 검정), 좁은 `area`로 한 칸씩 고르고 맞는 영역이 없으면 실패. 검사(규칙 · 영역 · 단계마다 영역 · 선)가 모두 통과해야 파일을 쓴다 — 실패하면 폴더는 그대로 | 레이어 없이 완성 그림만 받았을 때 → 뒤에 `ArtCheck.py` → `ChapterArtExport.py` → `ChapterArtBuilder` | `python … ArtSource/ChapterN`(원본 · 설정은 `ArtSource/ChapterN/_source/` — `original.png` · `split.json`) |
| `ArtCheck.py` | (읽기 전용) 그림 파일 규격 점검 — `Docs/ArtSpec.md` §6 | 그림을 받았을 때 | `python … [원본 폴더]`(없으면 `ArtSource/Chapter1`) |
| `ChapterArtExport.py` | 점검 → 절반 크기 · 여백 자르기 → `Assets/Art/Chapters/Chapter1` + `layout.json` | 챕터 그림을 바꿀 때(다음 줄과 차례로) | `python … [원본 폴더] [출력 폴더]` |
| `ChapterArtBuilder.cs` | 스프라이트 설정(WebGL은 ASTC — 선화 4×4 · 단계 6×6, 2026-10-11) · `Assets/Data/Chapters/ChapterN/ChapterArt.asset`(그림 조각은 `Assets/Art/Chapters/ChapterN/`) | `ChapterArtExport.py` 바로 뒤 | `Build`(args=[챕터 번호]) |

## QA/ — 점검(읽기 전용이거나 에디터 플레이 중에만)

| 파일 | 하는 일 | entry |
|---|---|---|
| `QaScene.cs` | 보드 씬 셋업 전수 점검(`/qa-scene`) — 참조 누락 · 폰트(씬 글자 · 스테이지 이름이 폰트에 있는지 포함) · 팔레트 · 스테이지가 풀리는지 · 그림 단계 수 | `Check` |
| `BoardQa.cs` | 에디터 플레이 보드 QA — 실제 포인터 이벤트로 탭 · 끌기 · 버튼 · 흐름(아래 "BoardQa 사용 순서", 플레이 요령은 CLAUDE.md §3) | `Flow` · `ChooseStage` · `Press` · `SolveByDrag` · `SolveLong`(최소 수보다 많이 둬서 풂 — "완벽!" 문구 확인, 2026-11-25) · `ClearLabel` · `Drag` · `State` · `Lab`(시험 목록 열기) · `UnlockAll`(주소 `?unlock`처럼 모든 챕터 · 스테이지를 엶) · `ClearChapter`(args=`[챕터 번호, 남길 판 수]` — 그 챕터를 깬 기록을 게임의 `SaveData`로 씀, 2026-11-15) · `HintProbe`(args=`[목록으로 나갈지]` — 힌트를 누른 같은 호출 안에서 되돌리기 · 처음부터 · 끌기 · 붓질 메서드 · 힌트를 직접 불러 탐색 중 잠금을 봄, 탐색이 여러 프레임에 걸치는 판에서) · `HintStatus`(탐색 중인지 · 힌트 횟수 · 잠금, 2026-11-17) · 힌트 개수(2026-11-25): `HintSeed`(args=`[개수, 몇 분 전]` — **플레이 전**에 저장 값을 씀. `SaveData`는 `GameFlow.Start`에서 한 번만 읽는다) · `HintPull`(args=`[분]` — 플레이 중 메모리의 충전 시각을 당김, 분 단위라 버튼 글자가 바뀌는 분 경계는 그대로) · `Hints`(개수 · 남은 초 · 버튼 글자 · 저장 값) · `Saved`(args=`["Endless"]` 등 — 저장 키 값 그대로) · `SolveStep`(풀이 한 수) · `DeadStroke`(긋자마자 막히는 획) · `QuietDeadEnd`(한 획으로 가는 조용한 막다른 길) · `Lesson`(args=`[레슨 번호]` — 레슨을 바로 엶, 4 = 혼자 풀기) · 건너뛰기 확인 창: `SkipProbe`(힌트를 누른 같은 호출에서 건너뛰기 — 돌던 탐색이 버려지는지) · `EndlessWith`(args=`["AutumnPumpkin"]` — 스케치북 어려움 자리에 큰 판을 메모리에서만 끼움. 스케치북 퍼즐은 작아 탐색이 한 프레임에 끝난다) → 다른 호출에서 `PumpkinDeadEnd` · `TopHit`(args=`[q, r]` — 칸 자리의 실제 레이캐스트: 덮개가 입력을 막는지) · `Back`(Android 뒤로가기 `HandleBack` 직접 호출) · `ClearSave`(플레이 밖 — 에디터 저장 키 지움) · 리뷰 후속(2026-11-26): `DeadThenPress`(args=`[건너뛰기인지]` — 막히는 획을 긋고 물결이 끝나기 전에 힌트 · 건너뛰기를 누름: 0개일 때 막힘 띠가 가려지지 않는지, 1.5초 뒤 `Flow`) · `DragThenSkip`(끄는 중에 건너뛰기를 누르고 그 뒤에 뗌 — 창 뒤에서 획이 그어지지 않는지) · `ClockBack`(args=`[분]` — 플레이 중 기기 시계가 뒤로 간 것과 같은 상태를 만듦: 버튼 글자가 다음 프레임에 다시 맞춰지는지) 등 |
| `LevelEditorQa.cs` | 레벨 에디터 씬 플레이 QA — 칠하기 · 획 기록 · 저장 · 생성 조건 · 그림 → 시작 칸 찾기 · 붙여넣기 · 시험 플레이(2026-10-13) | `Paint` · `Record` · `Check` · `Save` · `GenerateWith` · `FindSeeds` · `Paste` · `Play` · `PlaySolve` · `PlayDeadMove` · `PlayUndo` 등 (시험 플레이 열기와 끌기는 다른 호출로) |
| `ConsoleDump.cs` | 콘솔 창의 에러를 직접 읽음(MCP 버퍼가 놓친 것까지) | `Errors` |

### BoardQa 사용 순서 (2026-11-07 CLAUDE.md에서 옮김)

- 칸 탭 · 드래그 · 방향 버튼 · 되돌리기 · 처음부터 · 상태 — 실제 포인터 이벤트 경로를 탄다. 화면 흐름: `Flow`(지금 화면 · 선택 화면 버튼 상태) · `ChooseStage` · `Press`(버튼 경로).
- 첫 화면은 타이틀이라 `Press("TitleScreen/StartButton")` → 선택 화면. 저장 키가 없으면 따라 하기 1이 열린다 — `Press("BoardScreen/BackButton")`으로 나가면 목록 · 봤음으로 저장된다. 보드 QA 전에 `ChooseStage(1)`.
- 연속 플레이: `SolveByDrag`(솔버 풀이를 실제 끌기로) → 1.5초 기다린 뒤 다음 호출에서 `Press("BoardScreen/ClearBanner/NextButton")` 반복(`run_script` 한 번에 한 스테이지씩 확인).
- 시험 목록(`?lab`)은 에디터에 주소가 없어 `Lab()`으로, 모든 챕터 열기(`?unlock`)는 `UnlockAll()`로 켠다. 앞 챕터를 깬 상태가 필요하면 `ClearChapter(n)`(마지막 판만 남기려면 `ClearChapter(n, 1)`) — 타이틀이나 목록에서 부르고, 끝나면 저장 키를 지운다.
- 호출 나누기 · 띠가 켜지는 때 · 끝난 뒤 저장 키 지우기는 `CLAUDE.md` §3 "에디터 플레이 확인".
- `BuildScene` 직후에는 씬이 "수정됨"으로 남는다(다시 저장해도 파일 차이 없음 — 표시뿐). 그대로 EditMode `run_tests`를 돌리면 테스트 러너가 "씬이 수정됨" 대화상자를 띄워 에디터가 멈춘다 → `save_scene` 뒤 `list_open_scenes`의 `isDirty: false`를 보고 돌린다(2026-11-25).

## Tools/

| 파일 | 하는 일 |
|---|---|
| `Refresh.cs` | 디스크에 직접 쓴 에셋을 임포트(`Refresh.All`) — 빌더가 참조하기 전에 |
| `RemoveStage.cs` | 스테이지를 그 챕터 목록 · 파일에서 뺌(`RemoveStage.Remove`, args=`["파일 이름"]` — 챕터 폴더에서 찾음) → 뒤에 `FontBuilder.Build` → `BuildPrefabs` → `BuildEditorScene` → `BuildScene` |
| `WebTemplate.cs` | gh-pages 웹 템플릿을 원본 `Setup/WebTemplate/ColoringBoot/`에서 `Assets/WebGLTemplates/ColoringBoot/`로 복사(`WebTemplate.Install`) — 앱인토스 SDK가 `Assets/WebGLTemplates/`를 git에서 빼므로(2026-10-11). 저장소를 새로 받았을 때 · 템플릿을 고친 뒤 · gh-pages 빌드 전 |
| `ChapterSurvey.cs` | (읽기 전용) 챕터 표 — `ChapterSurvey.Table`, args=`[챕터 번호]`. 챕터 목록 순서대로 판마다 칸 수 · 팔레트 · 최소 수 · 순서 성공률 · 막힐 칸 · 조용한 막다른 길 · 대충 풀림 · 닿는 상태와 챕터 평균(Core `Solver` · `StageMetrics` 그대로). 막히는 획(긋자마자 막히는 획의 비율 — 대충 풀림이 세지 않는 어려움, 2026-11-16)도 함께 낸다. 값이 없는 칸은 "—"와 이유(8수 이상 · 상태 초과), 평균에서 빼고 뺀 판 수를 적는다. 대충 풀림이 상태 초과면 그 판만 상한 200만으로 다시 잰다. 결과는 응답과 `Builds/ChapterSurvey/ChapterN.md`(git이 무시). 챕터 1 11판 약 3초(2026-11-15) |
| `SubjectLab.cs` | (읽기 전용) 소재 맵 후보 생성 — `SubjectLab.Generate`, args=`["vine"\|"hill"\|"sky", 후보 수, 시드]`. 소재마다 맵 모양 · 시작 색 구성 · 목표 색 구성(소재 단서)을 정해 두고 무작위 획으로 목표를 만든 뒤 막힐 수 있는 칸 30% 이상 · 최소 수 · 순서 민감도로 거름(후보마다 난이도 지표 한 줄 — 대충 풀림은 2026-10-11부터, 거르지는 않음). 결과는 `Builds/SubjectLab/<소재>.json`(git이 무시) — 고른 것을 챕터 `Stages/`에 쓴다(2026-10-11 챕터 1 덩굴 = vine 시드 1의 7번 · 언덕 = hill 시드 2의 4번 · 하늘 = sky 시드 2의 16번). 새 소재를 넣으려면 파일 안의 표에 더한다. 45초 동안 돌아 `run_script` 응답이 30초에 끊길 때가 있다 — 그래도 후보 파일은 끝까지 써진다(2026-10-11) 챕터 2 소재 8개(lawn · stone · fence · bush · lavender · ladybug · can · sunflower, 2026-11-15)와 챕터 3 소재 10개(beachsky · sea · sand · palm · gull · fish · umbrella · crab · shell · castle, 2026-11-16)를 더했고, 그림을 먼저 정하고 시작 칸만 찾는 `SubjectLab.Picture`(args=`["파일 키", "화면 이름", "팔레트", "rows", 시작 칸 최소, 최대, 최소 수 하한, 상한, 대충 풀림 하한 %, 상한 %, 후보 수, 시드]` — rows는 줄을 `/`로 나눈 글자 그림: `.` 칸 없음 · `0`~`7` 목표 색 · `A`~`G` 미리 칠한 칸)를 더했다. 챕터 2 · 3에 넣은 후보의 인자와 번호는 파일 주석에 있다. 같은 키로 다시 돌리면 후보 파일을 덮어쓴다 — 넣을 후보는 넣기 직전에 같은 인자로 다시 뽑는다. 2026-11-16 색 규칙(목표 색은 그 소재의 색 + 이미 칠한 것의 색, 아직 칠하지 않은 소재 자리는 `0` 비워 둘 칸 — `DECISIONS.md`)에 맞춰 챕터 2 튤립 · 덤불, 챕터 3 모래사장 · 하늘 · 게를 `Picture` 후보로 바꿨다(소재 표의 bush · sand · beachsky · crab은 기록으로 남음). 챕터 4 소재 10개(duskhill · maple · meadow · trail · mushroom · pumpkin · squirrel · acorn · leaves · aster, 2026-11-16) — 넣은 후보의 인자와 번호는 파일 주석. 소재 자리 조건(산은 위쪽 · 꼭지 · 줄기)을 걸면 후보가 안 나와 색 구성만 거르고 눈으로 고른다. 챕터 5 소재 8개(snowhill · smoke · roof · house · window · fir · snowman · sled, 2026-11-16) + 그림 먼저 판 셋(달 · 밤하늘 · 별) |
| `PrepaintLab.cs` | (읽기 전용) 배경 + 미리 칠한 소재 칸 후보(GDD §5 2026-10-19) — `PrepaintLab.Generate`, args=`["sky"\|"hill", 시드]` 또는 `[..., 시드, 칸 수]`(미리 칠할 칸 수 고정). 지금 챕터 판(하늘 · 언덕)의 목표 그림을 그대로 두고, 챕터 그림 속 소재 자리(앵커 — 벌 3마리 · 바구니)에서 칸 너비 1.6 안의 칸을 소재 색으로 미리 칠한 뒤(벌은 서로 떨어지게 · 바구니는 한 덩어리로) 나머지 시작 칸을 무작위로 찾고 6~7수 · 순서 ≤ 34% · 대충 풀림 ≤ 50%로 거름. 후보마다 그림 일치(앵커와의 평균 거리)를 적어 `Builds/PrepaintLab/<배경>_<시드>.json`(git이 무시). 2026-10-19 챕터 1 하늘 = sky 시드 1(벌 `(1,2) (-1,3) (2,3)`) · 언덕 = hill 시드 1(바구니 `(1,2) (2,1) (2,2)`). 2026-11-16 하늘의 벌 세 칸은 비워 둘 칸으로 바꿨다(벌은 하늘 뒤에 칠하는 소재 — 미리 칠하는 것은 이미 칠한 소재만, `DECISIONS.md`). 새 배경은 파일 안의 표에 더한다. 45초 돌아 응답이 30초에 끊기지만 파일은 끝까지 써진다 |
| `deploy-pages.sh` | `Builds/WebGL`을 gh-pages에 배포(`bash AgentScripts/Tools/deploy-pages.sh "메시지"`) — gh-pages는 커밋 하나만 두고 강제 push(`--force-with-lease`), 메시지에 빌드 바이트를 붙인다. `index.html`에 우리 템플릿 표식이 없으면(앱인토스 SDK 값이 남은 설정으로 빌드) 중단(2026-11-11) |

## Setup/ — 한 번 적용한 설정 기록

새 환경 · Unity 업그레이드 · 설정이 의심될 때 다시 본다. 이름은 적용한 Phase 그대로 둔다.

| 파일 | 적용한 것 |
|---|---|
| `Phase0ClearVolumeProfile.cs` | URP 에셋 2개의 볼륨 프로필 참조 해제(2026-09-24) |
| `Phase0WebGLSettings.cs` | WebGL Player 설정 — Decompression Fallback · Stripping High · 캔버스 540×960 · 남은 심볼 정리(`Preview` → `Apply`) |
| `Phase1Assets.cs` | TMP Essential Resources 임포트(대화상자 없이) · 기본 팔레트 색(`CreatePalette` — 다시 실행하면 덮어씀) |
| `Phase4BuildSize.cs` | 스플래시 끄기 · 안 쓰는 LiberationSans 삭제(2026-09-30) |
| `Phase7WebTemplate.cs` | 전용 웹 템플릿 · 제품 이름 "컬러링붓" · 파일 이름 해시(2026-10-03) |
| `WebTemplate/ColoringBoot/` | gh-pages 웹 템플릿 원본(index.html · 아이콘) — `Tools/WebTemplate.cs`가 `Assets/WebGLTemplates/`로 복사(2026-10-11) |
| `Phase8ChapterFolders.cs` | 데이터를 챕터 단위 폴더로 옮김 · 챕터 1 `Chapter` 에셋 만듦(2026-10-07, `Preview` → `Apply`) |
| `Phase8ProjectWideActions.cs` | 안 쓰는 프로젝트 전체 입력(`InputSystem_Actions`) 등록 해제 · 삭제(2026-10-07, `Preview` → `Apply`) |
| `Phase8Chapter1Pairing.cs` | 챕터 1 스테이지 ↔ 그림 소재 다시 짝짓기 — 스테이지 파일을 소재 이름으로 옮김(GUID 그대로) · 빠진 6개는 시험 목록으로(2026-10-11, `Preview` → `Apply` → `StageOrder`) |
| `Phase8TempChapter2.cs` | (기록용 — 2026-11-15 임시 챕터를 지움, 다시 실행하지 않는다. `GameFlow._testChapters` · `?chapters`도 없음) 임시 챕터 2 — 시험 목록의 옛 챕터 판을 `Chapters/Chapter2/Stages/Temp01~11`로 복사 · 목록 · `Chapter` 에셋(그림 = 임시 도안). 주소 `?chapters`일 때만 게임에 들어감(2026-10-11, 순서: `Setup/TempChapterArt.py`(그 폴더는 2026-11-13 지움 — 먼저 다시 만든다) → `ChapterArtExport.py ArtSource/_archive/Chapter1-temp Assets/Art/Chapters/Chapter2` → `Apply` → `ChapterArtBuilder.Build(2)` → `Apply` → `StageOrder.SetOrder(2)`) |
| `Phase8Chapters.cs` | 챕터 2~5 데이터 만들기 — `Phase8Chapters.Create`, args=`[챕터 번호, "부제"]`. `Assets/Data/Chapters/ChapterN/`에 `Stages/` · `StageCatalog` · `ChapterArt` · `Chapter`(제목 "챕터 N" · 부제)를 만든다. 이미 있으면 그대로 두고 제목 · 부제 · 연결만 맞춤(2026-11-15). `Phase8Chapters.AddStages`(args=`[챕터 번호, "후보 키:번호:파일 이름,…"]`)는 `SubjectLab` 후보를 그 챕터의 `Stages/`에 스테이지 파일로 넣는다(솔버로 다시 풀어 `minMoves` 확인 · 파일 이름이 `Assets/Data` 안에서 겹치면 넣지 않음) → 뒤에 `StageOrder.SetOrder(N)`. 같은 챕터의 같은 파일 이름은 물어보지 않고 덮어쓴다(후보 교체용) — 파일 이름이 진행 기록의 키라 출시 뒤에는 덮어쓰지 않고 새 파일 이름으로 넣는다 |
| `Phase9AndroidSettings.cs` | Android 패키지 이름 · 회사 이름 · 세로 고정(2026-11-10, `Preview` → `Apply`) |
| `Phase9AndroidIcon.cs` | Android 앱 아이콘 지정 — Adaptive 6칸에 `Assets/Art/Icon`의 배경 · 전경, 두 그림의 임포트 설정(2026-11-30, `Preview` → `Apply`. 그림은 `Build/AppIcon.py`) |
| `ArtLineFix.py` | (기록용 — 2026-11-18 한 번 실행, 다시 실행하지 않는다) 챕터 4 완성 그림(`ArtSource/Chapter4/_source/original.png`)의 끊긴 선 보정 — 왼쪽 나무 빨간 단풍의 아래 윤곽선을 가지에 이음. `--apply` 없이는 `Builds/ArtIssue/Chapter4_fixed.png`만 쓴다. 고치기 전 원본은 커밋 `5cd1b35`. 챕터 2는 같은 날 사용자가 새 그림으로 바꿨다(`DECISIONS.md` 2026-11-18) |
| `TempChapterArt.py` | 임시 도안 생성 → `ArtSource/_archive/Chapter1-temp`(보관용 · 2026-10-11부터 임시 챕터 2 그림). 그 폴더는 2026-11-13 지움(사용자) — 게임의 임시 챕터 2 조각(`Assets/Art/Chapters/Chapter2`)은 그대로이고, 원본이 다시 필요하면 이 스크립트로 만든다. 2026-11-15 임시 챕터를 지워 게임에서 쓰는 곳이 없다(기록용 — 다시 실행하지 않음) |

## 옛 이름 (2026-10-04 정리 전에는 모두 `AgentScripts/` 바로 아래)

Docs/Task.md · Docs/DevelopLog.md의 지난 기록은 옛 이름 그대로다.

| 옛 이름 | 지금 |
|---|---|
| `Phase1Sprites.cs` | `Build/SpriteBuilder.cs` |
| `Phase2Font.cs` | `Build/FontBuilder.cs` |
| `Phase4Palettes.cs` | `Build/PaletteBuilder.cs` |
| `Phase4Stages.cs` | `Build/StageOrder.cs` |
| 그 밖의 파일 | 이름 그대로 `Build/` · `QA/` · `Tools/` · `Setup/` 중 한 곳 |
| `ArtSource/chapter1_test/` | `ArtSource/Chapter1/` → 2026-11-13 `ArtSource/_archive/Chapter1-v1/`(옛 챕터 1 그림 보관) |
| `ArtSource/Chapter1/`(임시 도안) | `ArtSource/_archive/Chapter1-temp/` → 2026-11-13 삭제(`Setup/TempChapterArt.py`로 다시 만듦) |
| `ArtSource/Chapter1.png`(새 챕터 1 완성 그림) | `ArtSource/Chapter1/_source/original.png`(2026-11-13) |
