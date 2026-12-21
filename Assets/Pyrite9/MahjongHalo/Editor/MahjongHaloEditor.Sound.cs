// Pyrite9 Mahjong Halo — inspector: the win (D55, rows in GATHER), the sounds (D56, a group at the end of EFFECTS) and AudioLink (D57, a group in BACK LAYER).
//   Kept in their own file so the older sections stay as they were; the sections call these.
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        /// <summary>동기화 bit — MahjongHaloPlugin과 같은 셈(켜기/끄기 1 + 세트 + 모으기 1 + 헤일로 1 + 이펙트 메뉴 + 소리 메뉴 1). 화료는 D58부터 모으기 Bool로 — bit 없음</summary>
        internal static int RingBits(MahjongHalo c, out int setBits, out int fxBits, out bool sound)
        {
            setBits = c.UsesFaceSets && MahjongHaloBuilder.BakedSets(c).Count > 1 ? MahjongHaloBuilder.SetBits(c) : 0;
            fxBits = c.FxMenuBits;
            sound = c.HasSoundMenu && MahjongHaloSounds.Any;
            return 1 + setBits + (c.HasGather ? 1 : 0) + (c.halo ? 1 : 0) + fxBits + (sound ? 1 : 0);
        }

        internal static int RingBits(MahjongHalo c) => RingBits(c, out _, out _, out _);

        // ---------------------------------------------------------------- win (D55·D58) — in GATHER
        /// <summary>모으기 구역의 '화료로 마무리' 줄 — rows에 넣어 모으기를 끄면 같이 흐려진다</summary>
        VisualElement WinRow() =>
            Child(Row(T(lang, "Win", "和了", "화료"),
                "Win — " + T(lang, "Every gather ends in a win. The winning tile pops up and lands with a ripple. Global · no synced bits",
                    "ギャザーはいつも和了で終わります。和了牌が跳ね上がり、波紋とともに着地します。グローバル · 同期 bit なし",
                    "모으기가 늘 화료로 끝납니다. 화료패가 튀어 올랐다가 파동과 함께 내려앉습니다. 글로벌 · 동기화 bit 없음"),
                Check("win", T(lang, "Gather ends in a win", "ギャザーを和了で締める", "모으기를 화료로 마무리"))));

        // ---------------------------------------------------------------- sounds (D56) — at the end of EFFECTS
        VisualElement SoundGroup()
        {
            var g = new VisualElement(); g.AddToClassList("mh-group");
            g.Add(Row(T(lang, "Sounds", "効果音", "효과음"),
                "Sound — " + T(lang, "A click as each tile lands, and a small bell for the winning tile. Global · 1 audio source",
                    "牌の着地でカチッ、和了牌には小さなベルが鳴ります。グローバル · オーディオソース 1",
                    "패가 내려앉을 때 탁, 화료패에는 작은 벨이 납니다. 글로벌 · 오디오 소스 1"),
                Check("sound", T(lang, "Tile clicks · win bell", "牌の音・和了のベル", "패 소리 · 화료 벨"))));   // 10-93: 반짝 터짐 체크와 같은 글이던 것
            var volume = GaugeRow("soundVolume", T(lang, "Volume", "音量", "볼륨"),
                "Sound Volume — " + T(lang, "1 is full. Default 0.8", "1 が最大です。初期値 0.8", "1이 최대입니다. 기본 0.8"),
                0.05f, 1f, float.NaN, () => 0.8f, 0.05f, "0.00", U(""));
            var range = GaugeRow("soundRange", T(lang, "Heard within", "聞こえる距離", "들리는 거리"),
                "Sound Range — " + T(lang, "The sounds fade out by this distance (full volume up to 2 m). Default 8 m", "この距離で効果音が消えます（2 m まではそのままの大きさ）。初期値 8 m", "이 거리에서 소리가 사라집니다(2 m까지는 제 크기). 기본 8 m"),
                1f, 20f, float.NaN, () => 8f, 0.5f, "0.0", U("m"));
            var menuRow = Child(Row(T(lang, "In the menu", "メニューで", "메뉴에서"),
                "Sound Menu — " + T(lang, "Adds Sound to the menu. Turning it off stops the sounds, and the setting is saved. Global · 1 synced bit",
                    "メニューに「サウンド」を入れます。オフにすると効果音が止まり、設定が保存されます。グローバル · 同期 1 bit",
                    "메뉴에 '소리'를 넣습니다. 끄면 효과음이 멈추고 설정이 저장됩니다. 글로벌 · 동기화 1 bit"),
                Check("soundMenu", T(lang, "Sound toggle (+1 bit)", "サウンドのトグル（+1 bit）", "소리 토글 (+1 bit)"))));
            g.Add(volume);
            g.Add(range);
            g.Add(menuRow);
            var note = Label("", "mh-note");
            g.Add(note);
            live.Add(() =>
            {
                var c = Cfg;
                bool any = MahjongHaloSounds.Any;
                volume.SetEnabled(c.sound && any);
                range.SetEnabled(c.sound && any);
                menuRow.SetEnabled(c.sound && any && c.installMenu);
                note.text = !any ? T(lang, "No files in the Sounds folder, so no sounds are built.", "Sounds フォルダーにファイルがないので、効果音は入りません。", "Sounds 폴더에 파일이 없어 효과음이 들어가지 않습니다.")
                    : !c.sound ? T(lang, "No sounds.", "効果音なし。", "효과음이 없습니다.")
                    : T(lang, "Adds 1 audio source to the Performance Rank (Good up to 4).", "オーディオソース 1 つが Performance Rank に加わります（Good は 4 つまで）。", "오디오 소스 1개가 Performance Rank에 더해집니다(Good은 4개까지).");
            });
            return g;
        }

        // ---------------------------------------------------------------- AudioLink (D57) — in BACK LAYER
        VisualElement AudioLinkGroup()
        {
            var g = new VisualElement(); g.AddToClassList("mh-group");
            g.Add(Row("AudioLink",
                "AudioLink — " + T(lang, "In AudioLink worlds, the back layer glows with the bass. No extra components · no synced bits",
                    "AudioLink のワールドで、裏の層が低音に合わせて光ります。コンポーネント・同期 bit なし",
                    "AudioLink 월드에서 뒤쪽 층이 저음에 맞춰 빛납니다. 컴포넌트·동기화 bit 없음"),
                Check("audioLink", T(lang, "Back layer glows with the bass", "裏の層が低音で光る", "저음에 맞춰 뒤쪽 층 빛내기"))));
            var strength = GaugeRow("audioLinkStrength", T(lang, "Glow strength", "光の強さ", "빛 세기"),
                "AudioLink Strength — " + T(lang, "How bright the glow gets on a strong beat. Default 1", "強い拍で光る明るさです。初期値 1", "강한 박자에서 빛나는 밝기입니다. 기본 1"),
                0.25f, 3f, float.NaN, () => 1f, 0.05f, "0.00", U("×"));
            g.Add(strength);
            live.Add(() => strength.SetEnabled(Cfg.audioLink));
            return g;
        }
    }
}
