using System.Linq;
using ColoringBoot.Game;
using ColoringBoot.LevelEditor;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 프리팹 · 보드 씬 구성 (Phase 1.2에서 만들고 Phase 2에서 확장) — run_script(file=AgentScripts/Build/BoardSceneBuilder.cs, entry=...)
// BuildPrefabs → BuildScene 순서. 둘 다 다시 실행하면 같은 결과로 덮어쓴다(씬은 Main Camera만 남기고 다시 만든다)
public static class BoardSceneBuilder
{
    private const string SpriteFolder = "Assets/Art/Sprites/";
    private const string CellPrefabPath = "Assets/Prefabs/Cell.prefab";
    private const string ButtonPrefabPath = "Assets/Prefabs/DirectionButton.prefab";
    private const string OldScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ScenePath = "Assets/Scenes/Board.unity";
    private const string FontAssetPath = "Assets/Art/Fonts/Dongle SDF.asset";
    // 게임이 여는 챕터(차례대로) — 데이터는 챕터마다 Assets/Data/Chapters/ChapterN/ (2026-10-07). 챕터를 등록할 때 번호를 하나씩 더한다(2026-11-14)
    private static readonly int[] Chapters = { 1, 2, 3, 4, 5 };
    private static string ChapterFolder(int chapter) => $"Assets/Data/Chapters/Chapter{chapter}";
    // 제목 · 부제 · 목록 · 그림 — AgentScripts/Setup/Phase8ChapterFolders.cs(챕터 1) · Phase8Chapters.cs(챕터 2~)가 만듦
    private static string ChapterPath(int chapter) => ChapterFolder(chapter) + "/Chapter.asset";
    private const string LabCatalogPath = "Assets/Data/Lab/LabCatalog.asset";   // 시험 목록(?lab) — AgentScripts/Build/StageOrder.cs SetLabOrder 먼저
    private const string TutorialCatalogPath = "Assets/Data/Tutorial/TutorialCatalog.asset";   // 따라 하기 — StageOrder.SetTutorialOrder 먼저
    private const string PaletteCatalogPath = "Assets/Data/Palettes/PaletteCatalog.asset";
    private const string SoundFolder = "Assets/Sound/Effect";
    private const int StrokeClipCount = 8;   // move-1 ~ move-8
    private const string EndlessFolder = "Assets/Data/Endless";   // 무한 모드 퍼즐 묶음 — AgentScripts/Build/EndlessPoolBuilder.cs 먼저 (2026-10-07)
    private static readonly string[] EndlessTiers = { "Easy", "Normal", "Hard" };
    private const string EditorScenePath = "Assets/Scenes/LevelEditor.unity";
    private const string ThemePath = "Assets/Data/Settings/UiTheme.asset";             // 디자인 기준(Phase 7.1) — 없으면 기본값으로 만든다
    private const string MotionPath = "Assets/Data/Settings/MotionSettings.asset";     // 보드 연출 값(Phase 7.4) — 없으면 기본값으로 만든다

    // 화면 색은 디자인 기준(UiTheme)에서 — 보드 칸 선택 링만 그대로
    private static UiTheme _theme;
    private static UiTheme T => _theme != null ? _theme : (_theme = LoadTheme());
    private static Color Lead => T.Ink;           // 칸 테두리 · 마커 테두리 · 외곽선
    private static Color Warn => T.Warn;          // 막힘
    private static readonly Color Focus = Hex("#2E6BD1");   // 보드 칸 선택
    private static Color Strong => T.Ink;         // 글자 · 채운 버튼 · 안내 바탕
    private static Color StrongInk => T.SurfaceInk;
    private static Color Muted => T.Muted;        // 보조 글자

    private static UiTheme LoadTheme() => LoadOrCreate<UiTheme>(ThemePath);

    // 값 에셋: 있으면 그대로(사람이 고친 값 유지), 없으면 코드 기본값으로 만든다
    private static TAsset LoadOrCreate<TAsset>(string path) where TAsset : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<TAsset>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<TAsset>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        return asset;
    }

    public static string BuildPrefabs()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");

        // 칸: 모든 층이 칸 크기(반지름 × 2 정사각형)에 비례한다 — BoardView가 sizeDelta만 바꾼다
        var cell = NewUI("Cell", null);
        var view = cell.AddComponent<CellView>();
        AddImage("Border", cell, "HexFill", Lead, 0f, 1f);
        Image fill = AddImage("Fill", cell, "HexFill", Color.white, 0.04f, 0.96f);
        GameObject marker = AddImage("Marker", cell, "HexFill", Lead, 0.35f, 0.65f).gameObject;
        Image markerFill = AddImage("MarkerFill", marker, "HexFill", Color.white, 0.15f, 0.85f);
        GameObject dead = AddImage("DeadRing", cell, "HexRing", Warn, 0.1f, 0.9f).gameObject;
        GameObject select = AddImage("SelectRing", cell, "HexRing", Focus, 0.02f, 0.98f).gameObject;
        // 미리보기 결과: 칠해질 색을 작은 반투명 육각형으로(프로토타입 0.72배 · 불투명도 0.92)
        Image ghost = AddImage("Ghost", cell, "HexFill", new Color(1f, 1f, 1f, 0.92f), 0.14f, 0.86f);
        ghost.transform.SetSiblingIndex(fill.transform.GetSiblingIndex() + 1);
        dead.SetActive(false);
        select.SetActive(false);
        ghost.gameObject.SetActive(false);
        // 접근성 기호 (R · Y · B) — 칸 크기에 맞춰 글자 크기 자동
        TMP_Text symbol = Label(cell, "", 40f);
        symbol.gameObject.name = "Symbol";
        symbol.rectTransform.anchorMin = Vector2.one * 0.18f;
        symbol.rectTransform.anchorMax = Vector2.one * 0.82f;
        symbol.enableAutoSizing = true;
        symbol.fontSizeMin = 8f;
        symbol.fontSizeMax = 72f;
        symbol.gameObject.SetActive(false);
        SetRefs(view, ("_fill", fill), ("_marker", marker), ("_markerFill", markerFill), ("_deadRing", dead), ("_selectRing", select), ("_ghost", ghost), ("_symbol", symbol));
        PrefabUtility.SaveAsPrefabAsset(cell, CellPrefabPath);
        Object.DestroyImmediate(cell);

        // 방향 버튼: 원 + 오른쪽을 가리키는 화살표. BoardView가 방향에 맞게 돌린다
        var button = NewUI("DirectionButton", null);
        Image circle = button.AddComponent<Image>();
        circle.sprite = Sprite("Circle");
        circle.color = Strong;
        button.AddComponent<Button>().targetGraphic = circle;
        AddImage("Arrow", button, "Arrow", StrongInk, 0f, 1f);
        PrefabUtility.SaveAsPrefabAsset(button, ButtonPrefabPath);
        Object.DestroyImmediate(button);

        return $"프리팹 → {CellPrefabPath}, {ButtonPrefabPath}";
    }

    // 레벨 에디터 씬 (에디터 전용 — 빌드 씬 목록에 넣지 않는다). 다 만들면 보드 씬을 다시 연다.
    // chapter: 레벨 에디터가 여는 · 저장하는 챕터 목록(Chapters/ChapterN/Stages/) — 새 챕터를 만들 때 그 번호로, 끝나면 1로 되돌린다
    public static string BuildEditorScene(int chapter = 1)
    {
        Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(EditorScenePath) != null
            ? EditorSceneManager.OpenScene(EditorScenePath)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);

        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        var camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Hex("#D9DFDC");

        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var cellPrefab = AssetDatabase.LoadAssetAtPath<CellView>(CellPrefabPath);
        var buttonPrefab = AssetDatabase.LoadAssetAtPath<Button>(ButtonPrefabPath);

        // 위쪽 절반 = 보드 (아래쪽은 IMGUI 조작 패널)
        var gridArea = NewUI("PaintGrid", canvasObject);
        Stretch(gridArea, new Vector2(40f, 940f), new Vector2(-40f, -40f));
        gridArea.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        var grid = gridArea.AddComponent<PaintGridView>();
        SetRefs(grid, ("_cellPrefab", cellPrefab));

        // 획 기록용 게임 보드 원본 — 꺼 둔 채로, 기록할 때 복제해서 쓴다
        var recordArea = NewUI("RecordBoardTemplate", canvasObject);
        Stretch(recordArea, new Vector2(40f, 940f), new Vector2(-40f, -40f));
        recordArea.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        var recordView = recordArea.AddComponent<BoardView>();
        SetRefs(recordView, ("_cellPrefab", cellPrefab), ("_directionButtonPrefab", buttonPrefab));
        SetValues(recordView, ("_showJudgement", false));
        recordArea.SetActive(false);

        // 시험 플레이용 게임 보드 원본 — 획 기록용과 같고 목표 마커 · 막힘 표시만 켜져 있다(2026-10-13)
        var playArea = NewUI("PlayBoardTemplate", canvasObject);
        Stretch(playArea, new Vector2(40f, 940f), new Vector2(-40f, -40f));
        playArea.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        var playView = playArea.AddComponent<BoardView>();
        SetRefs(playView, ("_cellPrefab", cellPrefab), ("_directionButtonPrefab", buttonPrefab));
        playArea.SetActive(false);

        var editor = new GameObject("LevelEditor", typeof(LevelEditorController));
        SetRefs(editor.GetComponent<LevelEditorController>(),
            ("_grid", grid),
            ("_recordTemplate", recordView),
            ("_playTemplate", playView),
            ("_catalog", Asset<StageCatalog>(ChapterFolder(chapter) + "/StageCatalog.asset")),
            ("_palettes", AssetDatabase.LoadAssetAtPath<PaletteCatalog>(PaletteCatalogPath)),
            ("_gameFont", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath)));

        EditorSceneManager.SaveScene(scene, EditorScenePath);
        int roots = scene.rootCount;
        EditorSceneManager.OpenScene(ScenePath);
        return $"에디터 씬 → {EditorScenePath} (루트 {roots}개, 빌드 목록 {EditorBuildSettings.scenes.Length}개 — 넣지 않음)";
    }

    public static string BuildScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OldScenePath) != null)
        {
            string error = AssetDatabase.RenameAsset(OldScenePath, "Board");
            if (!string.IsNullOrEmpty(error)) return $"씬 이름 변경 실패: {error}";
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "Main Camera") Object.DestroyImmediate(root);
            else root.GetComponent<Camera>().backgroundColor = T.Background;
        }

        var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 기준 영역이 어느 비율에서도 다 보이게

        // 모든 UI는 안전영역 패널 아래 (노치 · Dynamic Island 침범 방지)
        var safeArea = NewUI("SafeArea", canvasObject);
        Stretch(safeArea, Vector2.zero, Vector2.zero);
        safeArea.AddComponent<SafeAreaFitter>();

        var cellPrefab = AssetDatabase.LoadAssetAtPath<CellView>(CellPrefabPath);
        var buttonPrefab = AssetDatabase.LoadAssetAtPath<Button>(ButtonPrefabPath);

        // 화면(타이틀 · 선택 · 보드 · 그림)은 GameFlow가 켜고 끈다. 옵션 · 기록 패널은 그 위를 덮는다. 모두 켜질 때 짧게 나타난다(ScreenFade)
        GameObject titleScreen = TitleScreen(safeArea, out Button startButton, out Button endlessButton);
        StageSelectView selectView = SelectScreen(safeArea, out Button selectOptionsButton, out ChapterView selectPicture, out BookPage selectBook, out Button selectEndlessButton);
        EndlessView endlessView = EndlessScreen(safeArea);
        var boardScreen = NewUI("BoardScreen", safeArea);
        Stretch(boardScreen, Vector2.zero, Vector2.zero);
        Fade(boardScreen);

        // 위 버튼 줄: 목록(왼쪽) · 옵션(오른쪽)
        Button backButton = TopButton(boardScreen, "BackButton", "목록", false);
        Button boardOptionsButton = TopButton(boardScreen, "OptionsButton", "옵션", true);
        // 무한 모드 건너뛰기 (2026-10-07) — 위 버튼 줄 가운데, 무한 모드에서만 GameFlow가 켠다
        Button skipButton = TopButton(boardScreen, "SkipButton", "건너뛰기", false);
        var skipRect = (RectTransform)skipButton.transform;
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(0.5f, 1f);
        skipRect.anchoredPosition = new Vector2(0f, -30f);
        skipRect.sizeDelta = new Vector2(240f, 90f);
        skipButton.gameObject.SetActive(false);

        // 스테이지 이름 · 수 카운터(왼쪽), 목표 그림 썸네일(오른쪽)
        TMP_Text stageName = TopLeftText(boardScreen, "StageName", -150f, 90f, 64f, Strong);
        // 동글은 받침이 기준선 아래로 내려가 -250이면 이름의 받침(울타리의 "울")이 수 표시에 닿았다(2026-11-23)
        TMP_Text moveCounter = TopLeftText(boardScreen, "MoveCounter", -270f, 70f, 52f, Muted);
        var target = NewUI("TargetView", boardScreen);
        var targetRect = (RectTransform)target.transform;
        targetRect.anchorMin = targetRect.anchorMax = targetRect.pivot = new Vector2(1f, 1f);
        targetRect.anchoredPosition = new Vector2(-40f, -140f);
        targetRect.sizeDelta = new Vector2(300f, 300f);
        var targetView = target.AddComponent<BoardView>();
        SetRefs(targetView, ("_cellPrefab", cellPrefab), ("_directionButtonPrefab", buttonPrefab));
        SetValues(targetView, ("_showTarget", true), ("_fitMargin", 0.6f), ("_maxRadius", 60f), ("_emptyColor", T.EmptyCell));

        // 색 조합표 한 줄
        var mix = NewUI("MixTable", boardScreen);
        var mixRect = (RectTransform)mix.transform;
        mixRect.anchorMin = mixRect.anchorMax = mixRect.pivot = new Vector2(0.5f, 1f);
        mixRect.anchoredPosition = new Vector2(0f, -460f);
        mixRect.sizeDelta = new Vector2(1000f, 60f);
        var layout = mix.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        layout.spacing = 4f;
        var mixTable = mix.AddComponent<MixTableView>();
        SetRefs(mixTable, ("_chipSprite", Sprite("HexFill")));
        SetValues(mixTable, ("_textColor", Muted));

        // 보드 영역: 위 줄 · 조합표 · 아래 안내와 버튼 자리를 뺀 나머지. 투명 Image가 탭 · 드래그를 받는다
        var boardArea = NewUI("BoardArea", boardScreen);
        Stretch(boardArea, new Vector2(40f, 420f), new Vector2(-40f, -540f));
        var hitArea = boardArea.AddComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        var boardView = boardArea.AddComponent<BoardView>();
        SetRefs(boardView, ("_cellPrefab", cellPrefab), ("_directionButtonPrefab", buttonPrefab));
        SetValues(boardView, ("_emptyColor", T.EmptyCell), ("_emptyTrailColor", new Color(Lead.r, Lead.g, Lead.b, 0.55f)));
        SetRefs(boardView, ("_motion", LoadOrCreate<MotionSettings>(MotionPath)));   // 플레이 보드만 연출(목표 썸네일 · 레벨 에디터는 없음)
        SetRefs(boardView, ("_guideSprite", Sprite("Finger")));                        // 따라 하기 · 힌트 손가락 표시도 플레이 보드만(SpriteBuilder.BuildFinger, 2026-11-13)
        // 붓 표시(미리보기 출발 끝 · 붓질 연출) · 미리보기 선 끝 화살촉도 플레이 보드만(SpriteBuilder.BuildBrush, 2026-11-30)
        SetRefs(boardView, ("_brushSprite", Sprite("Brush")), ("_brushTipSprite", Sprite("BrushTip")), ("_headSprite", Sprite("Arrow")));
        SetValues(boardView, ("_brushColor", Lead));

        // 안내 띠 (아래 버튼 위). 클리어 안내에는 다음 버튼, 막힘 안내에는 되돌리기 버튼을 함께 둔다
        GameObject clearBanner = Banner(boardScreen, "ClearBanner", Strong, "", 300f);
        TMP_Text clearLabel = clearBanner.GetComponentInChildren<TMP_Text>();
        // 따라 하기 문구가 길어 한 줄 그대로 글자를 줄인다 (2026-10-07 — 줄바꿈을 두면 끝 낱말만 다음 줄로 꺾임)
        clearLabel.rectTransform.offsetMin = new Vector2(30f, 0f);
        clearLabel.textWrappingMode = TextWrappingModes.NoWrap;
        clearLabel.enableAutoSizing = true;
        clearLabel.fontSizeMin = 32f;
        clearLabel.fontSizeMax = 52f;
        Outlined(clearLabel, T.Star);   // 띠 문구는 진갈색 띠 위라 노란 글자 + 외곽선(2026-11-23)
        Button nextButton = BannerButton(clearBanner, "NextButton", "다음", Strong);
        GameObject paintCard = PaintCard(clearBanner, out ChapterView paintPicture, out TMP_Text paintProgress);
        GameObject stuckBanner = Banner(boardScreen, "StuckBanner", Warn, "목표에 없는 색이 섞였어요", 300f);
        Button stuckUndoButton = BannerButton(stuckBanner, "UndoButton", "되돌리기", Warn);
        // 따라 하기 · 힌트 안내 한 줄 (2026-10-07) — 막힘 띠와 같은 자리, 길면 글자를 줄인다
        GameObject guideBanner = Banner(boardScreen, "GuideBanner", T.Next, "", 0f);
        TMP_Text guideLabel = guideBanner.GetComponentInChildren<TMP_Text>();
        guideLabel.rectTransform.offsetMin = new Vector2(30f, 0f);
        guideLabel.rectTransform.offsetMax = new Vector2(-30f, 0f);
        guideLabel.enableAutoSizing = true;
        guideLabel.fontSizeMin = 32f;
        guideLabel.fontSizeMax = 52f;

        // 아래 버튼 줄 (한 손이 닿는 곳) — 되돌리기 · 처음부터 · 힌트
        Button undoButton = BottomButton(boardScreen, "UndoButton", "되돌리기", -340f, 300f, false);
        Button restartButton = BottomButton(boardScreen, "RestartButton", "처음부터", 0f, 300f, false);
        Button hintButton = BottomButton(boardScreen, "HintButton", "힌트", 340f, 300f, false);
        // 건너뛰기 확인 창 (2026-11-25) — 보드 화면의 맨 위 자식: 보드 전체를 덮고, 보드 화면을 끄면 함께 안 보인다
        SkipConfirmView skipConfirm = SkipConfirmPanel(boardScreen);
        boardScreen.SetActive(false);

        GameObject chapterScreen = ChapterScreen(safeArea, out ChapterView chapterPicture, out BookPage chapterBook, out TMP_Text chapterCaption, out Button chapterNextButton);

        OptionsView optionsView = OptionsPanel(safeArea);
        // 플레이테스트 기록 (주소 ?stats) — 맨 위를 덮는 패널, 처음엔 숨김
        StatsView statsView = StatsPanel(safeArea);

        // 사운드 효과음 · 켜고 끄기(옵션 화면) · 백그라운드 정지
        var sound = new GameObject("Sound", typeof(SoundController), typeof(AudioSource));
        var soundController = sound.GetComponent<SoundController>();
        var audioSource = sound.GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        SetRefs(soundController, ("_source", audioSource),
            ("_buttonClip", Asset<AudioClip>($"{SoundFolder}/ui_button.wav")),
            ("_popClip", Asset<AudioClip>($"{SoundFolder}/pop.ogg")),
            ("_wrongClip", Asset<AudioClip>($"{SoundFolder}/wrong.mp3")),
            ("_clearPopClip", Asset<AudioClip>($"{SoundFolder}/pop5.wav")));
        var strokeClips = new Object[StrokeClipCount];
        for (int i = 0; i < strokeClips.Length; i++) strokeClips[i] = Asset<AudioClip>($"{SoundFolder}/move-{i + 1}.mp3");
        SetArray(soundController, "_strokeClips", strokeClips);

        var puzzle = new GameObject("Puzzle", typeof(PuzzleController));
        var controller = puzzle.GetComponent<PuzzleController>();
        SetRefs(controller,
            ("_palettes", AssetDatabase.LoadAssetAtPath<PaletteCatalog>(PaletteCatalogPath)),
            ("_boardView", boardView),
            ("_targetView", targetView),
            ("_mixTable", mixTable),
            ("_stageName", stageName),
            ("_moveCounter", moveCounter),
            ("_undoButton", undoButton),
            ("_restartButton", restartButton),
            ("_stuckUndoButton", stuckUndoButton),
            ("_clearBanner", clearBanner),
            ("_clearLabel", clearLabel),
            ("_stuckBanner", stuckBanner),
            ("_hintButton", hintButton),
            ("_hintLabel", hintButton.GetComponentInChildren<TMP_Text>()),
            ("_guideBanner", guideBanner),
            ("_guideLabel", guideLabel),
            ("_sound", soundController));
        // 보드를 덮는 패널 — 열려 있으면 키보드가 뒤의 보드를 움직이지 않는다(2026-10-05 · 건너뛰기 확인 창 2026-11-25)
        SetArray(controller, "_overlays", optionsView.gameObject, statsView.gameObject, skipConfirm.gameObject);

        var game = new GameObject("Game", typeof(GameFlow));
        SetArray(game.GetComponent<GameFlow>(), "_chapters", Chapters.Select(c => (Object)Asset<Chapter>(ChapterPath(c))).ToArray());
        SetRefs(game.GetComponent<GameFlow>(),
            ("_puzzle", controller),
            ("_sound", soundController),
            ("_boardScreen", boardScreen),
            ("_select", selectView),
            ("_options", optionsView),
            ("_statsView", statsView),
            ("_backButton", backButton),
            ("_boardOptionsButton", boardOptionsButton),
            ("_selectOptionsButton", selectOptionsButton),
            ("_nextButton", nextButton),
            ("_nextLabel", nextButton.GetComponentInChildren<TMP_Text>()),
            ("_selectPicture", selectPicture),
            ("_paintCard", paintCard),
            ("_paintPicture", paintPicture),
            ("_paintProgress", paintProgress),
            ("_paintCardCenter", (RectTransform)boardArea.transform),
            ("_chapterScreen", chapterScreen),
            ("_chapterPicture", chapterPicture),
            ("_chapterCaption", chapterCaption),
            ("_chapterNextButton", chapterNextButton),
            ("_chapterNextLabel", chapterNextButton.GetComponentInChildren<TMP_Text>()),
            ("_selectBook", selectBook),
            ("_chapterBook", chapterBook),
            ("_titleScreen", titleScreen),
            ("_startButton", startButton),
            ("_labCatalog", AssetDatabase.LoadAssetAtPath<StageCatalog>(LabCatalogPath)),
            ("_tutorialCatalog", AssetDatabase.LoadAssetAtPath<StageCatalog>(TutorialCatalogPath)),
            ("_endless", endlessView),
            ("_endlessButton", endlessButton),
            ("_selectEndlessButton", selectEndlessButton),
            ("_skipButton", skipButton),
            ("_skipConfirm", skipConfirm));
        SetArray(game.GetComponent<GameFlow>(), "_endlessPools", System.Array.ConvertAll(EndlessTiers, tier =>
            (Object)(AssetDatabase.LoadAssetAtPath<TextAsset>($"{EndlessFolder}/{tier}.txt") ?? throw new System.InvalidOperationException($"{tier}.txt 없음 — EndlessPoolBuilder 먼저"))));
        // 버튼 소리 — 씬의 모든 버튼(복제되는 스테이지 버튼 원본 포함). 방향 버튼은 프리팹이라 빠진다(획 소리만 난다)
        foreach (Button button in safeArea.GetComponentsInChildren<Button>(true))
            UnityEventTools.AddPersistentListener(button.onClick, soundController.PlayButton);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"씬 → {ScenePath} (루트 {scene.rootCount}개: {string.Join(", ", System.Array.ConvertAll(scene.GetRootGameObjects(), g => g.name))}), EventSystem {eventSystem.name}";
    }

    // 무한 모드 화면 (2026-10-07): 뒤로(왼쪽 위) · 제목 · 한 줄 설명 · 난이도 버튼 셋(글자는 GameFlow가 이름 · 최소 수 범위 · 푼 수로 채움)
    private static EndlessView EndlessScreen(GameObject parent)
    {
        var screen = NewUI("EndlessScreen", parent);
        Stretch(screen, Vector2.zero, Vector2.zero);
        Fade(screen);
        Button back = TopButton(screen, "BackButton", "뒤로", false);
        CenterText(screen, "Title", -300f, 140f, 110f, Strong).text = "스케치북";
        CenterText(screen, "Subtitle", -420f, 70f, 46f, Muted).text = "난이도를 고르면 퍼즐이 계속 나와요";
        string[] names = { "EasyButton", "NormalButton", "HardButton" };
        var buttons = new Object[names.Length];
        var labels = new Object[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var go = NewUI(names[i], screen);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -700f - i * 290f);
            rect.sizeDelta = new Vector2(760f, 240f);
            buttons[i] = OutlinedButton(go, "", 54f);
            labels[i] = go.GetComponentInChildren<TMP_Text>();
        }
        var view = screen.AddComponent<EndlessView>();
        SetArray(view, "_tierButtons", buttons);
        SetArray(view, "_tierLabels", labels);
        SetRefs(view, ("_backButton", back));
        screen.SetActive(false);
        return view;
    }

    // 타이틀 화면 (Phase 7.3): 기본색 세 칸(빨강 · 노랑 · 파랑) · 제목 · 한 줄 소개 · 시작 버튼. 로고 그림이 생기면 제목 글자 자리를 바꾼다
    private static GameObject TitleScreen(GameObject parent, out Button start, out Button endless)
    {
        var screen = NewUI("TitleScreen", parent);
        Stretch(screen, Vector2.zero, Vector2.zero);
        Fade(screen);
        var palette = AssetDatabase.LoadAssetAtPath<ColorPalette>("Assets/Data/Palettes/DefaultPalette.asset");
        var chips = new[] { ColoringBoot.Core.PaintColor.Red, ColoringBoot.Core.PaintColor.Yellow, ColoringBoot.Core.PaintColor.Blue };
        for (int i = 0; i < chips.Length; i++)
        {
            var chip = NewUI($"Chip{i + 1}", screen);
            var rect = (RectTransform)chip.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2((i - 1) * 150f, -600f);
            rect.sizeDelta = new Vector2(150f, 150f);   // 육각 스프라이트는 정사각형 안에 비율이 들어 있다
            var fill = chip.AddComponent<Image>();
            fill.sprite = Sprite("HexFill");
            fill.color = palette.Get(chips[i]);
            fill.raycastTarget = false;
            AddImage("Outline", chip, "HexLine", Lead, 0f, 1f);
        }
        TMP_Text gameTitle = CenterText(screen, "Title", -820f, 200f, 160f, Strong);
        Outlined(gameTitle, StrongInk);
        // 제목 글자마다 기본색(2026-11-23 사용자): 컬 빨강 · 러 노랑 · 링 파랑(위 세 칸과 같은 차례) · 붓 초록(섞인 색). 외곽선은 진갈색 그대로
        var titleColors = new[] { ColoringBoot.Core.PaintColor.Red, ColoringBoot.Core.PaintColor.Yellow, ColoringBoot.Core.PaintColor.Blue, ColoringBoot.Core.PaintColor.Green };
        const string titleText = "컬러링붓";
        var titleBuilder = new System.Text.StringBuilder();
        for (int i = 0; i < titleText.Length; i++)
            titleBuilder.Append($"<color=#{ColorUtility.ToHtmlStringRGB(palette.Get(titleColors[i]))}>{titleText[i]}</color>");
        gameTitle.text = titleBuilder.ToString();
        // 동글은 받침이 기준선 아래로 내려가 -960이면 제목의 받침과 겹쳤다(2026-11-23)
        CenterText(screen, "Subtitle", -1010f, 70f, 48f, Muted).text = "붓으로 칠하는 육각 퍼즐";
        // [시작]은 무한 모드 버튼이 있든 없든 늘 위 자리 (2026-11-14 사용자 결정 — 읽는 순서대로 시작이 먼저, 버튼이 생겨도 자리가 바뀌지 않게)
        start = BottomButton(screen, "StartButton", "시작", 0f, 460f, true);
        ((RectTransform)start.transform).anchoredPosition = new Vector2(0f, 310f);
        // 무한 모드 (2026-10-07) — 시작 아래, 따라 하기를 본 뒤에 GameFlow가 켠다
        endless = BottomButton(screen, "EndlessButton", "스케치북", 0f, 460f, false);
        endless.gameObject.SetActive(false);
        screen.SetActive(false);
        return screen;
    }

    // 가운데 정렬 글자 줄 (y = 위에서부터, 가운데 기준)
    private static TMP_Text CenterText(GameObject parent, string name, float y, float height, float size, Color color)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(1000f, height);
        TMP_Text text = Label(go, "", size);
        text.color = color;
        return text;
    }

    // 화면 · 패널이 켜질 때 짧게 나타나게 (Phase 7.3)
    private static void Fade(GameObject screen)
    {
        screen.AddComponent<CanvasGroup>();
        screen.AddComponent<ScreenFade>();
    }

    // 플레이테스트 기록 패널: 어두운 바탕(아래 보드 입력을 막음) · 왼쪽 위부터 기록 글자 · 아래 닫기 버튼
    private static StatsView StatsPanel(GameObject parent)
    {
        var panel = NewUI("StatsPanel", parent);
        Stretch(panel, new Vector2(30f, 30f), new Vector2(-30f, -30f));
        Fade(panel);
        RoundImage(panel, "RoundFill", Strong);

        var textArea = NewUI("Text", panel);
        Stretch(textArea, new Vector2(40f, 200f), new Vector2(-40f, -40f));
        TMP_Text text = Label(textArea, "", 34f);
        text.alignment = TextAlignmentOptions.TopLeft;
        // 따라 하기 기록까지 한 화면에 들어가게 글자를 줄인다 (2026-10-07)
        text.enableAutoSizing = true;
        text.fontSizeMin = 20f;
        text.fontSizeMax = 34f;

        var close = NewUI("CloseButton", panel);
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0f);
        closeRect.anchoredPosition = new Vector2(0f, 100f);
        closeRect.sizeDelta = new Vector2(300f, 110f);
        Button closeButton = close.AddComponent<Button>();
        closeButton.targetGraphic = RoundImage(close, "RoundFill", T.Surface);
        Label(close, "닫기", 48f).color = Strong;

        var view = panel.AddComponent<StatsView>();
        SetRefs(view, ("_text", text), ("_closeButton", closeButton));
        panel.SetActive(false);
        return view;
    }

    // 챕터 그림 화면 (Phase 5): 진행 글자(왼쪽 위) · 큰 그림(캔버스 4:5) · 다음 버튼. 처음 클리어한 뒤 GameFlow가 켠다
    private static GameObject ChapterScreen(GameObject parent, out ChapterView picture, out BookPage book, out TMP_Text caption, out Button next)
    {
        var screen = NewUI("ChapterScreen", parent);
        Stretch(screen, Vector2.zero, Vector2.zero);
        Fade(screen);
        caption = TopLeftText(screen, "Caption", -40f, 90f, 64f, Strong);
        book = BookPicture(screen, -150f, new Vector2(960f, 1200f), out picture);
        next = BottomButton(screen, "NextButton", "다음", 0f, 460f, true);
        screen.SetActive(false);
        return screen;
    }

    // 클리어 띠의 그림 카드(2026-11-12): 챕터 그림(4:5) · 색칠 진행. 띠의 자식이라 띠와 함께 켜지고 꺼진다 — 처음 클리어한 판만 GameFlow가 켜고 보드 영역 가운데로 옮긴다.
    // 보드를 가린다(클리어 뒤라 보드 입력은 잠겨 있음). 막 칠한 단계를 확대해 칠한 뒤 전체로 물러난다 — 확대 · 잘라내기는 ChapterView가 그림 층만(_focusZoom > 1, 테두리는 그대로)
    private static GameObject PaintCard(GameObject banner, out ChapterView picture, out TMP_Text progress)
    {
        var card = NewUI("PaintCard", banner);
        var rect = (RectTransform)card.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(480f, 650f);   // 그림 440×550 — 280×350은 휴대폰에서 칠해진 게 잘 안 보였다(2026-11-12 사용자)
        RoundImage(card, "RoundFill", T.Surface).raycastTarget = false;
        AddImage("Outline", card, "RoundRing", Lead, 0f, 1f).type = Image.Type.Sliced;
        picture = Picture(card, -20f, new Vector2(440f, 550f));
        SetValues(picture, ("_focusZoom", 3f));
        var line = NewUI("Progress", card);
        var lineRect = (RectTransform)line.transform;
        lineRect.anchorMin = new Vector2(0f, 0f);
        lineRect.anchorMax = new Vector2(1f, 0f);
        lineRect.pivot = new Vector2(0.5f, 0f);
        lineRect.anchoredPosition = new Vector2(0f, 12f);
        lineRect.sizeDelta = new Vector2(0f, 56f);
        progress = Label(line, "", 40f);
        progress.color = Muted;
        card.SetActive(false);
        return card;
    }

    // 챕터 그림 자리 — 위쪽 가운데, size는 캔버스 비율(4:5)로
    private static ChapterView Picture(GameObject parent, float y, Vector2 size)
    {
        var go = NewUI("Picture", parent);
        PlaceTop(go, y, size);
        return AddPage(go);
    }

    private static void PlaceTop(GameObject go, float y, Vector2 size)
    {
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = size;
    }

    private static ChapterView AddPage(GameObject go)
    {
        var view = go.AddComponent<ChapterView>();
        SetRefs(view, ("_frame", Sprite("FrameRing")), ("_brushShader", BrushShader()));
        SetValues(view, ("_frameColor", Lead));
        return view;
    }

    // 챕터 그림 책장(2026-11-24 사용자 — 컬러링북처럼, 선택 화면 · 큰 그림 화면): Book(크기 · 자리) 안에 아래부터 겹친 종이 · 그림 장(Picture) · 넘기는 장(TurnPage, 평소 꺼짐) · 왼쪽 스프링.
    // 장은 Book을 꽉 채운다. 넘기기는 BookPage가 두 장의 순서를 바꿔 가며 한다(스프링은 늘 맨 위)
    private static BookPage BookPicture(GameObject parent, float y, Vector2 size, out ChapterView page)
    {
        var book = NewUI("Book", parent);
        PlaceTop(book, y, size);
        // 넘기는 장은 셰이더가 자기 사각형 밖으로 키워 그린다 — 캔버스는 원래 사각형으로 겹침을 판단해 이웃 UI(◀ ▶)와 그리는 순서가 뒤바뀔 수 있다.
        // 책장을 따로 캔버스로 묶어 계층 순서대로 그리게 한다(앞 형제 아래 · 뒤 형제(◀ ▶ · 격자) 위 — 비교 페이지 B안과 같음)
        book.AddComponent<Canvas>();
        var stack = NewUI("Stack", book);
        Stretch(stack, Vector2.zero, Vector2.zero);
        for (int k = SheetCount; k >= 1; k--) Sheet(stack, k);
        page = PageLayer(book, "Picture");
        ChapterView turning = PageLayer(book, "TurnPage");
        turning.gameObject.SetActive(false);
        Rings(book);
        var view = book.AddComponent<BookPage>();
        SetRefs(view, ("_page", page), ("_turning", turning), ("_turnShader", PageTurnShader()));
        return view;
    }

    private static ChapterView PageLayer(GameObject book, string name)
    {
        var go = NewUI(name, book);
        Stretch(go, Vector2.zero, Vector2.zero);
        return AddPage(go);
    }

    private const int SheetCount = 2;            // 그림 장 밑에 겹쳐 보이는 종이 수
    private const float SheetStep = 0.022f;      // 한 장마다 오른쪽 아래로 비켜나는 정도(장 너비 비율 — 세로는 4:5에 맞춰 같은 픽셀)
    private const float SheetShade = 0.035f;     // 밑의 종이일수록 이만큼씩 어둡게
    private const float PageFrameOutset = 7f;    // 테두리를 장 밖으로 넓히는 폭 — ChapterView._frameOutset과 같게
    private static readonly Color PagePaper = new Color32(0xFB, 0xFA, 0xF7, 0xFF);   // ChapterView._paper와 같게

    private static void Sheet(GameObject stack, int k)
    {
        var go = NewUI($"Sheet{k}", stack);
        var rect = (RectTransform)go.transform;
        float dx = SheetStep * k, dy = SheetStep * k * 0.8f;
        rect.anchorMin = new Vector2(dx, -dy);
        rect.anchorMax = new Vector2(1f + dx, 1f - dy);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var paper = go.AddComponent<Image>();
        paper.color = Color.Lerp(PagePaper, Color.black, SheetShade * k);
        paper.raycastTarget = false;
        Image frame = AddImage("Frame", go, "FrameRing", Lead, 0f, 1f);
        frame.type = Image.Type.Sliced;
        frame.rectTransform.offsetMin = -Vector2.one * PageFrameOutset;
        frame.rectTransform.offsetMax = Vector2.one * PageFrameOutset;
    }

    // 왼쪽 스프링: 고리마다 종이 구멍 · 고리(진갈색 테두리 + 은색 속). 모두 Circle 스프라이트 하나라 한 번에 그려지게 종류별로 모아 둔다(구멍 → 테두리 → 속).
    // 자리 · 크기는 장 비율(가로 W · 세로 H, 4:5 — 세로 값 = 가로 값 × 0.8이면 같은 픽셀)
    private const int RingCount = 12;
    private static readonly Color RingMetal = new Color32(0xC9, 0xCD, 0xD4, 0xFF);

    private static void Rings(GameObject book)
    {
        var rings = NewUI("Rings", book);
        Stretch(rings, Vector2.zero, Vector2.zero);
        var y = new float[RingCount];
        for (int i = 0; i < RingCount; i++) y[i] = 0.055f + i * 0.89f / (RingCount - 1);
        for (int i = 0; i < RingCount; i++) RingPart(rings, $"Hole{i + 1:00}", Lead, 0.024f, 0.06f, y[i], 0.0144f);
        for (int i = 0; i < RingCount; i++) RingPart(rings, $"Ring{i + 1:00}", Lead, -0.05f, 0.046f, y[i], 0.015f);
        for (int i = 0; i < RingCount; i++) RingPart(rings, $"Metal{i + 1:00}", RingMetal, -0.042f, 0.038f, y[i], 0.0086f);
    }

    private static void RingPart(GameObject parent, string name, Color color, float left, float right, float y, float halfHeight)
    {
        Image image = AddImage(name, parent, "Circle", color, 0f, 1f);
        image.rectTransform.anchorMin = new Vector2(left, y - halfHeight);
        image.rectTransform.anchorMax = new Vector2(right, y + halfHeight);
    }

    // 스테이지 선택 화면: 제목(챕터 · 진행) · 옵션 버튼 · 챕터 그림(작게) · 육각 번호 버튼 벌집(4 · 3줄 번갈아, 2026-11-23) · 잠김 안내. 버튼 원본은 꺼 둔 채 두고 StageSelectView가 복제한다
    private static StageSelectView SelectScreen(GameObject parent, out Button optionsButton, out ChapterView picture, out BookPage book, out Button endlessButton)
    {
        var screen = NewUI("SelectScreen", parent);
        Stretch(screen, Vector2.zero, Vector2.zero);
        Fade(screen);
        TMP_Text title = TopLeftText(screen, "Title", -40f, 90f, 64f, Strong);
        Outlined(title, StrongInk);
        optionsButton = TopButton(screen, "OptionsButton", "옵션", true);
        TMP_Text subtitle = TopLeftText(screen, "Subtitle", -125f, 60f, 40f, Muted);
        // 본문(2026-11-11): 위 -210부터 잠김 안내 띠 위까지. 격자는 줄 수만큼, 작은 그림은 남는 높이만큼(최대 480 × 600) —
        // 패널이 짧거나(앱인토스 ⋯ ✕) 줄이 늘면 그림만 작아지고 격자는 [무한 모드] · 안내 띠와 겹치지 않는다. 1920 높이 패널에서는 그림 -210 · 격자 -850.
        // 그림 칸은 ◀ ▶ 높이(ChapterArrowSize) 밑으로 줄지 않는다 — 화살표가 격자 버튼 · 부제와 겹쳐 터치를 빼앗기지 않게(그만큼도 안 남으면 격자가 아래로 밀린다)
        var body = NewUI("Body", screen);
        Stretch(body, new Vector2(0f, 265f), new Vector2(0f, -210f));
        var bodyLayout = body.AddComponent<VerticalLayoutGroup>();
        bodyLayout.childAlignment = TextAnchor.UpperCenter;
        bodyLayout.spacing = 40f;
        bodyLayout.childControlWidth = false;
        bodyLayout.childControlHeight = true;
        bodyLayout.childForceExpandWidth = false;
        bodyLayout.childForceExpandHeight = false;
        // 계층은 격자 → 그림 칸, 배치는 거꾸로(그림 칸이 위). 책장을 넘길 때 들린 장이 격자 버튼 위로 지나가게 그리는 순서만 바꾼다(2026-11-24)
        bodyLayout.reverseArrangement = true;

        var pictureSlot = NewUI("PictureSlot", body);
        ((RectTransform)pictureSlot.transform).sizeDelta = new Vector2(940f, 600f);
        var slotElement = pictureSlot.AddComponent<LayoutElement>();
        slotElement.minHeight = ChapterArrowSize;
        slotElement.preferredHeight = 600f;
        book = BookPicture(pictureSlot, 0f, new Vector2(480f, 600f), out picture);
        var pictureFitter = book.gameObject.AddComponent<AspectRatioFitter>();
        pictureFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        pictureFitter.aspectRatio = 480f / 600f;
        // 챕터 넘기기 (2026-10-11): 작은 그림 양옆 — 넘길 챕터가 없으면 StageSelectView가 숨긴다
        Button prevChapter = ChapterArrow(pictureSlot, "PrevChapterButton", -1);
        Button nextChapter = ChapterArrow(pictureSlot, "NextChapterButton", 1);

        // 벌집(2026-11-23 사용자 — 선택 화면 A안): 육각 너비 220 · 틈 16. 칸 = 육각을 담는 정사각형(스프라이트 반지름 0.98 → 220 / (0.98 × √3/2) ≈ 259),
        // 줄 사이 = 육각 높이(0.98 × 259 ≈ 254)의 3/4 + 틈 × √3/2 ≈ 204. 넓은 줄 너비 259 + 3 × 236 = 967
        var grid = NewUI("Grid", body);
        var gridRect = (RectTransform)grid.transform;
        gridRect.sizeDelta = new Vector2(980f, 0f);
        var gridLayout = grid.AddComponent<HoneycombLayout>();
        SetValues(gridLayout, ("_cell", StageCell), ("_columnStep", 236f), ("_rowStep", 204f), ("_wideRow", 4));
        grid.transform.SetAsFirstSibling();

        var notice = NewUI("Notice", screen);
        var noticeRect = (RectTransform)notice.transform;
        noticeRect.anchorMin = new Vector2(0f, 0f);
        noticeRect.anchorMax = new Vector2(1f, 0f);
        noticeRect.anchoredPosition = new Vector2(0f, 200f);
        noticeRect.sizeDelta = new Vector2(-80f, 110f);
        RoundImage(notice, "RoundFill", Strong).raycastTarget = false;
        TMP_Text noticeText = Label(notice, "", 46f);
        notice.SetActive(false);

        // 무한 모드 (2026-10-07) — 목록 아래(잠김 안내 띠 밑), 따라 하기를 본 뒤 챕터 목록에서만 GameFlow가 켠다
        endlessButton = BottomButton(screen, "EndlessButton", "스케치북", 0f, 460f, false);
        var endlessRect = (RectTransform)endlessButton.transform;
        endlessRect.anchoredPosition = new Vector2(0f, 80f);
        endlessRect.sizeDelta = new Vector2(460f, 110f);
        endlessButton.gameObject.SetActive(false);

        // 버튼 원본: 육각 바탕 · 다음 스테이지 테두리 · 번호 · 자물쇠 · 별
        var template = NewUI("StageButtonTemplate", screen);
        ((RectTransform)template.transform).sizeDelta = new Vector2(StageCell, StageCell);
        var fill = template.AddComponent<Image>();
        fill.sprite = Sprite("HexFill");
        Button button = template.AddComponent<Button>();
        button.targetGraphic = fill;
        AddImage("Outline", template, "HexLine", Lead, 0f, 1f);
        // 다음 판 테두리는 육각 안쪽에 — 벌집에서 밖으로 나가면 이웃 버튼을 덮는다
        Image ring = AddImage("Ring", template, "HexRing", T.Next, 0f, 1f);
        TMP_Text number = Label(template, "", 72f);
        Image lockIcon = AddImage("Lock", template, "Lock", Muted, 0.3f, 0.7f);
        // 별: 진갈색 별 위에 조금 작은 노란 별 — 깬 판 색(노랑 · 주황)에서도 보이게(2026-11-23)
        Image star = AddImage("Star", template, "Star", Lead, 0f, 1f);
        var starRect = star.rectTransform;
        starRect.anchorMin = new Vector2(0.39f, 0.12f);
        starRect.anchorMax = new Vector2(0.61f, 0.34f);
        AddImage("Fill", star.gameObject, "Star", T.Star, 0.14f, 0.86f);
        var buttonView = template.AddComponent<StageButtonView>();
        SetRefs(buttonView, ("_button", button), ("_fill", fill), ("_ring", ring), ("_number", number), ("_lock", lockIcon), ("_star", star));
        Outlined(number, StrongInk);
        template.SetActive(false);

        var view = screen.AddComponent<StageSelectView>();
        SetRefs(view, ("_title", title), ("_subtitle", subtitle), ("_grid", gridRect), ("_buttonTemplate", buttonView), ("_noticePanel", notice), ("_notice", noticeText),
            ("_prevChapterButton", prevChapter), ("_nextChapterButton", nextChapter));
        SetValues(view, ("_lockedFill", T.Locked), ("_openFill", T.Surface), ("_openText", StrongInk), ("_clearedText", StrongInk));
        screen.SetActive(false);
        return view;
    }

    private const float StageCell = 259f;   // 선택 화면 육각 버튼 칸(정사각형) 한 변
    private const string OutlineMaterialPath = "Assets/Art/Fonts/Dongle SDF Outline.mat";
    private static Material _outline;

    // 테두리 글자(2026-11-23 사용자 — 타이틀 · 목록 제목 · 육각 번호 · 클리어 띠 문구): 글자 색 + 진갈색 외곽선 재질.
    // 재질은 폰트 재질로 빌드마다 한 번 새로 만든다 — 폰트를 다시 만들면 아틀라스가 바뀌기 때문(그래서 FontBuilder 뒤에 BuildScene)
    private static void Outlined(TMP_Text text, Color color)
    {
        if (_outline == null)
        {
            _outline = new Material(text.font.material) { name = "Dongle SDF Outline" };
            _outline.EnableKeyword("OUTLINE_ON");
            _outline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
            _outline.SetColor(ShaderUtilities.ID_OutlineColor, Lead);
            _outline.SetFloat(ShaderUtilities.ID_FaceDilate, 0.25f);   // 외곽선은 가장자리 안팎에 반씩 — 면을 키워야 "챕"처럼 획이 많은 글자의 안쪽이 남는다(0.1 · 0.3은 크림색이 거의 사라짐)
            AssetDatabase.DeleteAsset(OutlineMaterialPath);
            AssetDatabase.CreateAsset(_outline, OutlineMaterialPath);
        }
        text.fontSharedMaterial = _outline;
        text.color = color;
    }

    // 챕터 넘기기 버튼 — 작은 그림 칸(PictureSlot) 세로 가운데 양옆, 외곽선 버튼 + 화살표(side -1 = 왼쪽, 화살표를 뒤집음)
    private const float ChapterArrowSize = 140f;

    private static Button ChapterArrow(GameObject parent, string name, int side)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(side * 360f, 0f);
        rect.sizeDelta = new Vector2(ChapterArrowSize, ChapterArrowSize);
        Button button = OutlinedButton(go, "", 44f);
        Image arrow = AddImage("Arrow", go, "Arrow", Strong, 0.22f, 0.78f);
        if (side < 0) arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
        go.SetActive(false);
        return button;
    }

    // 옵션 패널: 어두운 바탕(아래 입력을 막음) · 제목 · 기호 · 소리 켜고 끄기 · 닫기
    private static OptionsView OptionsPanel(GameObject parent)
    {
        var panel = NewUI("OptionsPanel", parent);
        Stretch(panel, new Vector2(30f, 30f), new Vector2(-30f, -30f));
        Fade(panel);
        RoundImage(panel, "RoundFill", Strong);
        TMP_Text title = TopLeftText(panel, "Title", -40f, 90f, 64f, StrongInk);
        title.text = "옵션";

        Button symbols = PanelButton(panel, "SymbolsButton", "", 260f);
        Button sound = PanelButton(panel, "SoundButton", "", 80f);
        Button tutorial = PanelButton(panel, "TutorialButton", "규칙 다시 보기", -100f);
        Button close = PanelButton(panel, "CloseButton", "닫기", -300f);

        var view = panel.AddComponent<OptionsView>();
        SetRefs(view,
            ("_symbolsButton", symbols), ("_symbolsLabel", symbols.GetComponentInChildren<TMP_Text>()),
            ("_soundButton", sound), ("_soundLabel", sound.GetComponentInChildren<TMP_Text>()),
            ("_closeButton", close), ("_tutorialButton", tutorial));
        panel.SetActive(false);
        return view;
    }

    // 건너뛰기 확인 창 (2026-11-25): 보드 화면 전체는 반투명 덮개(아래 입력을 막음 — 눌러도 닫히지 않는다), 가운데에 카드 —
    // 묻는 말 · 남은 힌트(SkipConfirmView가 채움) · [건너뛰기] [취소]. 화면을 가득 채우지 않고 가운데 카드로(사용자 2026-11-26)
    private static SkipConfirmView SkipConfirmPanel(GameObject parent)
    {
        var panel = NewUI("SkipConfirmPanel", parent);
        Stretch(panel, Vector2.zero, Vector2.zero);
        Fade(panel);
        panel.AddComponent<Image>().color = new Color(Strong.r, Strong.g, Strong.b, 0.6f);
        var card = NewUI("Card", panel);
        var cardRect = (RectTransform)card.transform;
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(900f, 680f);
        RoundImage(card, "RoundFill", Strong);
        PanelText(card, "Question", "힌트 1개를 써서 이 판을 건너뛸까요?", 220f, 52f);
        TMP_Text count = PanelText(card, "Count", "", 110f, 48f);
        Button confirm = PanelButton(card, "ConfirmButton", "건너뛰기", -60f);
        Button cancel = PanelButton(card, "CancelButton", "취소", -220f);

        var view = panel.AddComponent<SkipConfirmView>();
        SetRefs(view, ("_countLabel", count), ("_confirmButton", confirm), ("_cancelButton", cancel));
        panel.SetActive(false);
        return view;
    }

    // 패널 가운데 줄의 글자 (y = 가운데 기준) — 길면 한 줄 그대로 글자를 줄인다
    private static TMP_Text PanelText(GameObject parent, string name, string text, float y, float size)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(820f, 110f);
        TMP_Text label = Label(go, text, size);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = 32f;
        label.fontSizeMax = size;
        return label;
    }

    // 패널 가운데 줄의 밝은 버튼 (y = 가운데 기준)
    private static Button PanelButton(GameObject parent, string name, string text, float y)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(700f, 130f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = RoundImage(go, "RoundFill", T.Surface);
        Label(go, text, 52f).color = Strong;
        return button;
    }

    // 위 버튼 줄의 작은 버튼 (right = 오른쪽 끝)
    private static Button TopButton(GameObject parent, string name, string text, bool right)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(right ? 1f : 0f, 1f);
        rect.anchoredPosition = new Vector2(right ? -40f : 40f, -30f);
        rect.sizeDelta = new Vector2(200f, 90f);
        return OutlinedButton(go, text, 44f);
    }

    // 안내 띠 오른쪽 끝의 밝은 버튼 (글자는 띠 색)
    private static Button BannerButton(GameObject banner, string name, string text, Color textColor)
    {
        var go = NewUI(name, banner);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-16f, 0f);
        rect.sizeDelta = new Vector2(260f, 90f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = RoundImage(go, "RoundFill", T.Surface);
        Label(go, text, 44f).color = textColor;
        return button;
    }

    // primary = 갈색으로 채운 주요 버튼(다음), 아니면 외곽선 버튼
    private static Button BottomButton(GameObject parent, string name, string text, float x, float width, bool primary)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, 150f);
        rect.sizeDelta = new Vector2(width, 130f);
        if (!primary) return OutlinedButton(go, text, 48f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = RoundImage(go, "RoundFill", Strong);
        Label(go, text, 48f);
        return button;
    }

    // 종이색 바탕 + 갈색 외곽선 + 갈색 글자 (디자인 시안 A)
    private static Button OutlinedButton(GameObject go, string text, float size)
    {
        Button button = go.AddComponent<Button>();
        button.targetGraphic = RoundImage(go, "RoundFill", T.Surface);
        Image outline = AddImage("Outline", go, "RoundRing", Lead, 0f, 1f);
        outline.type = Image.Type.Sliced;
        Label(go, text, size).color = Strong;
        return button;
    }

    // 9-slice 둥근 사각형 Image (크기와 상관없이 모서리 반지름 그대로)
    private static Image RoundImage(GameObject go, string sprite, Color color)
    {
        var image = go.AddComponent<Image>();
        image.sprite = Sprite(sprite);
        image.type = Image.Type.Sliced;
        image.color = color;
        return image;
    }

    // 아래 버튼 위의 안내 띠 — 처음엔 숨김, PuzzleController가 켠다. rightSpace만큼 오른쪽을 버튼 자리로 비운다
    private static GameObject Banner(GameObject parent, string name, Color background, string text, float rightSpace)
    {
        var banner = NewUI(name, parent);
        var rect = (RectTransform)banner.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(0f, 330f);
        rect.sizeDelta = new Vector2(-80f, 120f);
        RoundImage(banner, "RoundFill", background).raycastTarget = false;
        Fade(banner);
        Label(banner, text, 52f).rectTransform.offsetMax = new Vector2(-rightSpace, 0f);
        banner.SetActive(false);
        return banner;
    }

    // 왼쪽 위 글자 줄 (스테이지 이름 · 수 카운터)
    private static TMP_Text TopLeftText(GameObject parent, string name, float y, float height, float size, Color color)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(60f, y);
        rect.sizeDelta = new Vector2(600f, height);
        TMP_Text text = Label(go, "", size);
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        return text;
    }

    private static void SetValues(Object target, params (string field, object value)[] values)
    {
        var so = new SerializedObject(target);
        foreach ((string field, object value) in values)
        {
            SerializedProperty property = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name}에 필드 {field} 없음");
            if (value is bool b) property.boolValue = b;
            else if (value is Color c) property.colorValue = c;
            else if (value is int i) property.intValue = i;
            else property.floatValue = (float)value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TMP_Text Label(GameObject parent, string text, float size)
    {
        var label = NewUI("Label", parent);
        Stretch(label, Vector2.zero, Vector2.zero);
        var tmp = label.AddComponent<TextMeshProUGUI>();
        tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) ?? throw new System.InvalidOperationException("한글 폰트 에셋 없음 — AgentScripts/Build/FontBuilder.cs 먼저 실행");
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = StrongInk;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject NewUI(string name, GameObject parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent.transform, false);
        return go;
    }

    private static Image AddImage(string name, GameObject parent, string sprite, Color color, float min, float max)
    {
        var go = NewUI(name, parent);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.one * min;
        rect.anchorMax = Vector2.one * max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<Image>();
        image.sprite = Sprite(sprite);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(GameObject go, Vector2 offsetMin, Vector2 offsetMax)
    {
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private static void SetRefs(Object target, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(target);
        foreach ((string field, Object value) in refs)
        {
            SerializedProperty property = so.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name}에 필드 {field} 없음");
            // 디스크에 막 쓴 에셋은 임포트 전이라 null로 읽힌다(2026-09-28: Grape.json) — 조용히 비우지 말고 멈춘다
            if (value == null) throw new System.ArgumentException($"{target.GetType().Name}.{field}에 넣을 에셋을 찾지 못함 — AgentScripts/Tools/Refresh.cs 먼저 실행");
            property.objectReferenceValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(Object target, string field, params Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name}에 필드 {field} 없음");
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(SpriteFolder + name + ".png");

    // 챕터 그림 붓질 셰이더(2026-11-24) — ChapterView가 직렬화 참조로 들고 있어야 빌드에 들어간다
    private const string BrushShaderPath = "Assets/Art/Shaders/BrushReveal.shader";
    private static Shader BrushShader() =>
        AssetDatabase.LoadAssetAtPath<Shader>(BrushShaderPath) ?? throw new System.InvalidOperationException("붓질 셰이더 없음: " + BrushShaderPath);

    // 책장 넘기기 셰이더(2026-11-24) — BookPage가 직렬화 참조로 들고 있어야 빌드에 들어간다
    private const string PageTurnShaderPath = "Assets/Art/Shaders/PageTurn.shader";
    private static Shader PageTurnShader() =>
        AssetDatabase.LoadAssetAtPath<Shader>(PageTurnShaderPath) ?? throw new System.InvalidOperationException("책장 셰이더 없음: " + PageTurnShaderPath);

    // 에셋 — 없으면 멈춘다(SetArray는 빈 값을 막지 않으므로)
    private static TAsset Asset<TAsset>(string path) where TAsset : Object =>
        AssetDatabase.LoadAssetAtPath<TAsset>(path) ?? throw new System.ArgumentException($"{path} 없음 — AgentScripts/Tools/Refresh.cs 먼저 실행");

    private static Color Hex(string html)
    {
        ColorUtility.TryParseHtmlString(html, out Color color);
        return color;
    }
}
