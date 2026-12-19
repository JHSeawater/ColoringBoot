// 앱인토스 이벤트 기록(eventLog — 콘솔 "분석 > 이벤트") — TossLog 전용. 첫 30초 이탈 지점을 보려고 넣었다(2026-12-16). 예외를 던지지 않는다.
// 기록 실패는 게임에 영향이 없게 조용히 버린다(응답을 기다리지 않음 · 재시도하지 않음 — 앱인토스 체크리스트 "재시도 제어").
// 모든 이벤트에 t_ms(페이지를 연 뒤 지난 ms — performance.now)를 붙인다. cb_ready의 t_ms가 첫 로딩 시간이다.
// 브리지(unity-bridge — type="module" 스크립트)는 늦게 보일 수 있어, 처음 보낸 뒤 BridgeWaitMs 동안 큐에 모았다가 보낸다. 그때까지 안 보이면 토스 밖으로 보고 버린다.
// 화면이 가려지면(visibilitychange hidden) 마지막으로 보낸 이벤트 이름을 담아 cb_hide를 보낸다 — 이탈 직전 화면.
// 상태(window.__cbLog)는 앱인토스 로딩 화면(Assets/AppsInToss/loading.html — cb_load_start · cb_load_error)과 함께 쓴다: 로딩 화면이 먼저 만들고 큐 · last · cb_hide 등록을 이어받는다
// (Unity가 뜨기 전에 나간 사람도 cb_hide에 남게 — 2026-12-19). 로딩 화면이 없는 빌드(Pages · 우리 템플릿)는 여기서 만든다. 상태 모양 · 보내는 형식을 바꾸면 loading.html도 함께 고친다.
// SDK 3.9.0 브리지는 window.AppsInToss.Analytics를 web-analytics 판(log 없음)으로 덮으므로 eventLog를 먼저 쓴다(둘 다 같은 eventLog 호출 — web-framework 3.9.0 소스)
mergeInto(LibraryManager.library, {
    CbLogEvent: function (namePtr, key1Ptr, value1Ptr, key2Ptr, value2Ptr) {
        var BridgeWaitMs = 10000;   // 브리지를 기다리는 상한(AI 가정 — 저장소 대기 3초보다 넉넉히: 첫 이벤트가 로딩 직후라)
        var BridgePollMs = 500;
        var MaxQueue = 50;          // 브리지를 기다리는 동안 모을 이벤트 상한(넘으면 버림)

        var log = window.__cbLog || (window.__cbLog = { queue: [], state: 0, firstAt: -1, last: "", hideHooked: false });
        // state: 0 대기 · 1 보냄 가능 · 2 토스 밖(버림)
        if (log.state === 2) return;

        var params = { t_ms: Math.round(performance.now()) };
        var key1 = UTF8ToString(key1Ptr), key2 = UTF8ToString(key2Ptr);
        if (key1) params[key1] = UTF8ToString(value1Ptr);
        if (key2) params[key2] = UTF8ToString(value2Ptr);
        var name = UTF8ToString(namePtr);

        function sender() {
            var bridge = window.AppsInToss;
            if (!bridge) return null;
            if (typeof bridge.eventLog === "function") return bridge.eventLog;
            if (bridge.Analytics && typeof bridge.Analytics.log === "function") return bridge.Analytics.log;
            return null;
        }
        function send(fn, item) {
            try {
                var result = fn({ log_name: item.name, log_type: "event", params: item.params });
                if (result && typeof result.then === "function") result.then(null, function () {});
            } catch (e) {
                // 기록 실패는 버린다
            }
        }
        function flush() {
            var fn = sender();
            if (fn) {
                log.state = 1;
                var items = log.queue;
                log.queue = [];
                for (var i = 0; i < items.length; i++) send(fn, items[i]);
                hookHide();
                return;
            }
            if (performance.now() - log.firstAt >= BridgeWaitMs) {
                log.state = 2;   // 토스 밖(Pages · 우리 템플릿) — 브리지가 없다
                log.queue = [];
                return;
            }
            setTimeout(flush, BridgePollMs);
        }
        function hookHide() {
            if (log.hideHooked) return;
            log.hideHooked = true;
            document.addEventListener("visibilitychange", function () {
                if (document.visibilityState !== "hidden") return;
                var fn = sender();
                if (fn) send(fn, { name: "cb_hide", params: { t_ms: Math.round(performance.now()), last: log.last } });
            });
        }

        log.last = name;
        var item = { name: name, params: params };
        if (log.state === 1) {
            var fn = sender();
            if (fn) send(fn, item);
            return;
        }
        if (log.queue.length < MaxQueue) log.queue.push(item);
        if (log.firstAt < 0) {
            log.firstAt = performance.now();
            flush();
        }
    }
});
