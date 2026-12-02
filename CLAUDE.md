# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

> 2026-11-17 시작. 단계가 진행될 때마다 `(TBD)` 부분을 실제 내용으로 채운다. 작업 순서와 배경은 `Docs/Dev/01_프로젝트환경구축.md`, 전투 설계는 `Docs/Dev/02_전투뼈대설계.md`에 있다.

## Project

- 가제 미정 (세계관 문서명은 "PROJECT : VITA"). 스토리 게임에 **포인트앤클릭 탐색**과 **포켓몬식 스탯 기반 턴제 전투**(인물이 싸우고, 인조 생물은 적)를 섞은 2D 게임이다.
- 목표
  - 2027년 3월 행사용 데모 (03-22 데브캠프, 03-31 스마일게이트 공모전, 04-06 인디크래프트, 04-10 BIC)
  - 2027년 5월 전후 스토브 / itch.io / 스팀 출시
- Unity **6000.3.11f1** (Unity 6.3 LTS), URP 2D 템플릿. 새 PC에도 같은 버전을 설치한다.
- Git 루트 = Unity 프로젝트 루트. GitHub `cutesiha/PROJECTVITA`.
- 팀
  - **사용자** (팀장): 프로그래밍, 디렉팅, 기획 정리, 빌드, QA
  - **비디**: 시나리오, 캐릭터, 기획 전반 (전투 규칙 포함)
  - **두부**: 일러스트, 배경, UI 아트
  - 비디와 두부는 Git과 Unity를 모른다. 대사는 VS Code로 쓰고, GitHub Desktop으로 `dialogue` 브랜치에 올린다.
- 레퍼런스는 림버스 컴퍼니, 네가 죽어, 단간론파다. UI와 연출의 감각만 참고하고, 에셋, 레이아웃, 로고는 베끼지 않는다.
- **이전 팀 프로젝트(BlackJokerTrials)와 그 계열(Devdup, DOS, HelpDoNyang)의 코드, 프리팹, 아트, 유료 에셋은 쓰지 않는다.** 이 레포의 모든 시스템은 새로 작성한 것이다.
- 기획(스토리, 캐릭터, 전투 규칙)은 비디의 영역이다. Claude는 대신 확정하지 않고, 필요하면 질문 목록이나 양식을 만들어 사용자에게 준다.

## Commands

| Task | How |
|---|---|
| 기본 세팅 (Player Settings, TMP, 폰트, 빌드 씬) | `Tools > Project Vita > 1단계 기본 세팅 적용` (여러 번 실행해도 안전) |
| 커밋 전 Dynamic 폰트 비우기 | `Tools > Project Vita > Dynamic 폰트 비우기 (커밋 전)` |
| 씬 생성 (Yarn Project, 리소스 목록, CSV 임포트, 씬 4개, 빌드 씬) | `Tools > Project Vita > 씬 생성 (Title, Story, Exploration, Battle)`. **씬 4개를 지우고 처음부터 다시 만든다. 사용자가 Unity에서 직접 고친 내용이 전부 사라지므로, 사용자가 요청할 때만 실행한다.** 씬의 기준은 이제 씬 파일 자체다 (`Scripts/Editor/DialogueSetup.cs`는 처음 만들 때 쓴 생성기) |
| 리소스 목록 갱신 | 자동 (Art, Audio 폴더나 `Characters.csv`가 바뀌면 `Resources/AssetCatalog.asset`이 저절로 갱신됨). 수동: `Tools > Project Vita > 리소스 목록 갱신` |
| 임시 그림과 소리 만들기 | `Tools > Project Vita > 임시 그림과 소리 만들기`. 목록은 `Scripts/Editor/PlaceholderArt.cs` (소리는 이제 만들지 않는다. 실제 소리로 바꿨다). **이미 있는 파일은 건너뛴다** (최종 아트를 덮어쓰지 않음). 임시 그림의 모양을 바꾼 뒤에는 `임시 그림 다시 그리기`: 왼쪽 아래 첫 픽셀이 표식 색(86,73,84)인 파일(=이 도구가 그린 임시 그림)만 다시 그린다 |
| 임시 UI 그림 만들기 | `Tools > Project Vita > 임시 UI 그림 만들기` (씬 생성이 먼저 부른다). `Art/UI/*.png`(깎인 패널 9-slice, 아이콘, 육각형, 스캔라인 등, 흰색)와 UI 폰트 에셋. 이미 있는 파일은 건너뛴다. 두부님 UI 아트는 같은 파일 이름으로 덮어쓴다 |
| 합성 효과음 만들기 | `Tools > Project Vita > 합성 효과음 만들기`. `type_tick`, `sting_win`, `sting_lose`, `footsteps`, `footsteps_far`를 다시 만든다 (`Scripts/Editor/SoundForge.cs`. 발소리는 Kenney `step_1~4.ogg`를 이어 붙인 것) |
| 소리 출처 | `Docs/소리_출처.md` (BGM은 OpenGameArt CC0, 효과음은 Kenney CC0 + 합성). 소리를 넣거나 바꾸면 같이 고친다. 곡마다 음량은 `Data/Audio_Volume.csv` |
| 스크린샷, 캡처 | 플레이 중 F10 = 화면 모드 (보통 → 개발 표시 숨김 → UI 숨김), F12 = 스크린샷 (Shift는 2배). 저장 위치 `%USERPROFILE%/AppData/LocalLow/TeamVita/PROJECTVITA/Screenshots/` (`Runtime/UI/CaptureMode.cs`, 숨기는 오브젝트 이름 목록도 거기) |
| 에피소드 표 검사 | `Tools > Project Vita > 에피소드 표 검사` (start_node 노드 존재, next_episode, 씬 등록 확인) |
| 대사 플레이 | `Title` 씬에서 Play → `처음부터` (표의 첫 에피소드) 또는 오른쪽 `에피소드 선택 (개발용)`. `Story` 씬을 바로 Play하면 `StoryDirector.fallbackEpisodeId` (비면 첫 에피소드) |
| 에피소드 목록 | `Assets/_Project/Data/Episodes.csv`: `episode_id, display_name, unity_scene, start_node, next_episode`. 행을 추가하면 타이틀의 에피소드 버튼도 늘어난다 |
| CSV 임포트 (탐색, 전투) | 자동 (`Data/Exploration_*.csv`, `Battle_*.csv`가 바뀌면). 수동: `Tools > Project Vita > CSV 임포트 (탐색, 전투)`. 없는 Yarn 노드, 중복 id, 없는 스킬/상태이상/유닛, 효과 문법, 조건식 오류를 행 번호와 함께 경고 |
| 전투 시뮬레이터 | `Tools > Project Vita > 전투 시뮬레이터` (조우, 반복 횟수, 아군 AI 랜덤/탐욕 → 승률, 평균 라운드, 유닛별 피해, 스킬 빈도, CSV 저장). 코드에서는 `BattleSimulatorWindow.Simulate(...)` |
| 탐색, 전투 예시 | 타이틀의 개발용 에피소드 선택에서 `[예시] 탐색 확인`(ExploreTest), `[예시] 전투 확인`(BattleTest). 대사는 `Dialogue/_Example/ExploreExample.yarn`, `BattleExample.yarn` |
| 대사 테스트 러너 | `Tools > Project Vita > 대사 테스트 러너`. 노드를 누르면 그 노드부터 플레이한다 (변수는 비우고 창의 "시작 변수"를 넣음, 끝나면 원래 씬으로 돌아옴). "읽은 대사 기록 지우기" 버튼도 있다 |
| 핫리로드 | 플레이 중에 `.yarn`을 저장하면 1~2초 뒤 지금 노드(탐색이면 장소나 지도)를 처음부터 다시 연다. 게임 안에서 F5도 같다 (개발 빌드) |
| 세이브 파일 | `%USERPROFILE%/AppData/LocalLow/TeamVita/PROJECTVITA/`: `autosave.json`, `save_1~7.json`과 썸네일 `.png`, `read_lines.json`(읽은 대사). 지우면 처음 상태가 된다 |
| 테스트 | 없음 |
| 에디터 없이 컴파일 확인 | Unity가 만든 `Assembly-CSharp.csproj`는 `dotnet build`로 빌드된다. 새 `.cs`는 Unity가 csproj를 다시 만들기 전까지 빠져 있으니, 복사본 csproj에 `<Compile Include>`를 추가해서 확인한다 |

**Windows에서 Python을 실행할 때**: `python3`이나 `python`이 Microsoft Store 스텁으로 연결되어 있으면, `Python`만 출력하고 exit 49로 끝난다. 실제 설치 여부를 먼저 확인한다. 없으면 `dotnet`으로 대체하거나 사용자에게 설치를 묻는다.

## Branches

- `main`: 사용자가 관리한다. 코드, 씬, 반영이 끝난 대사가 있다.
- `ui`: UI 작업 브랜치 (2026-11-18, `main`의 4-7 커밋 위에서 시작). 사용자가 확인하고 `main`에 머지한다.
- `dialogue`: 팀원이 `Assets/_Project/Dialogue/**/*.yarn`만 커밋한다. 사용자가 `main`으로 머지하고, 작가의 `// 연출 메모`를 명령으로 바꾼다.
- `.meta`는 사용자만 커밋한다. 작가가 만든 새 `.yarn`의 `.meta`는 사용자가 Unity에서 열 때 생성된다.
- **Claude는 커밋하지 않는다.** 사용자가 GitHub Desktop으로 직접 커밋한다. 푸시, 머지, 브랜치 생성은 사용자가 요청할 때만 한다.
- Unity가 열린 작업 폴더에서 브랜치를 체크아웃하지 않는다 (에셋이 다시 임포트된다). 브랜치를 맞출 때는 `git push origin main:dialogue`처럼 포인터만 옮긴다.

## Dialogue (Yarn Spinner)

- Yarn Spinner for Unity **v3.3.2** (무료 Git 패키지, `manifest.json`에 `#v3.3.2` 태그로 고정). 올릴 때는 태그만 바꾼다. 3.3 문서는 `yarnspinner.dev/docs/unity/`에 있다 (`docs.yarnspinner.dev`는 3.2 이하).
- `.yarn` 파일은 `Assets/_Project/Dialogue/` 아래에 있다 (Yarn Spinner가 임포트하려면 Assets 안이어야 한다). `Dialogue/Dialogue.yarnproject` 하나가 `**/*.yarn`으로 이 폴더 전체를 포함하므로, 새 파일은 자동으로 들어간다.
- 예시와 문법 확인은 `Dialogue/_Example/Example.yarn` (에피소드 `Example`). 프롤로그와 챕터 1-1은 임시 대사다.
- 작가 문법
  - `화자: 대사`
  - 화자가 없으면 나레이션이고, 이름표를 숨긴다
  - 선택지는 `->`
  - 연출 메모는 `//` (주석이라 게임에 나오지 않는다)
- 노드 이름은 `{EpisodeId}_{장면}`이고 영어, 숫자, `_`만 쓴다 (예: `Prologue_Start`, `Ch1_01_Start`).
- 명령은 `Scripts/Runtime/Story/StoryCommands.cs`의 `[YarnCommand]` 정적 메서드다. Yarn이 컴파일할 때 자동 등록하고, 명령 정의를 `ProjectSettings/Packages/dev.yarnspinner/*.ysls.json`에 생성한다 (커밋한다. VS Code 확장도 이것으로 명령을 검사한다). `[ ]`는 생략 가능.

  | 명령 | 기다림 | 비고 |
  |---|---|---|
  | `<<bg 이름 [cut\|fade\|wipe] [시간]>>` | O | `none`이면 배경 지움. 기본 fade 0.6 |
  | `<<cg 이름 [cut\|fade] [시간]>>`, `<<cg off>>` | O | 스탠딩 위에 뜬다 |
  | `<<show 캐릭터 [표정] [위치] [시간]>>` | X | 위치 `left center right farleft farright`. 표정 없이 위치만 써도 됨. 이미 있으면 표정과 위치만 바꿈 |
  | `<<hide 캐릭터 [시간]>>`, `<<hide all>>` | X | |
  | `<<move 캐릭터 위치 [시간]>>` | X | |
  | `<<face 캐릭터 표정>>` | X | 줄 끝 태그 `#face:표정`도 됨 (그 줄의 화자에게 적용) |
  | `<<fade out [시간] [black\|white\|#색]>>`, `<<fade in [시간]>>` | O | 대사창까지 덮는다. fade in 뒤에 대사를 쓴다 |
  | `<<shake [세기] [시간]>>` | X | 세기 1 = 약 30px. 무대만 흔든다. 1.5 이상이면 강한 흔들림(화면 전체 일그러짐 + 무대 살짝 확대, 값은 StoryStage "흔들림"). 타격음(퍼억, 쿵)에는 2~3 |
  | `<<flash [색] [시간]>>`, `<<vignette on\|off\|0~1>>` | X | |
  | `<<bgm 이름 [페이드]>>`, `<<bgm stop [페이드]>>`, `<<sfx 이름 [볼륨]>>` | X | BGM은 에피소드가 바뀌어도 이어진다 |
  | `<<episode episode_id>>` | - | 즉시 이동 |
  | `<<wait 초>>`, `<<stop>>` | O | Yarn 내장 |
  | `<<explore 장소id>>` | - | 탐색 씬의 그 장소로 (Exploration_Location.csv) |
  | `<<battle 조우id>>` | - | 전투로. 끝나면 시작한 씬(이야기 또는 탐색 장소)으로 돌아와 win_node/lose_node 실행. BGM도 전투 전으로 |
  | `<<title>>` | - | 타이틀로 |

  - 캐릭터는 id(`Protagonist`)나 Yarn 화자 이름(`주인공`) 둘 다 된다. 표정, 배경, 소리 이름은 파일 이름이다.
  - 줄 태그 `#cutin`: 그 줄을 컷인(기울어진 보라 띠 + 큰 대사 + 얼굴)으로 먼저 보여 주고 대사창에 띄운다. 얼굴 = 캐릭터의 `cutin` 표정(`Art/Characters/{id}/{id}_cutin.png`), 없으면 실루엣. 화자 이름이 `?`로 시작하면 눈을 검열 바로 가린다. 스킵 중에는 건너뛴다.
  - 등록되지 않은 명령은 Yarn이 일반 로그만 남기므로, `StoryPresenter.RunCommand`가 경고를 띄운다.
- 작가 가이드는 `Docs/`에 있다 `(TBD)`. 문법이 바뀌면 같이 고친다.
- **Yarn 함정**
  - 나레이션 줄의 첫 `:` 앞부분은 화자 이름이 된다. 문장을 바꾸거나 `\:`로 쓴다.
  - `#`은 태그가 시작되는 기호다. 그 뒤가 잘리니 `\#`로 쓴다.
  - `[ ]`는 마크업, `{ }`는 변수다. 대사에 쓰려면 `\[`, `\{`로 쓴다.
  - 선언하지 않은 변수는 기본값이 없어서 조건문이 의도대로 동작하지 않는다. 변수는 `<<declare>>`로 선언한다.

## Architecture

`(TBD: 단계가 진행될 때마다 채운다)`
- **씬**: 모드 단위다. `Title`, `Story` (4-2, 4-4), `Exploration`, `Battle` `(TBD)`. 에피소드는 `Episodes.csv`의 `start_node`로 구분하고, 전용 씬이 필요한 에피소드만 `unity_scene` 열에 씬 이름을 쓴다 (Story 씬을 복제해서 만들고 Build Settings에 추가).
- **에피소드 흐름** (`Scripts/Runtime/Story/`)
  - `EpisodeFlow` (정적): 현재 에피소드, 씬 로드. **에피소드를 시작할 때는 항상 씬을 새로 로드한다** (Story → Story도). DialogueRunner를 중간에 멈출 필요가 없다.
  - `StoryDirector`: 씬이 뜨면 현재 에피소드의 `start_node`를 실행한다. 대사가 끝나면 `next_episode`로, 비어 있으면 타이틀로 간다.
  - `<<episode X>>`: `EpisodeFlow.TryGo` 후, 씬이 바뀌어 토큰이 취소될 때까지 기다린다 (다음 대사가 보이지 않게).
  - `GameVariables`: Yarn 변수 저장소를 `DontDestroyOnLoad`에 둔다. 씬을 다시 로드해도 변수가 유지되고, 타이틀에서 새로 시작할 때만 비운다.
  - `StoryPresenter` (`DialoguePresenterBase`): 이름표(캐릭터 색), 타이핑 효과(진행 중 클릭하면 끝까지 표시), 나레이션 모드(이름표 숨김, 본문 색), `#face:` 태그, 말하는 사람 강조, 선택지 (클릭 또는 숫자 키). 대사창과 무대의 `raycastTarget`은 꺼 둔다 (버튼 위 클릭만 넘기기에서 제외하려고). 노드에 들어갈 때 `NodeEntered` 이벤트를 낸다.
  - `StoryStage`: 무대 (배경 2장 크로스페이드, 스탠딩, CG, 비네트, 와이프, 플래시, 페이드, 흔들림). 세이브용 `GetState`/`ApplyState`.
  - `SaveSystem`: 자동 저장(슬롯 0. 노드에 들어갈 때마다, 탐색은 장소에 들어갈 때, 지도, 조사 후)과 수동 슬롯 1~7(썸네일 PNG). 에피소드, 노드(또는 장소), 변수, 무대, BGM을 저장한다. 수동 저장은 마지막 자동 저장 시점(`LastSnapshot`)을 복사하므로, **불러오면 그 노드(장소)의 처음부터** 시작한다. 전투 중에는 저장할 수 없다.
  - `EpisodeFlow.Resume(save)`: 이어하기, 슬롯 불러오기, 핫리로드가 모두 이 함수로 들어온다 (변수, 대사 기록, 스킵 초기화 후 씬 로드).
  - `DevOverlay`: 에피소드, 노드, 최근 명령을 왼쪽 위에 표시한다. F1로 숨기고, 메뉴가 열려 있으면 저절로 숨는다(썸네일에도 안 찍힘). F5는 지금 노드 다시 시작. Development Build가 아니면 꺼진다.
- **UI 방향 교체 (2026-11-26, "격리 기록물")**: 사용자가 무드 시안 UI(얇은 선, 반투명 창, 온통 보라)를 "AI 티 난다"며 버렸다. 새 레퍼런스는 SCP 문서, Angel Engine, Fear & Hunger, 로보토미, 림버스, 벅샷 룰렛. **아래 "UI" 항목의 무드 시안 설명 중 타이틀, 대사창, 설정창, 확인창, 색은 이것으로 대체됐다** (전투, 탐색 화면은 아직 옛 구조에 색만 무채색으로 바꾼 상태).
  - 규칙: 바탕은 그을린 검정과 낡은 종이색, **보라는 강조에만**(고른 항목, 마우스 올린 곳, 켜진 것, 다음 표시). 얇은 선과 깔끔한 판 대신 거친 가장자리, 종이 얼룩, 붓 자국. 글자는 균명조(`Art/Fonts/gyun`, 사용자가 넣은 폰트).
  - 화면 보정: `Art/Shaders/GrimScreen.shader` + `GrimScreen.mat` (Renderer2D의 Full Screen Pass Renderer Feature). 노이즈, 스캔라인, 줄 떨림, 색 번짐, 색 단계 줄이기, 비네팅. **값은 머티리얼 인스펙터에서 고친다.** `Runtime/UI/GrimScreen.cs`가 실행 중에 모든 캔버스를 Screen Space - Camera로 바꾼다 (Overlay 캔버스는 카메라 보정을 못 받는다. 씬 파일은 Overlay 그대로). `GrimScreen.Pulse()`로 화면을 잠깐 일그러뜨린다. 옛 `ScreenFx`의 노이즈/스캔라인 그림은 꺼 두었다.
  - 그림: `Art/GrimUI/grim_*.png` (`Editor/GrimArt.cs`가 만든 임시 그림. 있는 파일은 건너뜀). 씬 적용: `Editor/GrimUIBuilder.cs` (`Tools > Project Vita > 새 UI > 씬에 입히기`. 타이틀/설정창/확인창을 다시 만들고 대사창은 모양만 바꾼다. **손으로 고친 것이 사라지니 요청할 때만**).
  - 타이틀: 배경 사진 + 인물(가끔 얼굴이 바뀜) + 로고 + 글자 메뉴(고른 항목에 보라 붓 자국). 설정/확인창: 낡은 종이 문서(손으로 그린 체크 칸 = `UIToggleSwitch`, 굵은 먹 막대 슬라이더). 대사창: 거친 검은 판 + 종이 쪽지 이름표.
  - `UITheme`의 옛 이름(Deep, Lav, Cyan 등)은 새 색의 별칭이다. `StoryStage.standingTint`/`standingDrop`으로 스탠딩을 어둡게 누르고 아래로 내린다.
  - 임시 리소스: 배경 `ward_office/ward_hall/ward_door`(Unsplash, 출처는 `Art/Backgrounds/_credits.txt`), 캐릭터 `Victoria`(두부님 초안 8표정, 드라이브에서 받아 높이 2000으로 줄임). 확인용 에피소드 `[예시] 새 UI 확인`(GrimPreview).
  - 2차 (같은 날): 전투, 탐색 화면도 같은 모양으로 입혔다 (`Editor/GrimUIBuilderScenes.cs`. 배치와 스크립트 연결은 그대로, 그림과 글자만). 전투 = 종이 스킬 카드, 종이 적 정보, 흑백 경고 테이프 교전 배너, 종이 결과 보고서. 탐색 = 손으로 그린 동그라미 표식, 종이 지도. 화면 글자는 한국어로 (ROUND → 라운드, VICTORY → 제압 완료 등).
  - 화면 전환(`ScreenFader`): 가로 띠 14줄이 뒤섞인 순서로 꺼졌다 켜진다 + 화면 일그러짐. 선택지: 쪽지가 비뚤게 내려찍히듯 나타난다(`StoryPresenter.choiceTilt`). 타이틀 등장: 형광등 깜빡임 → 배경이 다가옴 → 인물이 다른 얼굴로 번쩍 → 메뉴에 붓 자국이 스침, 그 뒤로 가끔 불이 깜빡인다.
  - 스탠딩: 숨쉬듯 조금 오르내린다 (`StoryStage`의 breathAmount, breathPeriod, breathScale). 캐릭터별 키는 `Characters.csv`의 `stand_scale` (빅토리아 0.9).
  - 주의: 화면 보정이 어두운 회색을 검정으로 뭉갠다. 어두운 판이 보이려면 색을 0.3쯤으로 밝게 잡는다 (`PanelLight`). 레이아웃 그룹 안의 Image에 큰 그림을 넣으면 칸이 그림 크기만큼 벌어지니, 그림은 `ignoreLayout` 자식에 둔다 (행동 순서 칩).
  - 3차 (같은 날, 기획 자료 반영): 전투 배치 = 왼쪽 아래에 행동 중인 아군의 큰 뒷모습(`BattleBackFigure`, 그림은 `Art/Battle/{portrait_id}_back.png`, 없으면 `back_placeholder.png` = 사용자 스케치), 아군 카드는 명령 판 위에 가로 줄. **전투 대사**(`BattleBarks`, `Data/Battle_Bark.csv`: unit_id, situation, about, text): encounter/attack/hit/death/ally_death/kill/win/idle은 지금 나오고, join/revive/ult_ready/ult_done은 데이터만 있다(규칙 대기). **주연 6명**(Tiana, Gabriel, Ivan, Vivian, Hosea, Ronnie)을 `Battle_Unit.csv`와 `Characters.csv`에 넣었다. 스탯, 스킬, 이름표 색은 전부 임시 값이다(포지션만 문무님 표를 참고). **합류 대화**: `<<join 캐릭터>>` 다음 줄에 `<<detour {$join_talk}>>` (본문은 `Dialogue/Party/JoinTalk.yarn`, 노드 `Join_{먼저 있던 id}_{합류한 id}`, 파티 여부는 `$party_{id}`). 예시 에피소드 `[예시] 합류 대화 확인`. 대사는 디스코드 사진에서 옮겨 적은 것이라 문무님 원문과 대조가 필요하다.
  - 4차 (같은 날): **진행 상태**(`Runtime/Story/GameProgress`, 전부 Yarn 변수라 세이브에 들어간다). 퀘스트 `$quest_{id}` 0/1/2 (`<<quest start id>>`, `<<quest done id>>`, 목록은 `Data/Quest.csv`), 결속 `$bond_{id}` (`<<bond 캐릭터 양>>`), 영입 `$recruit_{id}` (`<<recruit id>>`), 엔딩 판정 `ending()` (bad → true → sad → normal → none 순서. 2026-11-23 임시 엔딩 설계 그대로이고 겹칠 때 순서는 임의다). 변수 선언은 `Dialogue/_Generated/Progress.yarn` (Quest.csv가 바뀌면 `Editor/ProgressDeclGenerator`가 다시 만든다). 전투가 끝나면 `$last_battle_hp_percent`에 남은 체력 비율이 남는다. **탐색 화면 창**: 오른쪽 위 "퀘스트"(Q, `Menus/QuestLogPanel`. 개발 빌드에서는 시작 전 퀘스트와 결속/영입/엔딩 판정도 보임), "인물"(C, `Menus/ProfilePanel`, 내용은 `Data/Profile.csv`). 창을 만드는 코드는 `Editor/GrimUIBuilderPanels.cs`. `[예시] 새 UI 확인`의 빅토리아 대사는 화면 확인용으로 임의로 쓴 것이다 (말투와 설정 미정).
  - 5차 (2026-11-27): **데모 뼈대** = 프롤로그(Story, 전투 `Demo_Prologue`) → `Ch1_01` 의뢰(Story, 이반·비비안 합류) → `Ch1_02` 현장(Exploration, 장소 `ch1_gate/ch1_hall/ch1_room`, 전투 `Demo_Ch1_Pack`, `Demo_Ch1_Boss`, 가브리엘 합류) → `Ch1_03` 귀환(Story) → 타이틀. 대사는 개발 쪽에서 쓴 **자리 채움 임시 대사**다 (`Dialogue/Prologue/Prologue.yarn`, `Dialogue/Chapter1/Ch1_0*.yarn`. 원고가 오면 노드 이름만 두고 통째로 바꾼다. 챕터 1의 "수상한 현상" 내용은 기획 미정이라 자리만 있다). 탐색 장소는 CSV 하나에 다 있어서 에피소드별로 `unlock_if`로 가린다 (데모 `$ch1_field`, 예시 `$explore_example`). **자료집**(`Menus/ArchivePanel`, 일시정지 메뉴의 "자료집", Story/Exploration/Battle 씬): 탭 = 인물(`Data/Profile.csv`), 전투 스킬(`Data/Archive_Skill.csv`: 캐릭터별 칸과 A/B 갈래. 문무님 11-26 초안을 옮긴 글이고 실제 전투와 이어져 있지 않다), 안내서(`Data/Archive_Guide.csv`: 조작, 전투 용어, 세계. `show_if`). 줄바꿈은 `|`. 만드는 코드는 `Editor/GrimUIBuilderArchive.cs` (`Tools > Project Vita > 새 UI > 자료집 만들기`). 스킬 초안 정리는 `Docs/Dev/기획정리_스킬외형_2026-11-26.md`, 기획에 보낼 질문지는 `Docs/전투시스템_질문지.txt`, `Docs/프로토타입_기획요청.txt`. 비디님: 스킬 초안에 맞춰 전투 시스템을 만들 필요 없음.
  - 7차 (2026-12-02): **프롤로그를 문무님 각본 초안(11-28)으로 교체**. 앞부분은 원문 그대로이고 연출 메모는 `// 원문:` 아래에 명령으로 붙였다. 원고가 끝난 뒤(합류 → 전투 → AfterBattle)는 자리 채움 임시 대사. 티아나, 가브리엘, 이반이 프롤로그에서 합류하고(`Demo_Prologue` 아군 3명), Ch1_01의 합류는 개발용으로 거기부터 시작할 때만 돈다. 플레이어는 구조된 ???이다. 표정 파일 이름: 평시 default, 놀람 surprised, 시큰둥 annoyed, 화남 angry. 임시 그림 목록(`PlaceholderArt`)에 플레이어블 8명 스탠딩(4표정)을 넣었다 (**`임시 그림과 소리 만들기` 메뉴를 실행해야 생긴다**). **배경과 CG는 그리지 않고 Unsplash 무료 사진을 보정해서 넣는다** (사용자 요청. 1920x1080으로 자르고 채도를 낮추고 톤을 맞춤. 화면 보정이 어두운 곳을 뭉개니 평균 밝기를 기존 ward 배경(약 45~55)에 맞춘다). `city_a_mart`, `ruins_night`, CG `prologue_creature`/`prologue_finale`이 사진이고 출처는 `Art/Backgrounds/_credits.txt`. Unsplash+(유료) 사진은 쓰지 않는다. `Profile.csv`에 `appearance`(외형) 열 (자료집 인물 탭). Yarn 문법은 Unity 없이 `Library/PackageCache/dev.yarnspinner.unity@*/Runtime/DLLs/YarnSpinner.Compiler.dll`을 참조한 콘솔 프로그램으로 컴파일해 볼 수 있다.
  - 6차 (2026-11-27): **소리**. BGM 6곡(OpenGameArt CC0)과 효과음(Kenney CC0 + `SoundForge` 합성)으로 임시 합성음을 바꿨다. 출처와 쓰는 곳은 `Docs/소리_출처.md`. 버튼 소리는 `UI/UISound`가 씬이 뜰 때 모든 Selectable에 `UISoundHook`을 자동으로 단다 (씬 수정 없음. 버튼 하나만 바꾸려면 그 버튼에 직접 달아 고친다). 창 열기/닫기는 `UIPanelAnim.openSound/closeSound`, 타이핑과 선택지는 `StoryPresenter` "소리", 전투는 `BattleController` "소리", 탐색은 `ExplorationController` "소리", 타이틀 BGM과 형광등은 `TitleMenu`. `AudioManager.PlaySfx`는 이름이 비면 조용히 넘어가고, 없는 소리는 이름마다 한 번만 경고한다. **캡처 모드**(`UI/CaptureMode`, F10/F12). 개발용 표시를 새로 만들 때는 `Debug.isDebugBuild` 대신 `CaptureMode.DevVisible`을 보고 `CaptureMode.Changed`를 들으면 캡처 때 같이 숨는다.
- **UI** (`ui` 브랜치, 2026-11-22 무드 시안으로 전면 교체. 기준 = `Docs/Dev/UI_Mood/vita_mood.html`, 브라우저로 열면 움직임까지 보인다. 1920x1080 좌표가 Unity와 같다)
  - 방향 (사용자, 비디님 확정): 사이버펑크 HUD + 약간 페르소나 느낌. **두 겹 규칙**: 평소(HUD, 대사창, HP, 분석 창)는 얇은 선과 작은 모노 라벨로 조용하게, 결정과 클라이맥스(메뉴 커서, 선택지, 에피소드 카드, 컷인, ENGAGE, 라운드, 결과)만 굵고 기울어진 판(+ 딱딱한 그림자)으로. **검열 바 모티프**(페르소나의 오려 붙인 글자 대신): 메뉴 커서, 화면 전환, 고르지 않은 선택지, 쓰러진 적 이름, 정체불명 화자의 눈.
  - 색 = "보라 1 울트라바이올렛" (`Runtime/UI/UITheme`): 진한 보라 `Deep` = 판/커서, 푸른 보라 `Violet` = 선/강조/그림자, 라벤더 `Lav` = 작은 라벨, 파랑 `Blue` = 아군 정보/정체불명 화자, 흰색 = 적(뒤집힌 색)과 큰 글자, `Alert`(분홍빨강) = 피해 숫자/피격/REC에만. 옛 이름(Cyan, Amber, Periwinkle, Danger)은 새 색의 별칭이다. 주인공 이름표 색 #7B5CFF, ??? #3FA7FF.
  - 부품: 생성은 `Editor/UIKit`(`Slab` 기울어진 판 = UISkew + Outline + Shadow, `FramePanel` 얇은 테두리 판, `Tape` 경고 테이프, `Halftone`, `Barcode`, `Stamp` 도장, `Chip`, `Brackets` 꺾쇠, `ShadowText` 그림자 글자, `MoodBackdrop` 그림이 없을 때의 보라 배경)과 `Editor/DialogueSetup`. 그림은 `Art/UI`(`UIArtGenerator`: 하프톤, 줄무늬, 바코드, 테두리, 빛, 실루엣 `ui_sil_stand`/`ui_sil_bust`/`ui_construct`, 타이틀 키 비주얼 자리 `title_kv`).
  - 실행 중 부품(`Runtime/UI/`): `UIHoverFx`(마우스 올림: 나타나기, 밀리기, 색, 테두리, 자간 + **sweep**(왼쪽부터 차오르는 판) + **shadows**(판 그림자) + `SetForced`(선택 고정)), `UIFx`(Scramble 해독, StampIn 도장, Shake, Redacted 검열 바 = TMP mark), `UIGlitch`(파랑/보라 복사본이 띠 단위로 어긋남, interval이면 자동), `UITextShadow`, `CutInPresenter`(대사 `#cutin`과 전투 스킬이 같이 씀), `UIPanelAnim`, `UIToggleSwitch`, `ConfirmDialog`, `UIToast`, `ScreenFx`(스캔라인, 노이즈, 비네트), `HudPanel`(REC + "EP.00 // 에피소드" + "LOC ████ — 배경 이름"). 애니메이션은 모두 실제 시간(`UIAnim.Run`).
  - **"AI 티" 안 나게 (2026-11-22 다듬기, 사용자 요청)**: 뜻 없는 SF 장식(2진수, 바코드, 시계, 코드 번호, ACCESSING FILE 같은 영문 머리글, 줄 번호 LOG 000)은 두지 않는다. 화면 글자는 한국어로 쓸모 있는 정보만(최근 저장, 상대 이름, 조작 키, 아군 생존 수). 안쪽 id(ALLY_A, 스킬 id, 장소 id)는 `Debug.isDebugBuild`일 때만 보인다. 한국어 글자는 한국어 폰트(`K.Text`)로, 자간 0~6 (모노 폰트에 한국어를 넣으면 자간이 벌어진다). 영문 모노 라벨은 자간을 시안의 절반(`K.Mono`가 자동). 창 제목은 굵은 한국어 + 작은 영문 꼬리표(`ConfirmDialog.WindowTitle`). 같은 뜻을 한국어와 영어로 두 번 쓰지 않는다(설정 줄, 일시정지 항목의 영문 부제 뺌).
  - 화면 전환(`Core/ScreenFader`): 기울어진 검열 바 7줄이 왼쪽부터 덮고 오른쪽으로 걷힌다 (글자 없음). 코드로 만드는 오브젝트라 모양은 파일 안 상수에서 고친다.
  - 타이틀(`Menus/TitleMenu`): 판이 미끄러져 들어오고 → 키 비주얼 → 로고 해독(VITA, 6초마다 글리치) → 메뉴가 차례로 → 검열 바 커서(마우스, ↑↓, Enter)와 도장. 왼쪽 아래 조작 안내, 오른쪽 아래 최근 기록(자동 저장의 에피소드 · 장소, 시각). 개발용 에피소드 목록은 오른쪽 위 `DEV` 버튼으로 연다 (Esc 닫기). 장식(시계, 2진수, 동기화 막대, `TitleDecor`)은 지웠다. 키 비주얼 일러스트가 오면 `Art/UI/title_kv.png`를 덮어쓰고 `TitleCanvas/Intro/KeyVisual/Body` 색을 흰색으로, Rim은 끄거나 둔다.
  - 대사창: 얇은 테두리 판(평소 겹). 이름표 = 기울어진 진한 보라 판 + [칩] + 굵은 이름, 판 그림자 = 화자 색, 화자가 바뀌면 미끄러져 들어온다. ???(이름이 ?로 시작)는 밝은 판 + 검은 글자. 오른쪽 위 AUTO/SKIP/LOG/MENU, 오른쪽 아래 ▸(다음).
  - 선택지(`Story/ChoiceOptionView`): 오른쪽이 어두워지고 뒤판이 깔린 뒤 선택지가 날아든다. 고르면 흰 판 + SELECTED, 나머지는 REDACTED. `StoryPresenter.choiceResultTime`(0.65초) 동안 보여 준다.
  - 에피소드 카드(`Story/EpisodeTitleCard`): 에피소드를 처음 시작할 때만(이어하기, 전투 복귀, 핫리로드 제외). EPISODE {행 번호} + display_name + CLASSIFIED 도장 → 검열 바로 덮으며 사라짐. 끄려면 `showOnEpisodeStart`.
  - 설정: 텍스트 속도, 오토 속도, 읽은 대사만 스킵, 스캔라인, 노이즈, 화면 흔들림(끄면 `<<shake>>`와 전투 흔들림 없음), 전체 화면, BGM, 효과음.
  - 시안의 HUD 중 신호/배터리 수치는 세계관 설정이 필요해서 뺐다. 검열 바 모티프는 임시이고 세계관 단어는 쓰지 않았다.
  - 씬은 2026-11-22에 씬 생성 메뉴 대신 **제자리 수정**(MCP)으로 바꿨다. 생성기 코드(DialogueSetup, UIKit, ExplorationUIBuilder)도 같은 모양으로 고쳐 두었다.
- **편의 기능** (4-7, `Scripts/Runtime/Story/`, `Menus/`)
  - `DialogueModes`: 오토(A, 설정의 오토 속도), 스킵(Tab, **읽은 대사만**. 처음 보는 대사, 선택지, 대화 끝, 씬 전환에서 멈춤), 빨리감기(Ctrl 누르는 동안, 안 읽은 대사도. 선택지에서 멈춤). 스킵 중에는 `GamePause.SetSpeed(6)`으로 트윈과 `<<wait>>`도 빨라진다. 오토는 씬이 바뀌어도 유지, 타이틀에서 꺼짐.
  - `ReadLines`: 읽은 줄 = Yarn 줄 id + 본문 해시. 작가가 대사를 고치면 그 줄은 다시 "안 읽음"이 된다. 게임 전체에 하나 (`read_lines.json`).
  - `Backlog`(내용, 최근 300개, 씬이 바뀌어도 유지, 새 게임/불러오기에서 비움) + `BacklogPanel`(L, 휠 위로, 로그 버튼, 일시정지 메뉴의 "대사 기록"). 닫기: 오른쪽 클릭, L, Esc, 맨 아래에서 휠 아래로.
  - `DialogueQuickMenu`: 대사창 오른쪽 위의 로그/오토/스킵 버튼과 단축키. 대사창의 자식이라 대사가 없으면 숨는다.
  - `SaveSlotPanel` + `SaveSlotCard`: 타이틀의 불러오기, 일시정지의 저장/불러오기. 덮어쓰기와 게임 중 불러오기는 한 번 더 눌러야 실행된다. 썸네일은 일시정지 메뉴를 열기 직전에 `Core/ScreenThumbnail`로 찍는다 (0.3초 안에 못 찍으면 썸네일 없이 연다).
  - `DialogueTest`: 노드 테스트(`Run`: 노드 이름으로 에피소드를 추측해서 그 씬에서 실행, 못 찾으면 임시 에피소드 `_NodeTest`로 Story 씬에서 실행하고 끝나면 타이틀)와 핫리로드(`ReloadCurrent`: `LastSnapshot`으로 `Resume`. 씬을 다시 로드하므로 새로 컴파일된 Yarn이 들어온다). 에디터 쪽은 `Editor/DialogueTestRunnerWindow`, `Editor/YarnProjectAutoRefresh`(플레이 중 `.yarn` 수정 시각을 1초마다 보고 직접 임포트 → Yarn 프로젝트가 다시 컴파일되면 게임에 알림).
  - 일시정지 메뉴: 계속하기, 대사 기록(전투 씬에는 없음), 저장, 불러오기, 설정, 타이틀로, 게임 종료. Esc는 위에 열린 것부터 닫는다 (슬롯 → 설정 → 대사 기록 → 메뉴).
- **공용** (`Scripts/Runtime/Core/`)
  - `CsvTable`: BOM, 따옴표, CRLF 처리, 4행부터 데이터. 4-5 임포터도 이것을 쓴다.
  - `AssetCatalog` (`Resources/AssetCatalog.asset`): 이름 → 그림/소리/캐릭터. `Editor/AssetCatalogBuilder`가 폴더를 감시해서 자동으로 채운다. 캐릭터 = `Data/Characters.csv` (`character_id, yarn_name, name_color`) + `Art/Characters/{id}/{id}_{표정}.png`.
  - `AudioManager` (DontDestroyOnLoad): BGM 크로스페이드, 효과음. `ScreenFader` (DontDestroyOnLoad): 씬 전환 페이드.
  - `GameSettings` (PlayerPrefs: 음량, 텍스트 속도 1~10, 창 모드), `GamePause` (timeScale 0, 대사 입력 차단), `Tween` (DOTween 대신 쓰는 Awaitable 트윈), `UISkew` (UI 평행사변형).
- **메뉴** (`Scripts/Runtime/Menus/`): `TitleMenu` (처음부터, 이어하기, 설정, 종료, 개발용 에피소드 선택), `PauseMenu` (Esc 또는 오른쪽 위 버튼), `SettingsPanel` (타이틀과 일시정지 공용).
- **탐색** (`Scripts/Runtime/Exploration/`, Exploration 씬): 지도 → 장소 → 오브젝트 클릭 → Yarn 노드 → 탐색으로 복귀. 대사 UI와 무대는 Story와 같은 것(`BuildDialogueScene`).
  - 데이터: `Exploration_Location.csv` (location_id, display_name, background, enter_node, unlock_if), `Exploration_Object.csv` (object_id, location_id, display_name, node, show_if, once, area, encounter_id) → `Resources/ExplorationData.asset`
  - **클릭 영역은 문서의 장소 프리팹 대신 CSV `area` 열**(`x y 너비 높이`, 1920x1080, 왼쪽 위 기준)로 정한다. 개발 빌드에서는 영역이 옅게 보인다. 마커는 영역 가운데에 뜬다.
  - 조건(`unlock_if`, `show_if`)은 Yarn식 (`Story/YarnCondition.cs`: `$a and not $b`, `$day >= 2`, `==`, 괄호). 선언 초기값도 읽는다.
  - 자동 변수: `$오브젝트id_seen`(대사가 끝나면), `$장소id_visited`(처음 들어갈 때). 임포터가 `Dialogue/_Generated/Exploration.yarn`에 선언을 만든다 (다른 파일에서 또 declare하면 중복 오류).
  - enter_node는 처음 들어갈 때 한 번만. once 오브젝트는 조사 후 사라짐. encounter_id가 있으면 대사 뒤 [전투 시작] 버튼(또는 Enter)을 눌러 전투.
  - 에피소드의 unity_scene이 Exploration이면 start_node를 먼저 실행하고 지도를 보여 준다. 나갈 때는 대사에서 `<<episode>>`, `<<explore>>`, `<<battle>>`, `<<title>>`.
  - 화면 (`ui` 브랜치, 다른 AI의 시안 `explore-b-click.html`):
    - 마커: `ExplorationHotspot`. CSV area 가운데에 육각형 + 마름모 + 맥동 테두리를 두고, 마우스를 올리면 이름표(한국어)가 나온다. 상태는 보통(보라/라벤더), 위험(encounter_id가 있음, 분홍빨강), 조사함(흐림) 세 가지. 탐색 화면은 무드 시안에 없어서 공용 부품과 두 겹 규칙으로 맞췄다.
    - 지도: `ExplorationMapPanel`. 장소 화면 위에 창으로 뜬다 (MAP 버튼, M, 일시정지 메뉴의 "지도". Esc나 X로 닫음). 노드(`ExplorationMapNode`)는 씬의 `ExplorationMap/Window/Body/Board/Nodes`에 장소마다 미리 놓여 있고 `locationId`로 이어진다. **위치는 씬에서 끌어서 옮긴다.** 새 장소는 노드를 복제해서 locationId를 적는다 (안 놓으면 자동 배치). 지금 장소("현재 위치")에서 다른 장소로 점선이 뻗는다. 안 가 본 곳은 NEW. 노드 아래 영문 id는 개발 빌드에서만.
    - 이동: `ExplorationTravelFx` (어두워짐 + "이동 중 — 장소" + 막대, 어두운 동안 배경 교체) → "도착" 알림.
    - `ExplorationCallouts`: 조사하는 동안 대사창 오른쪽 위에 [조사] 이름(위험이면 [경고]), 전투가 있는 대상이면 대사 뒤 "적과 마주쳤다" + 흰 기울어진 판 [▸ 전투 시작](분홍 그림자, 마우스를 올리면 진한 보라 판이 차오름). 이 부분만 다시 만들려면 `ExplorationUIBuilder.RebuildCallouts()`.
    - HUD 둘째 줄은 "에피소드 // 장소" (`HudPanel.SetLocation`). 왼쪽 아래 조작 안내 ("클릭 조사 · M 지도").
    - 시안과 다른 점: 조사 결과는 팝업 대신 대사창에 나온다 (캐릭터, 선택지, 연출 명령을 그대로 쓰려고). 자원 바(물, 식량, 부품, 데이터)와 이동 비용, 잠긴 장소 표시는 기획이 없어서 뺐다. 시안의 세계관 단어(먼지세계 등)는 쓰지 않았다.
    - 처음 만든 코드는 `Editor/ExplorationUIBuilder` (`ApplyToExplorationScene`은 기존 씬에서 탐색 UI만 다시 만든다. 손으로 고친 탐색 UI가 사라지므로 요청할 때만).
  - 세이브: 장소에 들어갈 때와 조사 후 (scene=Exploration, location). 이어하기는 그 장소로.
- **전투** (`Scripts/Runtime/Battle/`, Battle 씬, 문서 02)
  - `BattleCore`: 순수 C#. `Start()` → `RunRound(아군 행동)` → `TakeEvents()`. 아군 행동이 null이면 `Rules.AllyAI`가 고른다 (자동 전투, 시뮬레이터). 난수는 `System.Random(seed)` 하나.
  - 교체 가능한 규칙 (`BattleRules`): `ITurnOrderRule`(속도순), `IDamageFormula`(포켓몬식), `IWinCondition`(전멸), `IActionResolver`(순서대로), `IUnitAI`(가중치 랜덤, 탐욕). 스탯 이름(hp, atk, def, spd), 출전 인원 3, 라운드 제한 99도 여기. `TODO(규칙 대기)`
  - 데이터: `Battle_Stat`, `Battle_Unit`(스탯 열 = stat_id), `Battle_Skill`, `Battle_Status`, `Battle_TypeChart`, `Battle_Encounter` → `Resources/BattleDatabase.asset`
  - 효과 문법: `Damage(power)` `FixedDamage(n)` `PercentDamage(n)` `Heal(n%)` `ApplyStatus(id,턴,확률%)` `RemoveStatus(id)` `ModifyStat(stat,단계)` `ChangeGauge(id,양)` `SkipTurn()`을 `;`로 잇는다. 앞에 `self:`(사용자), `other:`(OnHit의 공격자). 쉼표가 있으니 CSV 칸을 따옴표로 감싼다.
  - **공용 부품 (2026-11-27, 규칙과 상관없이 쓰일 것만)**: 효과 `Shield(n% 또는 n)` 보호막(피해를 체력보다 먼저 받음), `Taunt(턴)` 도발(상대의 단일 공격이 이 유닛만 노림), `Evade(횟수)` 회피(상대의 공격 스킬을 통째로 피함), `Revive(n%)` 부활(대상 `single_down_ally`), `TurnShift(칸)` 차례 당기기(음수면 미루기). **차례 방식** `BattleRules.Mode`: `Round`(지금 기본값, 라운드마다 속도순) / `Timeline`(행동 순서 줄이 계속 돌아가고 빠른 유닛이 더 자주 행동. 다음 시각 = `TimelineBase / 속도`). Battle 씬 BattleController의 `turnMode`와 전투 시뮬레이터의 "차례 방식"에서 고른다. Round에서 `TurnShift`는 이번 라운드의 남은 순서 안에서만 움직인다 (이미 행동했으면 효과 없음). 보호막 경감 절반, 회피 불가 공격, 부활 후 즉시 행동처럼 기획 초안에만 있는 규칙은 넣지 않았다. 확인용으로 주연 5명의 스킬 한 칸씩을 새 스킬로 바꿨다 (`Guardian_Stance`, `Pressing_Strike`, `Pinning_Shot`/`Sidestep`, `Cover_Field`, `Field_Revive`. 전부 임시). 조사는 `Josa.IGa(이름)`처럼 쓴다 (`BattleCore.cs`).
  - **공용 부품 2차 (2026-12-02)**: `Battle_Skill.csv`에 `cooldown`(재사용 대기 시간, 자기 차례 기준. 쓴 차례의 감소가 끝난 뒤에 건다)과 `kind`(`basic` = 일반 공격) 열. 효과 `ExtraTurn(n)` 추가 행동 (추가 행동은 행동만 한 번 더 한다: 턴 시작/끝 상태이상, 지속 턴, 대기 시간 감소 없음. 라운드 행동으로 세지 않는다. **Round 방식에서는 AI가 고른다**. Timeline에서는 플레이어가 고른다). 상태이상 trigger `passive`(걸려 있는 동안 늘) / `on_apply` / `on_expire`와 `kind`(`debuff`면 면역이 막는다). 상시 보정 효과 `DamageDealt(%)` `DamageTaken(%)` `HealTaken(%)` `BasicMiss(%)` `CritChance(%)` `Immune()`는 passive 상태이상에만 쓴다 (`Unit.Modifier`). 상태이상의 `Damage(n)`는 **건 유닛의 능력치**로 계산한다 (`StatusInstance.Source`). 기획 공통 정의(12-02 정리)대로 기절, 치유 감소, 부상, 혼란, 감전, 실명, 출혈, 면역, 주목을 `Battle_Status.csv`에 넣었다 (턴 수와 위력은 임시). 치명타 기준 `BattleRules.CritChancePercent/CritDamagePercent` = 20/150 (문무님 공통 기준). 확인용 임시 스킬(Second_Wind, Bleed_Cut, Shock_Round, Blinding_Flash, Immunize, Mark_Prey, Confuse_Howl, Hamstring, Sap_Wound)을 주연과 데모 적에게 한 칸씩 넣었다. 벤자민, 수지, 마리카 전투 유닛도 임시 값으로 있다. 로직 검사는 스크래치 테스트(BattleCore.cs + BattleData.cs만 링크한 콘솔 프로젝트, BattleDatabase는 Unity 없는 복사본)로 했다.
  - 스킬 비용 = 게이지(`cost_kind`), 게이지 처음 값은 같은 이름의 스탯. 상태이상 트리거: turn_start, turn_end, on_hit, on_act.
  - `BattleController` + `BattleUnitView`: 이벤트를 순서대로 재생한다. 스킬은 클릭 또는 숫자 키, 대상은 클릭, 오른쪽 클릭이나 뒤로 버튼으로 취소. 개발 빌드에 자동 전투 버튼.
  - 화면 (무드 시안. **전투 기획 전의 UI 틀이라 규칙이 오면 바뀔 수 있다**): 위 = HUD + ROUND/조우 칩, 가운데 행동 순서 줄(기울어진 칩, 아군 어두운 판 / 적 흰 테두리, 지금 행동은 꽉 찬 판), LOG/MENU. 왼쪽 = 적 분석 창(`BattleScanPanel`: TYPE/WEAK/RESIST/HP, 카드에 마우스를 올리면 바뀜), 아군 카드 세로(얼굴, 파란 HP, 게이지 마름모, 행동 중이면 오른쪽으로 나오고 ACTIVE 탭). 가운데 위 = 적 카드(큰 그림 칸, 흰 이름판, 흰 HP). 아래 오른쪽 = 전투 기록 한 줄 + 명령 창(기울어진 스킬 카드 4칸: 숫자 키, 타입 칩, 비용 마름모, 이름, 설명 / 능력치, 전투 기록, 뒤로, 자동 / COMMAND LOCK 덮개).
  - 연출: ENGAGE 배너(`BattleBanners`: 경고 테이프 두 줄 + 흰 판 + 글리치 → 브라운관 꺼지듯 접힘)와 카드 등장, ROUND 배너, 아군 스킬 컷인(`cutInRule`: 비용이 있거나 위력 60 이상), 돌진, 피격(흰 번쩍임 + 흔들림 + 피해 숫자 = 흰 글자 + 분홍 그림자), HP 붉은 잔상, 세게 맞으면 흔들림 + 경직 + 보라 가장자리, 아군 피격 시 분홍 가장자리, 판 태그(CRITICAL/WEAK POINT/RESISTED/STAT ▲), 쓰러지면 이름판이 NEUTRALIZED 검열 바로 덮임, 대상 고르기 중 꺾쇠 + TARGET + 아래 안내, 결과 창(기울어진 보라 판, VICTORY/DEFEAT 해독 + 글리치, ROUNDS/DAMAGE DEALT/PARTY HP).
  - `BattleStatusPanel`(능력치 창): 카드 클릭(또는 오른쪽 클릭), 능력치 버튼, I 키. 능력치 줄은 `Battle_Stat.csv`의 행마다 만들어진다 (기본값 → 지금 값, 단계, 전체 유닛 최고값 기준 막대). 상태이상, 상성(약점/내성, `Battle_TypeChart.csv`), 스킬.
  - `BattleLog`: 전투 기록. 대사 기록 창(`BacklogPanel`, `battleSource`)을 그대로 쓴다. 스킬 타입 색(보조/무속성/속성)은 임시라 기획이 오면 데이터로 뺀다.
  - 패배 처리 `lose_rule`: gameover(타이틀로), retry(다시), continue(lose_node). 전투 그림: `Art/Battle/{portrait_id}.png`, 없으면 같은 id 캐릭터의 기본 표정.
  - 더미 데이터(아군 3, 적 3, 스킬 12, 상태이상 3)는 세계관 고유명사를 쓰지 않는다. 비디님의 양식이 오면 CSV와 규칙 클래스를 바꾼다.
- **데이터 테이블**: `Assets/_Project/Data/*.csv`, UTF-8 BOM, LF. 1행은 컬럼명, 2행은 설명, 3행은 허용값이다. id는 영어로 쓴다.

## Gotchas

- **OneDrive 밖, 영문 경로**에 프로젝트를 둔다. OneDrive 동기화는 Library 잠금과 지연을, 한글 경로는 빌드 도구 문제를 일으킨다.
- TMP Settings에서 **"Use Modern Hangul Line Breaking Rules"를 켠다.** TMP Essential Resources를 다시 임포트하면 꺼지니 `1단계 기본 세팅 적용` 메뉴를 다시 실행한다.
- 한글 폰트는 **에이투지체** (상업 이용 가능 무료 폰트, `Assets/_Project/Art/Fonts/A2Z/A2Z-Medium.ttf`, `A2Z-Bold.ttf`. 2026-11-18 Pretendard에서 바꿈)다. TMP 기본 폰트는 `A2Z-Medium SDF` (Dynamic, 2048 멀티 아틀라스)이고, `<b>`는 `A2Z-Bold SDF`를 쓴다. Pretendard 폴더는 남아 있지만 쓰지 않는다. UI 영문 폰트 IBM Plex Mono, Michroma(OFL, `Art/Fonts/`)도 Dynamic이라 커밋 전에 같이 비워진다. 폰트 설정은 `UIArtGenerator.EnsureFonts`(씬 생성이 부름)와 `ProjectSetup`의 상수에 있다.
- TMP `<font="이름">` 태그는 폰트 에셋이 Resources 안에 있어야 동작한다. 한 줄에 영문 폰트와 한글을 섞을 때는 영문 폰트 에셋의 fallback(에이투지체)에 맡긴다.
- 에셋 파일 이름은 영어로 한다 (받은 한글 파일 이름은 `.meta`와 같이 옮겨서 바꾼다. GUID가 유지된다).
- Git LFS는 쓰지 않는다. `.gitattributes`에서 이미지, 오디오, 폰트는 `binary`다.
- Dynamic TMP 폰트 에셋은 플레이하는 동안 커진다. 커밋 전에 비우거나, Static 아틀라스(KS X 1001 2350자)로 굽는다.
- 에디터 도구의 네임스페이스는 `.EditorTools`로 한다. `.Editor`로 끝나면 `: Editor`가 `UnityEditor.Editor` 대신 그 네임스페이스로 해석된다.
- Unity YAML에서 한글 오브젝트 이름은 유니코드 이스케이프(`\uXXXX`)로 저장된다. 프리팹을 한글로 grep하면 찾지 못한다.
- **씬과 UI는 사용자가 Unity 에디터에서 직접 만들고, 값은 인스펙터로 조절한다** (사용자 선호, 2026-11-18 확정. 처음에는 파섹 때문에 스크립트 생성을 원했지만 바뀌었다).
  - 씬 생성 메뉴로 씬을 다시 만들지 않는다. 씬을 바꿀 때는 씬을 직접 고치거나(MCP), 사용자에게 어느 오브젝트의 어느 값을 바꾸면 되는지 알려 준다.
  - 사용자가 조절할 만한 값(색, 크기, 위치, 시간, 연출 세기, 문구)은 코드 상수 대신 `[SerializeField]`로 둬서 인스펙터에 보이게 한다.
  - 새 화면이나 부품이 필요하면 프리팹이나 씬에 직접 만드는 쪽을 먼저 제안한다.
- 버튼을 클릭하면 EventSystem의 선택 상태로 남아서, 대사 넘기기(Space/Enter)가 그 버튼까지 누른다. 대사 중에 보이는 버튼은 누른 뒤 `EventSystem.current.SetSelectedGameObject(null)`을 한다 (`DialogueQuickMenu`).
- **새 .yarn 파일은 Yarn Project에 저절로 안 들어간다** (Yarn Spinner 3.3.2. 기존 파일 수정은 반영됨). `Editor/YarnProjectAutoRefresh.cs`가 Dialogue 폴더의 .yarn 추가/삭제/이동 때 프로젝트를 다시 임포트한다.
- ScriptableObject 클래스는 **클래스 이름과 같은 파일**에 둔다. 다른 파일에 있으면 에셋이 스크립트를 잃는다 (`m_Script: {fileID: 0}`).
- `EditorApplication.delayCall`은 에디터에 포커스가 없으면 돌지 않을 때가 있다. 리소스 목록과 CSV 자동 갱신은 Unity로 돌아오면 돈다. 꼭 바로 해야 하는 것은 후처리기 안에서 직접 한다.
- UI는 선형 색공간에서 섞인다. **밝은 반투명(선, 강조, 노이즈)은 브라우저보다 훨씬 진하게, 어두운 반투명 판은 훨씬 비쳐 보인다.** HTML/CSS 값을 옮길 때 판은 알파 0.98 이상, 선과 강조는 절반쯤으로, 노이즈는 흰색 대신 검은색으로 쓴다 (`UITheme` 참고). **겹쳐 뜨는 창의 바탕은 알파 1** (0.99여도 어두운 판 위에서는 뒤 창의 글자가 비친다. `UITheme.Panel2`). 자식 Image는 항상 부모 위에 그려지니, 카드 테두리는 `Outline` 효과나 테두리 그림으로 만든다.
- **HTML 시안을 옮길 때**: CSS `rotate(14deg)`는 시계 방향이라 Unity에서는 `-14`도다. CSS `skewX(-14deg)`(위가 오른쪽)는 `UISkew` 양수 = `UIKit.SkewFor(높이, 14)` px. `box-shadow` 딱딱한 그림자는 uGUI `Shadow`(effectDistance (x, -y)), 판 테두리는 `Outline`. 효과 순서는 컴포넌트 순서라 UISkew → Outline → Shadow로 붙인다.
- 기울어진(회전한) 판 안을 자를 때는 `RectMask2D`가 아니라 `Mask`를 쓴다. RectMask2D는 축에 맞는 사각형으로만 자른다 (컷인 띠).
- 움직이는 판을 레이아웃 그룹 안에 둘 때는 투명한 누름 판(레이아웃 자리, Button)을 두고 그 첫 자식(Slab)을 움직인다 (선택지, 스킬 카드). 누름 판 자체를 움직이면 마우스가 들락거리며 깜빡인다.
- uGUI `Slider`는 Fill과 Handle을 부모(FillArea, HandleArea) 높이에 맞춰 늘린다. 얇은 막대는 부모 높이를 막대 두께로, 손잡이는 부모 높이를 0으로 둔다 (`UIKit.Slider`).
- 레이아웃 그룹 안의 자식은 위치를 애니메이션하면 레이아웃과 싸운다. 차례로 나타나기는 CanvasGroup 알파만 바꾸고, 움직임은 레이아웃 밖의 자식(Content 등)에 준다. 카드를 흐리게 하는 알파도 등장 애니메이션과 겹치지 않게 안쪽 CanvasGroup에 둔다.
- **Yarn 명령의 float 기본값**: Yarn Spinner 3.3.2 소스 제너레이터가 `float time = 0.6f`를 `0.6`(double)로 옮겨 써서 컴파일 에러가 난다. 소수 기본값은 `-1`(`StoryCommands.Auto`)로 두고 메서드 안에서 바꾼다. 정수 기본값은 괜찮다.
- 생성된 Yarn 코드를 보려면 복사본 csproj를 `dotnet build -p:EmitCompilerGeneratedFiles=true -p:CompilerGeneratedFilesOutputPath=gen`으로 빌드한다.
- **MCP for Unity**는 프로젝트 `.mcp.json` (`http://127.0.0.1:8080/mcp`)으로 연결한다. 서버는 Unity의 `Window > MCP for Unity`에서 시작한다 (에디터 시작 시 자동 실행 옵션이 꺼져 있으면 Unity를 재시작할 때마다 다시 눌러야 한다). VS Code 확장은 프로젝트 경로를 `c:/...`(소문자)로, Configure 버튼은 `~/.claude.json`에 `C:/...`(대문자)로 저장해서 서로 안 맞는다.
- **MCP로 플레이 테스트할 때**
  - 대사를 자동으로 넘길 때는 `DialogueModes.SetAuto(true)`를 쓴다. `DialogueRunner.RequestNextLine()`을 `<<wait>>` 도중에 부르면 대화가 멈춘다 (취소 예외).
  - 에디터가 포커스를 잃으면 플레이 루프가 멈춘다 (`runInBackground` false). 플레이 중에 `Application.runInBackground = true`를 실행한다 (런타임 값이라 설정은 바뀌지 않는다).
  - 포커스가 없으면 Input System이 키와 마우스 입력(시뮬레이션 포함)을 게임에 보내지 않는다. 입력 확인은 사용자 플레이로 한다.
  - **`InputSystem.settings`를 런타임에 바꾸거나 새 인스턴스로 교체하지 않는다.** 도메인 리로드 뒤에도 Input System이 깨지고, 복구하면 장치 목록이 사라져서 에디터를 재시작해야 한다.
  - `manage_camera` screenshot은 `Assets/Screenshots/`에 저장된다. 테스트 후 지운다. `execute_code`는 `AssetDatabase.DeleteAsset`을 막으므로 파일 시스템에서 지우고 Refresh한다.
  - 테스트로 만든 세이브 슬롯과 `read_lines.json`은 사용자 PC의 세이브 폴더에 남는다. 테스트 후 지운다.
  - 플레이하면 Dynamic 폰트 에셋이 커진다. 테스트 후 `Dynamic 폰트 비우기` 메뉴를 실행한다.

## Conventions

- 게임 콘텐츠는 `Assets/_Project/`에 둔다 (`Dialogue`, `Art`, `Audio`, `Data`, `Prefabs`, `Scenes`, `ScriptableObjects`, `Scripts/Runtime`, `Scripts/Editor`). 문서는 `Docs/` (작가용), `Docs/Dev/` (개발용), 개발 도구는 `Tools/`에 둔다.
- 빈 폴더는 `.gitkeep`으로 유지한다 (Unity는 `.`으로 시작하는 파일을 무시한다). 폴더에 실제 파일이 생기면 지운다.
- 코드 네임스페이스는 `ProjectVita.*`이고 (에디터 도구는 `ProjectVita.EditorTools`), 주석은 한국어로 단다.
- 임시 그림은 단색 PNG와 이름표로 만든다. 최종 아트는 같은 파일명으로 덮어쓴다. 다른 게임이나 이전 프로젝트의 그림은 넣지 않는다.
- 커밋 메시지는 `type : message` (`init`, `feat`, `fix`, `minor`)다.
