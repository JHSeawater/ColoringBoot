using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace ColoringBoot.Core.Tests
{
    // 최악 저장 크기 (Docs/plans/2026-12-05-toss-integration.md 2단계) — 앱인토스 SDK PlayerPrefs 자동 층은 PlayerPrefs 파일 전체를 base64로 올리고,
    // 512KB(글자 수)를 넘으면 그 뒤 모든 저장을 올리지 않는다(ait-playerprefs.js MAX_MANIFEST_CHARS). 모든 판 · 무한 모드 3,000판을 열고 깬 기록의
    // 저장 값 합을 base64로 늘린 길이가 상한의 70% 안이어야 한다(사용자 결정 2026-12-05). 값 문자열만 잰다 — 실제 파일(키 이름 · 형식 머리)과의 비율은 빌드에서 잰다(4단계).
    // B안(Docs/plans/2026-12-05-toss-storage.md — TossStore가 토스 Storage에 키마다 따로 씀, 자동 층 끔)에서는 이 전체 상한이 적용되지 않는다.
    // 자동 층을 다시 쓸 때를 위해 기준은 그대로 둔다. B안의 위험은 키 하나의 크기(문서에 상한 없음 — 최악 PlayStats 값이 이 테스트 로그에 나옴)
    public class SaveSizeTests
    {
        private const int UploadLimitChars = 512 * 1024;
        private const double AllowedShare = 0.7;
        private static readonly string[] EndlessTiers = { "Easy", "Normal", "Hard" };   // GameFlow.EndlessKeys — 퍼즐 id "Endless{난이도}{번호:D4}"

        // 판 하나의 넉넉한 최댓값: 열기 999 · 둔 수 99999 · 되돌리기 9999 · 처음부터 999 · 힌트 999 · 99999.9초 · 클리어 99수
        private const string WorstStatsFields = "\t999\t99999\t9999\t999\t999\t99999.9\t99";
        private const int WorstBestMoves = 99;
        private const string WorstUserHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";   // 128자 — 실제 길이는 문서에 없다

        [Test]
        public void WorstCaseSave_FitsInSeventyPercentOfUploadLimit()
        {
            string[] stages = TestStages.GameStageFiles().Select(Path.GetFileNameWithoutExtension)
                .Concat(EndlessTiers.SelectMany(tier => Enumerable.Range(0, TestStages.ReadEndlessPool(tier).Length).Select(i => $"Endless{tier}{i:D4}")))
                .ToArray();
            Assert.Greater(stages.Length, 3000, "무한 모드 3,000판 + 챕터 · 따라 하기 · 시험 목록");

            var progress = new Progress();
            foreach (string stage in stages) progress.RecordClear(stage, WorstBestMoves);

            var statsText = new StringBuilder("stats 2\n");
            foreach (string stage in stages) statsText.Append(stage).Append(WorstStatsFields).Append('\n');
            PlayStats stats = PlayStats.Deserialize(statsText.ToString(), out RecordReadStatus statsStatus);
            Assert.AreEqual(RecordReadStatus.Ok, statsStatus, "최악 기록이 지금 형식으로 읽힘");

            var endlessText = new StringBuilder("endless 1\n");
            foreach (string tier in EndlessTiers) endlessText.Append(tier).Append("\t999\t99999\t99999\n");
            EndlessProgress endless = EndlessProgress.Deserialize(endlessText.ToString(), out RecordReadStatus endlessStatus);
            Assert.AreEqual(RecordReadStatus.Ok, endlessStatus);

            var hints = new HintStock();
            hints.TrySpend(1_800_000_000);

            string[] records = { progress.Serialize(), stats.Serialize(), endless.Serialize(), hints.Serialize() };
            string[] settings = { "1", "1", "1", WorstUserHash };   // 기호 · 소리 · 따라 하기 · 사용자 식별 값
            int recordBytes = records.Sum(Encoding.UTF8.GetByteCount);
            int settingBytes = settings.Sum(Encoding.UTF8.GetByteCount);
            int base64 = Base64Length(recordBytes + settingBytes);
            int withUnread = Base64Length(recordBytes * 2 + settingBytes);   // 기록 네 개가 모두 .Unread 백업을 가진 경우(참고 — 기준 밖)
            int allowed = (int)(UploadLimitChars * AllowedShare);

            TestContext.WriteLine($"판 {stages.Length}개 · Progress {records[0].Length}자 · PlayStats {records[1].Length}자 · 값 합 {recordBytes + settingBytes}바이트 → base64 {base64}자" +
                $"(상한의 {100.0 * base64 / UploadLimitChars:0.0}%) · .Unread 백업까지 {withUnread}자({100.0 * withUnread / UploadLimitChars:0.0}%) · 기준 {allowed}자");
            Assert.LessOrEqual(base64, allowed, "최악 저장 크기가 자동 층 상한의 70%를 넘음 — B안 · 기록 줄이기 중 결정 필요(계획 2단계)");
        }

        private static int Base64Length(int bytes) => 4 * ((bytes + 2) / 3);
    }
}
