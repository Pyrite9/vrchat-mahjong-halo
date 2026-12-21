// Pyrite9 Mahjong Halo — inspector: the setting sections (basics, size, halo, gather, tiles & sets, orbit, tile motion, menu — D54 order:
//   what a first-time user touches first, then what usually stays as it is). Each opens with one line on what it changes in game
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        // ---------------------------------------------------------------- 01 basics
        VisualElement BasicSection()
        {
            var sec = Section(Num(), T(lang, "BASICS", "基本", "기본"), null);
            Caption(sec, T(lang, "Pick the menu language and the set shown first.", "メニューの言語と、最初に見えるセットを選びます。", "메뉴 언어와 처음 보일 세트를 고릅니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            grid.Add(Row(T(lang, "Menu language", "メニュー言語", "메뉴 언어"),
                "Menu Language — " + T(lang, "Language of the Expression Menu labels (set names included) and this inspector.",
                    "Expression Menu の表示（セットの名前を含む）とこのインスペクターの言語です。",
                    "Expression Menu 글자(세트 이름 포함)와 이 인스펙터의 언어입니다."),
                Seg("menuLanguage", new[] { 0, 1, 2 }, new[] { "EN", "日本語", "한국어" })));

            var setRow = Row(T(lang, "Set at first", "最初のセット", "처음 세트"),
                "Default Face Set — " + T(lang, "The set shown when the avatar is first worn. Without the set picker, only this set goes in.",
                    "最初に着たときに見えるセットです。セットの選択がなければ、このセットだけが入ります。",
                    "처음 입었을 때 보이는 세트입니다. 세트 선택이 없으면 이 세트만 들어갑니다."),
                SetPopup());
            grid.Add(setRow);
            live.Add(() => setRow.style.display = Cfg.UsesFaceSets ? DisplayStyle.Flex : DisplayStyle.None);
            return sec;
        }

        // the default face set: a dropdown of the sets with items, named in the menu language. Choices refresh in place (Poll)
        VisualElement SetPopup()
        {
            List<int> Choices()
            {
                var l = new List<int>();
                var sets = Cfg.faceSets;
                if (sets != null) for (int i = 0; i < sets.Length; i++) if (sets[i] != null && sets[i].Count > 0) l.Add(i);
                if (l.Count == 0) l.Add(0);
                return l;
            }
            string Name(int i)
            {
                var sets = Cfg.faceSets;
                var n = sets != null && i < sets.Length && sets[i] != null ? sets[i].Label((MahjongMenuLanguage)lang) : "";
                return string.IsNullOrEmpty(n) ? $"Set {i}" : n;
            }
            var popup = new PopupField<int>(Choices(), Cfg.DefaultFaceSet < 0 ? 0 : Cfg.DefaultFaceSet, Name, Name);
            popup.AddToClassList("mh-popup");
            // in an inspector Unity sizes the field as an inspector row (wider than ours) — hold it to the row's control column
            var box = new VisualElement { style = { flexDirection = FlexDirection.Row, minWidth = 0, overflow = Overflow.Hidden } };
            popup.style.flexGrow = 1; popup.style.flexShrink = 1; popup.style.minWidth = 0; popup.style.width = Length.Percent(100);
            box.Add(popup);
            popup.RegisterValueChangedCallback(e =>
            {
                var prop = serializedObject.FindProperty(nameof(MahjongHalo.faceSetDefault));
                if (prop.intValue == e.newValue) return;
                prop.intValue = e.newValue;
                serializedObject.ApplyModifiedProperties();
            });
            live.Add(() =>
            {
                var ch = Choices();
                if (!ch.SequenceEqual(popup.choices)) popup.choices = ch;
                int v = Cfg.DefaultFaceSet < 0 ? ch[0] : Cfg.DefaultFaceSet;
                if (popup.value != v) popup.SetValueWithoutNotify(v);
            });
            return box;
        }

        // ---------------------------------------------------------------- 02 menu
        VisualElement MenuSection()
        {
            var sec = Section(Num(), T(lang, "MENU", "メニュー", "메뉴"), null);
            Caption(sec, T(lang, "Choose whether it goes in the Expression Menu, and its name and place.", "Expression Menu に入れるか、メニューの名前と場所を決めます。", "Expression Menu에 넣을지, 메뉴 이름과 위치를 정합니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var menu = new VisualElement(); menu.AddToClassList("mh-group");
            grid.Add(menu);
            menu.Add(Row(T(lang, "Menu", "メニュー", "메뉴"),
                "Install Menu — " + T(lang, "Off: no menu is made. To make your own, put a MahjongHalo_On toggle under this object. Global",
                    "オフにするとメニューを作りません。自分で作るときは、このオブジェクトの下に MahjongHalo_On のトグルを置きます。グローバル",
                    "끄면 메뉴를 만들지 않습니다. 직접 만들 땐 이 오브젝트 밑에 MahjongHalo_On 토글을 둡니다. 글로벌"),
                Check("installMenu", T(lang, "Put 'Mahjong Halo' in the Expression Menu", "Expression Menu に「Mahjong Halo」を入れる", "Expression Menu에 'Mahjong Halo' 넣기"))));
            var nameRow = Child(Row(T(lang, "Menu name", "メニュー名", "메뉴 이름"),
                "Menu Name — " + T(lang, "The toggle's name. With more items, it names the submenu instead.",
                    "トグルの名前です。ほかの項目も入るとサブメニューの名前になります。",
                    "토글 이름입니다. 다른 항목도 들어가면 하위 메뉴 이름이 됩니다."),
                Text("menuName")));
            menu.Add(nameRow);
            var pickRow = Child(Row(T(lang, "Set picker", "セットの選択", "세트 선택"),
                "Face Set Menu — " + T(lang, "Off: only the set at first is built. Global · 3 synced bits (up to 8 sets)",
                    "オフにすると最初のセットだけをビルドします。グローバル · 同期 3 bit（8 種まで）",
                    "끄면 처음 세트만 빌드합니다. 글로벌 · 동기화 3 bit(8종까지)"),
                Check("faceSetMenu", T(lang, "Pick the set from the menu", "メニューでセットを選ぶ", "메뉴로 세트 고르기"))));
            menu.Add(pickRow);
            string setNameTip = "Face Set Menu Name — " + T(lang, "The set picker's submenu name in each menu language. Empty: the English one, or 'Sets' when that is empty too.",
                "言語ごとのセット選択サブメニューの名前です。空なら英語の名前、それも空なら「セット」になります。",
                "언어별 세트 선택 하위 메뉴 이름입니다. 비우면 영어 이름, 그것도 비면 '세트'가 됩니다.");
            var setNames = new List<VisualElement>
            {
                Row(T(lang, "Set menu · EN", "セット名 · EN", "세트 메뉴 · EN"), setNameTip, Text("faceSetMenuName")),
                Row(T(lang, "Set menu · JP", "セット名 · 日本語", "세트 메뉴 · 日本語"), setNameTip, Text("faceSetMenuNameJapanese")),
                Row(T(lang, "Set menu · KO", "セット名 · 한국어", "세트 메뉴 · 한국어"), setNameTip, Text("faceSetMenuNameKorean")),
            };
            // install place (Kit MenuInstall, 0.1.1): one 'Install to' row — the menu asset field (installTo), or the MA Menu Item object
            // (installToObject) while that is set — and the avatar's menu tree; the build warning goes under the rows
            var installRows = MenuInstallRows(menu, sec, nameof(MahjongHalo.installTo), nameof(MahjongHalo.installToObject), null, oneRow: true);
            // 세부(D49): 세트 하위 메뉴 이름 3개 언어
            var namesBox = Rows();
            foreach (var r in setNames) namesBox.Add(r);
            var namesFold = Details("Details.Menu", namesBox, () =>
                (Cfg.faceSetMenuName != "Yakuman" ? 1 : 0) + (Cfg.faceSetMenuNameJapanese != "役満" ? 1 : 0) + (Cfg.faceSetMenuNameKorean != "역만" ? 1 : 0));
            sec.Add(namesFold);

            var bitsNote = Label("", "mh-note");
            sec.Add(bitsNote);
            live.Add(() =>
            {
                var c = Cfg;
                bool sets = c.UsesFaceSets;
                nameRow.SetEnabled(c.installMenu);
                foreach (var r in installRows) r.SetEnabled(c.installMenu);
                pickRow.style.display = sets ? DisplayStyle.Flex : DisplayStyle.None;
                pickRow.SetEnabled(c.installMenu);
                Display(namesFold, sets);
                namesBox.SetEnabled(c.installMenu && c.faceSetMenu);
                // the same count as MahjongHaloPlugin: on / off, set bits (more than one set baked), gather
                int bits = RingBits(c, out int setBits, out int fxBits, out bool soundBit);
                bitsNote.text = T(lang, $"Synced parameters: {bits} bit (on / off 1", $"同期パラメーター：{bits} bit（オン／オフ 1", $"동기화 파라미터: {bits} bit(켜기/끄기 1")
                    + (setBits > 0 ? T(lang, $" + set {setBits}", $" + セット {setBits}", $" + 세트 {setBits}") : "")
                    + (c.HasGather ? T(lang, " + gather 1", " + ギャザー 1", " + 모으기 1") : "")
                    + (c.halo ? T(lang, " + halo / waist 1", " + ヘイロー／腰 1", " + 헤일로/허리 1") : "")
                    + (fxBits > 0 ? T(lang, $" + effects menu {fxBits}", $" + エフェクトメニュー {fxBits}", $" + 이펙트 메뉴 {fxBits}") : "")
                    + (soundBit ? T(lang, " + sound 1", " + サウンド 1", " + 소리 1") : "") + T(lang, ")", "）", ")");
            });
            return sec;
        }

        // ---------------------------------------------------------------- 03 size
        VisualElement SizeSection()
        {
            var sec = Section(Num(), T(lang, "SIZE", "大きさ", "크기"), null);
            Caption(sec, T(lang, "Tile size and the ring's height and radius, in ×h (the Hips height).", "牌の大きさとリングの高さ・半径です（×h は Hips の高さ）。", "패 크기와 링 높이·반지름입니다(×h는 Hips 높이)."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            grid.Add(GaugeRow("itemSize", T(lang, "Tile size", "牌の大きさ", "패 크기"),
                "Item Size — " + T(lang, "Height of each tile (its long side).", "牌一つの高さ（長い辺）です。", "패 한 장의 높이(긴 변)입니다."),
                0.02f, 0.2f, float.NaN, () => 0.075f, 0.001f, "0.000", U("×h")));
            grid.Add(GaugeRow("height", T(lang, "Ring height", "リングの高さ", "링 높이"),
                "Height — " + T(lang, "Height of the ring's centre above the feet. 1 = the Hips height. The ring follows the Hips.",
                    "足元からリングの中心までの高さです。1 が Hips の高さで、リングは Hips についていきます。",
                    "발밑에서 링 중심까지의 높이입니다. 1이 Hips 높이이고, 링은 Hips를 따라갑니다."),
                0.3f, 2f, float.NaN, () => 1f, 0.01f, "0.00", U("×h")));
            grid.Add(GaugeRow("radius", T(lang, "Radius", "半径", "반지름"),
                "Radius — " + T(lang, "Smallest distance of the tiles from the Hips' vertical axis (before the scale).", "Hips の垂直軸から牌までの最小距離です（倍率の前）。", "Hips 수직축에서 패까지의 최소 거리입니다(배율 전)."),
                0.2f, 1.5f, float.NaN, () => 0.55f, 0.01f, "0.00", U("×h")));

            var auto = new VisualElement(); auto.AddToClassList("mh-group");
            grid.Add(auto);
            auto.Add(Row(T(lang, "Clear the body", "体をよける", "몸 피하기"),
                "Auto Radius — " + T(lang, "At build, measures the body mesh and widens the radius so the tiles don't sink into it. Narrow tails and bags aren't measured.",
                    "ビルド時に体のメッシュを測り、牌がめり込まないよう半径を広げます。細いしっぽ・かばんは測りません。",
                    "빌드 때 몸 메시를 재서 패가 박히지 않게 반지름을 넓힙니다. 가는 꼬리·가방은 재지 않습니다."),
                Check("autoRadius", T(lang, "Widen to clear the body mesh", "体のメッシュの外まで広げる", "몸 메시 바깥까지 넓히기"))));
            var margin = Child(GaugeRow("radiusMargin", T(lang, "Margin", "余白", "여유"),
                "Radius Margin — " + T(lang, "Room left between the body and the tiles.", "体と牌のあいだに空ける距離です。", "몸과 패 사이에 남겨 둘 거리입니다."),
                0f, 0.2f, float.NaN, () => 0.04f, 0.005f, "0.000", U("×h")));
            auto.Add(margin);
            grid.Add(GaugeRow("radiusScale", T(lang, "Radius scale", "半径の倍率", "반지름 배율"),
                "Radius Scale — " + T(lang, "Multiplies the final radius (after clearing the body).", "最終的な半径（体をよけた後）に掛けます。", "몸 피하기 뒤의 최종 반지름에 곱합니다."),
                0.5f, 2f, float.NaN, () => 1f, 0.05f, "0.00", U("×")));

            var avatarNote = Label("", "mh-note mh-note--gap");
            sec.Add(avatarNote);
            live.Add(() =>
            {
                var c = Cfg;
                margin.SetEnabled(c.autoRadius);
                bool ok = Avatar(c, out var avatar, out var hips, out float h);
                avatarNote.style.display = ok ? DisplayStyle.Flex : DisplayStyle.None;
                if (!ok) return;
                float s = avatar.lossyScale.y, hm = h * s;
                avatarNote.text = T(lang, $"On this avatar (Hips {hm:0.00} m): tile {c.itemSize * hm * 100f:0.0} cm · ring {c.height * hm:0.00} m above the feet · radius {c.radius * hm * c.radiusScale:0.00} m",
                                      $"このアバター（Hips {hm:0.00} m）：牌 {c.itemSize * hm * 100f:0.0} cm · リング 足元から {c.height * hm:0.00} m · 半径 {c.radius * hm * c.radiusScale:0.00} m",
                                      $"이 아바타(Hips {hm:0.00} m): 패 {c.itemSize * hm * 100f:0.0} cm · 링 발밑에서 {c.height * hm:0.00} m · 반지름 {c.radius * hm * c.radiusScale:0.00} m")
                                 + (c.autoRadius ? T(lang, " or more", " 以上", " 이상") : "");
            });
            return sec;
        }

        // ---------------------------------------------------------------- 04 halo (D30: halo above the head <-> ring at the waist)
        // 한 장씩 옮기기(D47)의 비용(D48) — 툴팁에
        (int constraints, int transforms) CascadeCost => MahjongHaloBuilder.CascadeCost(Cfg);

        /// <summary>치비 안내를 띄우는 Hips 높이(m, 월드) — Kipfel 0.47 · Milfy 0.76 · 보통 사람 체형 0.75~0.95</summary>
        internal const float ChibiHips = 0.55f;

        VisualElement HaloSection()
        {
            var sec = Section(Num(), T(lang, "HALO", "ヘイロー", "헤일로"), null);
            Caption(sec, T(lang, "Grab the ring to switch between a halo over the head and a ring at the waist.", "頭の上のヘイローと腰のリングを、つかんで切り替えます。", "머리 위 헤일로와 허리 링을 잡아서 오갑니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var g = new VisualElement(); g.AddToClassList("mh-group");
            grid.Add(g);
            g.Add(Row(T(lang, "Halo", "ヘイロー", "헤일로"),
                "Halo — " + T(lang, "Starts as a halo over the head; grab it to switch to the waist and back. Off: always at the waist. Global · 1 synced bit · PhysBone 2 · Contact 2",
                    "頭の上のヘイローから始まり、つかんで腰と行き来します。オフにするといつも腰です。グローバル · 同期 1 bit · PhysBone 2 · Contact 2",
                    "머리 위 헤일로로 시작하고, 잡아서 허리와 오갑니다. 끄면 늘 허리입니다. 글로벌 · 동기화 1 bit · PhysBone 2 · Contact 2"),
                Check("halo", T(lang, "Start as a halo, grab to switch", "ヘイローから、つかんで切り替え", "헤일로로 시작해 잡아서 바꾸기"))));
            var radiusRow = Child(GaugeRow("haloRadius", T(lang, "Halo radius", "ヘイローの半径", "헤일로 반지름"),
                "Halo Radius — " + T(lang, "Radius of the halo (× Hips height). Raise it for a big head (chibi: about 0.22).",
                    "ヘイローの半径です（× Hips の高さ）。頭が大きければ上げます（ちびキャラは 0.22 くらい）。",
                    "헤일로 반지름입니다(× Hips 높이). 머리가 크면 올립니다(치비는 0.22쯤)."),
                0.04f, 0.4f, float.NaN, () => 0.15f, 0.01f, "0.00", U("×h")));

            // 기준 본(D41): 비우면 머리. 고르면 그 본을 따라가고, '맞추기'가 그 본에 붙은 메시를 재서 높이·앞뒤·좌우·회전·반지름을 넣는다
            var anchorField = ObjectField("haloAnchor", typeof(Transform), true);
            anchorField.style.flexGrow = 1;
            var fitButton = Button(T(lang, "Fit", "合わせる", "맞추기"), FitHaloToAnchor);
            fitButton.tooltip = T(lang, "Measures the mesh on this bone and fills in the values below. On an arm or leg bone it wraps the limb like a bracelet.",
                "このボーンに付いたメッシュを測って、下の値を埋めます。腕・脚のボーンなら腕輪のように囲みます。",
                "이 본에 붙은 메시를 재서 아래 값을 채웁니다. 팔·다리 본이면 팔찌처럼 감쌉니다.");
            var anchorRow = Child(Row(T(lang, "Anchor bone", "基準ボーン", "기준 본"),
                "Halo Anchor — " + T(lang, "Empty: over the head. The halo follows the bone you pick (a crown, a hat…). Outside Head it shows in first person too.",
                    "空なら頭の上です。選んだボーン（王冠、帽子など）についていきます。Head の下でなければ一人称でも見えます。",
                    "비우면 머리 위입니다. 고른 본(왕관, 모자 등)을 따라갑니다. Head 밑이 아니면 1인칭에서도 보입니다."),
                FieldRow(anchorField, fitButton)));
            var anchorWarn = Warn("");
            var anchorNote = Label("", "mh-note");
            // 치비 안내(10-84, 유저 평가): Hips가 낮은 아바타는 머리가 상대적으로 커서 기본 0.15가 모자·머리보다 좁게 얹힌다 — 툴팁에만 있던 0.22를 바로 보이게
            var chibiNote = Label(T(lang, "Low Hips on this avatar. If the halo is narrower than the head, raise the halo radius to about 0.22.",
                "Hips が低いアバターです。ヘイローが頭より狭ければ、ヘイローの半径を 0.22 くらいに上げます。",
                "Hips가 낮은 아바타입니다. 헤일로가 머리보다 좁으면 헤일로 반지름을 0.22쯤으로 올립니다."), "mh-note");
            // 높이는 한 필드(haloHeight)를 두 행이 나눠 쓴다 — 머리 기준(머리 꼭대기 위, 0~0.3)과 기준 본(본에서 위아래, ±0.15)
            var headHeightRow = Child(GaugeRow("haloHeight", T(lang, "Above the head", "頭の上", "머리 위"),
                "Halo Height — " + T(lang, "Gap from the top of the head (hair included) to the halo (× Hips height).", "頭のてっぺん（髪を含む）からヘイローまでの間隔です（× Hips の高さ）。", "머리 꼭대기(머리카락 포함)에서 헤일로까지의 간격입니다(× Hips 높이)."),
                0f, 0.3f, float.NaN, () => 0.03f, 0.01f, "0.00", U("×h")));
            var boneHeightRow = Child(GaugeRow("haloHeight", T(lang, "Up / down", "上下", "위아래"),
                "Halo Height — " + T(lang, "Height from the anchor bone to the halo's middle (× Hips height). Fit fills it in.", "基準ボーンからヘイローの真ん中までの高さです（× Hips の高さ）。「合わせる」が埋めます。", "기준 본에서 헤일로 한가운데까지의 높이입니다(× Hips 높이). '맞추기'가 채웁니다."),
                -0.15f, 0.15f, 0f, () => 0f, 0.005f, "0.000", U("×h", T(lang, "down", "下", "아래"), T(lang, "up", "上", "위"))));

            // 처음 위치(D49): 다시 입었을 때 헤일로 / 허리 / 마지막 위치
            var startRow = Child(Row(T(lang, "Start at", "最初の位置", "처음 위치"),
                "Halo Start — " + T(lang, "Where the ring is when you put the avatar on again. Global · no synced bits",
                    "アバターを着なおしたときのリングの位置です。グローバル · 同期 bit なし",
                    "다시 입었을 때 링이 있을 자리입니다. 글로벌 · 동기화 bit 없음"),
                Seg("haloStart", new[] { 0, 1, 2 }, new[] { T(lang, "Halo", "ヘイロー", "헤일로"), T(lang, "Waist", "腰", "허리"), T(lang, "Last", "前回", "마지막") })));
            var rows = new List<VisualElement>
            {
                startRow,
                anchorRow,
                anchorWarn,
                anchorNote,
                radiusRow,
                chibiNote,
                headHeightRow,
                boneHeightRow,
            };
            // 세부(D49): 헤일로 패 크기·앞뒤·좌우·회전·전환·끌어내림·들어올림 — 기본 접힘, 칸은 자식 행이 아닌 보통 행(헤일로가 꺼지면 묶음째 흐림)
            var detail = new List<VisualElement>
            {
                GaugeRow("haloItemSize", T(lang, "Halo tiles", "ヘイローの牌", "헤일로 패"),
                    "Halo Item Size — " + T(lang, "Tile size while it is a halo (× the halo radius). Never bigger than at the waist.", "ヘイローのときの牌の大きさです（× ヘイローの半径）。腰のときより大きくはなりません。", "헤일로일 때 패 크기입니다(× 헤일로 반지름). 허리 때보다 커지지 않습니다."),
                    0.1f, 0.6f, float.NaN, () => 0.37f, 0.01f, "0.00", U("×")),
                GaugeRow("haloForward", T(lang, "Forward / back", "前後", "앞뒤"),
                    "Halo Forward — " + T(lang, "Moves the halo forward or back (× Hips height).",
                        "ヘイローを前後に動かします（× Hips の高さ）。",
                        "헤일로를 앞뒤로 옮깁니다(× Hips 높이)."),
                    -0.15f, 0.15f, 0f, () => 0f, 0.005f, "0.000", U("×h", T(lang, "back", "後ろ", "뒤"), T(lang, "front", "前", "앞"))),
                GaugeRow("haloRight", T(lang, "Left / right", "左右", "좌우"),
                    "Halo Right — " + T(lang, "Moves the halo sideways (× Hips height).",
                        "ヘイローを左右に動かします（× Hips の高さ）。",
                        "헤일로를 좌우로 옮깁니다(× Hips 높이)."),
                    -0.15f, 0.15f, 0f, () => 0f, 0.005f, "0.000", U("×h", T(lang, "left", "左", "왼쪽"), T(lang, "right", "右", "오른쪽"))),
                GaugeRow("haloRotation.x", T(lang, "Rotate X · front/back", "回転 X・前後", "회전 X · 앞뒤"),
                    "Halo Rotation X — " + T(lang, "Tilts the halo forward or back. The waist ring's tilt and tilt turn aren't used.",
                        "ヘイローを前後に傾けます。腰のリングの傾き・首振りは使いません。",
                        "헤일로를 앞뒤로 기울입니다. 허리 링의 기울기·기울기 회전은 쓰지 않습니다."),
                    -60f, 60f, 0f, () => 0f, 1f, "0", U("°", T(lang, "back low", "後ろが下", "뒤가 낮게"), T(lang, "front low", "前が下", "앞이 낮게"))),
                GaugeRow("haloRotation.y", T(lang, "Rotate Y · spin", "回転 Y・回す", "회전 Y · 돌림"),
                    "Halo Rotation Y — " + T(lang, "Turns the halo in place to move where the tiles start.", "ヘイローをその場で回して、牌の並び始めを変えます。", "헤일로를 제자리에서 돌려 패가 시작하는 자리를 바꿉니다."),
                    -180f, 180f, 0f, () => 0f, 5f, "0", U("°")),
                GaugeRow("haloRotation.z", T(lang, "Rotate Z · left/right", "回転 Z・左右", "회전 Z · 좌우"),
                    "Halo Rotation Z — " + T(lang, "Tilts the halo left or right.", "ヘイローを左右に傾けます。", "헤일로를 좌우로 기울입니다."),
                    -60f, 60f, 0f, () => 0f, 1f, "0", U("°", T(lang, "right low", "右が下", "오른쪽 낮게"), T(lang, "left low", "左が下", "왼쪽 낮게"))),
                GaugeRow("haloMove", T(lang, "Switch time", "切り替え時間", "전환 시간"),
                    "Halo Move — " + T(lang, "Time to switch between halo and waist. With One by one: from the first tile leaving to the last one landing.",
                        "ヘイローと腰を行き来する時間です。「一枚ずつ」なら、最初の牌が離れてから最後の牌が着くまでです。",
                        "헤일로와 허리를 오가는 시간입니다. '한 장씩'이면 첫 패가 떠나 마지막 패가 닿을 때까지입니다."),
                    0.3f, 4f, float.NaN, () => 1.2f, 0.1f, "0.0", U("s")),
                Row(T(lang, "One by one", "一枚ずつ", "한 장씩"),
                    "Halo Cascade — " + T(lang, $"The tiles fly one by one, changing size on the way. Off: the whole ring moves at once. Constraint +{CascadeCost.constraints} · Transform +{CascadeCost.transforms}",
                        $"牌が一枚ずつ飛び、途中で大きさが変わります。オフにすると輪ごと動きます。Constraint +{CascadeCost.constraints} · Transform +{CascadeCost.transforms}",
                        $"패가 한 장씩 날아가며 크기가 바뀝니다. 끄면 링째 옮겨 갑니다. Constraint +{CascadeCost.constraints} · Transform +{CascadeCost.transforms}"),
                    Check("haloCascade", T(lang, "Move the tiles one by one", "牌を一枚ずつ動かす", "패를 한 장씩 옮기기"))),
                GaugeRow("haloPullAngle", T(lang, "Pull-down angle", "引き下ろし角度", "끌어내림 각도"),
                    "Halo Pull Angle — " + T(lang, "Pull the grabbed halo past this angle from straight up and let go to switch to the waist.", "つかんだヘイローを真上からこの角度より大きく引き下ろして離すと、腰に切り替わります。", "잡은 헤일로를 바로 위에서 이 각도 넘게 끌어내려 놓으면 허리로 바뀝니다."),
                    30f, 180f, float.NaN, () => 100f, 5f, "0", U("°")),
                GaugeRow("haloLiftRadius", T(lang, "Lift distance", "持ち上げ距離", "들어올림 거리"),
                    "Halo Lift Radius — " + T(lang, "Holding the waist ring, let go with your hand within this distance of the halo spot (× Hips height) to send it back up.", "腰のリングをつかんだ手を、ヘイローの位置からこの距離（× Hips の高さ）以内で離すとヘイローに戻ります。", "허리 링을 잡고 헤일로 자리에서 이 거리(× Hips 높이) 안에 놓으면 헤일로로 돌아갑니다."),
                    0.05f, 0.5f, float.NaN, () => 0.25f, 0.01f, "0.00", U("×h")),
                Row(T(lang, "Grab cue", "つかみの合図", "잡기 신호"),
                    "Halo Grab Cue — " + T(lang, "Where letting go would switch, the tiles float up a little and sway. Local · no synced bits",
                        "離せば切り替わる位置で、牌が少し浮いて揺れます。ローカル · 同期 bit なし",
                        "놓으면 바뀌는 자리에서 패가 살짝 떠올라 출렁입니다. 로컬 · 동기화 bit 없음"),
                    Check("haloGrabCue", T(lang, "Tiles float when letting go would switch", "離せば切り替わるとき牌が浮く", "놓으면 바뀔 때 패 띄우기"))),
            };
            foreach (var r in rows) g.Add(r);
            var detailBox = Rows();
            foreach (var r in detail) detailBox.Add(r);
            sec.Add(Details("Details.Halo", detailBox, () =>
            {
                var c = Cfg;
                return Changed((c.haloItemSize, 0.37f), (c.haloForward, 0f), (c.haloRight, 0f), (c.haloRotation.x, 0f), (c.haloRotation.y, 0f), (c.haloRotation.z, 0f),
                    (c.haloMove, 1.2f), (c.haloCascade ? 1f : 0f, 1f), (c.haloPullAngle, 100f), (c.haloLiftRadius, 0.25f), (c.haloGrabCue ? 1f : 0f, 1f));
            }));
            var avatarNote = Label("", "mh-note mh-note--gap");
            sec.Add(avatarNote);
            live.Add(() =>
            {
                var c = Cfg;
                foreach (var r in rows) r.SetEnabled(c.halo);
                detailBox.SetEnabled(c.halo);
                // 기준 본(D41): 고른 본이 쓸 수 있으면 높이 행을 '위아래'로, 아니면 빌드처럼 머리 — 경고는 빌드 WARN과 같은 판정
                // 아바타 밖(프리팹 에셋 등)에선 판정하지 않는다
                Transform anchorBone = null;
                var st = Avatar(c, out var av, out _, out _) ? MahjongHaloPlugin.HaloAnchor(c, av, out anchorBone) : MahjongHaloPlugin.AnchorState.Head;
                bool onBone = st == MahjongHaloPlugin.AnchorState.Bone;
                Display(headHeightRow, !onBone);
                Display(boneHeightRow, onBone);
                fitButton.SetEnabled(c.halo && onBone);
                string warn = st switch
                {
                    MahjongHaloPlugin.AnchorState.Missing => T(lang, "The anchor bone is gone (deleted, or EditorOnly) — the build puts the halo over the head.", "基準ボーンがありません（削除、または EditorOnly）— ビルドは頭の上に置きます。", "기준 본이 없습니다(삭제 또는 EditorOnly). 빌드 때 머리 위에 둡니다."),
                    MahjongHaloPlugin.AnchorState.AvatarRoot => T(lang, "The avatar root isn't a bone to sit on — the build puts the halo over the head.", "アバターのルートは基準になりません — ビルドは頭の上に置きます。", "아바타 루트는 기준 본이 될 수 없어 빌드 때 머리 위에 둡니다."),
                    MahjongHaloPlugin.AnchorState.NotInAvatar => T(lang, "This bone isn't inside this avatar — the build puts the halo over the head.", "このボーンはこのアバターの中にありません — ビルドは頭の上に置きます。", "이 아바타 밖의 본이라 빌드 때 머리 위에 둡니다."),
                    MahjongHaloPlugin.AnchorState.InRing => T(lang, "This is part of the ring itself — the build puts the halo over the head.", "これはリング自身の一部です — ビルドは頭の上に置きます。", "이 링의 일부라 빌드 때 머리 위에 둡니다."),
                    _ => null,
                };
                anchorWarn.Q<Label>(className: "mh-warn__text").text = warn ?? "";
                Display(anchorWarn, c.halo && warn != null);
                var anim = av != null ? av.GetComponent<Animator>() : null;
                var headBone = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                string where = !onBone ? null
                    : headBone != null && anchorBone.IsChildOf(headBone)
                        ? T(lang, "Under Head: hidden in your own first-person view.", "Head の下なので、一人称では隠れます。", "Head 밑이라 1인칭에선 숨습니다.")
                        : T(lang, "Not under Head: you see it in first person too.", "Head の下ではないので、一人称でも見えます。", "Head 밑이 아니라 1인칭에서도 보입니다.");
                anchorNote.text = where == null ? "" : fitText != null && fitFor == anchorBone ? where + " " + fitText : where;
                Display(anchorNote, c.halo && where != null);
                bool lowHips = PlaceOf(c, out _, out float hipsM) == Place.Ok && hipsM < ChibiHips;
                Display(chibiNote, c.halo && !onBone && lowHips && c.haloRadius < 0.2f);

                HaloView hp = default;
                bool ok = c.halo && HaloPreview(c, out hp);
                avatarNote.style.display = ok ? DisplayStyle.Flex : DisplayStyle.None;
                if (!ok) return;
                float rad = hp.radius * 100f, tile = hp.tile * 100f, lift = c.haloLiftRadius * hp.h * hp.scale * 100f;
                avatarNote.text = T(lang, $"On this avatar: halo radius {rad:0.0} cm, tiles {tile:0.0} cm, lift within {lift:0} cm",
                    $"このアバター：ヘイロー半径 {rad:0.0} cm、牌 {tile:0.0} cm、持ち上げ {lift:0} cm 以内",
                    $"이 아바타: 헤일로 반지름 {rad:0.0} cm, 패 {tile:0.0} cm, 들어올림 {lift:0} cm 안");
            });
            return sec;
        }

        // '맞추기'(D41) — MahjongHaloMeasure.FitHaloToAnchor(Undo 하나). 결과 한 줄은 그 본을 고른 동안 기준 본 행 밑에 남는다
        string fitText;
        Transform fitFor;

        void FitHaloToAnchor()
        {
            var c = Cfg;
            serializedObject.ApplyModifiedProperties();
            var fit = MahjongHaloMeasure.FitHaloToAnchor(c);
            serializedObject.Update();
            fitFor = c.haloAnchor;
            float mr = fit.meshRadius * 100f, rr = fit.radius * fit.h * 100f;
            fitText = fit.ok
                ? T(lang, $"Fitted to {fit.vertices} vertices. Axis to mesh {mr:0.0} cm, halo radius {rr:0.0} cm.",
                    $"頂点 {fit.vertices} 個に合わせました。軸からメッシュまで {mr:0.0} cm、ヘイロー半径 {rr:0.0} cm。",
                    $"정점 {fit.vertices}개에 맞췄습니다. 축에서 메시까지 {mr:0.0} cm, 헤일로 반지름 {rr:0.0} cm.")
                : FitError(fit.error);
            Debug.Log("[Pyrite9 Mahjong Halo] " + fit);
        }

        // 맞추기 실패 문구(D48) — MahjongHaloMeasure.FitHaloToAnchor의 error(영어 원인)를 원인별로. 모르는 원인은 그 영어를 그대로 붙인다
        string FitError(string error)
        {
            switch (error)
            {
                case "the ring is not on a humanoid avatar":
                    return T(lang, "Can't fit: this ring isn't on a humanoid avatar.",
                        "合わせられません。このリングがヒューマノイドのアバターの中にありません。",
                        "맞출 수 없습니다. 이 링이 휴머노이드 아바타 안에 있지 않습니다.");
                case "the bone is not one of this avatar's bones":
                    return T(lang, "Can't fit: the anchor bone isn't on this avatar.",
                        "合わせられません。基準ボーンがこのアバターのボーンではありません。",
                        "맞출 수 없습니다. 이 아바타의 본이 아닙니다.");
                case "the Hips height is too small":
                    return T(lang, "Can't fit: the Hips is at or below the feet, so there is no size to measure by. Check the Hips and the root.",
                        "合わせられません。Hips が足元以下にあり、大きさの基準がありません。Hips とルートの確認が必要です。",
                        "맞출 수 없습니다. Hips가 발밑 이하라 크기 기준이 없습니다. Hips와 루트 확인이 필요합니다.");
                case "no mesh is weighted to this bone":
                    return T(lang, "Nothing to fit: no mesh is weighted to this bone (or under it).",
                        "合わせられません：このボーンにウェイトのある（または下にある）メッシュがありません。",
                        "이 본에 가중치가 실린 메시도, 밑의 메시도 없어 맞출 수 없습니다.");
                case "no bone picked":
                    return T(lang, "No anchor bone is set.", "基準ボーンが空です。", "기준 본이 비어 있습니다.");
                default:
                    return T(lang, "Can't fit: ", "合わせられません：", "맞출 수 없습니다: ") + (error ?? "");
            }
        }

        // ---------------------------------------------------------------- 05 orbit (the ring as a whole)
        VisualElement OrbitSection()
        {
            var sec = Section(Num(), T(lang, "ORBIT", "軌道", "궤도"), null);
            Caption(sec, T(lang, "How fast the whole ring turns, and how it leans.", "リング全体が回る速さと傾きです。", "링 전체가 도는 빠르기와 기울기입니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            grid.Add(GaugeRow("orbitPeriod", T(lang, "Orbit", "公転", "공전"),
                "Orbit Period — " + T(lang, "Seconds for one turn around you.", "周りを一周する秒数です。", "내 둘레를 한 바퀴 도는 시간입니다."),
                5f, 120f, float.NaN, () => 30f, 1f, "0", U("s")));
            grid.Add(GaugeRow("tiltAngle", T(lang, "Tilt", "傾き", "기울기"),
                "Tilt Angle — " + T(lang, "Degrees the ring leans.", "リングが傾く角度です。", "링이 기우는 각도입니다."),
                0f, 60f, float.NaN, () => 15f, 1f, "0", U("°")));
            var tiltWarn = Warn(T(lang, "Tilted 30° or more: the low side of the ring passes the legs.",
                "30° 以上傾くと、リングの低い側が脚を通ります。", "30° 이상이면 낮은 쪽이 다리를 지납니다."));
            grid.Add(tiltWarn);

            // 세부(D49): 방향·낮은 쪽·세차
            var fine = Rows();
            fine.Add(Row(T(lang, "Direction", "向き", "방향"),
                "Clockwise — " + T(lang, "Seen from above.", "上から見た向きです。", "위에서 본 기준입니다."),
                Check("clockwise", T(lang, "Clockwise", "時計回り", "시계 방향"))));
            var tiltDir = GaugeRow("tiltDirection", T(lang, "Low side", "低い側", "낮은 쪽"),
                "Tilt Direction — " + T(lang, "Direction of the low side at the start (0 = front, 90 = right). The tilt turn starts from here.",
                    "最初の低い側の向きです（0 = 前、90 = 右）。首振りはここから始まります。",
                    "처음 낮은 쪽의 방향입니다(0 = 앞, 90 = 오른쪽). 기울기 회전은 여기서 시작합니다."),
                -180f, 180f, 0f, () => 0f, 5f, "0", U("°"));
            fine.Add(tiltDir);
            var pre = new VisualElement(); pre.AddToClassList("mh-group");
            fine.Add(pre);
            pre.Add(Row(T(lang, "Tilt turn", "首振り", "기울기 회전"),
                "Precess — " + T(lang, "The tilt direction slowly turns, so the low side moves.", "傾きの向きそのものがゆっくり回り、低い側が移っていきます。", "기운 방향이 천천히 돌아 낮은 쪽이 옮겨 갑니다."),
                Check("precess", T(lang, "Turn the tilt", "傾きを回す", "기울기 돌리기"))));
            var prePeriod = Child(GaugeRow("precessPeriod", T(lang, "Period", "周期", "주기"),
                "Precess Period — " + T(lang, "Seconds for the tilt to turn once.", "傾きが一周する秒数です。", "기운 방향이 한 바퀴 도는 시간입니다."),
                10f, 300f, float.NaN, () => 60f, 5f, "0", U("s")));
            pre.Add(prePeriod);
            sec.Add(Details("Details.Orbit", fine, () =>
            {
                var c = Cfg;
                return Changed((c.clockwise ? 1f : 0f, 0f), (c.tiltDirection, 0f), (c.precess ? 1f : 0f, 1f), (c.precessPeriod, 60f));
            }));
            live.Add(() =>
            {
                var c = Cfg;
                tiltDir.SetEnabled(c.tiltAngle > 0f);
                tiltWarn.style.display = c.tiltAngle >= 30f ? DisplayStyle.Flex : DisplayStyle.None;
                prePeriod.SetEnabled(c.precess);
            });
            return sec;
        }

        // ---------------------------------------------------------------- 05 item motion (each item on the ring)
        VisualElement ItemMotionSection()
        {
            var sec = Section(Num(), T(lang, "TILE MOTION", "牌の動き", "패 움직임"), null);
            Caption(sec, T(lang, "How each tile spins and bobs on the ring.", "牌一枚ずつの自転と上下の揺れです。", "패 한 장 한 장의 자전과 출렁임입니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var spin = new VisualElement(); spin.AddToClassList("mh-group");
            grid.Add(spin);
            spin.Add(Stack(Row(T(lang, "Spin", "自転", "자전"),
                "Spin Axis — " + T(lang, "How each tile spins on its own.",
                    "牌が自分で回るしかたです。",
                    "패가 스스로 도는 방식입니다."),
                Seg("spinAxis", new[] { 0, 1, 2, 3 }, new[]
                {
                    T(lang, "Upright", "縦軸", "세로축"), T(lang, "Face out", "表向き", "앞면 밖"),
                    T(lang, "Tumble", "揺れ", "흔들림"), T(lang, "Flip", "反転", "한 바퀴"),
                }, true))));
            var spinDesc = Label("", "mh-desc");
            spin.Add(spinDesc);
            var spinPeriod = GaugeRow("spinPeriod", T(lang, "Spin period", "自転の周期", "자전 주기"),
                "Spin Period — " + T(lang, "Seconds for one turn of each tile.", "牌一枚が一回転する秒数です。", "패가 한 바퀴 자전하는 시간입니다."),
                2f, 60f, float.NaN, () => 10f, 0.5f, "0.0", U("s"));
            var stagger = Row(T(lang, "Spin stagger", "自転をずらす", "자전 엇갈림"),
                "Spin Stagger — " + T(lang, "Each tile starts its spin at a different angle.", "牌ごとに自転の始まりの角度をずらします。", "패마다 자전을 다른 각도에서 시작합니다."),
                Check("spinStagger", T(lang, "Different start per tile", "牌ごとに違う角度から", "패마다 다른 각도에서")));
            var tumble = GaugeRow("tumbleAngle", T(lang, "Rock", "揺れ幅", "흔들림 폭"),
                "Tumble Angle — " + T(lang, "Degrees each tile rocks back and forth.", "牌が前後に揺れる角度です。", "패가 앞뒤로 흔들리는 각도입니다."),
                0f, 60f, float.NaN, () => 20f, 1f, "0", U("°"));
            var flipAt = GaugeRow("flipAngle", T(lang, "Flip at", "反転の位置", "도는 자리"),
                "Flip Angle — " + T(lang, "Where the tiles turn once (0 = front, 90 = right).", "一回転する位置です（0 = 前、90 = 右）。", "한 바퀴 도는 지점입니다(0 = 앞, 90 = 오른쪽)."),
                -180f, 180f, 0f, () => 0f, 5f, "0", U("°"));
            var flipTime = GaugeRow("flipDuration", T(lang, "Flip time", "反転の時間", "도는 시간"),
                "Flip Duration — " + T(lang, "Seconds one turn takes.", "一回転にかかる秒数です。", "한 바퀴 도는 시간입니다."),
                0.5f, 10f, float.NaN, () => 3f, 0.1f, "0.0", U("s"));
            // 세부(D49): 자전의 주기·엇갈림·흔들림 폭·도는 자리·시간(자전 축에 따라 보였다 숨음), 출렁임 주기·파도 수, 흩어짐 셋
            var fine = Rows();
            foreach (var e in new[] { spinPeriod, stagger, tumble, flipAt, flipTime }) fine.Add(e);
            var flipWarn = Warn("");
            spin.Add(flipWarn);

            grid.Add(GaugeRow("bobAmplitude", T(lang, "Bob", "上下の揺れ", "출렁임"),
                "Bob Amplitude — " + T(lang, "How far the tiles rise and fall as a wave runs round the ring (× Hips height).", "リングを回る波で牌が上下する幅です（× Hips の高さ）。", "링을 도는 파도에 패가 오르내리는 폭입니다(× Hips 높이)."),
                0f, 0.1f, float.NaN, () => 0.03f, 0.001f, "0.000", U("×h")));
            var bobPeriod = GaugeRow("bobPeriod", T(lang, "Bob period", "揺れの周期", "출렁임 주기"),
                "Bob Period — " + T(lang, "Seconds for one rise and fall.", "一回上下する秒数です。", "한 번 오르내리는 시간입니다."),
                1f, 30f, float.NaN, () => 6f, 0.5f, "0.0", U("s"));
            var bobWaves = GaugeRow("bobWaves", T(lang, "Bob waves", "揺れの波の数", "출렁임 파도 수"),
                "Bob Waves — " + T(lang, "Waves around the ring at once.", "リング一周に入る波の数です。", "링 한 바퀴에 들어가는 파도 수입니다."),
                0f, 6f, float.NaN, () => 1f, 1f, "0", U(""));
            fine.Add(bobPeriod); fine.Add(bobWaves);

            var scatter = new VisualElement(); scatter.AddToClassList("mh-group");
            fine.Add(scatter);
            scatter.Add(GaugeRow("heightJitter", T(lang, "Height scatter", "高さのばらつき", "높이 흩어짐"),
                "Height Jitter — " + T(lang, "Each tile sits a little higher or lower (× Hips height).", "牌ごとに高さを少しずつ変えます（× Hips の高さ）。", "패마다 높이를 조금씩 달리합니다(× Hips 높이)."),
                0f, 0.08f, float.NaN, () => 0.025f, 0.001f, "0.000", U("×h")));
            scatter.Add(GaugeRow("bobJitter", T(lang, "Slow drift", "ゆっくりした揺れ", "느린 출렁임"),
                "Bob Jitter — " + T(lang, "Adds a slower bob with its own timing per tile (× Hips height).", "牌ごとに周期の違う、ゆっくりした揺れを足します（× Hips の高さ）。", "패마다 주기가 다른 느린 출렁임을 더합니다(× Hips 높이)."),
                0f, 0.05f, float.NaN, () => 0.015f, 0.001f, "0.000", U("×h")));
            // not a child: the seed serves both rows above
            scatter.Add(GaugeRow("jitterSeed", T(lang, "Scatter pattern", "ばらつきの型", "흩어짐 모양"),
                "Jitter Seed — " + T(lang, "Changes which tile gets which height and drift.", "どの牌にどの高さ・揺れが付くかを変えます。", "어느 패가 어떤 높이와 출렁임을 받을지 바꿉니다."),
                0f, 99f, float.NaN, () => 1f, 1f, "0", U("")));
            sec.Add(Details("Details.Motion", fine, () =>
            {
                var c = Cfg;
                return Changed((c.spinPeriod, 10f), (c.spinStagger ? 1f : 0f, 1f), (c.tumbleAngle, 20f), (c.flipAngle, 0f), (c.flipDuration, 3f),
                    (c.bobPeriod, 6f), (c.bobWaves, 1f), (c.heightJitter, 0.025f), (c.bobJitter, 0.015f), (c.jitterSeed, 1f));
            }));

            var timing = Label("", "mh-note");
            fine.Add(timing);
            live.Add(() =>
            {
                var c = Cfg;
                bool flip = c.spinAxis == MahjongSpinAxis.FaceOutFlip;
                spinDesc.text = c.spinAxis == MahjongSpinAxis.Tumble ? T(lang, "Turns upright and rocks back and forth.", "縦の軸で回りながら前後に揺れます。", "세로축으로 돌며 앞뒤로 흔들립니다.")
                    : flip ? T(lang, "Faces out, then turns once at one point.", "表が外を向き、一点でだけ一回転します。", "앞면이 바깥을 보다가 한 지점에서만 한 바퀴 돕니다.")
                    : c.spinAxis == MahjongSpinAxis.Vertical ? T(lang, "Turns on its vertical axis: front, side, back.", "縦の軸で回り、表・横・裏が順に見えます。", "세로축으로 돌며 앞·옆·뒤가 번갈아 보입니다.")
                    : T(lang, "The face keeps looking out, turning in place.", "表が外を向いたまま、その場で回ります。", "앞면이 늘 바깥을 보며 제자리에서 돕니다.");
                spinPeriod.style.display = flip ? DisplayStyle.None : DisplayStyle.Flex;
                stagger.style.display = flip ? DisplayStyle.None : DisplayStyle.Flex;
                tumble.style.display = c.spinAxis == MahjongSpinAxis.Tumble ? DisplayStyle.Flex : DisplayStyle.None;
                flipAt.style.display = flip ? DisplayStyle.Flex : DisplayStyle.None;
                flipTime.style.display = flip ? DisplayStyle.Flex : DisplayStyle.None;
                bobPeriod.SetEnabled(c.bobAmplitude > 0f);
                bobWaves.SetEnabled(c.bobAmplitude > 0f);

                var t = MahjongHaloBuilder.ComputeTiming(c);
                int shown = Mathf.Max(1, MahjongHaloBuilder.DefaultCount(c));
                bool longFlip = flip && c.flipDuration > 0.9f * t.PassPeriod;
                flipWarn.style.display = longFlip ? DisplayStyle.Flex : DisplayStyle.None;
                if (longFlip)
                    flipWarn.Q<Label>(className: "mh-warn__text").text = T(lang,
                        $"The flip takes longer than the gap between passing items, so the build shortens it to {0.9f * t.PassPeriod:0.##} s.",
                        $"反転が牌どうしの通過間隔より長いので、ビルドで {0.9f * t.PassPeriod:0.##} 秒に縮めます。",
                        $"도는 시간이 패가 지나가는 간격보다 길어 빌드 때 {0.9f * t.PassPeriod:0.##} s로 줄입니다.");
                string P(int cycles) => t.Period(cycles).ToString("0.##") + " s";
                string spinText = flip
                    ? T(lang, $"a flip every {t.PassPeriod / shown:0.##} s", $"反転 {t.PassPeriod / shown:0.##} 秒ごと", $"한 바퀴 {t.PassPeriod / shown:0.##} s마다")
                    : T(lang, "spin ", "自転 ", "자전 ") + P(t.spinCycles);
                timing.text = T(lang, $"Periods fitted to one {t.length:0.##} s loop: orbit {P(t.orbitCycles)}",
                                  $"動き一周 {t.length:0.##} 秒に合わせた周期：公転 {P(t.orbitCycles)}",
                                  $"움직임 한 바퀴 {t.length:0.##} s에 맞춘 주기: 공전 {P(t.orbitCycles)}")
                              + (c.precess ? T(lang, " · tilt turn ", " · 首振り ", " · 기울기 회전 ") + P(t.precessCycles) : "")
                              + " · " + spinText + T(lang, " · bob ", " · 揺れ ", " · 출렁임 ") + P(t.bobCycles);
            });
            return sec;
        }

        // ---------------------------------------------------------------- 06 gather
        // what the arc reads (MahjongHaloBuilder): height, distance, lean back, hold, flight, next after, gap, chest zone, group gap (with sets), last item gap
        VisualElement GatherSection()
        {
            var sec = Section(Num(), T(lang, "GATHER", "ギャザー", "모으기"), null);
            Caption(sec, T(lang, "Gathers the tiles into an arc in front of you, readable from the front.", "牌を体の前のアーチに集め、正面に見せます。", "패를 몸 앞 아치에 모아 정면에서 보여 줍니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var g = new VisualElement(); g.AddToClassList("mh-group");
            grid.Add(g);
            g.Add(Row(T(lang, "Gather", "ギャザー", "모으기"),
                "Gather — " + T(lang, "Gathers the tiles into an arc in front of you and sends them back when the time is up. Global · 1 synced bit",
                    "牌を体の前のアーチに集め、時間が来ると戻します。グローバル · 同期 1 bit",
                    "패를 몸 앞 아치로 모았다가 시간이 지나면 돌려보냅니다. 글로벌 · 동기화 1 bit"),
                Check("gather", T(lang, "Gather the tiles in an arc", "牌をアーチに集める", "패를 아치로 모으기"))));
            // 손짓(D48) — 끄면 정렬 버튼으로만. 둘 다 없으면 모으기가 빌드에 들어가지 않는다(경고)
            var gestureRow = Child(Row(T(lang, "Gesture", "手の動き", "손짓"),
                "Gather Gesture — " + T(lang, "Bring a fist to your chest, reach out, and open it within 1.5 s to gather. Turn it off if your fist gesture does something else. Chest Contact 2",
                    "拳を胸に当ててから伸ばし、1.5 秒以内に開くと集まります。拳のジェスチャーをほかに使うならオフにします。胸 Contact 2",
                    "주먹을 가슴에 댔다가 뻗어 1.5초 안에 펴면 모입니다. 주먹 제스처를 따로 쓰면 끕니다. 가슴 Contact 2"),   // 10-95: 실제 판정(Away → fire)·인게임 조작 줄과 같은 순서
                Check("gatherGesture", T(lang, "Fist to the chest, then reach out", "拳を胸に、そして伸ばす", "주먹을 가슴에 댔다가 뻗기"))));
            var noWayWarn = Warn(T(lang, "No gesture and no Arrange button (menu on), so the build leaves out the gather.",
                "手の動きも理牌ボタン（メニューがオン）もないので、ビルドでギャザーを外します。",
                "손짓도 정렬 버튼(메뉴 켬)도 없어 빌드에서 모으기를 뺍니다."));
            var rows = new List<VisualElement>
            {
                gestureRow,
                Child(Row(T(lang, "Hold toggle", "固定トグル", "고정 토글"),
                    "Gather Lock — " + T(lang, "While on, the tiles stay gathered after the time is up. No synced bits",
                        "オンの間は時間が過ぎても集まったままです。同期 bit なし",
                        "켜 두면 시간이 지나도 모인 채로 있습니다. 동기화 bit 없음"),
                    Check("gatherLock", T(lang, "Hold toggle in the menu", "メニューに固定トグル", "메뉴에 고정 토글")))),
                Child(Row(T(lang, "Arrange button", "理牌ボタン", "정렬 버튼"),
                    "Gather Button — " + T(lang, "Press to gather without the gesture; press again to send them back. No synced bits",
                        "押すと手の動きなしで集まり、もう一度押すと戻ります。同期 bit なし",
                        "누르면 손짓 없이 모이고, 다시 누르면 돌아갑니다. 동기화 bit 없음"),
                    Check("gatherButton", T(lang, "Arrange button in the menu", "メニューに理牌ボタン", "메뉴에 정렬 버튼")))),
                WinRow(), // 화료(D55)
            };
            foreach (var r in rows) g.Add(r);
            g.Add(noWayWarn);

            // fine tuning
            var fine = new VisualElement(); fine.AddToClassList("mh-rows");
            fine.Add(GaugeRow("gatherHold", T(lang, "Hold time", "保持時間", "유지 시간"),
                "Gather Hold — " + T(lang, "Seconds the tiles stay gathered.", "集まったままでいる秒数です。", "모인 채로 있는 시간입니다."),
                2f, 30f, float.NaN, () => 10f, 0.5f, "0.0", U("s")));
            fine.Add(GaugeRow("gatherHeight", T(lang, "Arc height", "アーチの高さ", "아치 높이"),
                "Gather Height — " + T(lang, "Height of the arc's centre (× Hips height, the Hips = 1).", "アーチの中心の高さです（× Hips の高さ、Hips = 1）。", "아치 중심의 높이입니다(× Hips 높이, Hips = 1)."),
                0.6f, 2f, float.NaN, () => 1.2f, 0.01f, "0.00", U("×h")));
            fine.Add(GaugeRow("gatherRadius", T(lang, "Arc distance", "アーチの距離", "아치 거리"),
                "Gather Radius — " + T(lang, "How far in front of you the arc is (× Hips height); never closer than the ring.", "アーチまでの距離（× Hips の高さ）。リングより近くはなりません。", "아치까지의 거리입니다(× Hips 높이). 링보다 가까워지지 않습니다."),
                0.2f, 1.5f, float.NaN, () => 0.6f, 0.01f, "0.00", U("×h")));
            fine.Add(GaugeRow("gatherTilt", T(lang, "Lean back", "後ろに倒す", "뒤로 눕힘"),
                "Gather Tilt — " + T(lang, "Degrees the arc leans back, its top toward you, so the people in front can read it.", "アーチの上側を自分のほうへ倒す角度です。正面の人が読みやすくなります。", "아치 위쪽을 내 쪽으로 눕히는 각도입니다. 앞에 선 사람이 읽기 쉬워집니다."),
                0f, 90f, float.NaN, () => 60f, 1f, "0", U("°")));
            fine.Add(GaugeRow("gatherMove", T(lang, "Flight", "飛ぶ時間", "날아가는 시간"),
                "Gather Move — " + T(lang, "Seconds one tile takes to fly over.", "牌一枚が飛んでいく秒数です。", "패 하나가 날아가는 시간입니다."),
                0.1f, 2f, float.NaN, () => 0.6f, 0.05f, "0.00", U("s")));
            fine.Add(GaugeRow("gatherStagger", T(lang, "Next after", "次まで", "다음까지"),
                "Gather Stagger — " + T(lang, "Seconds before the next tile sets off.", "次の牌が出発するまでの秒数です。", "다음 패가 출발하기까지의 시간입니다."),
                0f, 0.3f, float.NaN, () => 0.06f, 0.01f, "0.00", U("s")));
            fine.Add(GaugeRow("gatherGap", T(lang, "Gap", "すき間", "간격"),
                "Gather Gap — " + T(lang, "Gap between tiles in the arc (× Hips height).", "アーチ内の牌どうしのすき間です（× Hips の高さ）。", "아치 속 패 사이 간격입니다(× Hips 높이)."),
                0f, 0.02f, float.NaN, () => 0.003f, 0.001f, "0.000", U("×h")));
            fine.Add(GaugeRow("gatherChestRadius", T(lang, "Chest zone", "胸の判定", "가슴 판정"),
                "Gather Chest Radius — " + T(lang, "The fist must come this close to the chest to count (× Hips height).", "拳が胸にこれだけ近づくと認識されます（× Hips の高さ）。", "주먹이 가슴에 이만큼 가까이 와야 인식됩니다(× Hips 높이)."),
                0.05f, 0.4f, float.NaN, () => 0.15f, 0.01f, "0.00", U("×h")));
            var groupGap = GaugeRow("gatherGroupGap", T(lang, "Group gap", "まとまりのすき間", "묶음 간격"),
                "Gather Group Gap — " + T(lang, "Extra gap between the set's groups (melds, a pair), × tile width.", "セットのまとまり（面子・対子）どうしに足すすき間です（× 牌の幅）。", "세트 묶음(면자·또이) 사이 추가 간격입니다(× 패 폭)."),
                0f, 1f, float.NaN, () => 0.2f, 0.05f, "0.00", U("×"));
            var cycleGap = GaugeRow("gatherCycleGap", T(lang, "Last tile gap", "最後の牌のすき間", "마지막 패 간격"),
                "Gather Cycle Gap — " + T(lang, "Gap before the winning tile (× tile width).", "和了牌の前のすき間です（× 牌の幅）。", "화료패 앞 간격입니다(× 패 폭)."),
                0f, 2f, float.NaN, () => 0.5f, 0.05f, "0.00", U("×"));
            fine.Add(groupGap);
            fine.Add(cycleGap);
            // 세부(D49): 유지·아치 높이·거리·눕힘 + 전의 '세부 조정'(나는 시간·다음까지·간격·가슴 판정·묶음 간격·마지막 패 간격)을 한 묶음으로 — 접기 상태 키는 전 것 그대로
            sec.Add(Details("ShowGatherFine", fine, () =>
            {
                var c = Cfg;
                return Changed((c.gatherHold, 10f), (c.gatherHeight, 1.2f), (c.gatherRadius, 0.6f), (c.gatherTilt, 60f), (c.gatherMove, 0.6f),
                    (c.gatherStagger, 0.06f), (c.gatherGap, 0.003f), (c.gatherChestRadius, 0.15f), (c.gatherGroupGap, 0.2f), (c.gatherCycleGap, 0.5f));
            }));
            live.Add(() =>
            {
                var c = Cfg;
                foreach (var r in rows) r.SetEnabled(c.gather);
                fine.SetEnabled(c.HasGather);
                Display(noWayWarn, c.gather && !c.HasGather);
                groupGap.style.display = c.UsesFaceSets ? DisplayStyle.Flex : DisplayStyle.None;
            });
            return sec;
        }

        // ---------------------------------------------------------------- 07 tiles & sets (the tile data preset's — plain fields, read only)
        static readonly string[] ItemFields =
        {
            nameof(MahjongHalo.count), nameof(MahjongHalo.sharedMesh), nameof(MahjongHalo.sharedMaterials), nameof(MahjongHalo.atlasFaceRect),
            nameof(MahjongHalo.atlasColumns), nameof(MahjongHalo.atlasRows), nameof(MahjongHalo.slotFaces), nameof(MahjongHalo.faceSets),
            nameof(MahjongHalo.cycleSlots),
        };

        static bool ItemFieldShown(MahjongHalo c, string f)
        {
            bool sets = c.UsesFaceSets;
            switch (f)
            {
                case nameof(MahjongHalo.count): case nameof(MahjongHalo.slotFaces): case nameof(MahjongHalo.cycleSlots): return !sets;
                default: return true;
            }
        }

        // something to cycle: a baked set with a cycle, or (no sets) a cycle slot inside the count with two variants or more
        static bool CanCycle(MahjongHalo c)
        {
            if (c.UsesFaceSets) return MahjongHaloBuilder.BakedSets(c).Any(i => c.faceSets[i] != null && c.faceSets[i].Cycles);
            return c.cycleSlots != null && c.cycleSlots.Any(s => s != null && s.slot >= 0 && s.slot < c.count && s.VariantCount >= 2);
        }

        VisualElement ItemsSection()
        {
            var sec = Section(Num(), T(lang, "TILES & SETS", "牌とセット", "패·세트"), null);
            Caption(sec, T(lang, "Which tiles turn: the yakuman sets and your own hand.", "回る牌（役満のセットとマイ手牌）です。", "도는 패(역만 세트와 내 손패)입니다."));
            // the tile data in one line, readable with the fold closed (D54: was a preface note and three facts)
            var summary = Label("", "mh-note mh-note--gap");
            sec.Add(summary);

            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var cyc = new VisualElement(); cyc.AddToClassList("mh-group");
            grid.Add(cyc);
            cyc.Add(Row(T(lang, "Cycle", "巡回", "순환"),
                "Cycle — " + T(lang, "The last tile steps through its faces (mahjong: the winning tile through its waits). When off, it stays on the first face.", "最後の牌の顔が順に変わります（麻雀：和了牌の待ち）。オフにすると最初の顔のままです。", "마지막 패의 앞면이 차례로 바뀝니다(마작: 화료패의 대기패). 끄면 첫 앞면에 머뭅니다."),
                Check("cycle", T(lang, "Step through the faces", "顔を巡る", "앞면 순환"))));
            var cycInterval = Child(GaugeRow("cycleInterval", T(lang, "Each", "一枚ごと", "한 장마다"),
                "Cycle Interval — " + T(lang, "Time each one shows (s).", "一枚を見せる時間（秒）です。", "앞면 하나를 보여 주는 시간(초)입니다."),
                0.5f, 10f, float.NaN, () => 2f, 0.1f, "0.0", U("s")));
            cyc.Add(cycInterval);
            grid.Add(MyHandGroup());

            var raw = new VisualElement(); raw.AddToClassList("mh-raw");
            var fields = new List<(string name, VisualElement field)>();
            foreach (var f in ItemFields)
            {
                var prop = serializedObject.FindProperty(f);
                if (prop == null) continue;
                var pf = new PropertyField(prop);
                raw.Add(pf);
                fields.Add((f, pf));
            }
            sec.Add(Fold("Pyrite9MH.ShowItems", false, T(lang, "MESH · ATLAS · SETS", "メッシュ・アトラス・セット", "메시·아틀라스·세트"), raw));

            // warnings stay outside the fold so a broken setup shows even folded
            var meshWarn = Warn(""); sec.Add(meshWarn);
            var listWarn = Warn(""); sec.Add(listWarn);
            // 패 셰이더(lilToon)·Android 빌드 대상(D48) — 빌드 로그 WARN과 같은 판정(MahjongHaloPlugin.WarnShader)
            var shaderWarn = Warn(""); sec.Add(shaderWarn);
            void Say(VisualElement w, string text)
            {
                w.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
                if (!string.IsNullOrEmpty(text)) w.Q<Label>(className: "mh-warn__text").text = text;
            }
            live.Add(() =>
            {
                var c = Cfg;
                foreach (var (name, field) in fields) field.style.display = ItemFieldShown(c, name) ? DisplayStyle.Flex : DisplayStyle.None;
                // the preset owns these (copied back on every validate) — editing them would only be undone
                raw.SetEnabled(c.preset == null);
                int shown = MahjongHaloBuilder.DefaultCount(c);
                bool sets = c.UsesFaceSets;
                string data = c.preset != null ? c.preset.name : T(lang, "no data (import the package again)", "データなし（パッケージを再インポート）", "데이터 없음(패키지를 다시 임포트)");
                string what = c.sharedMesh != null ? T(lang, $"{shown} tiles", $"牌 {shown} 枚", $"패 {shown}장") : T(lang, "no mesh", "メッシュなし", "메시 없음");
                string setText = "";
                if (sets)
                {
                    int all = c.faceSets.Count(f => f != null && f.Count > 0), baked = MahjongHaloBuilder.BakedSets(c).Count;
                    setText = baked == all ? T(lang, $" · {all} sets", $" · セット {all}", $" · 세트 {all}개")
                        : T(lang, $" · {baked} of {all} sets built", $" · セット {all} のうち {baked} だけビルド", $" · 세트 {all}개 중 {baked}개만 빌드");
                }
                summary.text = data + " · " + what + setText + T(lang, " (package data, read only).", "（パッケージのデータ、読み取り専用）。", " (패키지 데이터, 읽기 전용).");
                bool canCycle = CanCycle(c);
                cyc.style.display = canCycle ? DisplayStyle.Flex : DisplayStyle.None;
                cycInterval.SetEnabled(c.cycle);

                string mesh = null, list = null;
                if (c.sharedMesh == null)
                    mesh = T(lang, "No mesh, so only empty slots turn after the build.", "メッシュがないので、ビルドしても空のスロットだけが回ります。", "메시가 없어 빌드하면 빈 슬롯만 돕니다.");
                else if (!c.sharedMesh.isReadable)
                    mesh = T(lang, "The mesh's Read/Write is off. Turn it on in the model's import settings.", "メッシュの Read/Write がオフです。モデルのインポート設定でオンにする必要があります。", "메시의 Read/Write가 꺼져 있습니다. 모델 임포트 설정에서 켜야 합니다.");
                if (sets)
                {
                    var big = c.faceSets.FirstOrDefault(f => f != null && f.Count > MahjongHalo.MaxCount);
                    if (big != null)
                        list = T(lang, $"Set '{big.Label((MahjongMenuLanguage)lang)}' has {big.Count} tiles; only the first {MahjongHalo.MaxCount} are used.",
                            $"セット「{big.Label((MahjongMenuLanguage)lang)}」の {big.Count} 個のうち、最初の {MahjongHalo.MaxCount} 個だけを使います。",
                            $"세트 '{big.Label((MahjongMenuLanguage)lang)}'의 패 {big.Count}개 중 앞 {MahjongHalo.MaxCount}개만 씁니다.");
                }
                else if (c.cycleSlots != null)
                {
                    var bad = c.cycleSlots.FirstOrDefault(s => s != null && (s.slot < 0 || s.slot >= c.count));
                    if (bad != null)
                        list = T(lang, $"Cycle slot {bad.slot} is outside the count ({c.count}) and is ignored.",
                            $"巡回スロット {bad.slot} は個数（{c.count}）の外なので無視されます。",
                            $"순환 슬롯 {bad.slot}번이 패 개수({c.count})를 벗어나 무시됩니다.");
                }
                if (list == null)
                {
                    int steps = MahjongHaloBuilder.CycleSteps(c, out bool seamless);
                    if (steps >= 2 && !seamless)
                        list = T(lang, $"The cycle slots have different numbers of variants, so the loop is cut at {steps} steps and the order jumps at the seam.",
                            $"巡回スロットごとに変形の数が違うため、ループを {steps} ステップで切ります。つなぎ目で順番がずれます。",
                            $"순환 슬롯마다 변형 수가 달라 {steps}단계에서 끊으므로 이음매에서 순서가 어긋납니다.");
                }
                Say(meshWarn, mesh);
                Say(listWarn, list);
                string shader = null;
                var missing = MahjongHaloPlugin.TileShaderMissing(c).ToList();
                if (missing.Count > 0)
                    shader = T(lang, $"The tile material ({string.Join(", ", missing)}) can't find its shader — import lilToon (see the README), or the tiles show pink.",
                        $"牌のマテリアル（{string.Join("、", missing)}）のシェーダーが見つかりません — lilToon をインポートしてください（README 参照）。このままでは牌がピンクになります。",
                        $"패 머티리얼({string.Join(", ", missing)})의 셰이더가 없어 분홍색으로 보입니다. lilToon 임포트가 필요합니다.");
                else if (MahjongHaloEffects.AndroidTarget != null && MahjongHaloEffects.AndroidTarget())
                    shader = T(lang, "Quest and cross-platform avatars are not supported: Quest can't use the lilToon tiles.",
                        "Quest・クロスプラットフォームには対応していません。Quest では lilToon の牌が使えません。",
                        "Quest·크로스 플랫폼은 지원하지 않습니다. Quest에서는 lilToon 패를 쓸 수 없습니다.");
                Say(shaderWarn, shader);
            });
            return sec;
        }

        // ---------------------------------------------------------------- my hand (D49)
        /// <summary>패 칸 이름(一萬…中) — 그림 칸의 툴팁·그림이 없을 때 글자</summary>
        static readonly string[] TileNames =
        {
            "一萬", "二萬", "三萬", "四萬", "五萬", "六萬", "七萬", "八萬", "九萬",
            "一筒", "二筒", "三筒", "四筒", "五筒", "六筒", "七筒", "八筒", "九筒",
            "一索", "二索", "三索", "四索", "五索", "六索", "七索", "八索", "九索",
            "東", "南", "西", "北", "白", "發", "中",
        };

        /// <summary>내 손패 칸: 손패 13(빈 칸 −1) + 화료패 1(−1 = 아직 없음). 저장값이 14장이 아니면 앞에서부터 채운다</summary>
        static void ReadHand(MahjongHalo c, out List<int> hand, out int win)
        {
            hand = new List<int>(); win = -1;
            var f = c.customHandFaces ?? new int[0];
            if (f.Length == MahjongHalo.CustomHandCount)
            {
                for (int k = 0; k < MahjongHalo.CustomHandCount - 1; k++) if (f[k] >= 0 && f[k] < MahjongHalo.MahjongTiles) hand.Add(f[k]);
                int w = f[MahjongHalo.CustomHandCount - 1];
                if (w >= 0 && w < MahjongHalo.MahjongTiles) win = w;
            }
            else
                foreach (int x in f) if (x >= 0 && x < MahjongHalo.MahjongTiles && hand.Count < MahjongHalo.CustomHandCount - 1) hand.Add(x);
            hand.Sort();
        }

        /// <summary>손패(理牌 순서로 정렬, 빈 칸은 −1로 13까지) + 화료패를 customHandFaces에 쓴다(Undo)</summary>
        void WriteHand(List<int> hand, int win)
        {
            var arr = new int[MahjongHalo.CustomHandCount];
            var sorted = new List<int>(hand); sorted.Sort();
            for (int k = 0; k < MahjongHalo.CustomHandCount - 1; k++) arr[k] = k < sorted.Count ? sorted[k] : -1;
            arr[MahjongHalo.CustomHandCount - 1] = win;
            serializedObject.Update();
            var p = serializedObject.FindProperty(nameof(MahjongHalo.customHandFaces));
            if (p == null) return;
            p.arraySize = arr.Length;
            for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).intValue = arr[k];
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>내 손패를 고를 수 있나 — 패 데이터(프리셋)가 있고, 세트를 쓰고, 아틀라스에 패 34칸이 있을 때</summary>
        static bool CanMyHand(MahjongHalo c) =>
            c.preset != null && c.preset.faceSets != null && c.preset.faceSets.Length > 0 && c.atlasColumns * c.atlasRows >= MahjongHalo.MahjongTiles;

        /// <summary>
        /// 내 손패(D49): 켜기 + 지금 14장(손패 13 · 간격 · 화료패 — 누르면 뺀다) + 34장 고르기 판(누르면 손패 13까지, 그다음 화료패;
        /// 같은 패는 4장까지). 그림은 패 머티리얼의 텍스처에서 아틀라스 칸을 잘라 보인다(MahjongHaloBuilder와 같은 칸 UV)
        /// </summary>
        VisualElement MyHandGroup()
        {
            var g = new VisualElement(); g.AddToClassList("mh-group");
            g.Add(Row(T(lang, "My hand", "マイ手牌", "내 손패"),
                "My Hand — " + T(lang, "Adds the 14 tiles you pick as one more set in the set menu. No extra synced bits · BlendShape 1",
                    "選んだ 14 枚をセットメニューにもう一つ加えます。同期 bit 追加なし · BlendShape 1",
                    "고른 14장을 세트 메뉴에 하나 더합니다. 동기화 bit 추가 없음 · BlendShape 1"),
                Check("customHand", T(lang, "Add my 14 tiles as a set", "選んだ 14 枚をセットに", "고른 14장을 세트로"))));

            var body = new VisualElement(); body.AddToClassList("mh-rows");
            g.Add(body);
            var offNote = Child(Row("", "My Hand — " + T(lang, "Turn it on to pick the 14 tiles here.", "オンにするとここで 14 枚を選べます。", "켜면 여기서 14장을 고릅니다."),
                Note(T(lang, "Turn it on to pick the 14 tiles here.", "オンにするとここで 14 枚を選べます。", "켜면 여기서 14장을 고릅니다."))));
            g.Add(offNote);

            // the hand: 13 + gap + winning tile
            var handRow = new VisualElement(); handRow.AddToClassList("mh-hand");
            var handTiles = new VisualElement[MahjongHalo.CustomHandCount];
            for (int k = 0; k < handTiles.Length; k++)
            {
                int slot = k;
                if (k == MahjongHalo.CustomHandCount - 1) { var gap = new VisualElement(); gap.AddToClassList("mh-hand__gap"); handRow.Add(gap); }
                var t = Tile(() =>
                {
                    ReadHand(Cfg, out var hand, out int win);
                    if (slot == MahjongHalo.CustomHandCount - 1) win = -1;
                    else if (slot < hand.Count) hand.RemoveAt(slot);
                    else return;
                    WriteHand(hand, win);
                });
                if (k == MahjongHalo.CustomHandCount - 1) t.AddToClassList("mh-tile--win");
                handTiles[k] = t;
                handRow.Add(t);
            }
            var clear = Button(T(lang, "Clear", "クリア", "지우기"), () => WriteHand(new List<int>(), -1));
            clear.style.marginLeft = 6f;
            handRow.Add(clear);
            body.Add(Row(T(lang, "Tiles", "牌", "패"),
                "My Hand Tiles — " + T(lang, "13 in hand (characters, dots, bamboo, honours) and the winning tile on the right. Click a tile to take it out.",
                    "手牌 13 枚（萬子・筒子・索子・字牌の順）と右の和了牌です。クリックすると外します。",
                    "손패 13장(만수·통수·삭수·자패 순)과 오른쪽 화료패입니다. 누르면 뺍니다."),
                handRow));

            // the palette: 34 tiles in 4 rows (萬 · 筒 · 索 · 字)
            var palette = new VisualElement(); palette.AddToClassList("mh-palette");
            var pick = new VisualElement[MahjongHalo.MahjongTiles];
            int[] rowStart = { 0, 9, 18, 27, MahjongHalo.MahjongTiles };
            for (int r = 0; r < 4; r++)
            {
                var line = new VisualElement(); line.AddToClassList("mh-palette__row");
                palette.Add(line);
                for (int cell = rowStart[r]; cell < rowStart[r + 1]; cell++)
                {
                    int face = cell;
                    var t = Tile(() =>
                    {
                        ReadHand(Cfg, out var hand, out int win);
                        int have = hand.Count(x => x == face) + (win == face ? 1 : 0);
                        if (have >= MahjongHalo.CustomHandMaxCopies) return;
                        if (hand.Count < MahjongHalo.CustomHandCount - 1) hand.Add(face);
                        else if (win < 0) win = face;
                        else return;
                        WriteHand(hand, win);
                    });
                    pick[cell] = t;
                    line.Add(t);
                }
            }
            body.Add(Row(T(lang, "Pick", "選ぶ", "고르기"),
                "My Hand Palette — " + T(lang, "Click to add: the 13 hand tiles first, then the winning tile. Up to 4 of the same tile.",
                    "クリックすると手牌 13 枚、次に和了牌の順に加えます。同じ牌は 4 枚までです。",
                    "누르면 손패 13장, 그다음 화료패 순으로 더합니다. 같은 패는 4장까지입니다."),
                palette));

            var note = Label("", "mh-note");
            body.Add(note);
            var warn = Warn("");
            body.Add(warn);

            string shown = null;
            Texture shownTex = null;
            live.Add(() =>
            {
                var c = Cfg;
                bool can = CanMyHand(c);
                Display(g, can);
                if (!can) return;
                Display(body, c.customHand);
                Display(offNote, !c.customHand);
                ReadHand(c, out var hand, out int win);
                var tex = TileTexture(c);
                string sig = string.Join(",", hand) + "|" + win;
                if (sig != shown || tex != shownTex)
                {
                    shown = sig; shownTex = tex;
                    for (int k = 0; k < handTiles.Length; k++)
                    {
                        int face = k == MahjongHalo.CustomHandCount - 1 ? win : k < hand.Count ? hand[k] : -1;
                        Paint(handTiles[k], c, tex, face);
                    }
                    for (int cell = 0; cell < pick.Length; cell++) Paint(pick[cell], c, tex, cell);
                }
                bool full = hand.Count >= MahjongHalo.CustomHandCount - 1 && win >= 0;
                for (int cell = 0; cell < pick.Length; cell++)
                {
                    int have = hand.Count(x => x == cell) + (win == cell ? 1 : 0);
                    pick[cell].SetEnabled(!full && have < MahjongHalo.CustomHandMaxCopies);
                }
                clear.SetEnabled(hand.Count > 0 || win >= 0);

                int n = hand.Count + (win >= 0 ? 1 : 0);
                var lines = new List<string>();
                lines.Add(T(lang, $"{n} / 14", $"{n} / 14 枚", $"{n} / 14장"));
                int idx = c.CustomHandIndex;
                if (c.customHand && n == MahjongHalo.CustomHandCount && idx >= 0)
                {
                    if (!c.installMenu || !c.faceSetMenu)
                        lines.Add(c.DefaultFaceSet == idx
                            ? T(lang, "No set picker, so only my hand is built.", "セットの選択がないので、マイ手牌だけが入ります。", "세트 선택이 없어 내 손패만 들어갑니다.")
                            : T(lang, "No set picker, so my hand is built only if it is the first set (01).", "セットの選択がないので、マイ手牌は最初のセット（01）のときだけ入ります。", "세트 선택이 없어 내 손패가 처음 세트(01)일 때만 들어갑니다."));
                    else
                        lines.Add(T(lang, $"Goes into the set menu as the last set ({idx + 1}).", $"セットメニューの最後（{idx + 1} 番目）に入ります。", $"세트 메뉴의 마지막({idx + 1}번째)에 들어갑니다."));
                }
                note.text = string.Join("  ·  ", lines);
                string w = c.customHand && n < MahjongHalo.CustomHandCount
                    ? T(lang, $"My hand is built only with all 14 tiles ({n} now).",
                        $"マイ手牌は 14 枚そろうとビルドに入ります（いま {n} 枚）。",
                        $"내 손패는 14장을 채워야 빌드에 들어갑니다(지금 {n}장).")
                    : null;
                Display(warn, w != null);
                if (w != null) warn.Q<Label>(className: "mh-warn__text").text = w;
            });
            return g;
        }

        /// <summary>패 그림 칸 하나(누를 수 있는 아틀라스 칸) — 그림은 Paint가 넣는다</summary>
        static VisualElement Tile(System.Action click)
        {
            var t = new VisualElement(); t.AddToClassList("mh-tile");
            var img = new Image { scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            img.style.flexGrow = 1;
            t.Add(img);
            var text = new Label { pickingMode = PickingMode.Ignore };
            text.style.position = Position.Absolute;
            text.style.left = text.style.right = text.style.top = text.style.bottom = 0f;
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            text.style.fontSize = 9f;
            text.style.paddingLeft = text.style.paddingRight = text.style.paddingTop = text.style.paddingBottom = 0f;
            text.style.marginLeft = text.style.marginRight = text.style.marginTop = text.style.marginBottom = 0f;
            t.Add(text);
            var clickable = new Clickable(click);
            t.AddManipulator(clickable);
            t.userData = clickable; // 개발 하네스가 클릭을 흉내 낼 때 쓴다(UI Toolkit은 조작자 목록을 내주지 않는다)
            return t;
        }

        /// <summary>칸에 아틀라스 칸 face를 그린다(−1 = 빈 칸). 텍스처가 없으면 글자로</summary>
        static void Paint(VisualElement tile, MahjongHalo c, Texture tex, int face)
        {
            var img = tile.Q<Image>();
            var text = tile.Q<Label>();
            bool empty = face < 0;
            tile.EnableInClassList("mh-tile--empty", empty);
            tile.tooltip = empty ? "" : face < TileNames.Length ? TileNames[face] : face.ToString();
            if (empty || tex == null)
            {
                img.image = null;
                text.text = empty ? "" : face < TileNames.Length ? TileNames[face] : face.ToString();
                return;
            }
            text.text = "";
            int cols = Mathf.Max(1, c.atlasColumns), rows = Mathf.Max(1, c.atlasRows);
            var r = c.atlasFaceRect;
            float cw = r.width / cols, ch = r.height / rows;
            img.image = tex;
            img.uv = new Rect(r.xMin + face % cols * cw, r.yMax - ch - face / cols * ch, cw, ch);
        }

        /// <summary>패 머티리얼(첫째)의 메인 텍스처 — 앞면 아틀라스</summary>
        static Texture TileTexture(MahjongHalo c)
        {
            var m = c.sharedMaterials != null && c.sharedMaterials.Length > 0 ? c.sharedMaterials[0] : null;
            if (m == null) return null;
            if (m.HasProperty("_MainTex")) return m.GetTexture("_MainTex");
            return m.mainTexture;
        }
    }
}
