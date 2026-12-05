#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ColoringBoot.Game
{
    // 앱인토스 사용자 식별 값 받기(Docs/plans/2026-12-05-toss-integration.md 3단계) — 상태는 ColoringBootUser.jslib가 들고 있고 여기서는 묻기만 한다.
    // WebGL 빌드만 jslib을 부르고, 그 밖(에디터 · Android)은 바로 토스 밖이다
    public static class TossUser
    {
        // jslib CbUserStatus의 값과 같은 순서
        public enum Status
        {
            Pending = 0,
            Succeeded = 1,
            OutsideToss = 2,
            Failed = 3,
            TimedOut = 4,
        }

        // 지금 상태. detail은 성공이면 해시, 실패 · 시간 초과면 이유, 그 밖에는 null(대기 중에는 문자열을 만들지 않는다)
        public static Status Poll(out string detail)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var status = (Status)CbUserStatus();
            detail = status == Status.Pending || status == Status.OutsideToss ? null : CbUserDetail();
            return status;
#else
            detail = null;
            return Status.OutsideToss;
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int CbUserStatus();
        [DllImport("__Internal")] private static extern string CbUserDetail();
#endif
    }
}
