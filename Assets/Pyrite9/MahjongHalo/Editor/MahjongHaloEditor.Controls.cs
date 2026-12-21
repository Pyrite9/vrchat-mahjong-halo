// Pyrite9 Mahjong Halo — inspector: the shared Assay pieces moved to the Kit (Editor/Kit/Core/KitInspector.Controls.cs — Fold, Check,
//   Seg, Warn, Label, Section, Divider, Row, Child, Stack, Text, Fact, GaugeRow). What stays here is how Mahjong Halo's gauges take
//   a typed number, and the DETAILS fold (D49) that keeps the less used rows of a section out of the way.
using Pyrite9.Mahjong.Kit;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        // Mahjong Halo's rule: a typed number may go past the gauge's ends (the gauge only covers the usual range); the component's
        // OnValidate keeps it sane. Only the gauge's own drag is clamped
        protected override bool ClampTypedDefault => false;

        /// <summary>
        /// 세부 묶음(D49, 10-66): 구역에서 자주 안 쓰는 칸을 기본 접힘 'DETAILS / 詳細 / 세부'로 — Kit의 Fold 그대로(상태는 EditorPrefs Pyrite9MH.&lt;key&gt;).
        /// 접혀 있어도 값은 빌드에 그대로 쓰인다. 기본값이 아닌 칸이 들어 있으면 제목 옆에 금색 점 수(n)를 붙여 접힌 채로도 알 수 있게
        /// </summary>
        VisualElement Details(string key, VisualElement content, System.Func<int> changed = null)
        {
            var fold = Fold(Pref(key), false, T(lang, "DETAILS", "詳細", "세부"), content);
            fold.AddToClassList("mh-fine");
            if (changed != null)
            {
                var head = fold.Q(className: "mh-fold__head");
                var badge = Label("", "mh-fine__changed");
                head?.Add(badge);
                live.Add(() =>
                {
                    int n = changed();
                    badge.text = n > 0 ? T(lang, $"{n} changed", $"{n} 件変更", $"{n}개 바뀜") : "";
                    Display(badge, n > 0);
                });
            }
            return fold;
        }

        /// <summary>구역 제목 밑 한 줄(D54): 그 구역이 인게임에서 무엇을 바꾸나</summary>
        static void Caption(VisualElement sec, string text) => sec.Add(Label(text, "mh-caption"));

        /// <summary>게이지 값 옆 단위(D54): ×h = Hips 높이의 배수, × = 배율, s, °, "" = 단위 없음(칸 맞춤). lo / hi = 게이지 양 끝 뜻(두 줄 행)</summary>
        static KitGauge U(string unit, string lo = null, string hi = null) => new KitGauge { Unit = unit, Lo = lo, Hi = hi };


        /// <summary>기본값과 다른 float 필드 수(세부 묶음 제목의 '바뀜' 표시)</summary>
        static int Changed(params (float now, float def)[] fields)
        {
            int n = 0;
            foreach (var (now, def) in fields) if (UnityEngine.Mathf.Abs(now - def) > 1e-5f) n++;
            return n;
        }
    }
}
