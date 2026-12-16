using System;
using System.Collections;
using System.Linq;
using ColoringBoot.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ColoringBoot.Game
{
    // 화면 흐름 (Phase 4.3) — 타이틀(Phase 7.3) → 스테이지 선택 → 보드 → 다음 스테이지 · 목록, 옵션 · 기록 패널. 씬은 하나이고 패널을 켜고 끈다(다시 불러오지 않음).
    // 저장소 · 기록 · 광고 자리 · 설정을 여기서 한 번 만든다(static · 싱글턴 없음 — .claude/rules/game-code.md 유니티 코딩)
    public sealed class GameFlow : MonoBehaviour
    {
        private const string StageQuery = "stage";   // ?stage=<파일 이름> — 해금과 상관없이 그 스테이지를 바로 연다(QA)
        private const string StatsQuery = "stats";   // ?stats — 플레이테스트 기록 보기
        private const string PaletteQuery = "palette"; // ?palette=<이름> — 모든 스테이지를 그 팔레트로(QA · 휴대폰 색 확인)
        private const string ResetQuery = "reset";   // ?reset — 진행 · 기록 지우기 (휴대폰 하나로 여러 명이 테스트할 때)
        private const string LabQuery = "lab";       // ?lab — 시험 목록(소재 맵 시험, 2026-10-06): 모두 열림 · 그림 화면 없음
        private const string UnlockQuery = "unlock"; // ?unlock — 모든 챕터 · 스테이지를 연다(2026-11-14). 표시 · 판정만 바꾸고 해금 상태는 저장하지 않는다
        private const string LabTitle = "시험";
        private const string NextText = "다음";
        private const string NextChapterText = "다음 챕터";
        private const string ListText = "목록";
        private const string CompleteText = "그림 완성!";   // 부제가 빈 챕터만 — 완성 문구는 챕터 부제(2026-11-20 사용자)
        private const float TossUserPollSeconds = 0.5f;   // 앱인토스 사용자 식별 값 상태를 묻는 간격(계획 2026-12-05 3단계)
        private const float StorePollSeconds = 0.1f;      // 토스 Storage 미리 읽기 상태를 묻는 간격 — 첫 화면을 여는 시간에 더해진다(계획 2026-12-05-toss-storage)
        private const float StoreErrorPollSeconds = 1f;   // 토스 Storage 쓰기 에러를 묻는 간격
        private const int AndroidFrameRate = 60;    // 모바일 기본 30fps면 끌기가 끊겨 보인다. 120은 배터리 · 발열 부담 대비 얻는 것이 적다(2026-11-10)
        // 무한 모드 난이도(2026-10-07): 기록의 키(EndlessProgress · 퍼즐 id "Endless{키}{번호}") · 화면 이름 — _endlessPools와 같은 순서
        private static readonly string[] EndlessKeys = { "Easy", "Normal", "Hard" };
        private static readonly string[] EndlessNames = { "쉬움", "보통", "어려움" };

        [SerializeField] private Chapter[] _chapters;       // 챕터 차례 — 앞 챕터를 완성하면 다음 챕터가 열린다(2026-10-07 결정 · 2026-10-11 여러 챕터)
        [SerializeField] private PuzzleController _puzzle;
        [SerializeField] private SoundController _sound;
        [SerializeField] private GameObject _boardScreen;
        [SerializeField] private StageSelectView _select;
        [SerializeField] private OptionsView _options;
        [SerializeField] private StatsView _statsView;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _boardOptionsButton;
        [SerializeField] private Button _selectOptionsButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private TMP_Text _nextLabel;
        [Header("챕터 그림 (Phase 5)")]
        [SerializeField] private ChapterView _selectPicture;   // 선택 화면 위쪽(작게)
        [SerializeField] private GameObject _paintCard;        // 클리어 띠 위 작은 그림 — 처음 클리어하면 그 자리에서 칠한다(2026-11-12)
        [SerializeField] private ChapterView _paintPicture;
        [SerializeField] private TMP_Text _paintProgress;
        [SerializeField] private RectTransform _paintCardCenter;   // 카드를 놓는 곳(보드 영역) — 어차피 보드를 가리니 한가운데에(2026-11-12 사용자)
        [SerializeField] private GameObject _chapterScreen;    // 챕터를 완성한 클리어 뒤 크게 칠하는 화면
        [SerializeField] private ChapterView _chapterPicture;
        [SerializeField] private TMP_Text _chapterCaption;
        [SerializeField] private Button _chapterNextButton;
        [SerializeField] private TMP_Text _chapterNextLabel;
        [Header("책장 넘기기 (2026-11-24)")]
        [SerializeField] private BookPage _selectBook;         // 선택 화면 작은 그림 책장 — ◀ ▶로 챕터를 넘길 때
        [SerializeField] private BookPage _chapterBook;        // 큰 그림 책장 — 챕터를 완성하고 다음 챕터로 갈 때
        [SerializeField] private float _turnHoldSeconds = 0.4f;   // 큰 그림을 넘긴 뒤 새 장을 보여 주는 초(그 뒤 다음 챕터 목록)
        [Header("타이틀 (Phase 7.3)")]
        [SerializeField] private GameObject _titleScreen;      // 실행하면 처음 보는 화면(주소에 ?stage=가 있으면 건너뜀)
        [SerializeField] private Button _startButton;
        [Header("시험 목록 (?lab)")]
        [SerializeField] private StageCatalog _labCatalog;
        [Header("따라 하기 (튜토리얼)")]
        [SerializeField] private StageCatalog _tutorialCatalog;   // 레슨 i = TutorialLessons의 i번째 (2026-10-07)
        [Header("무한 모드 (2026-10-07)")]
        [SerializeField] private TextAsset[] _endlessPools;    // 쉬움 · 보통 · 어려움 — Assets/Data/Endless/*.txt(한 줄에 스테이지 코드 하나)
        [SerializeField] private EndlessView _endless;
        [SerializeField] private Button _endlessButton;        // 타이틀 — 따라 하기를 본 뒤에 보인다
        [SerializeField] private Button _selectEndlessButton;  // 스테이지 목록 아래 — 목록에서 타이틀로 돌아가는 버튼이 없으므로(Android 뒤로가기뿐)
        [SerializeField] private Button _skipButton;           // 보드 위쪽 가운데 — 무한 모드에서만
        [SerializeField] private SkipConfirmView _skipConfirm; // 건너뛰기 확인 창 — 안 풀린 판을 건너뛰면 힌트 1개를 쓴다(2026-11-25)

        private SaveData _data;              // Start에서 저장소가 준비된 뒤에 만든다
        private TossStore _tossStore;        // 앱인토스 빌드의 저장소(그 밖에는 null)
        private IAdService _ads;
        private Chapter[] _chapterList;      // 이번 실행의 챕터 — _chapters
        private string[][] _chapterStages;   // 챕터마다 스테이지 파일 이름(챕터 해금 · 지금 챕터 계산)
        private int _chapterIndex;
        private bool _toNextChapter;         // 그림 화면 버튼 = 다음 챕터(이 챕터를 막 완성했고 다음 챕터가 있음)
        private StageCatalog _list;  // 지금 여는 목록 — 지금 챕터 또는 시험 목록(_labCatalog)
        private bool _lab;
        private bool _unlockAll;     // ?unlock — 잠긴 챕터 · 스테이지도 연다
        private int _lesson = -1;    // 따라 하기 중이면 레슨 번호
        private string[] _stages;    // 스테이지 파일 이름 — 기록의 키
        private int?[] _minMoves;
        private Color[] _clearedFills;   // 선택 화면의 깬 판 버튼 색 — 판마다 대표 색(Stage.MainTargetColor)을 그 판 팔레트로(2026-11-23)
        private int _current = -1;
        private bool _paintShown;    // 지금 판의 첫 클리어 연출을 이미 보여 줬는가
        private bool[] _painted;
        private string _paletteOverride;
        private int _endlessTier = -1;      // 무한 모드 중이면 난이도
        private bool _endlessFromTitle;     // 난이도 화면의 뒤로 → 타이틀(아니면 목록)
        private Stage[][] _endlessStages;   // 난이도별 퍼즐 — 처음 쓸 때 읽는다

        private void Awake()
        {
#if UNITY_ANDROID
            Application.targetFrameRate = AndroidFrameRate;
#endif
            _ads = new NoAdService();
            SetChapters(_chapters);
            UseChapter(0);
        }

        private Chapter CurrentChapter => _chapterList[_chapterIndex];

        private void SetChapters(Chapter[] chapters)
        {
            _chapterList = chapters;
            _chapterStages = chapters.Select(c => c.Stages.Stages.Select(s => s.name).ToArray()).ToArray();
            foreach (Chapter chapter in chapters)
            {
                if (chapter.Art.Steps.Count != chapter.Stages.Stages.Count)
                    Debug.LogWarning($"{chapter.Title} 그림 단계 {chapter.Art.Steps.Count}개 ≠ 스테이지 {chapter.Stages.Stages.Count}개 — 앞에서부터 짝짓습니다", this);
            }
        }

        private void UseChapter(int index)
        {
            _chapterIndex = index;
            UseList(CurrentChapter.Stages, false);
        }

        // 여는 목록을 정한다 — 스테이지 파일 이름(기록의 키)과 최소 수를 그 목록에서 읽는다. lab: 시험 목록(모두 열림 · 그림 없음)
        private void UseList(StageCatalog list, bool lab)
        {
            _list = list;
            _lab = lab;
            _stages = new string[list.Stages.Count];
            _minMoves = new int?[_stages.Length];
            _clearedFills = new Color[_stages.Length];
            for (int i = 0; i < _stages.Length; i++)
            {
                _stages[i] = list.Stages[i].name;
                try
                {
                    Stage stage = Stage.Parse(list.Stages[i].text);
                    _minMoves[i] = stage.MinMoves;
                    _clearedFills[i] = _puzzle.StageColor(stage, list.Stages[i].name, stage.MainTargetColor(), _paletteOverride);
                }
                catch (FormatException)
                {
                    // 여는 순간 PuzzleController가 오류를 알린다
                }
            }
            _painted = new bool[_stages.Length];
        }

        private void OnEnable()
        {
            _backButton.onClick.AddListener(LeaveBoard);
            _boardOptionsButton.onClick.AddListener(ShowOptions);
            _selectOptionsButton.onClick.AddListener(ShowOptions);
            _nextButton.onClick.AddListener(Next);
            _chapterNextButton.onClick.AddListener(ContinueAfterPicture);
            _startButton.onClick.AddListener(StartGame);
            _endlessButton.onClick.AddListener(ShowEndlessFromTitle);
            _selectEndlessButton.onClick.AddListener(ShowEndlessFromSelect);
            _skipButton.onClick.AddListener(SkipEndless);
            _skipConfirm.Confirmed += ConfirmSkip;
            _endless.TierChosen += OpenEndless;
            _endless.Back += LeaveEndless;
            _select.StageChosen += OpenStage;
            _select.ChapterStepped += StepChapter;
            _options.Changed += ApplySettings;
            _options.TutorialRequested += StartTutorial;
            _puzzle.ClearShown += PaintOnBoard;
        }

        private void OnDisable()
        {
            _backButton.onClick.RemoveListener(LeaveBoard);
            _boardOptionsButton.onClick.RemoveListener(ShowOptions);
            _selectOptionsButton.onClick.RemoveListener(ShowOptions);
            _nextButton.onClick.RemoveListener(Next);
            _chapterNextButton.onClick.RemoveListener(ContinueAfterPicture);
            _startButton.onClick.RemoveListener(StartGame);
            _endlessButton.onClick.RemoveListener(ShowEndlessFromTitle);
            _selectEndlessButton.onClick.RemoveListener(ShowEndlessFromSelect);
            _skipButton.onClick.RemoveListener(SkipEndless);
            _skipConfirm.Confirmed -= ConfirmSkip;
            _endless.TierChosen -= OpenEndless;
            _endless.Back -= LeaveEndless;
            _select.StageChosen -= OpenStage;
            _select.ChapterStepped -= StepChapter;
            _options.Changed -= ApplySettings;
            _options.TutorialRequested -= StartTutorial;
            _puzzle.ClearShown -= PaintOnBoard;
        }

        // 타이틀의 [시작] — 따라 하기를 아직 안 봤으면 그것부터, 봤으면 목록. 여는 챕터는 아직 완성하지 않은 첫 챕터(2026-10-11 사용자 결정)
        private void StartGame()
        {
            if (!_lab) UseChapter(_data.Progress.CurrentChapter(_chapterStages));
            TossLog.Event("cb_start", "tutorial_seen", _data.TutorialSeen ? "1" : "0");
            if (_data.TutorialSeen) ShowSelect();
            else StartTutorial();
        }

        // 따라 하기 처음부터 (첫 시작 · 옵션 "규칙 다시 보기")
        private void StartTutorial() => OpenLesson(0);

        // 따라 하기 레슨을 연다 (GDD §6, 2026-10-07) — 보드 화면을 그대로 쓰고, 클리어 띠 "다음"으로 다음 레슨 · 마지막이면 목록
        private void OpenLesson(int lesson)
        {
            // 보드에서 옵션 "규칙 다시 보기"로 왔으면 목록 버튼(LeaveBoard)처럼 풀린 무한 모드 판을 정리한다.
            // 챕터를 막 완성한 클리어도 목록 버튼처럼 큰 그림 완성 연출 없이 지나간다(기록은 이미 남음 — 2026-11-18 사용자)
            FinishEndless();
            _titleScreen.SetActive(false);
            _select.gameObject.SetActive(false);
            _chapterScreen.SetActive(false);
            _boardScreen.SetActive(true);
            _current = -1;
            _lesson = lesson;
            _endlessTier = -1;
            _skipButton.gameObject.SetActive(false);
            _skipConfirm.Hide();
            _paintCard.SetActive(false);
            TossLog.Event("cb_lesson_open", "lesson", (lesson + 1).ToString());
            if (!_puzzle.OpenLesson(_tutorialCatalog.Stages[lesson], lesson, _data))
            {
                ShowSelect();
                return;
            }
            _nextLabel.text = NextText;
        }

        // 모든 Awake · OnEnable 뒤에 저장소를 열고 첫 화면을 연다. 앱인토스 빌드가 아니면 한 번도 기다리지 않는다(같은 프레임 — 지금 순서 그대로).
        // 앱인토스 빌드는 토스 Storage에서 미리 읽기가 끝날 때까지 타이틀을 끄고 기다린다(Docs/plans/2026-12-05-toss-storage.md)
        private IEnumerator Start()
        {
            TossStore.Status storeStatus = TossStore.Begin(SaveData.Keys);
            string storeDetail = null;
            if (storeStatus == TossStore.Status.Pending)
            {
                _titleScreen.SetActive(false);   // 기다리는 동안 [시작]을 누를 수 없게 — 빈 배경(사용자 결정 2026-12-06)
                var wait = new WaitForSecondsRealtime(StorePollSeconds);
                while ((storeStatus = TossStore.Poll(out storeDetail)) == TossStore.Status.Pending) yield return wait;
            }
            IKeyValueStore store = OpenStore(storeStatus, storeDetail);

            string url = Application.absoluteURL;
            // ?reset은 읽기 전에 — 읽은 뒤 지우면 곧 지울 값에 경고 · 백업이 먼저 생긴다. QA 주소 기능은 테스트 주소에서만 (2026-10-07, UrlQuery.IsQaHost)
            if (UrlQuery.IsQaHost(url) && UrlQuery.TryGet(url, ResetQuery, out _))
            {
                SaveData.ClearRecords(store);
                Debug.Log("주소에 ?reset — 진행 · 플레이 기록을 지웠습니다", this);
            }
            _data = new SaveData(store);

            // QA 주소 기능(?palette= · ?unlock · ?lab · ?stage= · ?stats — ?reset은 위)은 테스트 주소에서만 (2026-10-07, UrlQuery.IsQaHost)
            bool qa = UrlQuery.IsQaHost(url);
            ApplySettings();
            if (qa && UrlQuery.TryGet(url, PaletteQuery, out string palette) && palette.Length > 0)
            {
                _paletteOverride = palette;
                UseList(_list, _lab);   // Awake에서 고른 깬 판 버튼 색을 바꾼 팔레트로 다시
            }
            if (qa && UrlQuery.TryGet(url, UnlockQuery, out _)) _unlockAll = true;
            if (qa && UrlQuery.TryGet(url, LabQuery, out _)) UseList(_labCatalog, true);

            int start = -1;
            if (qa && UrlQuery.TryGet(url, StageQuery, out string name))
            {
                // 챕터 스테이지면 그 챕터를 연다
                int chapter = _lab ? -1 : Array.FindIndex(_chapterStages, c => c.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase)));
                if (chapter >= 0) UseChapter(chapter);
                start = Array.FindIndex(_stages, s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase));
                if (start < 0) Debug.LogWarning($"주소의 스테이지 '{name}'를 찾지 못해 타이틀을 엽니다", this);
            }
            // 첫 화면이 떴다 — t_ms가 첫 로딩(엔진 · 저장소 읽기 포함) 시간. store: 저장소 상태(토스 Storage 읽기 실패가 이탈과 겹치는지)
            TossLog.Event("cb_ready", "store", storeStatus.ToString(), "returning", _data.TutorialSeen ? "1" : "0");
            if (start >= 0) OpenStage(start);
            else if (_lab) ShowSelect();
            else ShowTitle();

            if (qa && UrlQuery.TryGet(url, StatsQuery, out _)) ShowStats();
            if (storeStatus == TossStore.Status.Ready) StartCoroutine(WatchStoreErrors());
            StartCoroutine(WatchTossUser());
        }

        // 미리 읽기 결과로 저장소를 고른다 — 준비됨: 토스 Storage · 앱인토스 빌드 아님: PlayerPrefs(지금 그대로).
        // 실패 · 시간 초과: 빈 사본의 TossStore(jslib이 쓰기를 보내지 않음) — 남은 원본을 빈 기록으로 덮지 않는다. 그 실행의 진행은 남지 않는다(사용자 결정 2026-12-06)
        private IKeyValueStore OpenStore(TossStore.Status status, string detail)
        {
            switch (status)
            {
                case TossStore.Status.NotToss:
                    return new PlayerPrefsStore();
                case TossStore.Status.Ready:
                    Debug.Log("[저장] 토스 Storage에서 기록을 읽었습니다", this);
                    break;
                default:
                    Debug.LogError($"[저장] 토스 Storage에서 기록을 읽지 못했습니다({status}) — {detail}. 빈 기록으로 시작하고 이번 실행 동안 저장하지 않습니다", this);
                    break;
            }
            _tossStore = new TossStore(SaveData.Keys);
            return _tossStore;
        }

        // 토스 Storage 쓰기 실패 · 응답 없음을 가끔 물어 로그로 남긴다(키마다 로드당 한 번 — jslib이 모아 둠). 게임은 그대로 진행한다
        private IEnumerator WatchStoreErrors()
        {
            var wait = new WaitForSecondsRealtime(StoreErrorPollSeconds);
            while (true)
            {
                yield return wait;
                _tossStore.PollWriteErrors();
            }
        }

        // 앱인토스 사용자 식별 값을 받아 저장한다 — 게임은 기다리지 않는다. 끝난 상태가 나오면 묻기를 멈추고 로그를 한 번 남긴다(2026-12-05 계획 3단계)
        private IEnumerator WatchTossUser()
        {
            var wait = new WaitForSecondsRealtime(TossUserPollSeconds);
            TossUser.Status status;
            string detail;
            while ((status = TossUser.Poll(out detail)) == TossUser.Status.Pending) yield return wait;
            switch (status)
            {
                case TossUser.Status.Succeeded:
                    UserCheck check = _data.RememberUser(detail);
                    Debug.Log($"[토스] 사용자 식별 값을 받았습니다({check})", this);
                    // 토스 안인데 토스 Storage를 쓰지 않음 — 앱인토스 템플릿 표지가 없어져(SDK 변경) PlayerPrefs로 도는 경우를 드러낸다(계획 요구사항 9)
                    if (_tossStore == null)
                        Debug.LogError("[저장] 토스 안인데 토스 Storage를 쓰지 않습니다 — 앱인토스 빌드 표지(window.__AIT_PLAYERPREFS)가 없어 PlayerPrefsStore(웹뷰 IndexedDB)에 저장합니다", this);
                    break;
                case TossUser.Status.OutsideToss:
                    Debug.Log("[토스] 토스 밖이라 사용자 식별 값을 받지 않습니다", this);
                    break;
                default:
                    Debug.LogError($"[토스] 사용자 식별 값을 받지 못했습니다({status}) — {detail}. 게임은 그대로 진행하고 다음 실행 때 다시 받습니다", this);
                    break;
            }
        }

        // 기록 보기(?stats) — 모든 챕터, ?lab과 함께면 그 뒤에 시험 목록도
        private void ShowStats()
        {
            var catalogs = _chapterList.Select(c => c.Stages).ToList();
            var titles = _chapterList.Select(c => c.Title).ToList();
            if (_lab)
            {
                catalogs.Add(_labCatalog);
                titles.Add(LabTitle);
            }
            _statsView.Show(catalogs, titles, _tutorialCatalog, _data, EndlessKeys, EndlessNames);
        }

        // 목록. 처음 클리어하고 그림 화면을 거치지 않고 왔으면(목록 버튼) 작은 그림에서 그 단계를 칠한다. 시험 목록에는 그림이 없다
        private void ShowSelect()
        {
            if (_lesson >= 0)
            {
                // 따라 하기를 끝냈거나 목록으로 나갔다 — 다음부터는 자동으로 열지 않는다. done: 마지막 레슨을 풀고 "다음"으로 왔는가
                bool done = _lesson + 1 >= _tutorialCatalog.Stages.Count && _puzzle.IsSolved;
                TossLog.Event("cb_tutorial_end", "lesson", (_lesson + 1).ToString(), "done", done ? "1" : "0");
                _lesson = -1;
                _data.TutorialSeen = true;
            }
            int justPainted = PaintPending ? _current : -1;
            _puzzle.Close();
            _skipConfirm.Hide();
            _current = -1;
            _endlessTier = -1;
            _titleScreen.SetActive(false);
            _boardScreen.SetActive(false);
            _chapterScreen.SetActive(false);
            _endless.gameObject.SetActive(false);
            _selectEndlessButton.gameObject.SetActive(!_lab && _data.TutorialSeen);
            bool locked = !_lab && !_unlockAll && !_data.Progress.IsChapterUnlocked(_chapterStages, _chapterIndex);
            _select.Show(_stages, _minMoves, _clearedFills, _data, _lab ? LabTitle : CurrentChapter.Title, _lab ? null : CurrentChapter.Subtitle, _lab || _unlockAll,
                locked, !_lab && _chapterIndex > 0, !_lab && _chapterIndex + 1 < _chapterList.Length);
            _selectBook.gameObject.SetActive(!_lab);
            if (!_lab) _selectPicture.Show(CurrentChapter.Art, UpdatePainted(), justPainted);
        }

        // 목록의 ◀ ▶ — 앞 · 다음 챕터 목록 (잠긴 챕터도 보여 준다). 작은 그림은 책장처럼 넘긴다(2026-11-24 사용자)
        private void StepChapter(int step)
        {
            int index = _chapterIndex + step;
            if (_lab || index < 0 || index >= _chapterList.Length) return;
            ChapterArt fromArt = CurrentChapter.Art;
            bool[] fromPainted = (bool[])UpdatePainted().Clone();
            UseChapter(index);
            ShowSelect();
            _selectBook.Turn(fromArt, fromPainted, step);
        }

        private void OpenStage(int index)
        {
            _titleScreen.SetActive(false);
            _select.gameObject.SetActive(false);
            _chapterScreen.SetActive(false);
            _boardScreen.SetActive(true);
            _paintShown = false;
            _toNextChapter = false;
            _lesson = -1;
            _endlessTier = -1;
            _skipButton.gameObject.SetActive(false);
            _skipConfirm.Hide();
            _paintCard.SetActive(false);
            TossLog.Event("cb_stage_open", "stage", _stages[index], "cleared", _data.Progress.IsCleared(_stages[index]) ? "1" : "0");
            if (!_puzzle.Open(_list.Stages[index], index + 1, _data, _paletteOverride))
            {
                ShowSelect();
                return;
            }
            _current = index;
            _nextLabel.text = index + 1 < _stages.Length ? NextText : ListText;
        }

        // 클리어 띠가 떴다 — 본편 첫 클리어면 띠 위 작은 그림에서 그 단계를 칠한다("다음"은 바로 다음 스테이지 — 그림 화면을 거치면 호흡이 끊긴다, 2026-11-12 사용자).
        // 챕터를 완성한 클리어는 칠하지 않고 남겨 둔다 — "다음"이 큰 그림 화면에서 완성 연출(Next)
        private void PaintOnBoard()
        {
            if (!PaintPending || _data.Progress.IsComplete(_stages)) return;
            _paintShown = true;
            bool[] painted = UpdatePainted();
            _paintProgress.text = PaintCaption(painted.Length);
            _paintCard.SetActive(true);   // 자리는 LateUpdate가 맞춘다
            _paintPicture.Show(CurrentChapter.Art, painted, _current);
        }

        // 본편 첫 클리어인데 아직 칠하지 않았다(띠 위 카드 · 목록의 작은 그림 · 큰 그림 화면 중 한 곳에서 한 번만 칠한다)
        private bool PaintPending => !_lab && _current >= 0 && _puzzle.FirstClear && !_paintShown;

        // 진행 문구 = 챕터 부제 + 칠한 수(2026-11-20 사용자 — "색칠"을 빼고 부제로). 부제가 비면 숫자만
        private string PaintCaption(int total) => $"{CurrentChapter.Subtitle} {_data.Progress.ClearedCount(_stages)} / {total}".TrimStart();


        // 클리어 띠의 "다음" — 챕터를 막 완성했으면 그림 화면에서 완성 연출 뒤, 아니면 바로 다음 스테이지(마지막이면 목록)
        private void Next()
        {
            if (_endlessTier >= 0)
            {
                int tier = _endlessTier;
                FinishEndless();
                _ads.ShowBetweenStages(() => OpenEndless(tier));
                return;
            }
            if (_lesson >= 0)
            {
                if (_lesson + 1 < _tutorialCatalog.Stages.Count) OpenLesson(_lesson + 1);
                else ShowSelect();
                return;
            }
            if (PaintPending)
            {
                ShowPicture(_current);
                return;
            }
            ContinueAfterPicture();
        }

        // 그림 화면: 칠한 단계 연출, 모든 단계를 칠했으면 완성 연출. 버튼은 다음 스테이지(마지막이면 목록)
        private void ShowPicture(int step)
        {
            _paintShown = true;
            _puzzle.Close();
            _boardScreen.SetActive(false);
            _chapterScreen.SetActive(true);
            bool[] painted = UpdatePainted();
            bool complete = _data.Progress.IsComplete(_stages);
            _toNextChapter = complete && _chapterIndex + 1 < _chapterList.Length;
            _chapterCaption.text = !complete ? PaintCaption(painted.Length)
                : string.IsNullOrEmpty(CurrentChapter.Subtitle) ? CompleteText : CurrentChapter.Subtitle;
            _chapterNextLabel.text = _toNextChapter ? NextChapterText : step + 1 < _stages.Length ? NextText : ListText;
            _chapterPicture.Show(CurrentChapter.Art, painted, step, complete);
        }

        // 다음 스테이지 — 스테이지 사이 광고 자리를 거친다. 마지막이면 목록, 챕터를 막 완성했으면 다음 챕터 목록(2026-10-11 사용자 결정)
        private void ContinueAfterPicture()
        {
            if (_toNextChapter)
            {
                _toNextChapter = false;
                StartCoroutine(TurnToNextChapter());
                return;
            }
            if (_current < 0 || _current + 1 >= _stages.Length)
            {
                ShowSelect();
                return;
            }
            int next = _current + 1;
            _ads.ShowBetweenStages(() => OpenStage(next));
        }

        // 완성한 그림 장을 넘겨 다음 챕터의 빈 장을 잠깐 보여 준 뒤 그 목록으로(2026-11-24 사용자 — 컬러링북처럼). 넘기는 동안 버튼은 잠근다
        private IEnumerator TurnToNextChapter()
        {
            ChapterArt fromArt = CurrentChapter.Art;
            bool[] fromPainted = (bool[])UpdatePainted().Clone();
            UseChapter(_chapterIndex + 1);
            _chapterPicture.Show(CurrentChapter.Art, UpdatePainted());
            _chapterNextButton.interactable = false;
            _chapterBook.Turn(fromArt, fromPainted, 1);
            float wait = _chapterBook.Seconds + _turnHoldSeconds;
            for (float time = 0f; time < wait; time += Time.unscaledDeltaTime) yield return null;
            _chapterNextButton.interactable = true;
            if (_chapterScreen.activeSelf) ShowSelect();   // 그사이 뒤로가기로 이미 목록이면 그대로
        }

        // 단계 i = i번째 스테이지를 클리어했는가
        private bool[] UpdatePainted()
        {
            _data.Progress.FillPainted(_stages, _painted);
            return _painted;
        }

        private void ShowOptions() => _options.Show(_data);

        private void LateUpdate()
        {
            // 띠 위 그림 카드: 보이는 동안 매 프레임 보드 영역 가운데에 맞춘다 — 카드는 띠의 자식(띠와 함께 켜지고 꺼짐)이라 자리만 따로 맞춘다.
            // 영역은 화면 비율 · 안전영역 · 회전 · 창 크기에 따라 바뀐다. 띠는 PuzzleController(Update · 코루틴)가 띄우므로 첫 프레임부터 제자리
            if (_paintCard.activeInHierarchy) _paintCard.transform.position = _paintCardCenter.TransformPoint(_paintCardCenter.rect.center);
#if UNITY_ANDROID
            // 화면 상태와 상관없이 매 프레임 읽는다 — wasPressedThisFrame은 처음 호출할 때만 아주 빠른 입력을 놓칠 수 있다(Input System)
            // LateUpdate인 이유: PuzzleController.Update도 같은 키를 읽는다. 이쪽이 먼저 옵션을 닫으면 보드 선택까지 풀린다(2026-11-11)
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) HandleBack();
#endif
        }

        // 시스템 뒤로가기 (Android, 2026-11-10) — 위에 덮인 것부터 빠져나간다. 타이틀이면 앱을 끝낸다(진행은 클리어 때 · 플레이 기록은 판을 떠날 때 저장해 잃는 것이 없다)
        private void HandleBack()
        {
            if (_options.gameObject.activeSelf)
            {
                _options.Hide();
            }
            else if (_skipConfirm.gameObject.activeInHierarchy)
            {
                _skipConfirm.Hide();   // 건너뛰기 확인 창 = 취소
            }
            else if (_boardScreen.activeSelf)
            {
                _lesson = -1;   // 따라 하기 중 뒤로가기는 본 것으로 치지 않는다 — 실수로 눌러도 다음에 다시 자동으로 연다(2026-11-11)
                LeaveBoard();
            }
            else if (_chapterScreen.activeSelf)
            {
                _toNextChapter = false;
                ShowSelect();
            }
            else if (_endless.gameObject.activeSelf)
            {
                LeaveEndless();
            }
            else if (_select.gameObject.activeSelf)
            {
                ShowTitle();
            }
            else
            {
                Application.Quit();
            }
        }

        // 타이틀 — 무한 모드 버튼은 따라 하기를 본 뒤에 보인다
        private void ShowTitle()
        {
            _select.gameObject.SetActive(false);
            _boardScreen.SetActive(false);
            _chapterScreen.SetActive(false);
            _endless.gameObject.SetActive(false);
            _endlessButton.gameObject.SetActive(_data.TutorialSeen);
            _titleScreen.SetActive(true);
        }

        // 보드의 목록 버튼 — 무한 모드면 난이도 화면, 아니면 스테이지 목록
        private void LeaveBoard()
        {
            if (_endlessTier < 0)
            {
                ShowSelect();
                return;
            }
            FinishEndless();
            ShowEndless();
        }

        private void ShowEndlessFromTitle()
        {
            _endlessFromTitle = true;
            ShowEndless();
        }

        private void ShowEndlessFromSelect()
        {
            _endlessFromTitle = false;
            ShowEndless();
        }

        private void LeaveEndless()
        {
            if (_endlessFromTitle) ShowTitle();
            else ShowSelect();
        }

        // 무한 모드 난이도 화면 (GDD §5, 2026-10-07) — 난이도마다 이름 · 최소 수 범위 · 푼 수
        private void ShowEndless()
        {
            _puzzle.Close();
            _skipConfirm.Hide();
            _endlessTier = -1;
            _current = -1;
            _lesson = -1;
            _titleScreen.SetActive(false);
            _select.gameObject.SetActive(false);
            _boardScreen.SetActive(false);
            _chapterScreen.SetActive(false);
            var labels = new string[EndlessKeys.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                Stage[] pool = EndlessPool(i);
                labels[i] = $"{EndlessNames[i]}\n{pool.Min(s => s.MinMoves ?? 0)}~{pool.Max(s => s.MinMoves ?? 0)}수 · 푼 {_data.Endless.Solved(EndlessKeys[i])}개";
            }
            _endless.Show(labels);
        }

        // 난이도의 지금 퍼즐을 연다 — 기록의 키는 퍼즐마다 따로("EndlessNormal0012")
        private void OpenEndless(int tier)
        {
            Stage[] pool = EndlessPool(tier);
            int index = _data.Endless.Current(EndlessKeys[tier]) % pool.Length;
            TossLog.Event("cb_endless_open", "tier", EndlessKeys[tier]);
            _titleScreen.SetActive(false);
            _endless.gameObject.SetActive(false);
            _select.gameObject.SetActive(false);
            _chapterScreen.SetActive(false);
            _boardScreen.SetActive(true);
            _endlessTier = tier;
            _current = -1;
            _lesson = -1;
            _puzzle.Open(pool[index], $"Endless{EndlessKeys[tier]}{index:D4}", $"{EndlessNames[tier]} {index + 1}번", _data, _paletteOverride);
            _nextLabel.text = NextText;
            _skipButton.gameObject.SetActive(true);
            _skipConfirm.Hide();
            _paintCard.SetActive(false);
        }

        // 풀린 판을 떠나면(다음 · 목록) 다음 퍼즐로 넘기고 푼 수를 센다
        private void FinishEndless()
        {
            if (_endlessTier < 0 || !_puzzle.IsSolved) return;
            _data.Endless.Solve(EndlessKeys[_endlessTier], EndlessPool(_endlessTier).Length);
            _data.SaveEndless();
        }

        // 건너뛰기 (GDD §5, 2026-11-25) — 풀린 판이면 푼 것으로 바로. 안 풀린 판이면 힌트 1개를 쓴다: 1개 이상이면 확인 창, 0개면 창 없이 남은 시간 안내(PuzzleController가 띄움)
        private void SkipEndless()
        {
            if (_endlessTier < 0 || SkipSolvedEndless()) return;
            int hints = _puzzle.HintsForSkip();
            if (hints > 0) _skipConfirm.Show(hints);
        }

        // 확인 창의 [건너뛰기] — 창은 이미 닫혔다(SkipConfirmView). 그사이 판이 풀렸으면 힌트 없이, 아니면 힌트 1개를 쓰고 건너뛴 수를 센다
        private void ConfirmSkip()
        {
            if (_endlessTier < 0 || SkipSolvedEndless() || !_puzzle.SpendHintForSkip()) return;
            int tier = _endlessTier;
            _data.Endless.Skip(EndlessKeys[tier], EndlessPool(tier).Length);
            _data.SaveEndless();
            OpenEndless(tier);
        }

        // 풀린 판이면 푼 것으로 세고 다음 판을 연다(힌트를 쓰지 않는다)
        private bool SkipSolvedEndless()
        {
            if (!_puzzle.IsSolved) return false;
            int tier = _endlessTier;
            FinishEndless();
            OpenEndless(tier);
            return true;
        }

        private Stage[] EndlessPool(int tier)
        {
            if (_endlessStages == null) _endlessStages = new Stage[EndlessKeys.Length][];
            if (_endlessStages[tier] == null)
                _endlessStages[tier] = _endlessPools[tier].text.Split('\n').Where(line => line.Trim().Length > 0).Select(Stage.Parse).ToArray();
            return _endlessStages[tier];
        }

        private void ApplySettings()
        {
            _puzzle.SetSymbols(_data.Symbols);
            _sound.SetSoundOn(_data.Sound);
        }
    }
}
