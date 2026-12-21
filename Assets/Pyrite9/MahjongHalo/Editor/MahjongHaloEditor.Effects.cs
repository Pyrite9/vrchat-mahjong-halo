// Pyrite9 Mahjong Halo — inspector: BACK LAYER (the tiles' rear layer: one colour + a pattern on the flat back, 10-35·10-36) and EFFECTS (sparkle trail, bursts — 10-35;
//   the comet tails — D39, 10-44, one crisp band in the tile's plane 10-46, opacity D40; the tile aura — D35 — was taken out in D40, 10-49, the winning tile's flash — D36, 10-40;
//   one colour with 7 swatches — D44, 10-57: the menu's colours went). Both sit after GATHER, before TILES & SETS
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        static Color DefaultFx => MahjongHalo.DefaultFxColor;
        /// <summary>꼬리 진하기 기본값(D40) — 런타임 필드 fxTailOpacity의 기본과 같게</summary>
        static float TailOpacityDefault => MahjongHalo.DefaultTailOpacity;

        void SetColor(string path, Color c)
        {
            var p = serializedObject.FindProperty(path);
            if (p == null || p.colorValue == c) return;
            p.colorValue = c;
            serializedObject.ApplyModifiedProperties();
        }

        // ---------------------------------------------------------------- back layer (10-36)
        // the tile's rear layer as one part — the flat back and the band behind the ivory on the sides, top and bottom: one colour, and a
        // pattern laid over the flat back only. Old 10-35 values (backStyle Colour / Image) move over once (MahjongHalo.MigrateBack)
        VisualElement BackSection()
        {
            MigrateBackOnce();
            var sec = Section(Num(), T(lang, "BACK LAYER", "裏の層", "뒤쪽 층"), null);
            Caption(sec, T(lang, "The colour and pattern of the tiles' back layer.", "牌の裏の層の色と文様です。", "패 뒤쪽 층의 색과 문양입니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            var g = new VisualElement(); g.AddToClassList("mh-group");
            grid.Add(g);

            // the swatch: the tile's back as built — the colour round the edge (the side band), the pattern stretched over the inside
            var swatch = new VisualElement();
            swatch.style.width = 22f; swatch.style.height = 30f; swatch.style.marginLeft = 8f; swatch.style.flexShrink = 0;
            swatch.style.borderTopLeftRadius = swatch.style.borderTopRightRadius = swatch.style.borderBottomLeftRadius = swatch.style.borderBottomRightRadius = 3f;
            swatch.style.borderTopWidth = swatch.style.borderBottomWidth = swatch.style.borderLeftWidth = swatch.style.borderRightWidth = 1f;
            swatch.style.borderTopColor = swatch.style.borderBottomColor = swatch.style.borderLeftColor = swatch.style.borderRightColor = new Color(1f, 1f, 1f, 0.18f);
            swatch.tooltip = T(lang, "The tile back as it will be built. The colour all round, the pattern on the flat back.",
                "ビルドされる牌の裏面です。まわりは色、平らな裏面は文様です。", "빌드될 패 뒷면입니다. 둘레는 색, 평평한 뒷면은 문양입니다.");
            var swatchInner = new VisualElement();
            swatchInner.style.position = Position.Absolute;
            swatchInner.style.left = swatchInner.style.right = swatchInner.style.top = swatchInner.style.bottom = 2f;
            swatchInner.style.borderTopLeftRadius = swatchInner.style.borderTopRightRadius = swatchInner.style.borderBottomLeftRadius = swatchInner.style.borderBottomRightRadius = 2f;
#pragma warning disable CS0618 // -unity-background-scale-mode: the 2022.3 way to stretch a background
            swatchInner.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
#pragma warning restore CS0618
            swatch.Add(swatchInner);

            var colorField = ColorField("backColor");
            colorField.style.flexGrow = 1;
            var colorRow = Row(T(lang, "Colour", "色", "색"),
                "Back Color — " + T(lang, "The colour of the flat back and of the band showing behind the ivory on the sides, top and bottom. Default #C4A252",
                    "平らな裏面と、側面・上下でアイボリーの後ろに見える帯の色です。初期値 #C4A252",
                    "평평한 뒷면과, 옆면·위아래에서 아이보리 뒤로 보이는 띠의 색입니다. 기본 #C4A252"),
                FieldRow(colorField, Button(T(lang, "Default", "初期値", "기본"), () => SetColor("backColor", MahjongHalo.DefaultBackColor)), swatch));
            g.Add(colorRow);

            var patternField = ObjectField("backPattern", typeof(Texture2D));
            patternField.style.flexGrow = 1;
            var patternRow = Row(T(lang, "Pattern", "文様", "문양"),
                "Back Pattern — " + T(lang, "An image laid over the flat back (about 0.69 : 1). The colour shows through transparent parts. No extra materials",
                    "平らな裏面に重ねる画像です（約 0.69 : 1）。透明な部分から色が見えます。マテリアル追加なし",
                    "평평한 뒷면에 겹치는 이미지입니다(약 0.69 : 1). 투명한 곳으로 색이 보입니다. 머티리얼 추가 없음"),
                patternField);
            // 세부(D49): 문양·샘플 — 색만 기본 화면에
            var fine = Rows();
            var fineGroup = new VisualElement(); fineGroup.AddToClassList("mh-group");
            fine.Add(fineGroup);
            fineGroup.Add(patternRow);

            var none = Button(T(lang, "None", "なし", "없음"), () => SetBackPattern(null, null));
            var engraved = Button(T(lang, "Engraved", "刻み", "새김"), () => SetBackPattern(Cfg.backPatternSample, null));
            var classic = Button(T(lang, "Classic", "クラシック", "클래식"), () => SetBackPattern(Cfg.backSample, MahjongHalo.ClassicBackColor));
            none.style.marginLeft = 0f;
            engraved.tooltip = T(lang, "A sample with the orbit crest, frame and lattice engraved dark over the colour.",
                "軌道の紋章・枠・格子を色の上に暗く刻んだ見本です。",
                "궤도 문장·테두리·격자를 색 위에 어둡게 새긴 샘플입니다.");
            classic.tooltip = T(lang, "A sample navy-and-gold back. It also sets the colour to #141620.",
                "紺と金の裏面の見本です。色も #141620 に変わります。",
                "남색·금색 뒷면 샘플입니다. 색도 #141620으로 바뀝니다.");
            var sampleRow = Child(Row(T(lang, "Samples", "見本", "샘플"),
                "Back Pattern Samples — " + T(lang, "Puts a sample pattern in or takes it out. Your own image goes in the field above.",
                    "見本の文様を入れたり外したりします。自分の画像は上の欄に入れます。", "샘플 문양을 넣거나 뺍니다. 내 이미지는 위 칸에 넣습니다."),
                FieldRow(none, engraved, classic)));
            fineGroup.Add(sampleRow);
            grid.Add(AudioLinkGroup()); // D57
            sec.Add(Details("Details.Back", fine, () => Cfg.backPattern != null ? 1 : 0));

            var patternNote = Label("", "mh-note");
            sec.Add(patternNote);
            var noBack = Warn(T(lang, "This tile data has no back cell — the back layer can't be changed.", "この牌データには裏面のセルがないため、裏の層は変えられません。", "이 패 데이터에는 뒷면 칸이 없어 뒤쪽 층을 바꿀 수 없습니다."));
            sec.Add(noBack);

            live.Add(() =>
            {
                var c = Cfg;
                bool can = c.atlasBackCell >= 0;
                Display(noBack, !can);
                colorRow.SetEnabled(can); patternRow.SetEnabled(can); sampleRow.SetEnabled(can);
                engraved.SetEnabled(c.backPatternSample != null);
                classic.SetEnabled(c.backSample != null);
                c.ResolveBack(out var color, out var pattern);
                swatch.style.backgroundColor = color;
                swatchInner.style.backgroundImage = pattern != null ? new StyleBackground(pattern) : new StyleBackground(StyleKeyword.None);
                Display(patternNote, can);
                if (!can) return;
                if (pattern == null)
                    patternNote.text = T(lang, "No pattern, so the whole back layer is one colour.", "文様がないため、裏の層全体が一色です。", "문양이 없어 뒤쪽 층 전체가 한 색입니다.");
                else
                {
                    float r = pattern.height > 0 ? (float)pattern.width / pattern.height : 0f;
                    bool off = r > 0f && Mathf.Abs(r - 0.694f) > 0.08f;
                    string sample = pattern == c.backPatternSample ? T(lang, " (sample: Engraved)", "（見本：刻み）", " (샘플: 새김)")
                                  : pattern == c.backSample ? T(lang, " (sample: Classic)", "（見本：クラシック）", " (샘플: 클래식)") : "";
                    patternNote.text = $"{pattern.width} × {pattern.height} ({r:0.00} : 1){sample}"
                                       + (off ? T(lang, ". It will be stretched to about 0.69 : 1.", "。約 0.69 : 1 に伸ばされます。", ". 약 0.69 : 1로 늘어납니다.") : "");
                }
            });
            return sec;
        }

        void SetBackPattern(Texture2D pattern, Color? color)
        {
            serializedObject.Update();
            var p = serializedObject.FindProperty("backPattern");
            if (p != null) p.objectReferenceValue = pattern;
            if (color.HasValue)
            {
                var cp = serializedObject.FindProperty("backColor");
                if (cp != null) cp.colorValue = color.Value;
            }
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>old 10-35 back values (Colour / Image) → the back layer, once, with undo (the build reads old values the same way)</summary>
        void MigrateBackOnce()
        {
            foreach (var t in targets)
            {
                var c = t as MahjongHalo;
                if (c == null || c.backStyle == MahjongBackStyle.Layer) continue;
                Undo.RecordObject(c, "Mahjong Halo back layer");
                c.SyncPreset();
                c.MigrateBack();
                EditorUtility.SetDirty(c);
                if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
            serializedObject.Update();
        }

        // ---------------------------------------------------------------- effects
        VisualElement EffectsSection()
        {
            var sec = Section(Num(), T(lang, "EFFECTS", "エフェクト", "이펙트"), T(lang, "no synced bits", "同期 bit なし", "동기화 bit 없음"));
            Caption(sec, T(lang, "Gold dust, sparkles and tails, and their colour.", "金の粉・光・彗星の尾と、その色です。", "금가루, 반짝이, 꼬리와 그 색입니다."));
            var grid = new VisualElement(); grid.AddToClassList("mh-rows");
            sec.Add(grid);
            grid.Add(Row(T(lang, "Gold dust", "金の粉", "금가루"),
                "FX Trail — " + T(lang, "Gold dust trails thinly from the orbiting tiles. Particle system 1",
                    "公転する牌から金の粉が細く流れ出ます。パーティクルシステム 1",
                    "공전하는 패에서 금가루가 가늘게 흘러나옵니다. 파티클 시스템 1"),
                Check("fxTrail", T(lang, "Trail behind the tiles", "牌の後ろに残す", "패 뒤에 남기기"))));
            grid.Add(Row(T(lang, "Bursts", "はじける光", "반짝 터짐"),
                "FX Burst — " + T(lang, "Sparkles burst when you switch yakuman, complete the arc, switch the halo or turn the ring on. A ripple spreads on the win. Particle system 1 (ripple +1) · Parent Constraint 0~1",
                    "役満の切り替え、アーチの完成、ヘイローの切り替え、リングをオンにしたときに光がはじけ、和了で波紋が広がります。パーティクルシステム 1（波紋 +1） · Parent Constraint 0~1",
                    "역만 전환, 아치 완성, 헤일로 전환, 링을 켤 때 반짝이가 터지고 화료 때 파동이 퍼집니다. 파티클 시스템 1(파동 +1) · Parent Constraint 0~1"),
                Check("fxBurst", T(lang, "On the big moments", "大事な瞬間に", "중요한 순간에"))));
            var tailRow = Row(T(lang, "Comet tails", "彗星の尾", "꼬리"),
                "FX Tails — " + T(lang, "As a halo, each tile leaves a tail along its orbit. Hidden in first person. Skinned mesh 1 · 1 bone per tile (Aim Constraint +1 by spin)",
                    "ヘイローのとき、牌ごとに公転に沿って尾が出ます。一人称視点では隠れます。スキンメッシュ 1 · 牌ごとにボーン 1（自転によって Aim Constraint +1）",
                    "헤일로일 때 패마다 궤도를 따라 꼬리가 생깁니다. 1인칭에선 숨습니다. 스킨 메시 1 · 패마다 본 1(자전에 따라 Aim Constraint +1)"),
                Check("fxHaloTail", T(lang, "Behind each tile", "牌ごとに", "패마다")));
            grid.Add(tailRow);
            var tailLength = GaugeRow("fxTailLength", T(lang, "Tail length", "尾の長さ", "꼬리 길이"),
                "FX Tail Length — " + T(lang, "A share of the gap between tiles. 1 reaches the next tile behind. Default 1",
                    "牌と牌の間隔に対する割合です。1 ですぐ後ろの牌まで届きます。初期値 1",
                    "패 사이 간격에 대한 비율입니다. 1이면 바로 뒤 패까지 닿습니다. 기본 1"),
                0.3f, 2f, float.NaN, () => 1f, 0.05f, "0.00", U("×"));
            var tailOpacity = GaugeRow("fxTailOpacity", T(lang, "Tail opacity", "尾の濃さ", "꼬리 진하기"),
                "FX Tail Opacity — " + T(lang, $"1 is the strongest. Default {TailOpacityDefault:0.##}",
                    $"1 がいちばん濃くなります。初期値 {TailOpacityDefault:0.##}",
                    $"1이 가장 진합니다. 기본 {TailOpacityDefault:0.##}"),
                0.1f, 1f, float.NaN, () => TailOpacityDefault, 0.05f, "0.00", U(""));
            // waist tails (D42, 2026-12-16): the same mesh and tail bones, a band on the waist orbit — the two bands swap by a blend shape.
            // The toggle puts them in the build; they show only on the Effects menu's Lavish, at the waist (so they need the level menu)
            var waistTailRow = Row(T(lang, "Waist tails", "腰の尾", "허리 꼬리"),
                "FX Waist Tails — " + T(lang, "Tails also form while orbiting the waist. They show only on Lavish, so In the menu > Level (and 10 Menu) must be on.",
                    "腰を回るときも尾が出ます。「華やか」のときだけ見えるので、「メニューで > 強さ」（と 10 メニュー）が必要です。",
                    "허리를 돌 때도 꼬리가 생깁니다. '화려하게'에서만 보이므로 '메뉴에서 > 단계'(와 10 메뉴)를 켜야 합니다."),   // 10-95: 설정 이름으로 가리킴
                Check("fxWaistTail", T(lang, "On Lavish, at the waist", "「華やか」のとき腰で", "'화려하게'일 때 허리에서")));
            grid.Add(waistTailRow);
            var waistTailLength = GaugeRow("fxWaistTailLength", T(lang, "Waist tail length", "腰の尾の長さ", "허리 꼬리 길이"),
                "FX Waist Tail Length — " + T(lang, $"A share of the gap between tiles at the waist. 1 reaches the next tile behind. Default {MahjongHalo.DefaultWaistTailLength:0.##}",
                    $"腰での牌と牌の間隔に対する割合です。1 ですぐ後ろの牌まで届きます。初期値 {MahjongHalo.DefaultWaistTailLength:0.##}",
                    $"허리에서의 패 간격에 대한 비율입니다. 1이면 바로 뒤 패까지 닿습니다. 기본 {MahjongHalo.DefaultWaistTailLength:0.##}"),
                0.3f, 2f, float.NaN, () => MahjongHalo.DefaultWaistTailLength, 0.05f, "0.00", U("×"));
            var waistTailOpacity = GaugeRow("fxWaistTailOpacity", T(lang, "Waist tail opacity", "腰の尾の濃さ", "허리 꼬리 진하기"),
                "FX Waist Tail Opacity — " + T(lang, $"1 is the strongest. Default {MahjongHalo.DefaultWaistTailOpacity:0.##}",
                    $"1 がいちばん濃くなります。初期値 {MahjongHalo.DefaultWaistTailOpacity:0.##}",
                    $"1이 가장 진합니다. 기본 {MahjongHalo.DefaultWaistTailOpacity:0.##}"),
                0.1f, 1f, float.NaN, () => MahjongHalo.DefaultWaistTailOpacity, 0.05f, "0.00", U(""));

            var look = new VisualElement(); look.AddToClassList("mh-group");
            grid.Add(look);
            var colorField = ColorField("fxColor");
            colorField.style.flexGrow = 1;
            var colorRow = Row(T(lang, "Colour", "色", "색"),
                "FX Color — " + T(lang, "The colour of the sparkles and tails. They add light, so darker colours look fainter. Global · Default #FFD873",
                    "光の粉と尾の色です。光を足す方式なので、暗い色ほど淡く見えます。グローバル · 初期値 #FFD873",
                    "반짝이와 꼬리의 색입니다. 빛을 더하는 방식이라 어두운 색일수록 옅게 보입니다. 글로벌 · 기본 #FFD873"),
                FieldRow(colorField, Button(T(lang, "Default", "初期値", "기본"), () => SetColor("fxColor", DefaultFx))));
            look.Add(colorRow);
            // the swatches (D44, 10-57): the colours that were in the menu, now picked here — a click puts one in fxColor (undo); the picked one is outlined
            var swatches = new VisualElement();
            swatches.style.flexDirection = FlexDirection.Row;
            swatches.style.flexWrap = Wrap.Wrap;
            swatches.style.alignItems = Align.Center;
            var swatch = new Button[MahjongHalo.FxPresetColors.Length];
            for (int i = 0; i < swatch.Length; i++)
            {
                var preset = MahjongHalo.FxPresetColors[i];
                var s = new Button(() => SetColor("fxColor", preset)) { text = "" };
                s.style.width = 22f; s.style.height = 16f; s.style.minWidth = 22f;
                s.style.marginLeft = 0f; s.style.marginRight = 5f; s.style.marginTop = 2f; s.style.marginBottom = 2f;
                s.style.paddingLeft = s.style.paddingRight = s.style.paddingTop = s.style.paddingBottom = 0f;
                s.style.borderTopLeftRadius = s.style.borderTopRightRadius = s.style.borderBottomLeftRadius = s.style.borderBottomRightRadius = 3f;
                s.style.backgroundColor = preset;
                string[] n = MahjongHalo.FxColorNames[i];
                s.tooltip = MahjongHalo.Pick((MahjongMenuLanguage)lang, n[0], n[1], n[2]) + " #" + ColorUtility.ToHtmlStringRGB(preset);
                swatch[i] = s;
                swatches.Add(s);
            }
            var swatchRow = Child(Row(T(lang, "Swatches", "見本", "견본"),
                "FX Color Swatches — " + T(lang, "Click one to put that colour in.",
                    "押すとその色が入ります。",
                    "누르면 그 색이 들어갑니다."),
                swatches));
            look.Add(swatchRow);
            var amountRow = GaugeRow("fxAmount", T(lang, "Particle amount", "粒の量", "입자 양"),
                "FX Amount — " + T(lang, "A multiplier on the amount of sparkles.", "光の粉の量の倍率です。", "반짝이 양의 배율입니다."),
                0.25f, 2f, float.NaN, () => 1f, 0.05f, "0.00", U("×"));
            // 세부(D49): 꼬리 길이·진하기, 허리 꼬리 길이·진하기, 양 — 켜기·색·견본·단계 메뉴는 기본 화면에
            var fine = Rows();
            fine.Add(tailLength); fine.Add(tailOpacity); fine.Add(waistTailLength); fine.Add(waistTailOpacity); fine.Add(amountRow);
            var fineFold = Details("Details.Effects", fine, () => Changed((Cfg.fxTailLength, 1f), (Cfg.fxTailOpacity, TailOpacityDefault),
                (Cfg.fxWaistTailLength, MahjongHalo.DefaultWaistTailLength), (Cfg.fxWaistTailOpacity, MahjongHalo.DefaultWaistTailOpacity), (Cfg.fxAmount, 1f)));

            // in the menu (fx-menu-design 4): level (+2 bits), notes — the colour is not in the menu (D44)
            var menuGroup = new VisualElement(); menuGroup.AddToClassList("mh-group");
            grid.Add(menuGroup);
            menuGroup.Add(Label(T(lang, "In the menu", "メニューで", "메뉴에서"), "mh-note"));
            var levelRow = Child(Row(T(lang, "Level", "強さ", "단계"),
                "FX Menu Level — " + T(lang, "Pick Off, No dust, Normal or Lavish in the menu. Normal is what you set here. Global · 2 synced bits",
                    "メニューでオフ・金粉なし・ふつう・華やかを選びます。「ふつう」はここでの設定です。グローバル · 同期 2 bit",
                    "메뉴에서 끔·금가루 끔·보통·화려하게를 고릅니다. '보통'은 여기 설정입니다. 글로벌 · 동기화 2 bit"),
                Check("fxMenuLevel", T(lang, "Off · No dust · Normal · Lavish (+2 bits)", "オフ・金粉なし・ふつう・華やか（+2 bit）", "끔 · 금가루 끔 · 보통 · 화려하게 (+2 bit)"))));
            menuGroup.Add(levelRow);
            // the short notes go above the fold — open, the fold's longer notes follow them instead of repeating under them
            var shortNote = Label("", "mh-note");
            sec.Add(shortNote);
            var menuOff = Label(T(lang, "The menu is off (10 Menu) — no effects menu.", "メニューがオフ（10 メニュー）のため、エフェクトメニューはありません。", "10 메뉴에서 메뉴를 꺼 두어 이펙트 메뉴도 없습니다."), "mh-note");
            sec.Add(menuOff);
            sec.Add(fineFold);
            sec.Add(SoundGroup()); // D56
            var menuNote = Label("", "mh-note mh-note--gap");
            fine.Add(menuNote);
            var meta = sec.Q<Label>(className: "mh-section__meta");

            var note = Label("", "mh-note");
            fine.Add(note);
            live.Add(() =>
            {
                var c = Cfg;
                tailRow.SetEnabled(c.halo);
                tailLength.SetEnabled(c.halo && c.fxHaloTail);
                tailOpacity.SetEnabled(c.halo && c.fxHaloTail);
                // 허리 꼬리(D42)는 단계 메뉴가 있어야 들어간다(보이는 게 '화려하게'뿐)
                waistTailRow.SetEnabled(c.HasFxMenuLevel);
                waistTailLength.SetEnabled(c.HasWaistTail);
                waistTailOpacity.SetEnabled(c.HasWaistTail);
                bool any = c.AnyEffect;
                look.SetEnabled(any);
                amountRow.SetEnabled(any);

                // the swatch in use: outlined (RGB and alpha the same as fxColor)
                var now = (Color32)c.fxColor;
                for (int i = 0; i < swatch.Length; i++)
                {
                    var p = (Color32)MahjongHalo.FxPresetColors[i];
                    bool on = p.r == now.r && p.g == now.g && p.b == now.b && p.a == now.a;
                    float w = on ? 2f : 1f;
                    var bc = on ? new Color(1f, 1f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.18f);
                    swatch[i].style.borderTopWidth = swatch[i].style.borderBottomWidth = swatch[i].style.borderLeftWidth = swatch[i].style.borderRightWidth = w;
                    swatch[i].style.borderTopColor = swatch[i].style.borderBottomColor = swatch[i].style.borderLeftColor = swatch[i].style.borderRightColor = bc;
                }

                // the menu: same decision as the build (installMenu, an effect at all, the toggle — not the build target)
                bool menuOk = c.installMenu && c.AnyEffect;
                menuGroup.SetEnabled(menuOk);
                int fxBits = c.FxMenuBits;
                if (meta != null)
                    meta.text = fxBits > 0 ? T(lang, $"+{fxBits} synced bits (menu)", $"同期 +{fxBits} bit（メニュー）", $"동기화 +{fxBits} bit(메뉴)")
                        : T(lang, "no synced bits", "同期 bit なし", "동기화 bit 없음");
                var mn = new System.Collections.Generic.List<string>();
                Display(menuOff, !c.installMenu && c.fxMenuLevel);
                if (fxBits > 0)
                {
                    int ring = RingBits(c);
                    mn.Add(T(lang, $"Uses {fxBits} more synced bits (ring total {ring} / 256).",
                        $"同期 bit を {fxBits} 個多く使います（リング合計 {ring} / 256）。",
                        $"동기화 bit를 {fxBits}개 더 씁니다(링 합계 {ring} / 256)."));
                }
                if (c.HasFxMenuLevel)
                {
                    if (c.fxAmount >= MahjongHaloEffects.LavishAmount)
                        mn.Add(T(lang, "Amount is already 2 — Lavish looks the same as Normal.", "量がすでに 2 なので、「華やか」は「ふつう」と同じです。", "양이 이미 2라 '화려하게'가 '보통'과 같습니다."));
                }
                menuNote.text = string.Join("\n", mn);
                Display(menuNote, mn.Count > 0);

                int ps = (c.fxTrail ? 1 : 0) + (c.fxBurst ? 1 : 0) + MahjongHaloEffects.RippleCount(c); // 화료 파동(10-80)
                shortNote.text = !any ? T(lang, "No effects.", "エフェクトはありません。", "이펙트가 없습니다.")
                    : ps > 0 ? T(lang, "Sparkles may be hidden by the viewer's Safety settings.", "見る人の安全設定によっては光の粉が隠れることがあります。", "보는 사람의 안전 설정에 따라 반짝이가 숨을 수 있습니다.")
                    : "";
                Display(shortNote, shortNote.text.Length > 0);
                bool tail = c.fxHaloTail && c.halo || c.HasWaistTail; // 허리 꼬리(D42)도 같은 메시·본
                int slots = ps + (tail ? 1 : 0);
                int tailBones = tail ? MahjongHaloBuilder.SlotCount(c) : 0;
                int tailAims = tail && !MahjongHaloEffects.TailsTurnByClip(c) ? tailBones : 0;   // 10-93: 세로축·한 바퀴 자전이면 움직임 클립이 돌려 Aim이 없다(D50)
                int max = MahjongHaloEffects.MaxParticles(c);
                string text = !any
                    ? T(lang, "No effects.", "エフェクトはありません。", "이펙트가 없습니다.")
                    : T(lang, $"Adds {ps} particle systems (max {max} particles)", $"パーティクルシステム {ps}（最大 {max} 粒）", $"파티클 시스템 {ps}개(입자 최대 {max}개)")
                      + (tail ? T(lang, ", 1 skinned mesh (2 on the ring with the tiles)", "、スキンメッシュ 1（牌と合わせてリングで 2）", ", 스킨 메시 1개(패와 합쳐 링에 2개)") : "")
                      + (tail ? T(lang, $", {tailBones} tail bones", $"、尾のボーン {tailBones}", $", 꼬리 본 {tailBones}개") : "")
                      + (tailAims > 0 ? T(lang, $", {tailAims} constraints", $"・Constraint {tailAims}", $"·Constraint {tailAims}개") : "")
                      + T(lang, $" and {slots} material slots to the Performance Rank.",
                          $"、マテリアルスロット {slots} が Performance Rank に加わります。",
                          $", 머티리얼 슬롯 {slots}개가 Performance Rank에 더해집니다.")
                      + (ps > 0 ? T(lang, "\nWith any particle system the PC rank is Good or below.",
                          "\nパーティクルシステムがあると PC のランクは Good 以下です。",
                          "\n파티클 시스템이 있으면 PC 랭크는 Good 이하입니다.") : "")
                      + (fxBits > 0 ? "" : T(lang, " No synced bits are used.", "同期 bit は使いません。", " 동기화 bit는 쓰지 않습니다."));
                note.text = text;
            });
            return sec;
        }
    }
}
