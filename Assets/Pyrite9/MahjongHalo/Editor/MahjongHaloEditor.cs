// Pyrite9 Mahjong Halo — MahjongHalo inspector (UI Toolkit, design 'Assay' — _common/inspector-assay.md), on the Kit's KitInspector
//   (Editor/Kit/, stamped from the Kit project — header, version box, about, LAST BUILD frame, CHANGELOG, the shared controls,
//   the 300 ms poll and the USS live there).
//   about + features (fold, one line each) · the guide (D54 — .Guide: status line, QUICK START, IN GAME; then the scene preview row) ·
//   01 basics (menu language, the set at first) · 02 size (gauges in ×h) · 03 halo (on, start at — D49, anchor + Fit, radius, height;
//   details: tile size, place, rotation, switch time, one by one, pull angle, lift distance, grab cue) · 04 gather (gesture, hold, arrange;
//   details) · 05 effects (dust, bursts, tails, colour + 7 swatches — D44, the level menu; details: lengths, amount, cost) · 06 tiles & sets
//   (one summary line, cycle, my hand — D49, the board only while on; fold — the preset's fields read only) · 07 back layer · 08 orbit · 09 tile
//   motion · 10 menu (install, name, set picker, install place — the Kit's MenuInstall, synced bits) — 08-10 'usually as is' ·
//   last build (KitBuildRecord<MhBuildEntry>) · changelog (fold — this version's line, read from the README). Fold state in EditorPrefs
//   (Pyrite9MH.). D49: each section's less used rows sit in a DETAILS fold, closed by default (.Controls Details). Text follows the menu language. Tooltips start with the English name the README uses.
//   Style: Kit/Core/KitInspector.uss, then MahjongHaloInspector.uss next to this script (Mahjong Halo's own rules) — without them
//   everything still works (Unity's default look).
//   Button groups, gauges, checks and the rows that show or hide with a setting refresh in place every 300 ms (rebuilding would
//   drop a gauge drag or a text field's focus); only the menu language and a new build record rebuild.
//   Scene view: the ring at its height and the build's radius, tilted, with the items at their size (02 size, 08 orbit), and the tiles
//   themselves at the start position or a picked one (D51 scene preview — .Preview, MahjongHaloPreview).
//   Files: this one (lifecycle) · .Header (glyph, intro, features) · .Guide (status, quick start, in game — D54) · .Preview (the scene preview row, D51) · .Settings (the setting sections) · .Effects (back, effects) · .Scene · .Record (last
//   build facts) · .Controls (the gauge as Mahjong Halo uses it)
using System.Collections.Generic;
using Pyrite9.Mahjong.Kit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    [CustomEditor(typeof(MahjongHalo))]
    public partial class MahjongHaloEditor : KitInspector
    {
        MahjongHalo Cfg => (MahjongHalo)target;

        protected override int Lang => (int)Cfg.menuLanguage;

        protected override string StyleSheetName => "MahjongHaloInspector.uss";

        protected override IEnumerable<VisualElement> Sections()
        {
            // D54: what a first-time user touches first; 08-10 usually stay as they are
            yield return BasicSection();
            yield return SizeSection();
            yield return HaloSection();
            yield return GatherSection();
            yield return EffectsSection();
            yield return ItemsSection();
            yield return BackSection();
            yield return OrbitSection();
            yield return ItemMotionSection();
            yield return MenuSection();
        }

        public override VisualElement CreateInspectorGUI()
        {
            AutoLanguage();
            var r = base.CreateInspectorGUI();
            // the scene view's ring and its preview tiles (D51) follow a gauge drag at once, not on the 300 ms poll
            string drawn = null;
            r.schedule.Execute(() =>
            {
                if (target == null) return;
                var c = Cfg;
                var k = $"{c.itemSize}|{c.height}|{c.radius}|{c.radiusScale}|{c.tiltAngle}|{c.tiltDirection}|{MahjongHaloBuilder.DefaultCount(c)}|{PreviewKey()}";
                if (k != drawn) { drawn = k; SceneView.RepaintAll(); }
            }).Every(50);
            return r;
        }

        /// 메뉴 언어 자동(D48) — 씬에 놓인 링을 인스펙터에서 처음 열 때 한 번만: menuLanguageChosen이 꺼져 있고 언어가 English(기본값)면
        /// 에디터 언어 → OS 언어 순으로 일본어·한국어를 고른다. 그 뒤 menuLanguageChosen을 켜서 다시는 건드리지 않는다(사용자가 고른 값 존중).
        /// 프리팹 에셋 자체·프리팹 모드는 건너뛴다 — 배포 프리팹은 English·플래그 꺼짐 그대로 두고, 씬에 놓은 인스턴스마다 정한다.
        void AutoLanguage()
        {
            foreach (var t in targets)
            {
                if (!(t is MahjongHalo c) || c.menuLanguageChosen) continue;
                if (EditorUtility.IsPersistent(c)) continue;
                if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(c.gameObject) != null) continue;
                var so = new SerializedObject(c);
                if (c.menuLanguage == MahjongMenuLanguage.English)
                    so.FindProperty("menuLanguage").enumValueIndex = (int)GuessLanguage();
                so.FindProperty("menuLanguageChosen").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            serializedObject.Update();
        }

        /// 에디터 UI 언어(내부 API, 리플렉션 — 못 읽으면 건너뜀)가 일본어·한국어면 그것, 아니면 OS 언어, 둘 다 아니면 English
        internal static MahjongMenuLanguage GuessLanguage()
        {
            MahjongMenuLanguage Of(SystemLanguage l) =>
                l == SystemLanguage.Japanese ? MahjongMenuLanguage.Japanese
                : l == SystemLanguage.Korean ? MahjongMenuLanguage.Korean
                : MahjongMenuLanguage.English;
            try
            {
                var db = typeof(Editor).Assembly.GetType("UnityEditor.LocalizationDatabase");
                var p = db?.GetProperty("currentEditorLanguage",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (p?.GetValue(null) is SystemLanguage ed && Of(ed) != MahjongMenuLanguage.English) return Of(ed);
            }
            catch (System.Exception) { }
            return Of(Application.systemLanguage);
        }
    }
}
