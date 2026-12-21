// Pyrite9 Mahjong Halo — inspector: the header's glyph, the about text and features — one line each (D54) (the header, version box
//   and about section themselves are the Kit's — KitInspector.Header)
using UnityEngine;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        // the header (PYRITE9 / Mahjong Halo, version box + update check) is the Kit's (KitInspector.Header); Mahjong Halo gives the glyph
        // a figure with a tilted ring around it (34x34): the back of the ring thin, the body, the front of the ring and three tiles on it
        protected override void DrawGlyph(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D;
            p.strokeColor = Gold; p.fillColor = Gold;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            const float cx = 17f, cy = 19f, rx = 15f, ry = 5f, tilt = -12f * Mathf.Deg2Rad;
            Vector2 On(float deg)
            {
                float a = deg * Mathf.Deg2Rad;
                float x = rx * Mathf.Cos(a), y = ry * Mathf.Sin(a);
                return new Vector2(cx + x * Mathf.Cos(tilt) - y * Mathf.Sin(tilt), cy + x * Mathf.Sin(tilt) + y * Mathf.Cos(tilt));
            }
            void Arc(float a0, float a1, float w)
            {
                p.lineWidth = w;
                p.BeginPath();
                const int n = 24;
                for (int i = 0; i <= n; i++) { var v = On(Mathf.Lerp(a0, a1, i / (float)n)); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
                p.Stroke();
            }
            Arc(180f, 360f, 0.8f);                                                     // ring, back
            p.lineWidth = 1.5f;
            p.BeginPath();                                                             // head
            for (int i = 0; i <= 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var v = new Vector2(cx + 2.6f * Mathf.Cos(a), 5.5f + 2.6f * Mathf.Sin(a));
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.Stroke();
            p.BeginPath(); p.MoveTo(new Vector2(cx, 9.5f)); p.LineTo(new Vector2(cx, 31f)); p.Stroke();   // body
            Arc(0f, 180f, 1.5f);                                                       // ring, front
            foreach (float a in new[] { 35f, 95f, 150f })                              // tiles on the front
            {
                var c = On(a);
                p.BeginPath();
                p.MoveTo(c + new Vector2(-1.8f, -2.6f)); p.LineTo(c + new Vector2(1.8f, -2.6f));
                p.LineTo(c + new Vector2(1.8f, 2.6f)); p.LineTo(c + new Vector2(-1.8f, 2.6f));
                p.ClosePath(); p.Fill();
            }
        }

        // ---------------------------------------------------------------- about + features
        // the section itself (intro + FEATURES fold, Pyrite9MH.ShowFeatures) is the Kit's (KitInspector.AboutSection)
        protected override string Intro() => T(lang, "Mahjong tiles orbit your avatar.\nIt is made when you build.",
            "麻雀牌がアバターを公転するギミックです。\nビルド時に作られます。",
            "마작패가 아바타를 공전하는 기믹입니다.\n빌드 때 만들어집니다.");

        protected override string[][] Features => FeatureList;

        // D54: one line each, what it does in game (10-86: four lines; fitting any humanoid is the intro's) (the README 'Features' section keeps the long version — change both together).
        // How to use it in game is the IN GAME block (.Guide), worked out from the settings
        static readonly string[][] FeatureList =
        {
            new[] { "Mahjong tiles circle you on a tilted ring; grab it to move it between a halo and your waist",
                    "傾いたリングで麻雀牌が回る。つかんで頭上のヘイローと腰を行き来",
                    "기울어진 링을 타고 마작패가 돕니다. 잡아서 머리 위와 허리로 옮깁니다." },
            new[] { "7 yakuman hands (Thirteen Orphans 13-wait among them) or a hand of your own",
                    "役満 7 種（国士無双十三面を含む）とマイ手牌から選ぶ",
                    "역만 7종(국사무쌍 13면 포함)과 내 손패 중에 고릅니다." },   // 10-95: 메뉴의 세트 이름·README와 같게
            new[] { "A gesture or the menu gathers the tiles in front of you",
                    "手の動きかメニューで牌を体の前に集める",
                    "손짓이나 메뉴로 패를 몸 앞에 모읍니다." },
            new[] { "Effects in a colour you pick, and your own colour and pattern on the tiles' back",
                    "好きな色のエフェクト、牌の裏の色と文様も自由に",
                    "이펙트 색과 패 뒤쪽 층의 색·문양을 고릅니다." },
        };
    }
}
