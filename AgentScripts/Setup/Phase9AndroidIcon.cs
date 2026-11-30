using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Phase 9.3 Android 앱 아이콘 지정 기록 — run_script(file=AgentScripts/Setup/Phase9AndroidIcon.cs, entry=Phase9AndroidIcon.Preview → Apply)
// 그림은 AgentScripts/Build/AppIcon.py가 Assets/Art/Icon에 만든다(색 바퀴 — 2026-11-30 사용자 선택 B안). 그림을 다시 만들면 Apply는 다시 하지 않아도 된다(같은 에셋)
// Unity 6.6의 Android 아이콘 종류는 Adaptive뿐이다(배경 · 전경 2층). 크기 칸마다 같은 그림을 넣는다 — 빌드할 때 Unity가 칸 크기로 줄인다
public static class Phase9AndroidIcon
{
    private const string Folder = "Assets/Art/Icon/";

    public static string Preview() => Current();

    public static string Apply()
    {
        foreach (string name in new[] { "AppIconBackground", "AppIconForeground" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name + ".png");
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        Set("Adaptive", "AppIconBackground", "AppIconForeground");
        AssetDatabase.SaveAssets();
        return Current();
    }

    private static void Set(string kindName, params string[] layers)
    {
        PlatformIconKind kind = PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android).Single(k => k.ToString().StartsWith(kindName));
        Texture2D[] textures = layers.Select(name => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png")).ToArray();
        if (textures.Any(texture => texture == null)) throw new System.InvalidOperationException($"{kindName}: 그림이 없다 — AppIcon.py를 먼저 실행하고 Refresh.All");
        PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        foreach (PlatformIcon icon in icons) icon.SetTextures(textures);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
    }

    private static string Current() => string.Join("\n", PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android).Select(kind =>
        $"{kind}: " + string.Join(" · ", PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind).Select(icon =>
            $"{icon.width}px[{icon.minLayerCount}~{icon.maxLayerCount}층: {string.Join(", ", icon.GetTextures().Select(texture => texture == null ? "빔" : texture.name))}]"))));
}
