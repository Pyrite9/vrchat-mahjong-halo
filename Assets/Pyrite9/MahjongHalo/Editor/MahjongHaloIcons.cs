using UnityEditor;
using UnityEngine;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// Expression 메뉴 아이콘(D51, orbit-ring.md 10-68) — `Icons/Icon_*.png`(128×128, 압축 Normal·밉맵, Source/menu_icons.py가 만든다).
    /// guid로 찾는다(배포판 폴더를 옮겨도 된다). 파일이 없으면(지웠거나 옛 패키지) null — 그 항목은 아이콘 없이 빌드된다.
    /// 그림: 선·도형은 자작, 패 앞면은 아틀라스(FluffyStuff CC0) 칸, '役'은 Noto Serif JP Black(SIL OFL)으로 렌더한 그림
    /// </summary>
    public static class MahjongHaloIcons
    {
        // guid = md5("Pyrite9.OrbitRing.MenuIcon." + 이름) — menu_icons.py와 같다. 옛 이름(Orbit Ring)을 그대로 둔다 — 바꾸면 guid가 바뀐다
        public const string Menu = "1218a137e1ac5a6bb6a9fb0915c31c39";
        public const string On = "73c202278317794797dc7c0071a75cb1";
        public const string Waist = "b97df04da91bd01c31bc575fa84b306e";
        public const string Arrange = "70f3f716c26e7ebd0de6645149159bbf";
        public const string Hold = "a66688fc691473a08cbfea8def5a3417";
        public const string Yakuman = "b45dbb11a02c951ca6b74887c84d6ee5";
        public const string MyHand = "75ca5b8368c84b2a8a0324df89c2badc";
        public const string Effects = "806ce275a0653e6edb6625ea469f2e3f";
        /// <summary>소리(D56). 화료 아이콘(D55)은 D58에서 화료 버튼과 같이 뺐다</summary>
        public const string Sound = "d0814d700d831522b86ee45640800b50";

        /// <summary>프리셋 역만 세트 0~6(Mahjong Preset의 faceSets 순서 — 국사무쌍·구련보등·대사희·대삼원·자일색·녹일색·청노두)</summary>
        public static readonly string[] Sets =
        {
            "f9fec4a6adf293bb9abafb5c7e0cd46d", "7604c496b09af91b068bae5bec6194b1", "0705c22da16a2910f4787f4c4cfa6a17",
            "c5830d23c335a815cf254953b687417b", "96d92b1449c6a02a435e7387b60db2b4", "3d96576c9efffa5eb3bb37ee8401f533",
            "4f0a376fe59aa7bd9ba283d290d832ac",
        };

        /// <summary>이펙트 단계 — MahjongHalo.FxLevel* 번호 순(보통·화려하게·금가루 끔·끔)</summary>
        public static readonly string[] FxLevels =
        {
            "8fe7ec27038abe2765eef5a578eaed0c", "a367d52d2b9b7e715fe8c5fb90008339", "35c4546cd7dbcb3250471de2aef6dbca", "13014917445b185ac01f990fb714df63",
        };

        public static Texture2D Load(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// 세트 i의 아이콘: 내 손패(D49 — 프리셋 세트 뒤에 붙은 세트)면 손패 그림, 프리셋 세트 0~6이면 그 역만 그림, 그 밖은 없음.
        /// 프리셋 세트 수는 프리셋에서 센다(내 손패가 7번)
        /// </summary>
        public static string SetGuid(MahjongHalo cfg, int i)
        {
            if (i < 0) return null;
            if (i == cfg.CustomHandIndex) return MyHand;
            int presetSets = cfg.preset != null && cfg.preset.faceSets != null ? cfg.preset.faceSets.Length : 0;
            return i < presetSets && i < Sets.Length ? Sets[i] : null;
        }

        public static string FxLevelGuid(int level) => level >= 0 && level < FxLevels.Length ? FxLevels[level] : null;
    }
}
