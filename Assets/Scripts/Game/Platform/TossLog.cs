#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ColoringBoot.Game
{
    // 앱인토스 이벤트 기록(콘솔 "분석 > 이벤트") — 첫 30초 이탈 지점을 보려고 넣었다(2026-12-16). 보내기 · 큐 · 토스 밖 판단은 ColoringBootLog.jslib가 한다.
    // WebGL 빌드만 보내고, 그 밖(에디터 · Android)은 아무것도 하지 않는다. 실패해도 게임에 영향이 없다(응답을 기다리지 않음).
    // 이벤트 이름은 "cb_" + 영어 소문자 · 숫자 · 밑줄(콘솔 목록에서 다른 기록과 구분). 값에 개인정보를 넣지 않는다(앱인토스 가이드).
    // 콘솔은 이벤트 이름별 건수만 보여 주고 값별 건수는 보여 주지 않는다 — 나눠 볼 것(레슨 번호 · 스테이지)은 이름에 넣는다(2026-12-26, TDD §5)
    public static class TossLog
    {
        // key가 null이면 그 짝은 보내지 않는다. 모든 이벤트에 t_ms(페이지를 연 뒤 ms)가 붙는다
        public static void Event(string name, string key1 = null, string value1 = null, string key2 = null, string value2 = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CbLogEvent(name, key1, value1, key2, value2);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void CbLogEvent(string name, string key1, string value1, string key2, string value2);
#endif
    }
}
