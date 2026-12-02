using System.IO;
using System.Net;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [2026-12-01] 보스 효과음 16개를 픽사베이에서 내려받는 에디터 도구.
///  - 에디터가 켜질 때 폴더에 없는 파일이 있으면 한 번 받아 온다 (에디터를 켠 동안 한 번만 시도).
///  - 다시 받기: 메뉴 EventHorizon ▸ 보스 효과음 내려받기 (픽사베이)
///  - 파일마다 정해 둔 guid 로 .meta 를 같이 만든다 — 보스 프리팹의 소리 칸이 이 guid 를 가리키고 있어서 받자마자 연결된다.
///  - 받는 곳: Assets/5. Sound/SFX/보스/Pixabay/   (출처 = 덕팔 픽사베이 재생목록: 궁수 보스 sfx · 참격 보스 sfx · 검 효과음 · 효과음)
///  다 받은 뒤에는 이 파일을 지워도 된다.
/// </summary>
[InitializeOnLoad]
public static class BossSfxDownloader
{
    const string Dir = "Assets/5. Sound/SFX/보스/Pixabay";
    const string TriedKey = "EventHorizon.BossSfxDownloader.Tried";

    // 파일 이름, guid, 주소
    static readonly string[][] Files =
    {
        new[] { "Pix_RopeLeatherTension2.mp3", "36ea4450b59c429c95222b301376e3d9", "https://cdn.pixabay.com/audio/2025/12/16/audio_2f44ca9396.mp3" },
        new[] { "Pix_SawBladeRiser.mp3", "299576ba90d74fb489402b2aaf2d1edc", "https://cdn.pixabay.com/audio/2024/10/02/audio_0dd3344b88.mp3" },
        new[] { "Pix_ComputerProcessing01.mp3", "c785986488834629b5c66ec704a6dfe4", "https://cdn.pixabay.com/audio/2022/10/07/audio_ccf8e739f7.mp3" },
        new[] { "Pix_ExplosionUnderSnow.mp3", "12e690b712fc45be83b22fb1d744d218", "https://cdn.pixabay.com/audio/2024/08/07/audio_c817d2595b.mp3" },
        new[] { "Pix_SwishSwooshWoosh51.mp3", "c2a52add758440319c95bc019d945843", "https://cdn.pixabay.com/audio/2025/06/09/audio_5107cf3477.mp3" },
        new[] { "Pix_ManyArrowsFlyingBy.mp3", "7084248483184646851c8c2fb23fdd46", "https://cdn.pixabay.com/audio/2025/02/25/audio_16119f408f.mp3" },
        new[] { "Pix_WindowBreak.mp3", "14f1d8f04111406fa059b607565a93cb", "https://cdn.pixabay.com/audio/2025/04/29/audio_f17d0cd739.mp3" },
        new[] { "Pix_WhooshVortex2.mp3", "7bf58b1f94db4c978e50709912acd271", "https://cdn.pixabay.com/audio/2025/08/11/audio_6445df6151.mp3" },
        new[] { "Pix_SwordClash.mp3", "8c909e90b324458585bc19da66171a0b", "https://cdn.pixabay.com/audio/2024/09/18/audio_52ea34712d.mp3" },
        new[] { "Pix_AbstractMagicWhoosh03.mp3", "ed6ff3d89c344da7adcb662cd3faf8c7", "https://cdn.pixabay.com/audio/2024/04/25/audio_04f975b04b.mp3" },
        new[] { "Pix_SwordSlashAndSwing.mp3", "9d0f76c566aa43b59be9ebc19af9b16e", "https://cdn.pixabay.com/audio/2024/01/11/audio_f5a8065509.mp3" },
        new[] { "Pix_DrawSword.mp3", "a7d8fdad00704fb097b370b32290865b", "https://cdn.pixabay.com/audio/2025/06/10/audio_230b955808.mp3" },
        new[] { "Pix_GlassBreaking.mp3", "3625fec7032240dfb0f18bff111a26d3", "https://cdn.pixabay.com/audio/2026/03/17/audio_2bb3b8a3fa.mp3" },
        new[] { "Pix_FantasySwordUnsheath02.mp3", "cea472bc4fe34bcba9c5503c4696b9ba", "https://cdn.pixabay.com/audio/2026/07/13/audio_32bbf92309.mp3" },
        new[] { "Pix_SwordSlashMetallicImpact.mp3", "cbfb7b8758644051a1da3ee367165829", "https://cdn.pixabay.com/audio/2024/01/11/audio_5341835895.mp3" },
        new[] { "Pix_VibrateTimeEffect4.mp3", "0a23a72fbccb4f1292b9cfd80d653a62", "https://cdn.pixabay.com/audio/2022/03/10/audio_39d48c765e.mp3" }
    };

    static BossSfxDownloader()
    {
        if (SessionState.GetBool(TriedKey, false)) return;
        SessionState.SetBool(TriedKey, true);
        EditorApplication.delayCall += () => { if (!Application.isBatchMode && Missing() > 0) Run(); };
    }

    static int Missing()
    {
        int n = 0;
        foreach (var f in Files) if (!File.Exists(Path.Combine(Dir, f[0]))) n++;
        return n;
    }

    [MenuItem("EventHorizon/보스 효과음 내려받기 (픽사베이)")]
    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        int ok = 0, fail = 0;
        try
        {
            for (int i = 0; i < Files.Length; i++)
            {
                string path = Path.Combine(Dir, Files[i][0]);
                if (File.Exists(path)) continue;
                EditorUtility.DisplayProgressBar("보스 효과음 내려받기", Files[i][0], (float)i / Files.Length);
                try
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0";
                        wc.Headers[HttpRequestHeader.Referer] = "https://pixabay.com/";
                        byte[] data = wc.DownloadData(Files[i][2]);
                        if (data == null || data.Length < 1000) throw new System.Exception("받은 파일이 너무 작음");
                        // .meta 를 먼저 써야 유니티가 새 guid 를 만들지 않는다
                        File.WriteAllText(path + ".meta", Meta(Files[i][1]));
                        File.WriteAllBytes(path, data);
                        ok++;
                    }
                }
                catch (System.Exception e)
                {
                    fail++;
                    Debug.LogWarning("[BossSfxDownloader] 못 받음: " + Files[i][0] + " — " + e.Message);
                }
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.Refresh();
        Debug.Log("[BossSfxDownloader] 보스 효과음 " + ok + "개 받음, 실패 " + fail + "개, 아직 없는 파일 " + Missing() + "개 → " + Dir);
    }

    static string Meta(string guid)
    {
        return "fileFormatVersion: 2\nguid: " + guid + "\nAudioImporter:\n  externalObjects: {}\n  serializedVersion: 8\n  defaultSettings:\n    serializedVersion: 2\n"
             + "    loadType: 0\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 1\n    quality: 0.7\n    conversionMode: 0\n    preloadAudioData: 1\n"
             + "  platformSettingOverrides: {}\n  forceToMono: 0\n  normalize: 0\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 0\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n";
    }
}
