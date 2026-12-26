using System;
using System.Collections;
using ColoringBoot.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace ColoringBoot.Game
{
    // 한 판 진행 — GameFlow가 연 스테이지로 세션을 만들고, 보드 입력 · 키보드를 붓질 · 되돌리기로 옮기고, 안내와 버튼 상태를 맞춘다.
    // 클리어 기록(Progress)과 플레이테스트 기록(PlayStats)을 SaveData에 남긴다
    public sealed class PuzzleController : MonoBehaviour
    {
        [SerializeField] private PaletteCatalog _palettes;
        [SerializeField] private BoardView _boardView;
        [SerializeField] private BoardView _targetView;
        [SerializeField] private MixTableView _mixTable;
        [SerializeField] private TMP_Text _stageName;
        [SerializeField] private TMP_Text _moveCounter;
        [SerializeField] private Button _undoButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _stuckUndoButton;
        [SerializeField] private GameObject _clearBanner;
        [SerializeField] private TMP_Text _clearLabel;
        [SerializeField] private GameObject _stuckBanner;
        [SerializeField] private GameObject[] _overlays;   // 보드를 덮는 패널(옵션 · 기록 · 건너뛰기 확인 창) — 하나라도 열려 있으면 키보드 입력을 받지 않는다
        [SerializeField] private Button _hintButton;
        [SerializeField] private TMP_Text _hintLabel;      // 힌트 버튼 글자 — 남은 개수 · 0개면 남은 분 (2026-11-25)
        [SerializeField] private GameObject _guideBanner;  // 따라 하기 · 힌트 안내 한 줄 (2026-10-07)
        [SerializeField] private TMP_Text _guideLabel;
        [SerializeField] private SoundController _sound;

        private const int HintLimit = HintSearch.RuntimeLimit;   // 20만. 힌트 탐색 상한(탐색 하나당) — 한 번 탐색은 최악 3.6만 상태(챕터 4 호박), 되돌리기 안내는 단계마다 다시 탐색해 합계 13만 상태. 한 프레임에 돌면 화면이 멈춰 프레임마다 HintFrameMs씩 나눠 돈다(실측은 DECISIONS 2026-11-17 · 2026-11-19)
        private const long HintFrameMs = 40;      // 힌트 탐색이 한 프레임에 쓰는 시간 — 탐색 중에는 20프레임 남짓으로 그린다(처음 값 25 ms에서 바꾼 이유 · 실측은 DECISIONS 2026-11-17)
        private const int HintStepStates = 64;    // 상태를 이만큼 펼칠 때마다 시계를 본다
        private const long SlowHintMs = 50;       // 힌트 계산이 이보다 오래 걸리면 콘솔에 남긴다(휴대폰 확인용)
        private const string HintSearching = "힌트를 찾고 있어요";
        private const string HintNotFound = "힌트를 찾지 못했어요";
        private const string HintText = "힌트";    // 힌트 버튼 글자(따라 하기 — 개수 없이)
        private const int MinuteSeconds = 60;
        private const string WrongStrokeText = "손가락을 따라 끌어 주세요";
        private const float GoalPulseScale = 0.12f;   // 따라 하기 1 클리어: 목표 그림이 커졌다 작아지는 정도 · 한 번 걸리는 초
        private const float GoalPulseCycle = 1f;
        private const float LessonStrokeSlow = 3f;    // 따라 하기(정해진 획)의 붓질 연출은 이 배수로 천천히 — 붓이 줄 끝에서 출발해 지나가는 것이 보이게(2026-11-30)
        private const float LessonMixHold = 0.6f;     // 따라 하기(정해진 획): 붓이 다른 색을 만나 섞이는 칸에서 멈추는 초 — 섞이는 순간이 보이게(2026-12-01)
        private const float MaxCountedFrame = 1f;    // 이보다 긴 프레임은 앱이 뒤로 갔다 온 것 — 걸린 시간에 넣지 않는다(2026-11-10 Android 실측: 복귀 첫 프레임에 나가 있던 시간이 통째로 들어옴)

        private int _lesson = -1;    // 따라 하기 레슨(-1 = 아님) — TutorialLessons
        private bool _trapDone;      // 레슨의 일부러 막혀 보기를 마쳤는가
        private bool _rejectLogged;  // 이번에 연 판에서 받지 않은 획을 기록했는가(cb_reject_판 — 판마다 한 번)
        private SaveData _data;
        private string _stageId;   // 스테이지 파일 이름 — 기록의 키
        private string _logKey;    // 이벤트 이름 끝에 붙는 판 이름(TossLog) — 스테이지 파일 이름 · "lesson_번호" · "endless_난이도", 소문자
        private PuzzleSession _session;
        private int? _minMoves;
        private bool _symbols;
        // 붓질 연출 (Phase 7.4): 긋기 전 붓 경로와 그 칸들의 색 — 스테이지를 열 때 칸 수만큼 만든다
        private int[] _path;
        private PaintColor[] _pathBrushes;
        private PaintColor[] _pathBefore;
        private Coroutine _afterStroke;   // 물결이 끝난 뒤 클리어 반응 · 막힘 흔들림 → 안내 띠
        private Coroutine _goalPulse;     // 목표 그림 강조(따라 하기 1 클리어 띠가 떠 있는 동안)
        // 힌트 탐색(2026-11-17): 한 프레임에 끝나지 않으면 코루틴으로 프레임마다 이어 돈다.
        // 도는 동안(_hintSearch != null) 보드 입력 · 되돌리기 · 처음부터 · 힌트를 받지 않는다 — 버튼을 흐리게 하고 메서드에서도 막는다(Ctrl+Z는 Undo를 바로 부른다)
        private HintSearch _hintSearch;
        private Coroutine _hintRoutine;
        private readonly System.Diagnostics.Stopwatch _hintWork = new System.Diagnostics.Stopwatch();   // 계산에 쓴 시간(프레임 몫의 합)
        private readonly System.Diagnostics.Stopwatch _hintWait = new System.Diagnostics.Stopwatch();   // 누른 때부터 결과까지
        private int _hintFrames;          // 탐색이 걸친 프레임 수
        // 힌트 개수(2026-11-25, GDD §6): 다음 한 수를 보여 줄 때 1개를 쓴다. 판 상태가 그대로면 이미 값을 치른 수(_paidHint)를 쓰지 않고 다시 보인다 —
        // 판 상태가 바뀌는 곳(받아들인 붓질 · 되돌리기 · 처음부터 · 판 열기)에서 지운다
        private Hint? _paidHint;
        private long _hintLabelDue = long.MaxValue;   // 힌트 버튼 글자가 다음에 바뀔 시각(유닉스 초)
        private long _hintClock;                      // Update가 직전에 본 시각 — 시계가 뒤로 갔는지 본다
        private bool _noHintsShown;                   // 안내 띠에 "힌트가 없어요 · 남은 N분"이 떠 있다 — 분이 바뀌면 고치고, 힌트가 차면 끈다

        // 지금 판을 풀었는가 — 무한 모드는 풀린 판을 떠날 때 다음 퍼즐로 넘어간다
        public bool IsSolved => _session != null && _session.IsSolved;

        // 이번에 연 판에서 처음 클리어했는가 — 그림 칠하기 연출(GameFlow, Phase 5). 되돌렸다 다시 풀어도 유지
        public bool FirstClear { get; private set; }

        // 클리어 연출이 끝나 클리어 띠를 띄웠다 — GameFlow가 띠 위 작은 그림에서 그 단계를 칠한다(2026-11-12)
        public event Action ClearShown;

        // 스테이지를 연다(같은 보드 화면을 다시 쓴다). 스테이지 코드를 읽지 못하면 false.
        // paletteOverride: 주소 ?palette= (QA — 모든 스테이지를 그 팔레트로), 없으면 스테이지의 palette
        public bool Open(TextAsset asset, int number, SaveData data, string paletteOverride = null, string logKey = null)
        {
            Stage stage;
            try
            {
                stage = Stage.Parse(asset.text);
            }
            catch (FormatException e)
            {
                Debug.LogError($"스테이지 '{asset.name}' 코드를 읽지 못했습니다: {e.Message}", this);
                return false;
            }
            Open(stage, asset.name, $"{number}. {stage.Name}", data, paletteOverride, logKey);
            return true;
        }

        // 스테이지를 연다 — id는 기록의 키(파일 이름 · 무한 모드 퍼즐 번호), title은 위쪽 이름 줄 (2026-10-07 무한 모드).
        // logKey: 이벤트 이름에 붙일 판 이름(없으면 id) — 무한 모드는 퍼즐마다 이름이 달라 난이도로 묶는다
        public void Open(Stage stage, string id, string title, SaveData data, string paletteOverride = null, string logKey = null)
        {
            ColorPalette palette = ChoosePalette(paletteOverride ?? stage.Palette, id);

            _data = data;
            _stageId = id;
            _logKey = (logKey ?? id).ToLowerInvariant();
            FirstClear = false;
            _lesson = -1;
            _trapDone = false;
            _rejectLogged = false;
            _paidHint = null;
            StopAfterStroke();
            StopHintSearch();
            _session = new PuzzleSession(new Board(stage));
            _minMoves = stage.MinMoves;
            int cells = _session.Board.CellCount;
            _path = new int[cells];
            _pathBrushes = new PaintColor[cells];
            _pathBefore = new PaintColor[cells];
            _boardView.Build(_session, palette);
            _targetView.Build(_session, palette);
            _targetView.SetInteractable(false);
            _mixTable.Build(palette);
            _boardView.SetSymbols(_symbols);
            _targetView.SetSymbols(_symbols);
            _stageName.text = title;

            _data.Stats.Opened(_stageId);
            _data.SaveStats();
            TossLog.Event("cb_open_" + _logKey);
            Refresh();
        }

        // 따라 하기 레슨을 연다(TutorialLessons의 lesson번째) — 정해진 획만 그을 수 있고, 손가락 표시와 한 줄 설명이 나온다
        public bool OpenLesson(TextAsset asset, int lesson, SaveData data)
        {
            if (!Open(asset, lesson + 1, data, null, "lesson_" + (lesson + 1))) return false;
            _lesson = lesson;
            Refresh();
            return true;
        }

        // 스테이지 색 하나의 화면 색 — 판을 열 때와 같은 팔레트(주소 ?palette= 우선)로. 선택 화면의 깬 판 버튼 색(2026-11-23).
        // 빈칸이면 흰색(목표가 모두 빈칸인 판은 없다 — ContentRegressionTests가 모든 판을 풀어 본다)
        public Color StageColor(Stage stage, string name, PaintColor color, string paletteOverride) =>
            color == PaintColor.Empty ? Color.white : ChoosePalette(paletteOverride ?? stage.Palette, name).Get(color);

        // 스테이지의 팔레트 이름 → 팔레트 에셋. 이름이 없으면 기본, 모르는 이름이면 기본 + 경고
        private ColorPalette ChoosePalette(string id, string stage)
        {
            int index = _palettes.IndexOf(id);
            if (index >= 0) return _palettes.Palettes[index];
            Debug.LogWarning($"스테이지 '{stage}'의 팔레트 '{id}'가 목록에 없어 기본 팔레트를 씁니다", this);
            return _palettes.Default;
        }

        // 보드를 떠난다(목록으로). 풀던 판은 저장하지 않는다(2026-09-30 사용자 결정)
        public void Close()
        {
            StopAfterStroke();
            StopHintSearch();
            StopGoalPulse();
            if (_session != null) _data.SaveStats();
            _session = null;
        }

        // 접근성 기호 켜고 끄기 (보드와 목표 썸네일 모두) — 옵션 화면에서
        public void SetSymbols(bool visible)
        {
            _symbols = visible;
            if (_session == null) return;
            _boardView.SetSymbols(visible);
            _targetView.SetSymbols(visible);
        }

        private void OnEnable()
        {
            _boardView.BrushRequested += OnBrushRequested;
            _boardView.CellPainted += _sound.PlayCellPainted;
            _boardView.ClearCellPopped += _sound.PlayClearPop;
            _undoButton.onClick.AddListener(Undo);
            _stuckUndoButton.onClick.AddListener(Undo);
            _restartButton.onClick.AddListener(Restart);
            _hintButton.onClick.AddListener(RequestHint);
        }

        private void OnDisable()
        {
            _boardView.BrushRequested -= OnBrushRequested;
            _boardView.CellPainted -= _sound.PlayCellPainted;
            _boardView.ClearCellPopped -= _sound.PlayClearPop;
            _undoButton.onClick.RemoveListener(Undo);
            _stuckUndoButton.onClick.RemoveListener(Undo);
            _restartButton.onClick.RemoveListener(Restart);
            _hintButton.onClick.RemoveListener(RequestHint);
        }

        // PC 입력 (.claude/rules/game-code.md 입력): Ctrl+Z 되돌리기 · 방향키 칸 선택 · 숫자키 1 · 3 · 5 · 7 · 9 · 0(11시) 붓질 · Esc 선택 해제
        private void Update()
        {
            if (_session == null) return;
            // 힌트 버튼 글자: 다음 충전 시각 · 표시 분이 바뀌는 시각이 지났을 때만 다시 쓴다(매 프레임은 시각 비교뿐).
            // 기기 시계가 뒤로 갔을 때도 다시 쓴다 — 바뀔 시각이 옛 시계 기준이라 그만큼 글자가 멈춘다(2026-11-26 리뷰)
            long now = Now();
            if (now >= _hintLabelDue || now < _hintClock) RefreshHintLabel();
            _hintClock = now;
            // 패널이 보드를 덮고 있으면 키보드로 뒤의 보드를 움직이지 않고, 걸린 시간도 세지 않는다 (2026-10-05 코드 점검 8 · DECISIONS 2026-11-13)
            if (IsCovered()) return;
            // 걸린 시간은 앱이 앞에 있고 아직 풀지 못했을 때만 센다
            float frame = Time.unscaledDeltaTime;
            if (!_session.IsSolved && Application.isFocused && frame < MaxCountedFrame) _data.Stats.AddTime(_stageId, frame);

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.zKey.wasPressedThisFrame && (keyboard.ctrlKey.isPressed || keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed))
            {
                Undo();
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame) _boardView.ClearSelection();
            if (keyboard.rightArrowKey.wasPressedThisFrame) _boardView.MoveSelection(Vector2.right);
            if (keyboard.leftArrowKey.wasPressedThisFrame) _boardView.MoveSelection(Vector2.left);
            if (keyboard.upArrowKey.wasPressedThisFrame) _boardView.MoveSelection(Vector2.up);
            if (keyboard.downArrowKey.wasPressedThisFrame) _boardView.MoveSelection(Vector2.down);
            if (Pressed(keyboard.digit1Key, keyboard.numpad1Key)) _boardView.BrushSelected(HexDirection.Clock1);
            if (Pressed(keyboard.digit3Key, keyboard.numpad3Key)) _boardView.BrushSelected(HexDirection.Clock3);
            if (Pressed(keyboard.digit5Key, keyboard.numpad5Key)) _boardView.BrushSelected(HexDirection.Clock5);
            if (Pressed(keyboard.digit7Key, keyboard.numpad7Key)) _boardView.BrushSelected(HexDirection.Clock7);
            if (Pressed(keyboard.digit9Key, keyboard.numpad9Key)) _boardView.BrushSelected(HexDirection.Clock9);
            if (Pressed(keyboard.digit0Key, keyboard.numpad0Key)) _boardView.BrushSelected(HexDirection.Clock11);
        }

        private static bool Pressed(KeyControl digit, KeyControl numpad) => digit.wasPressedThisFrame || numpad.wasPressedThisFrame;

        private void OnBrushRequested(int cell, HexDirection dir)
        {
            if (_session == null || _session.IsSolved || _hintSearch != null) return;
            // 따라 하기: 손가락이 가리킨 줄 · 방향만 긋는다(혼자 풀기 레슨은 아무 획이나). 아니면 안내를 다시 보인다
            if (_lesson >= 0 && !TutorialLessons.IsFree(_lesson) && !LessonAllows(cell, dir, out bool hasGuide))
            {
                // 받지 않은 획은 줄이 다르든 방향만 어긋났든 알린다 — 말없이 무시하면 고장으로 보인다(2026-12-11 앱인토스 제보)
                ShowLessonGuide();
                if (hasGuide) ShowGuideText(WrongStrokeText);
                if (!_rejectLogged)
                {
                    _rejectLogged = true;
                    TossLog.Event("cb_reject_" + _logKey);
                }
                return;
            }
            int count = _session.Trace(cell, dir, _path, _pathBrushes);
            for (int k = 0; k < count; k++) _pathBefore[k] = _session.ColorAt(_path[k]);
            bool wasDead = _session.IsDead;
            if (!_session.Brush(cell, dir)) return;
            _paidHint = null;
            if (!_session.IsDead) _sound.PlayStroke(_session.MoveCount, _minMoves);   // 막히는 획은 물결 뒤 AfterStroke에서 wrong
            _data.Stats.Stroked(_stageId);
            if (_session.IsSolved)
            {
                if (!_data.Progress.IsCleared(_stageId)) FirstClear = true;
                _data.Progress.RecordClear(_stageId, _session.MoveCount);
                _data.Stats.Cleared(_stageId, _session.MoveCount);
                _data.SaveProgress();
                _data.SaveStats();
                TossLog.Event("cb_clear_" + _logKey, "moves", _session.MoveCount.ToString());
            }
            else if (_session.IsDead && !wasDead) TossLog.Event("cb_stuck_" + _logKey);
            // 플레이 기록은 획마다 저장하지 않는다 — 판을 열 때 · 떠날 때 · 클리어 · 백그라운드 때만(앱인토스 저장소 호출 수, 2026-12-05)
            // 클리어 · 새로 막힘은 물결이 끝난 뒤 반응과 함께 안내 띠를 띄운다(이미 막혀 있었으면 띠는 그대로)
            bool react = _session.IsSolved || (_session.IsDead && !wasDead);
            StopAfterStroke();
            Refresh(react);
            bool guided = _lesson >= 0 && !TutorialLessons.IsFree(_lesson);
            float wave = _boardView.PlayStroke(_path, _pathBefore, _pathBrushes, count, guided ? LessonStrokeSlow : 1f, guided ? LessonMixHold : 0f);
            if (react) _afterStroke = StartCoroutine(AfterStroke(wave, _session.IsSolved));
            else if (guided) _afterStroke = StartCoroutine(GuideAfterStroke(wave));
        }

        // 따라 하기(정해진 획): 붓이 줄을 다 지나간 뒤에 다음 획 안내를 보인다 — 그동안 안내를 치우고 보드 입력을 잠가 붓을 보게 한다(2026-11-30).
        // 도중에 되돌리기 · 처음부터를 누르면 StopAfterStroke 뒤 Refresh가 잠금과 안내를 다시 정한다
        private IEnumerator GuideAfterStroke(float wave)
        {
            _boardView.HideGuide();
            _guideBanner.SetActive(false);
            _boardView.SetInteractable(false);
            yield return Wait(wave);
            _afterStroke = null;
            _boardView.SetInteractable(true);
            ShowLessonGuide();
        }

        private IEnumerator AfterStroke(float wave, bool solved)
        {
            yield return Wait(wave);
            if (solved)
            {
                yield return Wait(_boardView.PlayClear());
                _clearBanner.SetActive(true);
                if (_lesson >= 0 && TutorialLessons.PointsAtGoal(_lesson)) _goalPulse = StartCoroutine(PulseGoal());
                ClearShown?.Invoke();
            }
            else
            {
                _sound.PlayWrong();
                _boardView.PlayShake();
                _stuckBanner.SetActive(true);
            }
            _afterStroke = null;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime) yield return null;
        }

        private void StopAfterStroke()
        {
            if (_afterStroke == null) return;
            StopCoroutine(_afterStroke);
            _afterStroke = null;
        }

        // 목표 그림 강조: 커졌다 작아지기를 되풀이한다(멈추면 원래 크기)
        private IEnumerator PulseGoal()
        {
            Transform goal = _targetView.transform;
            for (float time = 0f; ; time += Time.unscaledDeltaTime)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(time / GoalPulseCycle * 2f * Mathf.PI);
                goal.localScale = Vector3.one * (1f + GoalPulseScale * k);
                yield return null;
            }
        }

        private void StopGoalPulse()
        {
            if (_goalPulse != null) StopCoroutine(_goalPulse);
            _goalPulse = null;
            _targetView.transform.localScale = Vector3.one;
        }

        private bool IsCovered()
        {
            foreach (GameObject overlay in _overlays)
            {
                if (overlay != null && overlay.activeInHierarchy) return true;
            }
            return false;
        }

        // 되돌리기 · 처음부터는 끌던 획을 버린다 — 바뀐 상태에 옛 미리보기 · 옛 획이 남지 않게 (2026-10-05 코드 점검 9)
        private void Undo()
        {
            bool wasDead = _session != null && _session.IsDead;
            if (_session == null || _hintSearch != null || !_session.Undo()) return;
            if (_lesson >= 0 && wasDead) _trapDone = true;   // 따라 하기: 막혔다가 되돌리면 본 풀이로
            _paidHint = null;
            StopAfterStroke();
            _boardView.CancelDrag();
            _data.Stats.Undid(_stageId);
            Refresh();
        }

        private void Restart()
        {
            if (_session == null || _hintSearch != null || _session.MoveCount == 0) return;
            if (_lesson >= 0 && _session.IsDead) _trapDone = true;
            StopAfterStroke();
            _boardView.CancelDrag();
            _session.Restart();
            _paidHint = null;
            _data.Stats.Restarted(_stageId);
            Refresh();
        }

        // 앱이 뒤로 가면 쌓인 시간을 저장한다 (WebGL은 탭을 닫을 때 알림이 없다)
        private void OnApplicationFocus(bool focus)
        {
            if (!focus && _session != null) _data.SaveStats();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _session != null) _data.SaveStats();
        }

        // holdBanners: 클리어 · 막힘 띠를 아직 띄우지 않는다(붓질 연출 뒤 AfterStroke가 띄움)
        private void Refresh(bool holdBanners = false)
        {
            StopGoalPulse();
            _boardView.Render();
            _targetView.Render();
            // 수 카운터: 현재 / 최소 (최소 수가 없는 스테이지는 현재만) · 최고 기록
            int? best = _data.Progress.BestMoves(_stageId);
            string counter = _minMoves.HasValue ? $"{_session.MoveCount} / {_minMoves.Value}수" : $"{_session.MoveCount}수";
            _moveCounter.text = best.HasValue ? $"{counter} · 최고 {best.Value}" : counter;
            bool solved = _session.IsSolved;
            // 힌트 탐색 중에는 보드 입력 · 되돌리기 · 처음부터 · 힌트를 모두 잠근다 — 잠금은 여기 한 곳에서 정한다(2026-11-17)
            bool searching = _hintSearch != null;
            // 클리어하거나 막히면 보드 입력을 잠근다(되돌리면 풀린다). 막힌 뒤에는 더 그어도 완성할 수 없다 — GDD §2.5 "헛수고를 막는다"(2026-10-08 사용자 결정)
            _boardView.SetInteractable(!solved && !_session.IsDead && !searching);
            _clearBanner.SetActive(solved && !holdBanners);
            if (solved)
            {
                if (_lesson >= 0) _clearLabel.text = TutorialLessons.Done(_lesson);
                else _clearLabel.text = ClearText(_session.MoveCount, _minMoves, best.Value);
            }
            _stuckBanner.SetActive(!solved && _session.IsDead && !holdBanners);
            _undoButton.interactable = _session.MoveCount > 0 && !searching;
            _restartButton.interactable = _session.MoveCount > 0 && !searching;
            // 안내(따라 하기 · 힌트)는 상태가 바뀔 때마다 지운다 — 따라 하기면 다음 획 안내를 다시 보인다. 따라 하기에서는 힌트를 쓰지 않는다(버튼은 흐리게 — 혼자 풀기 레슨만 씀)
            _boardView.HideGuide();
            _guideBanner.SetActive(false);
            _noHintsShown = false;
            // 힌트가 0개여도 버튼은 켜 둔다 — 눌러야 남은 시간 안내가 나온다
            _hintButton.interactable = !solved && !searching && (_lesson < 0 || TutorialLessons.IsFree(_lesson));
            RefreshHintLabel();
            if (_lesson >= 0 && !solved) ShowLessonGuide();
        }

        // 클리어 띠 문구(2026-11-25 — 지적 L1): "완벽!"은 이번 판을 최소 수로 깼을 때만. 저장된 최고 기록이 완벽이어도 이번에 더 많이 뒀으면 "완성!"
        // (목록 버튼의 별은 기록 기준 그대로 — 한 번이라도 최소 수로 깼다는 표시). moves: 이번 판의 수, best: 이번 판까지 넣은 최고 기록
        public static string ClearText(int moves, int? minMoves, int best) =>
            minMoves.HasValue && moves <= minMoves.Value ? $"완벽! 최소 {moves}수" : $"완성! 최고 {best}수";

        // 따라 하기: 지금 그을 획이 있으면 손가락 표시 · 한 줄 설명(막혀서 되돌려야 할 때는 막힘 띠의 되돌리기를 쓴다). 혼자 풀기 레슨은 안내 한 줄만
        private void ShowLessonGuide()
        {
            if (_session.IsDead) return;
            if (TutorialLessons.IsFree(_lesson))
            {
                ShowGuideText(TutorialLessons.Note(_lesson));
                return;
            }
            if (!TutorialLessons.TryGetGuide(_lesson, _session.MoveCount, _trapDone, out TutorialLessons.Guide guide)) return;
            // 손가락만 — 안내선 · 결과 색은 끌 때 보인다(사용자 2026-11-25: "손가락만 보이는게 더 직관적")
            _boardView.ShowGuide(_session.Board.IndexOf(guide.Cell), guide.Direction, withPreview: false);
            ShowGuideText(guide.Caption);
        }

        // 손가락이 가리킨 획과 결과가 같은 획인가 — 같은 줄 · 같은 방향이면 어느 칸에서 시작해도 받는다.
        // 손가락 칸에서 시작한 획만 받던 것(2026-11-13)을 풀었다: 너무 빡빡하고, 줄이 끝에서 끝까지 간다는 것만 전하면 된다(2026-12-11 사용자, DECISIONS.md)
        // hasGuide: 지금 그을 획이 있는가(없으면 따로 알릴 것이 없다)
        private bool LessonAllows(int cell, HexDirection dir, out bool hasGuide)
        {
            hasGuide = false;
            if (_session.IsDead || !TutorialLessons.TryGetGuide(_lesson, _session.MoveCount, _trapDone, out TutorialLessons.Guide guide)) return false;
            hasGuide = true;
            return dir == guide.Direction && _session.Board.CoordOf(cell).LineKey(dir) == guide.Cell.LineKey(dir);
        }

        // 힌트 버튼 (GDD §6, 2026-11-25) — 최대 3개 · 30분마다 1개(HintStock). 0개면 탐색하지 않고 남은 시간을 안내한다(막다른 길도 알려 주지 않음).
        // 1개 이상이면 탐색하고, 결과가 다음 한 수일 때만 1개를 쓴다(FinishHint). 혼자 풀기 레슨은 쓰지 않는다 — 0개여도 탐색. "완벽"과 무관
        private void RequestHint()
        {
            if (_session == null || _session.IsSolved || _hintSearch != null || (_lesson >= 0 && !TutorialLessons.IsFree(_lesson))) return;
            if (_paidHint.HasValue)
            {
                // 판 상태가 그대로다 — 이미 값을 치른 수를 탐색 · 소모 · 횟수 세기 없이 다시 보인다(0개여도)
                _boardView.CancelDrag();
                ShowNextHint(_paidHint.Value);
                return;
            }
            if (_lesson < 0 && HintCount(Now()) == 0)
            {
                ShowNoHints();
                return;
            }
            ShowHint();
        }

        // 스케치북 건너뛰기용(GameFlow.SkipEndless) — 지금 힌트 개수. 0이면 남은 시간을 안내한다.
        // 1개 이상이면(확인 창이 뜬다) 창 뒤에서 판이 바뀌지 않게 정리한다:
        // 끌던 획을 버린다 — 다른 손가락으로 끌던 중이면 창이 뜬 뒤 손가락을 뗄 때 획이 그어진다(2026-11-26 리뷰).
        // 진행 중인 힌트 탐색을 버린다(쓰지 않음) — 탐색은 창이 떠 있어도 계속 돌아, 두면 창 뒤에서 1개를 쓰고 [건너뛰기]로 1개를 더 쓴다
        public int HintsForSkip()
        {
            int count = HintCount(Now());
            if (count == 0)
            {
                ShowNoHints();
                return 0;
            }
            _boardView.CancelDrag();
            if (_hintSearch != null)
            {
                StopHintSearch();
                Refresh();
            }
            return count;
        }

        // 스케치북 건너뛰기 값 — 힌트 1개를 쓰고 저장한다. 없으면 false와 남은 시간 안내
        public bool SpendHintForSkip()
        {
            if (SpendHint()) return true;
            ShowNoHints();
            return false;
        }

        // 지금 힌트 개수. 기기 시계가 저장된 충전 시각보다 뒤라 충전 시계를 지금부터 다시 세게 됐으면 그 값을 한 번 저장한다(2026-11-26 코드 리뷰) —
        // 저장하지 않으면 저장된 시각이 계속 미래라 켤 때마다 30분이 처음부터 다시 시작한다
        private int HintCount(long now)
        {
            int count = _data.Hints.Count(now);
            if (_data.Hints.TakeClockReset()) _data.SaveHints();
            return count;
        }

        private bool SpendHint()
        {
            if (!_data.Hints.TrySpend(Now())) return false;
            _data.SaveHints();
            RefreshHintLabel();
            return true;
        }

        // 힌트가 없다 — 다음 힌트까지 남은 시간을 안내 띠에(분은 올림 — 0분은 나오지 않는다).
        // 막힌 판에서는 띄우지 않는다(2026-11-26 리뷰): 안내 띠는 막힘 띠와 같은 자리라 막힘 띠와 그 안의 되돌리기를 가린다 — 막힘은 바로 보여야 한다(CLAUDE.md §5).
        // 남은 시간은 힌트 버튼 글자에 있다. 붓질 연출 중(막힘 띠가 뜨기 전)에 눌러도 연출을 끊지 않는다 — 연출이 도는 것은 막 막혔을 때뿐이다(풀린 판은 여기 오지 않는다)
        private void ShowNoHints()
        {
            if (_session.IsDead) return;
            ShowGuideText(NoHintsText(_data.Hints.SecondsToNext(Now())));
            _noHintsShown = true;
        }

        private static string NoHintsText(long wait) => $"힌트가 없어요 · 다음 힌트까지 {Minutes(wait)}분";

        // 힌트 버튼 글자 — 남은 개수, 0개면 다음 힌트까지 남은 분. 따라 하기는 힌트를 쓰지 않아 개수 없이.
        // 글자가 다음에 바뀔 시각(_hintLabelDue)도 여기서 정한다
        private void RefreshHintLabel()
        {
            if (_lesson >= 0)
            {
                _hintLabel.text = HintText;
                _hintLabelDue = long.MaxValue;
                return;
            }
            long now = Now();
            int count = HintCount(now);
            long wait = _data.Hints.SecondsToNext(now);
            if (count > 0)
            {
                _hintLabel.text = $"힌트 {count}";
                _hintLabelDue = wait > 0 ? now + wait : long.MaxValue;   // 가득이면 바뀔 일이 없다
            }
            else
            {
                _hintLabel.text = $"힌트 · {Minutes(wait)}분";
                _hintLabelDue = now + (wait - 1) % MinuteSeconds + 1;    // 표시 분이 바뀌는 때
            }
            // 떠 있는 "힌트가 없어요" 안내도 같은 때 맞춘다 — 분이 바뀌면 문구를 고치고, 힌트가 찼으면 끈다(2026-11-26 리뷰)
            if (!_noHintsShown) return;
            if (count > 0)
            {
                _guideBanner.SetActive(false);
                _noHintsShown = false;
            }
            else
            {
                _guideLabel.text = NoHintsText(wait);
            }
        }

        private static long Minutes(long seconds) => (seconds + MinuteSeconds - 1) / MinuteSeconds;

        // 지금 시각(유닉스 초) — 힌트 충전 계산에 넘긴다. WebGL에서는 브라우저 시계
        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // 힌트 탐색을 시작한다. 첫 프레임 몫 안에 끝나면 바로 결과를 보이고, 아니면 "찾는 중" 안내를 띄우고 프레임마다 이어 돈다(CLAUDE.md §6)
        private void ShowHint()
        {
            if (_session == null || _session.IsSolved || _hintSearch != null) return;
            if (_afterStroke != null)
            {
                // 붓질 연출 중이면 끝난 모습으로 정리한 뒤(막힘 띠가 나중에 겹쳐 뜨지 않게)
                StopAfterStroke();
                Refresh();
            }
            _boardView.CancelDrag();
            // 횟수는 요청할 때 한 번 센다 — 탐색을 버려도(목록으로 나감) 누른 횟수다
            _data.Stats.Hinted(_stageId);

            _hintSearch = _session.StartHint(HintLimit);
            _hintWork.Reset();
            _hintWait.Restart();
            _hintFrames = 0;
            if (RunHintFrame())
            {
                FinishHint(false);
                return;
            }
            // 한 프레임에 끝나지 않았다 — Refresh가 잠그고(_hintSearch를 본다) 이전 힌트의 손가락 표시도 지운다
            Refresh();
            ShowGuideText(HintSearching);
            _hintRoutine = StartCoroutine(SearchHint());
        }

        private IEnumerator SearchHint()
        {
            do yield return null;
            while (!RunHintFrame());
            _hintRoutine = null;
            FinishHint(true);
        }

        // 이번 프레임 몫만큼 탐색한다. 힌트가 정해졌으면 true
        private bool RunHintFrame()
        {
            _hintFrames++;
            long end = _hintWork.ElapsedMilliseconds + HintFrameMs;
            _hintWork.Start();
            bool done = false;
            try
            {
                while (!done && _hintWork.ElapsedMilliseconds < end) done = _hintSearch.Step(HintStepStates);
            }
            catch
            {
                // 탐색이 예외로 죽어도 잠금이 남지 않게 버리고 실패를 알린다 — 예외는 그대로 던져 콘솔에 남긴다
                StopHintSearch();
                Refresh();
                ShowGuideText(HintNotFound);
                throw;
            }
            finally
            {
                _hintWork.Stop();
            }
            return done;
        }

        // 힌트 탐색을 버린다(보드를 떠남 · 다른 판을 엶) — 이 오브젝트는 보드 화면이 꺼져도 켜져 있어 코루틴이 저절로 멈추지 않는다.
        // 잠금은 뒤따르는 Refresh(Open)가 맞춘다
        private void StopHintSearch()
        {
            if (_hintRoutine != null) StopCoroutine(_hintRoutine);
            _hintRoutine = null;
            _hintSearch = null;
        }

        // locked: 여러 프레임에 걸쳐 잠가 둔 탐색이었다 — 잠금을 그냥 풀지 않고 지금 상태 기준(Refresh)으로 되돌린다(막힌 판의 보드 입력은 잠긴 채, CLAUDE.md §5)
        private void FinishHint(bool locked)
        {
            Hint hint = _hintSearch.Result;
            _hintSearch = null;
            if (_hintWork.ElapsedMilliseconds > SlowHintMs) Debug.Log($"힌트 계산 {_hintWork.ElapsedMilliseconds} ms · 누른 뒤 {_hintWait.ElapsedMilliseconds} ms · {_hintFrames}프레임 ({_stageId})", this);
            if (locked) Refresh();

            switch (hint.Kind)
            {
                case HintKind.Next:
                    // 힌트는 결과가 다음 한 수일 때만, 결과가 나온 뒤에 쓴다(막다른 길 · 못 찾음은 쓰지 않음). 혼자 풀기 레슨은 쓰지 않는다
                    if (_lesson < 0)
                    {
                        if (!SpendHint())
                        {
                            ShowNoHints();
                            break;
                        }
                        _paidHint = hint;
                    }
                    ShowNextHint(hint);
                    break;
                case HintKind.Undo:
                    ShowGuideText($"지금은 풀 수 없어요 · {hint.Count}수 되돌려 보세요");
                    break;
                default:
                    ShowGuideText(HintNotFound);
                    break;
            }
        }

        // 다음 한 수 — 줄의 출발 끝(붓이 처음 지나는 칸)에서 그 방향으로 끄는 모습과 남은 수
        private void ShowNextHint(Hint hint)
        {
            _session.Trace(hint.Move.Cell, hint.Move.Direction, _path, _pathBrushes);
            _boardView.ShowGuide(_path[0], hint.Move.Direction);
            ShowGuideText($"표시한 대로 그어 보세요 · 남은 {hint.Count}수");
        }

        // 안내 띠는 막힘 띠와 같은 자리 — 안내를 보이는 동안 막힘 띠를 가린다(다음 Refresh에서 돌아온다)
        private void ShowGuideText(string text)
        {
            _noHintsShown = false;
            _stuckBanner.SetActive(false);
            _guideLabel.text = text;
            _guideBanner.SetActive(true);
        }
    }
}
