using System.Collections.Generic;
using System.Linq;
using ColoringBoot.Core;
using ColoringBoot.Game;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// /qa-scene 2~4절 점검 (읽기 전용 — 아무것도 바꾸지 않는다) — run_script(file=AgentScripts/QA/QaScene.cs, entry=QaScene.Check)
// 실패한 항목만 모아 돌려준다. 모두 통과면 "통과 N항목"
public static class QaScene
{
    private const string FontPath = "Assets/Art/Fonts/Dongle SDF.asset";

    public static string Check()
    {
        var fails = new List<string>();
        int count = 0;
        void Expect(bool ok, string item) { count++; if (!ok) fails.Add(item); }

        GameObject canvas = GameObject.Find("Canvas");
        Expect(canvas.GetComponent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay, "Canvas renderMode");
        var scaler = canvas.GetComponent<CanvasScaler>();
        Expect(scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution == new Vector2(1080, 1920) && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand, "CanvasScaler");

        // 화면 · 패널은 처음엔 모두 꺼져 있다(GameFlow가 켠다) — 꺼진 오브젝트는 transform.Find로 찾는다
        Transform safeArea = canvas.transform.Find("SafeArea");
        foreach (string panel in new[] { "TitleScreen", "SelectScreen", "BoardScreen", "ChapterScreen", "OptionsPanel", "StatsPanel" })
        {
            Expect(safeArea.Find(panel) != null && !safeArea.Find(panel).gameObject.activeSelf, $"{panel} 있음 · 처음엔 꺼짐");
            Expect(safeArea.Find(panel)?.GetComponent<ScreenFade>() != null, $"{panel} 전환(ScreenFade)");
        }

        Transform area = safeArea.Find("BoardScreen/BoardArea");
        Image hit = area.GetComponent<Image>();
        Expect(hit.color.a == 0f && hit.raycastTarget, "BoardArea 투명 · raycast");
        CheckBoardView(area.GetComponent<BoardView>(), false, Expect);
        CheckBoardView(safeArea.Find("BoardScreen/TargetView").GetComponent<BoardView>(), true, Expect);
        // 연출(Phase 7.4): 플레이 보드만 MotionSettings — 목표 썸네일은 없음, 안내 띠는 나타나며 켜짐
        Expect(new SerializedObject(area.GetComponent<BoardView>()).FindProperty("_motion").objectReferenceValue is MotionSettings, "BoardArea 연출 값(MotionSettings)");
        Expect(new SerializedObject(safeArea.Find("BoardScreen/TargetView").GetComponent<BoardView>()).FindProperty("_motion").objectReferenceValue == null, "TargetView 연출 없음");
        // 따라 하기 · 힌트 손가락 표시(2026-10-07): 플레이 보드만
        Expect(new SerializedObject(area.GetComponent<BoardView>()).FindProperty("_guideSprite").objectReferenceValue != null, "BoardArea 안내 손가락 표시");
        Expect(new SerializedObject(safeArea.Find("BoardScreen/TargetView").GetComponent<BoardView>()).FindProperty("_guideSprite").objectReferenceValue == null, "TargetView 안내 표시 없음");
        // 붓 표시 · 화살촉(2026-11-30): 플레이 보드만
        foreach (string field in new[] { "_brushSprite", "_brushTipSprite", "_headSprite" })
        {
            Expect(new SerializedObject(area.GetComponent<BoardView>()).FindProperty(field).objectReferenceValue != null, $"BoardArea 붓 표시 {field}");
            Expect(new SerializedObject(safeArea.Find("BoardScreen/TargetView").GetComponent<BoardView>()).FindProperty(field).objectReferenceValue == null, $"TargetView 붓 표시 없음 {field}");
        }
        foreach (string banner in new[] { "BoardScreen/ClearBanner", "BoardScreen/StuckBanner", "BoardScreen/GuideBanner" })
            Expect(safeArea.Find(banner)?.GetComponent<ScreenFade>() != null, $"{banner} 전환(ScreenFade)");

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
            Expect(text.font == font, $"폰트 {text.transform.parent.name}/{text.name}");
        // 씬 글자가 모두 폰트에 있다 — 없으면 게임에 □(폰트 빌더를 다시 실행, 2026-10-05)
        string sceneMissing = MissingGlyphs(font, canvas.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text));
        Expect(sceneMissing.Length == 0, $"씬 글자가 폰트에 없음 [{sceneMissing}]");

        CheckRefs(Object.FindAnyObjectByType<PuzzleController>(), Expect,
            "_palettes", "_boardView", "_targetView", "_mixTable", "_stageName", "_moveCounter",
            "_undoButton", "_restartButton", "_stuckUndoButton", "_clearBanner", "_clearLabel", "_stuckBanner",
            "_hintButton", "_hintLabel", "_guideBanner", "_guideLabel", "_sound");
        // 보드를 덮는 패널(옵션 · 기록 · 건너뛰기 확인 창) — 열려 있으면 키보드 입력을 받지 않는다(2026-10-05 · 확인 창 2026-11-25)
        SerializedProperty overlays = new SerializedObject(Object.FindAnyObjectByType<PuzzleController>()).FindProperty("_overlays");
        Expect(overlays.arraySize == 3 && (overlays.GetArrayElementAtIndex(0).objectReferenceValue as GameObject)?.name == "OptionsPanel"
            && (overlays.GetArrayElementAtIndex(1).objectReferenceValue as GameObject)?.name == "StatsPanel"
            && (overlays.GetArrayElementAtIndex(2).objectReferenceValue as GameObject)?.name == "SkipConfirmPanel", "PuzzleController._overlays = 옵션 · 기록 패널 · 건너뛰기 확인 창");
        // 건너뛰기 확인 창(2026-11-25): 보드 화면의 맨 위 자식 · 처음엔 꺼짐 · 글자와 버튼 연결
        Transform skipPanel = safeArea.Find("BoardScreen/SkipConfirmPanel");
        Expect(skipPanel != null && !skipPanel.gameObject.activeSelf && skipPanel.GetSiblingIndex() == skipPanel.parent.childCount - 1, "SkipConfirmPanel 있음 · 처음엔 꺼짐 · 보드 화면 맨 위");
        Expect(skipPanel?.GetComponent<ScreenFade>() != null && skipPanel.GetComponent<Image>()?.raycastTarget == true, "SkipConfirmPanel 전환(ScreenFade) · 아래 입력 막음");
        // 화면 전체는 덮개(보드 화면에 꽉 참)이고 창은 가운데 카드(사용자 2026-11-26)
        var skipRect = skipPanel as RectTransform;
        Expect(skipRect != null && skipRect.anchorMin == Vector2.zero && skipRect.anchorMax == Vector2.one && skipRect.offsetMin == Vector2.zero && skipRect.offsetMax == Vector2.zero
            && skipPanel.Find("Card") != null, "SkipConfirmPanel 덮개는 보드 화면 전체 · 가운데 카드");
        if (skipPanel?.GetComponent<SkipConfirmView>() != null) CheckRefs(skipPanel.GetComponent<SkipConfirmView>(), Expect, "_countLabel", "_confirmButton", "_cancelButton");
        else Expect(false, "SkipConfirmPanel SkipConfirmView");
        var flow = Object.FindAnyObjectByType<GameFlow>();
        CheckRefs(flow, Expect, "_puzzle", "_sound", "_boardScreen", "_select", "_options", "_statsView",
            "_backButton", "_boardOptionsButton", "_selectOptionsButton", "_nextButton", "_nextLabel",
            "_selectPicture", "_paintCard", "_paintPicture", "_paintProgress", "_paintCardCenter", "_chapterScreen", "_chapterPicture", "_chapterCaption", "_chapterNextButton", "_chapterNextLabel",
            "_selectBook", "_chapterBook",
            "_titleScreen", "_startButton", "_labCatalog", "_tutorialCatalog",
            "_endless", "_endlessButton", "_selectEndlessButton", "_skipButton", "_skipConfirm");
        foreach (string picture in new[] { "SelectScreen/Body/PictureSlot/Book/Picture", "ChapterScreen/Book/Picture", "BoardScreen/ClearBanner/PaintCard/Picture",
            "SelectScreen/Body/PictureSlot/Book/TurnPage", "ChapterScreen/Book/TurnPage" })
        {
            var view = safeArea.Find(picture)?.GetComponent<ChapterView>();
            Expect(view != null, $"{picture} ChapterView");
            if (view == null) continue;
            // 테두리 · 확대(2026-11-13): 세 그림 모두 테두리, 확대는 띠 위 카드만(목록 · 큰 그림은 1 — 잘라내기 없음)
            var viewSo = new SerializedObject(view);
            float zoom = viewSo.FindProperty("_focusZoom").floatValue;
            Expect(viewSo.FindProperty("_frame").objectReferenceValue != null, $"{picture} 테두리 연결");
            Expect(picture.Contains("PaintCard") ? zoom > 1f : zoom <= 1f, $"{picture} 확대 배율 {zoom}");
        }
        // 책장(2026-11-24): 선택 화면 · 큰 그림 — 두 장(그림 · 넘기는 장, 넘기는 장은 꺼 둠) · 넘기기 셰이더 · 겹친 종이 · 스프링(맨 위)
        foreach (string bookPath in new[] { "SelectScreen/Body/PictureSlot/Book", "ChapterScreen/Book" })
        {
            var book = safeArea.Find(bookPath)?.GetComponent<BookPage>();
            Expect(book != null, $"{bookPath} BookPage");
            if (book == null) continue;
            CheckRefs(book, Expect, "_page", "_turning", "_turnShader");
            var bookSo = new SerializedObject(book);
            Expect((bookSo.FindProperty("_page").objectReferenceValue as ChapterView)?.name == "Picture"
                && (bookSo.FindProperty("_turning").objectReferenceValue as ChapterView)?.gameObject.activeSelf == false, $"{bookPath} 그림 장 · 넘기는 장(꺼짐)");
            Expect(book.transform.Find("Stack")?.GetSiblingIndex() == 0 && book.transform.Find("Rings")?.GetSiblingIndex() == book.transform.childCount - 1,
                $"{bookPath} 겹친 종이 맨 아래 · 스프링 맨 위");
            // 들린 장은 자기 사각형 밖으로 커진다 — 따로 캔버스여야 계층 순서대로 그린다(◀ ▶ 아래)
            Expect(book.GetComponent<Canvas>() != null, $"{bookPath} 자체 Canvas");
        }
        // 선택 화면: 그림 칸을 격자보다 뒤에 그려 들린 장이 격자 위로 지나가게(배치는 reverseArrangement로 그림 칸이 위)
        Transform body = safeArea.Find("SelectScreen/Body");
        Expect(body != null && body.GetComponent<VerticalLayoutGroup>().reverseArrangement
            && body.Find("Grid").GetSiblingIndex() < body.Find("PictureSlot").GetSiblingIndex(), "선택 화면 Body 계층 격자 → 그림 칸 · 배치 거꾸로");
        CheckRefs(Object.FindAnyObjectByType<StageSelectView>(FindObjectsInactive.Include), Expect, "_title", "_subtitle", "_grid", "_buttonTemplate", "_noticePanel", "_notice",
            "_prevChapterButton", "_nextChapterButton");
        CheckRefs(Object.FindAnyObjectByType<StageButtonView>(FindObjectsInactive.Include), Expect, "_button", "_fill", "_ring", "_number", "_lock", "_star");
        CheckRefs(Object.FindAnyObjectByType<OptionsView>(FindObjectsInactive.Include), Expect, "_symbolsButton", "_symbolsLabel", "_soundButton", "_soundLabel", "_closeButton", "_tutorialButton");
        CheckRefs(Object.FindAnyObjectByType<StatsView>(FindObjectsInactive.Include), Expect, "_text", "_closeButton");
        Expect(Object.FindAnyObjectByType<SoundController>() != null, "SoundController 있음");
        CheckRefs(Object.FindAnyObjectByType<SoundController>(), Expect, "_source", "_buttonClip", "_popClip", "_wrongClip", "_clearPopClip");
        SerializedProperty strokeClips = new SerializedObject(Object.FindAnyObjectByType<SoundController>()).FindProperty("_strokeClips");
        Expect(strokeClips.arraySize == 8 && Enumerable.Range(0, 8).All(i => strokeClips.GetArrayElementAtIndex(i).objectReferenceValue != null), "SoundController 획 소리 8개");
        // 챕터 에셋(2026-10-07 · 여러 챕터 2026-10-11): 챕터 목록 1개 이상. 챕터마다 제목 · 부제가 있고 글자가 폰트에 있음 · 목록 · 그림이 연결됨
        var flowSo = new SerializedObject(flow);
        Chapter[] mainChapters = Enumerable.Range(0, flowSo.FindProperty("_chapters").arraySize)
            .Select(i => flowSo.FindProperty("_chapters").GetArrayElementAtIndex(i).objectReferenceValue as Chapter).ToArray();
        Expect(mainChapters.Length >= 1 && mainChapters.All(c => c != null), $"GameFlow 챕터 {mainChapters.Length}개 · 빈 칸 없음");
        Chapter[] chapters = mainChapters.Where(c => c != null).ToArray();
        foreach (Chapter chapter in chapters)
        {
            Expect(!string.IsNullOrWhiteSpace(chapter.Title) && !string.IsNullOrWhiteSpace(chapter.Subtitle) && chapter.Stages != null && chapter.Art != null, $"챕터 '{chapter.Title}' · '{chapter.Subtitle}' 목록 · 그림 연결");
            string chapterMissing = MissingGlyphs(font, new[] { chapter.Title, chapter.Subtitle });
            Expect(chapterMissing.Length == 0, $"{chapter.Title} 제목 · 부제 글자가 폰트에 없음 [{chapterMissing}]");
            StageCatalog catalog = chapter.Stages;
            Expect(catalog.Stages.Count >= 9, $"{chapter.Title} 목록 9개 이상");
            for (int i = 0; i < catalog.Stages.Count; i++)
                Expect(catalog.Stages[i] != null && Stage.Parse(catalog.Stages[i].text).Cells.Count > 0, $"{chapter.Title} 목록[{i}] 읽힘");
            // 목록의 모든 스테이지가 솔버로 풀리고 저장된 최소 수와 같다 (스테이지를 바꿀 때마다 걸러진다, Phase 4.5)
            foreach (TextAsset asset in catalog.Stages)
            {
                Stage stage = Stage.Parse(asset.text);
                var board = new Board(stage);
                SolveResult solved = Solver.Solve(board, board.CreateStartState());
                Expect(solved.Solved && stage.MinMoves == solved.Path.Count, $"스테이지 {asset.name} 풀림 · minMoves {stage.MinMoves} = 솔버 {(solved.Solved ? solved.Path.Count : -1)}");
            }
            string nameMissing = MissingGlyphs(font, catalog.Stages.Select(s => Stage.Parse(s.text).Name));
            Expect(nameMissing.Length == 0, $"{chapter.Title} 스테이지 이름 글자가 폰트에 없음 [{nameMissing}]");

            // 챕터 그림 (Phase 5): 단계 수 = 스테이지 수(단계 i ↔ 스테이지 i) · 조각이 모두 있음 · 캔버스 4:5
            ChapterArt art = chapter.Art;
            Expect(art.Steps.Count == catalog.Stages.Count, $"{chapter.Title} 그림 단계 {art.Steps.Count}개 = 스테이지 {catalog.Stages.Count}개");
            Expect(art.Line.Sprite != null && art.Steps.All(s => s.Sprite != null && s.Rect.width > 0 && s.Rect.height > 0), $"{chapter.Title} 그림 선화 · 단계 조각 모두 있음");
            Expect(art.Canvas.x * 5 == art.Canvas.y * 4, $"{chapter.Title} 그림 캔버스 4:5 ({art.Canvas.x}×{art.Canvas.y})");
        }
        List<TextAsset> chapterStages = chapters.SelectMany(c => c.Stages.Stages).ToList();
        Expect(chapterStages.Select(s => s.name).Distinct().Count() == chapterStages.Count, "챕터 스테이지 파일 이름(기록의 키)이 챕터끼리 겹치지 않음");

        // 시험 목록(주소 ?lab, 2026-10-06): 읽힘 · 풀림 · minMoves 일치 · 이름 글자 · 파일 이름(기록의 키)이 챕터 목록과 겹치지 않음
        var lab = (StageCatalog)new SerializedObject(flow).FindProperty("_labCatalog").objectReferenceValue;
        Expect(lab.Stages.Count > 0 && lab.Stages.All(s => s != null), "시험 목록 비지 않음 · 빈 칸 없음");
        foreach (TextAsset asset in lab.Stages)
        {
            Stage stage = Stage.Parse(asset.text);
            var board = new Board(stage);
            SolveResult solved = Solver.Solve(board, board.CreateStartState());
            Expect(solved.Solved && stage.MinMoves == solved.Path.Count, $"시험 {asset.name} 풀림 · minMoves {stage.MinMoves} = 솔버 {(solved.Solved ? solved.Path.Count : -1)}");
        }
        string labMissing = MissingGlyphs(font, lab.Stages.Select(s => Stage.Parse(s.text).Name));
        Expect(labMissing.Length == 0, $"시험 목록 이름 글자가 폰트에 없음 [{labMissing}]");
        Expect(!lab.Stages.Any(s => chapterStages.Any(c => c.name == s.name)), "시험 목록 파일 이름이 챕터 목록과 겹치지 않음");

        // 따라 하기(2026-10-07): 레슨 수 = 목록 수 · 안내한 획대로 그으면 풀림(= 최소 수) · 일부러 막히는 획은 막힘 · 문구 글자 · 파일 이름이 다른 목록과 안 겹침
        var tutorial = (StageCatalog)new SerializedObject(flow).FindProperty("_tutorialCatalog").objectReferenceValue;
        Expect(tutorial.Stages.Count == TutorialLessons.Count && tutorial.Stages.All(s => s != null), $"따라 하기 목록 {tutorial.Stages.Count}개 = 레슨 {TutorialLessons.Count}개");
        for (int i = 0; i < Mathf.Min(tutorial.Stages.Count, TutorialLessons.Count); i++)
        {
            Stage stage = Stage.Parse(tutorial.Stages[i].text);
            var board = new Board(stage);
            PaintColor[] state = board.CreateStartState();
            if (TutorialLessons.IsFree(i))
            {
                // 혼자 풀기(복습): 솔버로 풀리고 최소 수가 맞는가
                SolveResult free = Solver.Solve(board, state);
                Expect(free.Solved && stage.MinMoves == free.Path.Count, $"따라 하기 {i + 1}(혼자 풀기) 풀림 · minMoves {stage.MinMoves} = 솔버 {(free.Solved ? free.Path.Count : -1)}");
                continue;
            }
            bool brushed = TutorialLessons.Path(i).All(g => board.IndexOf(g.Cell) >= 0 && board.Brush(state, board.IndexOf(g.Cell), g.Direction));
            Expect(brushed && board.IsSolved(state) && stage.MinMoves == TutorialLessons.Path(i).Count, $"따라 하기 {i + 1} 안내대로 풀림 · 최소 {stage.MinMoves}수");
            TutorialLessons.Guide? trap = TutorialLessons.Trap(i);
            if (trap.HasValue)
            {
                PaintColor[] trapped = board.CreateStartState();
                int cell = board.IndexOf(trap.Value.Cell);
                Expect(cell >= 0 && board.Brush(trapped, cell, trap.Value.Direction) && board.IsDead(trapped), $"따라 하기 {i + 1} 일부러 막히는 획이 막힘");
            }
        }
        string lessonMissing = MissingGlyphs(font, TutorialLessons.Texts().Concat(tutorial.Stages.Select(s => Stage.Parse(s.text).Name)));
        Expect(lessonMissing.Length == 0, $"따라 하기 문구 · 이름 글자가 폰트에 없음 [{lessonMissing}]");
        Expect(!tutorial.Stages.Any(s => chapterStages.Concat(lab.Stages).Any(c => c.name == s.name)), "따라 하기 파일 이름이 다른 목록과 겹치지 않음");

        // 무한 모드(2026-10-07): 묶음 3개(쉬움 · 보통 · 어려움)가 연결되고 퍼즐이 있음 · 첫 줄이 읽힘 · 난이도 화면 배선 · 난이도 이름과 버튼 글자가 폰트에 있음
        SerializedProperty pools = new SerializedObject(flow).FindProperty("_endlessPools");
        Expect(pools.arraySize == 3, $"무한 모드 묶음 {pools.arraySize}개 = 3");
        for (int i = 0; i < pools.arraySize; i++)
        {
            var pool = pools.GetArrayElementAtIndex(i).objectReferenceValue as TextAsset;
            string[] lines = pool == null ? new string[0] : pool.text.Split('\n').Where(l => l.Trim().Length > 0).ToArray();
            Expect(lines.Length > 0 && Stage.Parse(lines[0]).MinMoves.HasValue, $"무한 모드 묶음 {pool?.name} {lines.Length}개 · 첫 퍼즐 읽힘");
        }
        var endlessView = Object.FindAnyObjectByType<EndlessView>(FindObjectsInactive.Include);
        CheckRefs(endlessView, Expect, "_backButton");
        var endlessSo = new SerializedObject(endlessView);
        Expect(endlessSo.FindProperty("_tierButtons").arraySize == 3 && endlessSo.FindProperty("_tierLabels").arraySize == 3, "EndlessView 난이도 버튼 · 글자 3개");
        var endlessNames = (string[])typeof(GameFlow).GetField("EndlessNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        string endlessMissing = MissingGlyphs(font, endlessNames.Concat(new[] { "0123456789~수 · 푼 개 번" }));
        Expect(endlessMissing.Length == 0, $"무한 모드 글자가 폰트에 없음 [{endlessMissing}]");

        CheckRefs(Object.FindAnyObjectByType<MixTableView>(FindObjectsInactive.Include), Expect, "_chipSprite");
        CheckRefs(AssetDatabase.LoadAssetAtPath<CellView>("Assets/Prefabs/Cell.prefab"), Expect,
            "_fill", "_marker", "_markerFill", "_deadRing", "_selectRing", "_ghost", "_symbol");
        Expect(AssetDatabase.LoadAssetAtPath<Button>("Assets/Prefabs/DirectionButton.prefab").targetGraphic != null, "방향 버튼 targetGraphic");

        // 팔레트 목록: 첫 칸 = 기본(default) · 이름이 비지 않고 겹치지 않음 · 팔레트마다 7색 · 알파 1
        var palettes = AssetDatabase.LoadAssetAtPath<PaletteCatalog>("Assets/Data/Palettes/PaletteCatalog.asset");
        var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Data/Settings/UiTheme.asset");
        Expect(palettes != null && palettes.Palettes.Count >= 2 && palettes.Palettes.All(p => p != null), "팔레트 목록 2개 이상 · 빈 칸 없음");
        Expect(palettes.Default.Id == "default", "첫 팔레트 = default");
        Expect(palettes.Palettes.Select(p => p.Id).Distinct().Count() == palettes.Palettes.Count && palettes.Palettes.All(p => !string.IsNullOrWhiteSpace(p.Id)), "팔레트 이름 겹침 · 빈 이름 없음");
        foreach (ColorPalette each in palettes.Palettes)
        {
            var colors = new SerializedObject(each).FindProperty("_colors");
            Expect(colors.arraySize == 7 && Enumerable.Range(0, 7).All(i => colors.GetArrayElementAtIndex(i).colorValue.a == 1f), $"팔레트 {each.Id} 7색 · 알파 1");
            // 색 구분(GDD §2.3, 2026-11-13): 팔레트 안 색끼리 · 빈칸과 CIEDE2000 20 이상, 7번(세 색 섞임)이 가장 어두움(Lab L*)
            Color[] shown = Enumerable.Range(1, 7).Select(v => each.Get((PaintColor)v)).Prepend(theme.EmptyCell).ToArray();
            for (int a = 0; a < shown.Length; a++)
                for (int b = a + 1; b < shown.Length; b++)
                    Expect(DeltaE2000(shown[a], shown[b]) >= 20f, $"팔레트 {each.Id} {(a == 0 ? "빈칸" : a.ToString())}-{b} 색 구분(CIEDE2000 {DeltaE2000(shown[a], shown[b]):F1} < 20)");
            Expect(Enumerable.Range(1, 6).All(v => Lab(shown[v])[0] > Lab(shown[7])[0]), $"팔레트 {each.Id} 7번이 가장 어두움");
        }
        foreach (TextAsset stage in chapterStages.Concat(lab.Stages).Concat(tutorial.Stages))
            Expect(palettes.IndexOf(Stage.Parse(stage.text).Palette) >= 0, $"스테이지 {stage.name}의 팔레트가 목록에 있음");
        // 스케치북 묶음의 팔레트(2026-11-27 — 5판마다 돌려 쓴다): 모든 줄의 팔레트가 목록에 있음(모르는 이름이면 게임은 기본 팔레트로 그린다)
        for (int i = 0; i < pools.arraySize; i++)
        {
            var pool = pools.GetArrayElementAtIndex(i).objectReferenceValue as TextAsset;
            string[] unknown = pool == null ? new string[0] : pool.text.Split('\n').Where(l => l.Trim().Length > 0)
                .Select(l => Stage.Parse(l).Palette).Where(p => palettes.IndexOf(p) < 0).Distinct().ToArray();
            Expect(unknown.Length == 0, $"무한 모드 묶음 {pool?.name}의 팔레트가 목록에 없음 [{string.Join(" · ", unknown)}]");
        }
        foreach (string name in new[] { "HexFill", "HexRing", "Circle", "Arrow", "Lock", "Star", "RoundFill", "RoundRing", "FrameRing", "HexLine" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath($"Assets/Art/Sprites/{name}.png");
            Expect(importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single, $"스프라이트 {name}");
        }
        Expect(TMP_Settings.defaultFontAsset == font, "TMP 기본 폰트 = Dongle SDF");
        Expect(font.atlasPopulationMode.ToString() == "Static", "폰트 Static"); // TMP가 Static을 폐기 예정으로 표시 — 이름으로 비교(경고 회피)
        Expect(new SerializedObject(font).FindProperty("m_SourceFontFile").objectReferenceValue == null, "폰트 원본 참조 비움");

        return fails.Count == 0 ? $"통과 {count}항목" : $"실패 {fails.Count}/{count}: {string.Join(" · ", fails)}";
    }

    // 폰트에 없는 글자(제어 문자 제외)를 겹치지 않게 모은다
    private static string MissingGlyphs(TMP_FontAsset font, IEnumerable<string> texts) =>
        new string(texts.Where(t => t != null).SelectMany(t => t).Where(c => !char.IsControl(c) && !font.HasCharacter(c)).Distinct().ToArray());

    private static void CheckBoardView(BoardView view, bool target, System.Action<bool, string> expect)
    {
        var so = new SerializedObject(view);
        expect(so.FindProperty("_showTarget").boolValue == target, $"{view.name} _showTarget");
        float margin = so.FindProperty("_fitMargin").floatValue;
        expect(target ? margin < 1f : Mathf.Approximately(margin, 1.8f), $"{view.name} _fitMargin");
        expect(so.FindProperty("_cellPrefab").objectReferenceValue != null && so.FindProperty("_directionButtonPrefab").objectReferenceValue != null, $"{view.name} 프리팹 참조");
    }

    // sRGB → CIE Lab(D65)
    private static float[] Lab(Color c)
    {
        double F(double v) => v > 0.04045 ? System.Math.Pow((v + 0.055) / 1.055, 2.4) : v / 12.92;
        double T(double v) => v > 0.008856 ? System.Math.Pow(v, 1.0 / 3) : 7.787 * v + 16.0 / 116;
        double r = F(c.r), g = F(c.g), b = F(c.b);
        double x = T((r * 0.4124 + g * 0.3576 + b * 0.1805) / 0.95047), y = T(r * 0.2126 + g * 0.7152 + b * 0.0722), z = T((r * 0.0193 + g * 0.1192 + b * 0.9505) / 1.08883);
        return new[] { (float)(116 * y - 16), (float)(500 * (x - y)), (float)(200 * (y - z)) };
    }

    // 색차 CIEDE2000 (Sharma 2005 식)
    private static float DeltaE2000(Color c1, Color c2)
    {
        float[] p = Lab(c1), q = Lab(c2);
        double Rad(double d) => d * System.Math.PI / 180;
        double Deg(double r) => r * 180 / System.Math.PI;
        double cBar = (System.Math.Sqrt(p[1] * p[1] + p[2] * p[2]) + System.Math.Sqrt(q[1] * q[1] + q[2] * q[2])) / 2;
        double g = 0.5 * (1 - System.Math.Sqrt(System.Math.Pow(cBar, 7) / (System.Math.Pow(cBar, 7) + System.Math.Pow(25, 7))));
        double a1 = (1 + g) * p[1], a2 = (1 + g) * q[1];
        double c1p = System.Math.Sqrt(a1 * a1 + p[2] * p[2]), c2p = System.Math.Sqrt(a2 * a2 + q[2] * q[2]);
        double h1 = (Deg(System.Math.Atan2(p[2], a1)) + 360) % 360, h2 = (Deg(System.Math.Atan2(q[2], a2)) + 360) % 360;
        double dh = c1p * c2p == 0 ? 0 : h2 - h1 > 180 ? h2 - h1 - 360 : h2 - h1 < -180 ? h2 - h1 + 360 : h2 - h1;
        double dL = q[0] - p[0], dC = c2p - c1p, dH = 2 * System.Math.Sqrt(c1p * c2p) * System.Math.Sin(Rad(dh / 2));
        double lBar = (p[0] + q[0]) / 2, cBarP = (c1p + c2p) / 2;
        double hBar = c1p * c2p == 0 ? h1 + h2 : System.Math.Abs(h1 - h2) <= 180 ? (h1 + h2) / 2 : h1 + h2 < 360 ? (h1 + h2 + 360) / 2 : (h1 + h2 - 360) / 2;
        double t = 1 - 0.17 * System.Math.Cos(Rad(hBar - 30)) + 0.24 * System.Math.Cos(Rad(2 * hBar)) + 0.32 * System.Math.Cos(Rad(3 * hBar + 6)) - 0.2 * System.Math.Cos(Rad(4 * hBar - 63));
        double rc = 2 * System.Math.Sqrt(System.Math.Pow(cBarP, 7) / (System.Math.Pow(cBarP, 7) + System.Math.Pow(25, 7)));
        double sl = 1 + 0.015 * (lBar - 50) * (lBar - 50) / System.Math.Sqrt(20 + (lBar - 50) * (lBar - 50)), sc = 1 + 0.045 * cBarP, sh = 1 + 0.015 * cBarP * t;
        double rt = -System.Math.Sin(Rad(2 * 30 * System.Math.Exp(-System.Math.Pow((hBar - 275) / 25, 2)))) * rc;
        return (float)System.Math.Sqrt(System.Math.Pow(dL / sl, 2) + System.Math.Pow(dC / sc, 2) + System.Math.Pow(dH / sh, 2) + rt * (dC / sc) * (dH / sh));
    }

    private static void CheckRefs(Object target, System.Action<bool, string> expect, params string[] fields)
    {
        var so = new SerializedObject(target);
        foreach (string field in fields) expect(so.FindProperty(field).objectReferenceValue != null, $"{target.GetType().Name}.{field}");
    }
}
