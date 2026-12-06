using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace ColoringBoot.Game
{
    // 앱인토스 저장소 — 토스 Storage(Docs/plans/2026-12-05-toss-storage.md). 상태 · 사본 · 보내기는 ColoringBootStore.jslib가 들고 있고 여기서는 부르기만 한다.
    // 시작할 때 Begin → 대기가 끝날 때까지 Poll → 준비됨(또는 실패)이면 이 저장소로 SaveData를 만든다. 실패면 사본이 비어 있고 jslib이 쓰기를 보내지 않는다.
    // 미리 읽은 키(SaveData.Keys) 밖의 키는 에러 로그 — 읽기는 null, 쓰기 · 지우기는 보내지 않는다(읽지 않은 원본을 덮지 않게).
    // WebGL 빌드만 jslib을 부르고, 그 밖(에디터 · Android)은 Begin이 바로 "앱인토스 빌드 아님"이라 만들지 않는다
    public sealed class TossStore : IKeyValueStore
    {
        // jslib CbStoreStatus의 값과 같은 순서
        public enum Status
        {
            Pending = 0,
            Ready = 1,
            NotToss = 2,
            Failed = 3,
            TimedOut = 4,
        }

        private readonly HashSet<string> _keys;

        public TossStore(IReadOnlyList<string> keys)
        {
            _keys = new HashSet<string>(keys);
        }

        // 미리 읽기를 시작한다(로드당 한 번). 앱인토스 빌드가 아니면 바로 NotToss
        public static Status Begin(IReadOnlyList<string> keys)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return (Status)CbStoreBegin(string.Join("\n", keys));
#else
            return Status.NotToss;
#endif
        }

        // 지금 상태. detail은 실패 · 시간 초과면 이유, 그 밖에는 null
        public static Status Poll(out string detail)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var status = (Status)CbStoreStatus();
            detail = status == Status.Failed || status == Status.TimedOut ? CbStoreDetail() : null;
            return status;
#else
            detail = null;
            return Status.NotToss;
#endif
        }

        public string Load(string key)
        {
            if (!IsKnown(key, "읽기")) return null;
#if UNITY_WEBGL && !UNITY_EDITOR
            return CbStoreGet(key);
#else
            throw new NotSupportedException("TossStore는 WebGL 빌드에서만 씁니다");
#endif
        }

        public void Save(string key, string value) => Write(key, value ?? throw new ArgumentNullException(nameof(value)), "쓰기");

        public void Delete(string key) => Write(key, null, "지우기");

        // 쓰기 실패 · 응답 없음을 로그로 남긴다 — jslib이 키마다 로드당 한 번만 모아 둔다. 게임은 그대로 진행한다
        public void PollWriteErrors()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string error;
            while ((error = CbStoreTakeError()) != null)
                Debug.LogError($"[저장] {error} — 게임은 그대로 진행합니다");
#endif
        }

        private void Write(string key, string value, string what)
        {
            if (!IsKnown(key, what)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            CbStoreWrite(key, value);
#else
            throw new NotSupportedException("TossStore는 WebGL 빌드에서만 씁니다");
#endif
        }

        private bool IsKnown(string key, string what)
        {
            if (_keys.Contains(key)) return true;
            Debug.LogError($"[저장] {key}: 미리 읽지 않은 키라 토스 Storage {what}를 하지 않습니다 — SaveData.Keys에 더해야 합니다");
            return false;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int CbStoreBegin(string keys);
        [DllImport("__Internal")] private static extern int CbStoreStatus();
        [DllImport("__Internal")] private static extern string CbStoreDetail();
        [DllImport("__Internal")] private static extern string CbStoreGet(string key);
        [DllImport("__Internal")] private static extern void CbStoreWrite(string key, string value);
        [DllImport("__Internal")] private static extern string CbStoreTakeError();
#endif
    }
}
