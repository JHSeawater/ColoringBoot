namespace ColoringBoot.Game
{
    // 저장소 (CLAUDE.md §5 플랫폼 서비스) — 진행 · 기록을 문자열로 읽고 쓴다.
    // 앱인토스 빌드는 TossStore(토스 Storage), 그 밖(Android · GitHub Pages · 에디터)은 PlayerPrefsStore — GameFlow.Start가 고른다
    public interface IKeyValueStore
    {
        // 없으면 null
        string Load(string key);
        void Save(string key, string value);
        void Delete(string key);
    }
}
