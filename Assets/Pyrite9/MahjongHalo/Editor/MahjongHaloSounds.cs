using UnityEditor;
using UnityEngine;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 효과음(D56, orbit-ring.md 10-77~10-80) — `Sounds/MahjongHalo_*.wav`(Source/orbit_sounds.py — Freesound CC0 도미노 녹음의 탁, 화료엔 합성 실버 벨. 모노·Load In Background).
    /// Gather = 패가 내려앉는 때마다 탁 ×14(GatherClacks, 간격 GatherClackGap) — 클립이 첫 탁에서 시작하고 빌더가 모으기는 gatherMove, 헤일로 ↔ 허리는
    /// 첫 패가 내려앉는 때만큼 늦춘다(10-80). Win = 화료패가 내려앉을 때 탁 + 벨. 세트 전환·헤일로 ↔ 허리 전용 소리(Set·Mode)는 10-80에서 뺐다.
    /// guid로 찾는다(배포판 폴더를 옮겨도 된다). 파일이 없으면(지웠거나 옛 패키지) null — 그 소리만 빠진다. 둘 다 없으면 소리 기능이 통째로 빠진다.
    /// 녹음을 바꿀 땐 같은 이름의 WAV로 덮어쓴다(.meta guid는 그대로)
    /// </summary>
    public static class MahjongHaloSounds
    {
        // guid = md5("Pyrite9.OrbitRing.Sound." + 이름) — orbit_sounds.py와 같다. 옛 이름(Orbit Ring)을 그대로 둔다 — 바꾸면 guid가 바뀐다
        public const string Gather = "24e22350eb0c4845c89a9253a7ec9eb3";
        public const string Win = "4966dd8482fc5910f9569c82e0fc6398";
        // Set(06047000…)·Mode(3977c711…)는 10-80에서 뺐다 — 옛 패키지를 덮어 임포트해 남은 파일은 쓰지 않는다

        public static readonly string[] All = { Gather, Win };

        /// <summary>Gather 클립의 탁 수·간격(초) — orbit_sounds.py CLACK_COUNT·CLACK_GAP. 간격은 기본 gatherStagger(0.06)·기본 haloMove(1.2 s)의 패 간격에 맞췄다</summary>
        public const int GatherClacks = 14;
        public const float GatherClackGap = 0.06f;

        public static AudioClip Load(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        /// <summary>하나라도 있다</summary>
        public static bool Any
        {
            get
            {
                foreach (var g in All) if (Load(g) != null) return true;
                return false;
            }
        }
    }
}
