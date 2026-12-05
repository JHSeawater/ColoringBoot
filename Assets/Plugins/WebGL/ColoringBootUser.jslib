// 앱인토스 사용자 식별 값(User.getAnonymousKey) — TossUser 전용(Docs/plans/2026-12-05-toss-integration.md 3단계). 예외를 던지지 않는다.
// 상태: 0 대기 · 1 성공(해시) · 2 토스 밖 · 3 실패 · 4 시간 초과. 대기가 아닌 상태는 다시 바뀌지 않는다(늦게 온 응답은 버린다).
// 브리지(unity-bridge — type="module" 스크립트)는 늦게 보일 수 있어, 처음 물은 뒤 BridgeWaitMs 동안 기다린 뒤에만 "토스 밖"으로 정한다.
// API 호출은 로드당 한 번, 재시도하지 않는다(앱인토스 체크리스트 "재시도 제어" — 다음 실행 때 다시 받음)
mergeInto(LibraryManager.library, {
    // C#이 0.5초마다 부른다 — 부를 때마다 브리지를 다시 본다(ColoringBootSafeArea.jslib와 같은 방식)
    CbUserStatus: function () {
        var BridgeWaitMs = 3000;     // SDK 저장소 브리지 폴링 상한 1.5초의 두 배(AI 가정 — 계획 3단계)
        var ResponseWaitMs = 10000;  // 부른 뒤 응답을 기다리는 상한(AI 가정)
        var now = performance.now();
        var state = Module.cbUser || (Module.cbUser = { status: 0, detail: "", firstAsked: now, calledAt: -1 });
        if (state.status !== 0) return state.status;

        function finish(status, detail) {
            if (state.status !== 0) return;
            state.status = status;
            state.detail = detail;
        }
        function describe(error) {
            if (!error) return String(error);
            var code = error.code || error.name || "Error";
            return error.message ? code + ": " + error.message : String(code);
        }

        if (state.calledAt < 0) {
            var bridge = window.AppsInToss;
            var user = bridge && bridge.User;
            if (user && typeof user.getAnonymousKey === "function") {
                state.calledAt = now;
                try {
                    Promise.resolve(user.getAnonymousKey()).then(function (result) {
                        if (result && result.type === "HASH" && typeof result.hash === "string" && result.hash.length > 0) finish(1, result.hash);
                        else finish(3, "해시가 없는 응답(type: " + (result && result.type) + ")");
                    }, function (error) {
                        finish(3, "거부 — " + describe(error));
                    });
                } catch (e) {
                    finish(3, "예외 — " + describe(e));
                }
                return state.status;
            }
            if (now - state.firstAsked >= BridgeWaitMs) {
                if (bridge) finish(3, "브리지에 User.getAnonymousKey가 없음");
                else finish(2, "");
            }
            return state.status;
        }
        if (now - state.calledAt >= ResponseWaitMs) finish(4, "응답 없음 " + ResponseWaitMs / 1000 + "초");
        return state.status;
    },

    // 성공이면 해시, 실패 · 시간 초과면 이유. 대기 · 토스 밖이면 빈 문자열
    CbUserDetail: function () {
        var text = (Module.cbUser && Module.cbUser.detail) || "";
        var size = lengthBytesUTF8(text) + 1;
        var buffer = _malloc(size);
        stringToUTF8(text, buffer, size);
        return buffer;
    }
});
