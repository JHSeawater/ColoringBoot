// 앱인토스 저장소(토스 Storage) — TossStore 전용(Docs/plans/2026-12-05-toss-storage.md). 예외를 던지지 않는다.
// 상태: 0 대기 · 1 준비됨 · 2 앱인토스 빌드 아님 · 3 실패 · 4 시간 초과. 대기가 아닌 상태는 다시 바뀌지 않는다.
// 앱인토스 빌드 표지: AITTemplate의 index.html이 Unity 로더보다 먼저 선언하는 window.__AIT_PLAYERPREFS(자동 층을 꺼도 선언 — 우리 Pages 템플릿에는 없다).
// 시작할 때 C#이 준 키를 getItem으로 한 번씩 미리 읽어 사본에 두고, 읽기는 사본에서 · 쓰기는 사본을 바꾼 뒤 키마다 하나씩 보낸다(기다리지 않음).
// 읽기가 실패하면(거부 · 예외 · 브리지 없음 · 시간 초과 · 일부만 읽힘) 사본을 비우고 이번 실행 동안 보내지 않는다 — 남은 원본을 빈 기록으로 덮지 않게.
// 쓰기는 다시 보내지 않는다(앱인토스 체크리스트 "재시도 제어" — 다음 저장이 다시 보냄)
mergeInto(LibraryManager.library, {
    // C#이 한 번 부른다 — keys는 줄바꿈으로 이은 키 목록
    CbStoreBegin: function (keys) {
        if (Module.cbStore) return Module.cbStore.status;
        var marked = !!window.__AIT_PLAYERPREFS;
        Module.cbStore = {
            status: marked ? 0 : 2,
            detail: "",
            keys: UTF8ToString(keys).split("\n"),
            copy: {},              // 키 → 값(없으면 키가 없음)
            firstAsked: performance.now(),
            calledAt: -1,
            remaining: 0,          // 아직 응답이 오지 않은 getItem 수
            sending: {},           // 키 → 보내는 중인 쓰기 번호
            queued: {},            // 키 → { value } — 보내는 중에 바뀐 마지막 작업(value null = 지우기)
            reported: {},          // "키 · 종류" → true — 쓰기 실패 · 응답 없음은 키마다 로드당 한 번
            errors: [],            // C#이 가져갈 쓰기 에러 문구
            seq: 0
        };
        return Module.cbStore.status;
    },

    // C#이 0.1초마다 부른다 — 부를 때마다 브리지를 다시 본다(ColoringBootUser.jslib와 같은 방식)
    CbStoreStatus: function () {
        var BridgeWaitMs = 3000;     // 브리지가 보이기를 기다리는 상한(사용자 결정 2026-12-06)
        var ResponseWaitMs = 3000;   // getItem 응답을 기다리는 상한(사용자 결정 2026-12-06)
        var state = Module.cbStore;
        if (!state) return 3;
        if (state.status !== 0) return state.status;
        var now = performance.now();

        function finish(status, detail) {
            if (state.status !== 0) return;   // 끝난 뒤 늦게 온 응답은 버린다
            state.status = status;
            state.detail = detail;
            if (status !== 1) state.copy = {};   // 일부 키만 읽힌 사본으로 시작하지 않는다
        }
        function describe(error) {
            if (!error) return String(error);
            var code = error.code || error.name || "Error";
            return error.message ? code + ": " + error.message : String(code);
        }
        function read(storage, key) {
            try {
                Promise.resolve(storage.getItem(key)).then(function (value) {
                    if (state.status !== 0) return;
                    if (typeof value === "string") state.copy[key] = value;
                    else if (value !== null && value !== undefined) {
                        finish(3, key + ": 문자열이 아닌 값(" + typeof value + ")");
                        return;
                    }
                    if (--state.remaining === 0) finish(1, "");
                }, function (error) {
                    finish(3, key + ": 거부 — " + describe(error));
                });
            } catch (e) {
                finish(3, key + ": 예외 — " + describe(e));
            }
        }

        if (state.calledAt < 0) {
            var bridge = window.AppsInToss;
            var storage = bridge && bridge.Storage;
            if (storage && typeof storage.getItem === "function") {
                state.calledAt = now;
                state.remaining = state.keys.length;
                for (var i = 0; i < state.keys.length && state.status === 0; i++) read(storage, state.keys[i]);
                return state.status;
            }
            if (now - state.firstAsked >= BridgeWaitMs)
                finish(3, bridge ? "브리지에 Storage.getItem이 없음" : "브리지 없음 " + BridgeWaitMs / 1000 + "초");
            return state.status;
        }
        if (now - state.calledAt >= ResponseWaitMs) finish(4, "응답 없음 " + ResponseWaitMs / 1000 + "초(남은 키 " + state.remaining + "개)");
        return state.status;
    },

    // 실패 · 시간 초과의 이유. 그 밖에는 빈 문자열
    CbStoreDetail: function () {
        var text = (Module.cbStore && Module.cbStore.detail) || "";
        var size = lengthBytesUTF8(text) + 1;
        var buffer = _malloc(size);
        stringToUTF8(text, buffer, size);
        return buffer;
    },

    // 사본의 값. 없으면 null
    CbStoreGet: function (key) {
        var state = Module.cbStore;
        var name = UTF8ToString(key);
        if (!state || !Object.prototype.hasOwnProperty.call(state.copy, name)) return 0;
        var text = state.copy[name];
        var size = lengthBytesUTF8(text) + 1;
        var buffer = _malloc(size);
        stringToUTF8(text, buffer, size);
        return buffer;
    },

    // 사본을 바꾸고 보낸다. value 0(null) = 지우기
    CbStoreWrite: function (key, value) {
        var WriteWaitMs = 10000;   // 보낸 쓰기의 응답 상한(AI 가정 — 식별 값 응답 상한과 같음). 넘으면 로그만, 계속 기다린다(순서 보장 — 사용자 결정 2026-12-06)
        var state = Module.cbStore;
        if (!state) return;
        var name = UTF8ToString(key);
        var text = value ? UTF8ToString(value) : null;
        if (text === null) delete state.copy[name];
        else state.copy[name] = text;
        if (state.status !== 1) return;   // 읽기 실패 · 시간 초과 — 이번 실행 동안 보내지 않는다

        function describe(error) {
            if (!error) return String(error);
            var code = error.code || error.name || "Error";
            return error.message ? code + ": " + error.message : String(code);
        }
        function report(kind, message) {
            var mark = name + " " + kind;
            if (state.reported[mark]) return;
            state.reported[mark] = true;
            state.errors.push(name + ": " + message);
        }
        function send(item) {
            var id = ++state.seq;
            state.sending[name] = id;
            var settled = false;
            function done(error) {
                if (settled) return;
                settled = true;
                if (error !== undefined) report("실패", error + " — 다음 저장 때 다시 보냅니다");
                delete state.sending[name];
                var next = state.queued[name];
                if (next) {
                    delete state.queued[name];
                    send(next.value);
                }
            }
            setTimeout(function () {
                if (!settled && state.sending[name] === id)
                    report("응답 없음", "쓰기 응답 없음 " + WriteWaitMs / 1000 + "초 — 이 키는 응답을 계속 기다리며, 이번 실행 동안 저장되지 않을 수 있습니다");
            }, WriteWaitMs);
            try {
                var storage = window.AppsInToss && window.AppsInToss.Storage;   // 부를 때마다 새로 찾는다
                if (!storage) {
                    done("브리지 없음");
                    return;
                }
                var call = item === null ? storage.removeItem(name) : storage.setItem(name, item);
                Promise.resolve(call).then(function () { done(); }, function (error) { done((item === null ? "지우기" : "쓰기") + " 거부 — " + describe(error)); });
            } catch (e) {
                done((item === null ? "지우기" : "쓰기") + " 예외 — " + describe(e));
            }
        }

        if (state.sending[name]) state.queued[name] = { value: text };   // 늦게 도착한 옛 값이 새 값을 덮지 않게 — 끝나면 마지막 작업만 보낸다
        else send(text);
    },

    // 아직 C#이 가져가지 않은 쓰기 에러 하나. 없으면 null
    CbStoreTakeError: function () {
        var state = Module.cbStore;
        if (!state || state.errors.length === 0) return 0;
        var text = state.errors.shift();
        var size = lengthBytesUTF8(text) + 1;
        var buffer = _malloc(size);
        stringToUTF8(text, buffer, size);
        return buffer;
    }
});
