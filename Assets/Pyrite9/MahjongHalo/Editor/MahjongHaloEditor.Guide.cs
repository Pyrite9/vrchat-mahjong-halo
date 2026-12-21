// Pyrite9 Mahjong Halo — inspector: the guide under the about text (D54, orbit-ring.md 10-75), for someone opening it the first time.
//   Status: one line while all is well (the avatar, its Hips, the last build); otherwise one orange box per problem, each saying what to do.
//   QUICK START (fold Pyrite9MH.ShowStart, open): the three steps in the order they are done — inside the avatar, (optional) picks,
//   Play then upload — and what can be left alone. IN GAME (fold Pyrite9MH.ShowInGame, open): how it is used in VRChat, worked out from the
//   settings the same way the build is — the menu items as MahjongHaloPlugin.AddMenu makes them (MenuItems), the grab / gesture / button
//   rules of MahjongHaloBuilder (AddHaloLayers, AddGatherLayers). A feature turned off drops out of it. Then the scene preview row (.Preview).
//   Text follows the menu language
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        protected override VisualElement AfterAbout()
        {
            var box = Box("mh-guide");
            box.Add(StatusBlock());
            box.Add(StartFold());
            box.Add(InGameFold());
            box.Add(PreviewBar());
            return box;
        }

        // ---------------------------------------------------------------- where the ring is (the build's own checks, MahjongHaloPlugin.Process)
        internal enum Place { Outside, NotHumanoid, LowHips, Ok }

        /// <summary>안에 든 아바타와 그 Hips 높이(m) — 빌드가 거르는 순서 그대로: 아바타 밖 · 휴머노이드 Hips 없음 · Hips가 발밑(MinHipsHeight 이하)</summary>
        internal static Place PlaceOf(MahjongHalo c, out GameObject avatar, out float hipsMetres)
        {
            avatar = null; hipsMetres = 0f;
            var desc = c.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (desc == null) return Place.Outside;
            avatar = desc.gameObject;
            var anim = desc.GetComponent<Animator>();
            var hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) return Place.NotHumanoid;
            float h = MahjongHaloPlugin.MeasureHipsHeight(desc.transform, hips);
            if (h <= MahjongHaloPlugin.MinHipsHeight) return Place.LowHips;
            hipsMetres = h * desc.transform.lossyScale.y;
            return Place.Ok;
        }

        /// <summary>지금 고칠 것(메뉴 언어, 할 일까지) — 없으면 빈 목록과 상태 한 줄</summary>
        internal List<string> Problems(MahjongHalo c, out string okLine)
        {
            var list = new List<string>();
            okLine = "";
            var place = PlaceOf(c, out var avatar, out float hm);
            if (place == Place.Outside)
                list.Add(T(lang, "Outside an avatar — move it under the avatar root.", "アバターの外にあります。ルートの下へ移してください。", "아바타 밖입니다. 루트 밑으로 옮겨야 합니다."));
            else if (place == Place.NotHumanoid)
                list.Add(T(lang, "Not a humanoid avatar. Set its Rig to Humanoid.", "ヒューマノイドではありません。Rig を Humanoid にしてください。", "휴머노이드가 아닙니다. Rig를 Humanoid로 바꿔야 합니다."));
            else if (place == Place.LowHips)
                list.Add(T(lang, "The Hips are at the feet. Check the Hips and root.", "Hips が足元にあります。Hips とルートを確認してください。", "Hips가 발밑에 있습니다. Hips와 루트 확인이 필요합니다."));
            if (!c.gameObject.activeInHierarchy)
                list.Add(T(lang, "The ring is switched off — turn it on to build it.", "リングがオフのため、ビルドに入りません。", "링이 꺼져 있어 빌드에 들어가지 않습니다."));
            if (MahjongHaloPlugin.TileShaderMissing(c).Any())
                list.Add(T(lang, "lilToon is missing, so the tiles turn pink. Import lilToon.", "lilToon がないため、牌がピンクになります。lilToon をインポートしてください。", "lilToon이 없어 패가 분홍색이 됩니다. lilToon 임포트가 필요합니다."));
            else if (MahjongHaloEffects.AndroidTarget != null && MahjongHaloEffects.AndroidTarget())
                list.Add(T(lang, "The build target is Android. Mahjong Halo is PC only; Quest and cross-platform avatars are not supported.", "ビルド対象が Android です。Mahjong Halo は PC 専用で、Quest・クロスプラットフォームには対応していません。", "빌드 대상이 Android입니다. Mahjong Halo는 PC 전용이라 Quest·크로스 플랫폼은 지원하지 않습니다."));
            if (c.sharedMesh == null)
                list.Add(T(lang, "No tile mesh. Import the package again.", "牌のメッシュがありません。パッケージをもう一度インポートしてください。", "패 메시가 없습니다. 패키지를 다시 임포트해야 합니다."));
            if (c.gather && !c.HasGather)
                list.Add(T(lang, "No way to gather — turn on the gesture or the Arrange button (04).", "集める手段がありません。04 で手の動きか理牌ボタンをオンにしてください。", "모을 방법이 없습니다. 04에서 손짓이나 정렬 버튼을 켜야 합니다."));
            if (c.customHand && CanMyHand(c))
            {
                ReadHand(c, out var hand, out int win);
                int n = hand.Count + (win >= 0 ? 1 : 0);
                if (n < MahjongHalo.CustomHandCount)
                    list.Add(T(lang, $"My hand has {n} of 14 tiles. It is built only at 14 (06).", $"マイ手牌が {n} / 14 枚です。14 枚になるとビルドに入ります（06）。", $"내 손패가 {n}/14장입니다. 14장이 돼야 빌드에 들어갑니다(06)."));
            }
            if (c.halo && avatar != null)
            {
                var st = MahjongHaloPlugin.HaloAnchor(c, avatar.transform, out _);
                if (st != MahjongHaloPlugin.AnchorState.Head && st != MahjongHaloPlugin.AnchorState.Bone)
                    list.Add(T(lang, "The halo's anchor bone can't be used, so the head is used. Pick another in 03.", "ヘイローの基準ボーンが使えないため、頭を使います。03 で選び直してください。", "헤일로 기준 본을 못 써서 머리를 씁니다. 03에서 다시 골라야 합니다."));
            }
            if (list.Count == 0 && avatar != null)
            {
                var rec = Record(avatar.name);
                int warns = rec?.warnings?.Count ?? 0;
                string built = rec == null ? T(lang, "not built yet", "未ビルド", "아직 빌드 전")
                    : T(lang, "built ", "ビルド ", "빌드 ") + ShortTime(rec.time) + (warns > 0 ? T(lang, $" · {warns} warnings", $" · 警告 {warns}", $" · 경고 {warns}") : "");
                okLine = T(lang, $"In '{avatar.name}' · Hips {hm:0.00} m · {built}", $"「{avatar.name}」の中 · Hips {hm:0.00} m · {built}", $"'{avatar.name}' 안 · Hips {hm:0.00} m · {built}");
            }
            return list;
        }

        VisualElement StatusBlock()
        {
            var box = Box("mh-status");
            var ok = Box("mh-status__ok");
            var icon = Box("mh-status__icon");
            icon.generateVisualContent += mgc =>
            {
                var p = mgc.painter2D;
                p.strokeColor = Gold; p.lineWidth = 2f; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
                p.BeginPath(); p.MoveTo(new Vector2(2f, 7.5f)); p.LineTo(new Vector2(5.5f, 11f)); p.LineTo(new Vector2(12f, 3.5f)); p.Stroke();
            };
            ok.Add(icon);
            var okText = Label("", "mh-status__text");
            ok.Add(okText);
            box.Add(ok);
            var boxes = new List<(VisualElement w, Label l)>();
            for (int i = 0; i < 5; i++)
            {
                var w = Warn("");
                w.AddToClassList("mh-warn--inline");
                box.Add(w);
                boxes.Add((w, w.Q<Label>(className: "mh-warn__text")));
            }
            live.Add(() =>
            {
                var list = Problems(Cfg, out string okLine);
                Display(ok, list.Count == 0 && okLine.Length > 0);
                okText.text = okLine;
                for (int i = 0; i < boxes.Count; i++)
                {
                    Display(boxes[i].w, i < list.Count);
                    if (i < list.Count) boxes[i].l.text = list[i];
                }
            });
            return box;
        }

        // ---------------------------------------------------------------- QUICK START
        VisualElement StartFold()
        {
            var list = Box("mh-steps");
            var (n1, _) = Step(list, "1", T(lang, "Put the prefab anywhere under the avatar root.", "プレハブをアバターのルートの下のどこかに入れます。", "프리팹을 아바타 루트 밑 어디에든 넣습니다."));
            var (_, t2) = Step(list, "2", "");
            // 10-84(유저 평가): 에뮬레이터가 없으면 Play에서 링은 생기지만 돌지 않는다 — '고장'으로 오해하지 않게
            Step(list, "3", T(lang, "Check it in Play, then upload. Without Gesture Manager or Av3 Emulator, the ring doesn't move in Play.",
                "Play で確認してアップロードします。Gesture Manager か Av3 Emulator がないと、Play でリングが回りません。",
                "Play로 확인하고 업로드합니다. Gesture Manager나 Av3 Emulator가 없으면 Play에서 링이 돌지 않습니다."));
            var notes = Box("mh-steps__notes");
            list.Add(notes);
            notes.Add(Note(T(lang, "Hover a row for its tip; double-click a gauge to reset it.", "マウスを載せると説明が出て、ゲージをダブルクリックすると初期値に戻ります。", "마우스를 올리면 설명이 뜨고, 게이지를 더블클릭하면 기본값이 됩니다.")));
            live.Add(() =>
            {
                var c = Cfg;
                bool inside = PlaceOf(c, out _, out _) == Place.Ok;
                n1.EnableInClassList("mh-step__num--done", inside);
                n1.EnableInClassList("mh-step__num--todo", !inside);
                bool sets = c.UsesFaceSets;
                t2.text = sets && c.halo ? T(lang, "Optional: the first set in 01, the start position in 03.", "任意：01 で最初のセットを、03 で最初の位置を選びます。", "선택: 01에서 처음 세트를, 03에서 처음 위치를 고릅니다.")
                    : sets ? T(lang, "Optional: the first set in 01.", "任意：01 で最初のセットを選びます。", "선택: 01에서 처음 세트를 고릅니다.")
                    : c.halo ? T(lang, "Optional: the start position in 03.", "任意：03 で最初の位置を選びます。", "선택: 03에서 처음 위치를 고릅니다.")
                    : T(lang, "Optional: the menu language in 01.", "任意：01 でメニュー言語を選びます。", "선택: 01에서 메뉴 언어를 고릅니다.");
            });
            return Fold(Pref("ShowStart"), true, T(lang, "QUICK START", "はじめに", "빠른 시작"), list);
        }

        static (Label num, Label text) Step(VisualElement parent, string n, string text)
        {
            var row = Box("mh-step");
            var num = Label(n, "mh-step__num");
            var t = Label(text, "mh-step__text");
            row.Add(num);
            row.Add(t);
            parent.Add(row);
            return (num, t);
        }

        // ---------------------------------------------------------------- IN GAME
        /// <summary>
        /// 빌드가 만드는 메뉴(MahjongHaloPlugin.AddMenu와 같은 판정·순서·이름): 하위 메뉴면 그 안의 항목 이름, 토글 하나면 빈 목록. 세트·이펙트는 그 안에 또 하위 메뉴.
        /// 헤일로는 c.halo로 본다(빌드는 Head 본이 없으면 헤일로를 빼지만 그건 휴머노이드라면 없는 일)
        /// </summary>
        internal static List<string> MenuItems(MahjongHalo c, out bool submenu, out string title)
        {
            title = string.IsNullOrEmpty(c.menuName) ? "Mahjong Halo" : c.menuName;
            var l = c.menuLanguage;
            var sets = MahjongHaloBuilder.BakedSets(c);
            bool fx = c.HasFxMenuLevel;
            bool sound = c.HasSoundMenu && MahjongHaloSounds.Any;
            submenu = !(sets.Count < 2 && !c.HasGatherLock && !c.HasGatherButton && !c.halo && !fx && !sound);
            var items = new List<string>();
            if (!submenu) return items;
            items.Add(MahjongHalo.Pick(l, "On", "オン", "켜기"));
            if (c.halo) items.Add(MahjongHalo.Pick(l, "Waist", "腰", "허리"));
            if (c.HasGatherButton) items.Add(MahjongHalo.Pick(l, "Arrange", "理牌", "정렬"));
            if (c.HasGatherLock) items.Add(MahjongHalo.Pick(l, "Hold", "固定", "고정"));
            if (sets.Count >= 2) items.Add(c.FaceSetMenuLabel);
            if (fx) items.Add(MahjongHalo.Pick(l, "Effects", "エフェクト", "이펙트"));
            if (sound) items.Add(MahjongHalo.Pick(l, "Sound", "サウンド", "소리"));
            return items;
        }

        /// <summary>인게임 조작 줄(메뉴 언어) — 꺼 둔 기능은 빠진다. 근거: AddMenu(메뉴), AddHaloLayers(잡기), AddGatherLayers(손짓·버튼·고정)</summary>
        internal List<string> InGameLines(MahjongHalo c)
        {
            var L = new List<string>();
            var lg = c.menuLanguage;
            string Q(string s) => T(lang, "'" + s + "'", "「" + s + "」", "'" + s + "'");
            var items = MenuItems(c, out bool sub, out string title);
            if (!c.installMenu)
                L.Add(T(lang, "No menu. It can be turned on in 10.", "メニューがありません。10 でオンにできます。", "메뉴가 없습니다. 10에서 켤 수 있습니다."));
            else if (!sub)
                L.Add(T(lang, $"The {Q(title)} menu turns it on and off.", $"{Q(title)}メニューでオン／オフを切り替えます。", $"{Q(title)} 메뉴로 켜고 끕니다."));
            else
            {
                var sets = MahjongHaloBuilder.BakedSets(c).Count >= 2 ? c.FaceSetMenuLabel : null;
                string fxName = c.HasFxMenuLevel ? MahjongHalo.Pick(lg, "Effects", "エフェクト", "이펙트") : null;
                var shown = items.Select(x => x == sets || x == fxName ? x + " ▸" : x);
                L.Add(T(lang, "Menu ", "メニュー", "메뉴 ") + Q(title) + " ▸ " + string.Join(" · ", shown));
            }

            if (c.halo)
            {
                L.Add(T(lang, "Halo → waist: grab the halo, pull it down, let go.", "ヘイロー → 腰：つかんで引き下ろし、離します。", "헤일로 → 허리: 잡고 끌어내린 뒤 놓습니다."));
                L.Add(T(lang, "Waist → halo: grab the waist ring, raise it over your head, let go.", "腰 → ヘイロー：つかんで頭の上へ上げ、離します。", "허리 → 헤일로: 잡고 머리 위로 올린 뒤 놓습니다."));
            }

            if (c.HasGather)
            {
                string arrange = Q(MahjongHalo.Pick(lg, "Arrange", "理牌", "정렬")), hold = Q(MahjongHalo.Pick(lg, "Hold", "固定", "고정"));
                // 빌드의 Hold 길이 — 화료(D58)면 화료패가 내려앉을 때까지는 늘어난다
                float back = MahjongHaloBuilder.HoldLength(c, c.gatherMove + c.gatherStagger * (MahjongHaloBuilder.SlotCount(c) - 1));
                if (c.HasGatherGesture)
                    L.Add(T(lang, "Gather: fist to your chest, then reach out and open it within 1.5 s.", "ギャザー：拳を胸に当ててから伸ばし、1.5 秒以内に開きます。", "모으기: 주먹을 가슴에 댔다가 뻗어 1.5초 안에 폅니다."));
                if (c.HasGatherButton)
                    L.Add(T(lang, $"{arrange} in the menu gathers; press it again to send them back.", $"メニューの{arrange}で集まり、もう一度押すと戻ります。", $"메뉴 {arrange}로 모으고, 다시 누르면 돌아갑니다."));
                if (c.halo)
                    L.Add(T(lang, "Gathering works only at the waist.", "ギャザーは腰のときだけできます。", "모으기는 허리에서만 됩니다."));
                if (c.HasGatherLock)
                {
                    L.Add(T(lang, $"They go back after {back:0.#} s; with {hold} on they stay.", $"{back:0.#} 秒後に戻ります。{hold}をオンにすると集まったままです。", $"{back:0.#}초 뒤 돌아갑니다. {hold}을 켜면 모인 채로 있습니다."));
                }
                else
                    L.Add(T(lang, $"They go back after {back:0.#} s.", $"{back:0.#} 秒後に戻ります。", $"{back:0.#}초 뒤 돌아갑니다."));
            }

            return L;
        }

        /// <summary>헤일로가 내 1인칭에도 보이나 — 기준 본이 쓸 수 있고 Head 밑이 아닐 때만(빌드의 headChop과 같은 판정)</summary>
        static bool HaloSeenFirstPerson(MahjongHalo c)
        {
            if (!Avatar(c, out var av, out _, out _)) return false;
            if (MahjongHaloPlugin.HaloAnchor(c, av, out var bone) != MahjongHaloPlugin.AnchorState.Bone || bone == null) return false;
            var anim = av.GetComponent<Animator>();
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            return head == null || !bone.IsChildOf(head);
        }

        VisualElement InGameFold()
        {
            var list = Box("mh-features mh-ingame");
            string shown = null;
            live.Add(() =>
            {
                var lines = InGameLines(Cfg);
                string sig = string.Join("\n", lines);
                if (sig == shown) return;
                shown = sig;
                list.Clear();
                foreach (var t in lines)
                {
                    var row = Box("mh-feature");
                    row.Add(Box("mh-feature__dot"));
                    row.Add(Label(t, "mh-feature__text"));
                    list.Add(row);
                }
            });
            return Fold(Pref("ShowInGame"), true, T(lang, "IN GAME", "ゲーム内", "인게임 조작"), list);
        }
    }
}
