// Pyrite9 Mahjong Halo — inspector: LAST BUILD facts (KitBuildRecord<MhBuildEntry>). The section frame (outside an avatar / no
//   record / warnings / built with / the Build log and README buttons) and CHANGELOG are the Kit's (KitInspector.Record)
using System.Linq;
using Pyrite9.Mahjong.Kit;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        // ---------------------------------------------------------------- 08 last build
        protected override KitBuildEntry Record(string avatar)
        {
            var rec = KitBuildRecord<MhBuildEntry>.Get(avatar);
            // a record built from another scene (same avatar name) is not this one's (10-85, user evaluation)
            return rec != null && !string.IsNullOrEmpty(rec.scene) && Cfg != null && rec.scene != Cfg.gameObject.scene.path ? null : rec;
        }

        protected override void AddBuiltFacts(VisualElement grid, KitBuildEntry entry)
        {
            var rec = (MhBuildEntry)entry;
            grid.Add(Fact(T(lang, "Hips height", "Hips の高さ", "Hips 높이"), rec.hips.ToString("0.00") + " m", null));
            grid.Add(Fact(T(lang, "Radius", "半径", "반지름"), rec.radius.ToString("0.00") + " m"
                + (rec.bodyRadius > 0f ? T(lang, $" (body {rec.bodyRadius:0.00} m)", $"（体 {rec.bodyRadius:0.00} m）", $" (몸 {rec.bodyRadius:0.00} m)") : ""), null));
            grid.Add(Fact(T(lang, "Tile size", "牌の大きさ", "패 크기"), (rec.itemSize * 100f).ToString("0.0") + " cm", null));
            grid.Add(Fact(T(lang, "Ring height", "リングの高さ", "링 높이"), rec.ringHeight.ToString("0.00") + " m", null));
            grid.Add(Fact(T(lang, "Tiles", "牌", "패"), rec.items
                + (rec.sets > 1 ? T(lang, $" · {rec.sets} sets in the menu", $" · メニューにセット {rec.sets} 種", $" · 메뉴에 세트 {rec.sets}종") : "")
                + (rec.rings > 1 ? T(lang, $" · {rec.rings} rings", $" · リング {rec.rings} 個", $" · 링 {rec.rings}개") : ""), null));
            // the menu (0.1.1~): where the check after Modular Avatar found it, else where it was put (an older record: no row)
            if (rec.menus > 0)
            {
                string Where(string p) => p.Length == 0 ? T(lang, "Root", "ルート", "루트") : p;
                string menu = rec.menuChecked
                    ? rec.menuPaths != null && rec.menuPaths.Count > 0 ? string.Join(", ", rec.menuPaths.Select(Where))
                        : T(lang, "not in the menu", "メニューにありません", "메뉴에 없음")
                    : Where(rec.menuPlace ?? "");
                grid.Add(Fact(T(lang, "Menu", "メニュー", "메뉴"), menu, null));
            }
            // back and effects (10-35~; an older record: no rows)
            if (rec.back != null)
                grid.Add(Fact(T(lang, "Back layer", "裏の層", "뒤쪽 층"), rec.back.Length == 0 ? T(lang, "atlas", "アトラス", "아틀라스") : rec.back, null));
            if (rec.effects != null)
                grid.Add(Fact(T(lang, "Effects", "エフェクト", "이펙트"),
                    (rec.effects == "android" ? T(lang, "left out (Android)", "なし（Android）", "빠짐(Android)")
                     : rec.effects.Length == 0 ? T(lang, "off", "オフ", "끔")
                     : T(lang, $"{rec.particleSystems} particle systems (max {rec.maxParticles})", $"パーティクル {rec.particleSystems}（最大 {rec.maxParticles}）",
                         $"파티클 {rec.particleSystems}개(최대 {rec.maxParticles})"))
                    + T(lang, $" · material slots {rec.materialSlots}", $" · マテリアルスロット {rec.materialSlots}", $" · 머티리얼 슬롯 {rec.materialSlots}")
                    + (string.IsNullOrEmpty(rec.effectsMenu) ? "" : FxMenuFact(rec.effectsMenu)), null));
            grid.Add(Fact(T(lang, "Synced", "同期", "동기화"), rec.syncedBits + " bit", null));
            grid.Add(Fact(T(lang, "FX layers", "FX レイヤー", "FX 레이어"), rec.fxLayers.ToString(), null));
        }

        // the effect menu tail of the Effects fact: "level (+2 bits)" from the build (a record before D44 may read "level, colour (+5 bits)"), in the inspector's language
        string FxMenuFact(string m)
        {
            string s = m.Replace("level", T(lang, "level", "強さ", "단계")).Replace("colour", T(lang, "colour", "色", "색")).Replace(" bits)", T(lang, " bits)", " bit）", " bit)"))
                .Replace(" (+", T(lang, " (+", "（+", " (+"));
            return T(lang, " · menu: ", " · メニュー：", " · 메뉴: ") + s;
        }

        // the Kit's English note outside an avatar says "Put this inside…"; Mahjong Halo's has always said "the ring" (Japanese and
        // Korean are the same in both)
        protected override string OutsideAvatarNote() => T(lang, "Put the ring inside an avatar (under the object with the VRC Avatar Descriptor).",
            "アバターの中（VRC Avatar Descriptor のオブジェクトの下）に入れてください。",
            "아바타 안(VRC Avatar Descriptor가 있는 오브젝트 밑)에 넣어야 합니다.");
    }
}
