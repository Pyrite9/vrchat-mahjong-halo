// Pyrite9 Mahjong Halo — inspector: the scene preview (D51, orbit-ring.md 10-68). The tiles drawn in the Scene view where the build puts them
//   (MahjongHaloPreview — Graphics.DrawMesh on the scene camera, nothing in the scene, nothing saved), at the pose picked here:
//   where it starts (D49) / halo / waist / off — kept in EditorPrefs (Pyrite9MH.PreviewPose), not on the component.
//   It costs nothing while no ring inspector is open: the camera hook lives from OnEnable to OnDisable (.Scene)
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pyrite9.Mahjong
{
    public partial class MahjongHaloEditor
    {
        readonly Dictionary<MahjongHalo, MahjongHaloPreview> previews = new Dictionary<MahjongHalo, MahjongHaloPreview>();

        MahjongHaloPreview Preview(MahjongHalo c)
        {
            if (!previews.TryGetValue(c, out var p)) previews[c] = p = new MahjongHaloPreview(c);
            return p;
        }

        internal static MahjongHaloPreview.Pose PreviewPose
        {
            get => (MahjongHaloPreview.Pose)Mathf.Clamp(EditorPrefs.GetInt(Pref("PreviewPose"), 0), 0, 3);
            set => EditorPrefs.SetInt(Pref("PreviewPose"), (int)value);
        }

        /// <summary>이 링을 지금 어느 자세로 그리나(Off = 안 그림) — 꺼진 링·EditorOnly 밑·Play 중은 Off</summary>
        static MahjongHaloPreview.Pose PreviewShown(MahjongHalo c)
            => Application.isPlaying || !MahjongHaloPreview.Drawable(c) ? MahjongHaloPreview.Pose.Off : MahjongHaloPreview.Resolve(c, PreviewPose);

        // 씬 뷰 카메라에만(게임 뷰·다른 카메라·Play 안 됨). 고른 링이 여럿이면(다중 선택) 링마다
        void DrawPreview(Camera cam)
        {
            if (cam == null || cam.cameraType != CameraType.SceneView || target == null) return;
            foreach (var t in targets)
            {
                if (!(t is MahjongHalo c)) continue;
                var pose = PreviewShown(c);
                if (pose == MahjongHaloPreview.Pose.Off) continue;
                var p = Preview(c);
                if (p.Place(pose, out var l, EditorApplication.timeSinceStartup)) p.Draw(cam, l);
            }
        }

        /// <summary>씬 뷰를 다시 그릴 때(50 ms 검사 — MahjongHaloEditor.CreateInspectorGUI): 고른 링의 바뀜 수·자세 고르기, 몸을 다시 잴 차례면 늘 다르게</summary>
        string PreviewKey()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append((int)PreviewPose);
            foreach (var t in targets)
            {
                if (!(t is MahjongHalo c)) continue;
                sb.Append('|').Append(EditorUtility.GetDirtyCount(c)).Append(c.isActiveAndEnabled ? '+' : '-');
                if (previews.TryGetValue(c, out var p) && p.Pending) sb.Append('~').Append(EditorApplication.timeSinceStartup);
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- the row under the guide (Assay 'preview' place) — .Guide AfterAbout puts it last
        VisualElement PreviewBar()
        {
            var box = Box("mh-preview");
            var seg = Box("mh-seg");
            var names = new[]
            {
                T(lang, "At start", "最初", "처음 위치"), T(lang, "Halo", "ヘイロー", "헤일로"), T(lang, "Waist", "腰", "허리"), T(lang, "Off", "オフ", "끔"),
            };
            var items = new List<(Button b, MahjongHaloPreview.Pose v)>();
            var note = Note("");
            void Refresh()
            {
                if (target == null) return;
                var c = Cfg;
                var pick = PreviewPose;
                foreach (var (b, v) in items)
                {
                    b.EnableInClassList("mh-seg__item--on", v == pick);
                    if (v == MahjongHaloPreview.Pose.Halo) b.SetEnabled(c.halo);
                }
                var shown = MahjongHaloPreview.Resolve(c, pick);
                string where = shown == MahjongHaloPreview.Pose.Halo ? T(lang, "the halo", "ヘイロー", "헤일로")
                    : T(lang, "the waist", "腰", "허리");
                note.text = pick == MahjongHaloPreview.Pose.Off ? T(lang, "Not drawn.", "描きません。", "그리지 않습니다.")
                    : !Avatar(c, out _, out _, out _) ? T(lang, "Shown when the ring is inside a humanoid avatar.", "ヒューマノイドのアバターの中にあるときに表示します。", "링이 휴머노이드 아바타 안에 있어야 보입니다.")
                    : !MahjongHaloPreview.Drawable(c) ? T(lang, "It is off or EditorOnly, so it is not drawn.", "このリングはオフ（または EditorOnly）なので描きません。", "꺼져 있거나 EditorOnly라 그리지 않습니다.")
                    : T(lang, $"Shows the tiles standing still at {where} in the Scene view.",
                          $"シーンビューの{where}の位置に止まった牌を表示します。",
                          $"씬 뷰 {where} 자리에 멈춘 패를 보여 줍니다.");
            }
            foreach (var v in new[] { MahjongHaloPreview.Pose.Start, MahjongHaloPreview.Pose.Halo, MahjongHaloPreview.Pose.Waist, MahjongHaloPreview.Pose.Off })
            {
                var b = new Button(() => { PreviewPose = v; Refresh(); SceneView.RepaintAll(); }) { text = names[(int)v] };
                b.AddToClassList("mh-seg__item");
                if (items.Count == 0) b.AddToClassList("mh-seg__item--first");
                seg.Add(b);
                items.Add((b, v));
            }
            var row = Stack(Row(T(lang, "Scene preview", "シーンプレビュー", "씬 미리보기"),
                "Scene preview — " + T(lang,
                    "draws where the tiles go in the Scene view, without Play.",
                    "Play なしで牌の位置をシーンビューに描きます。",
                    "Play 없이 패 자리를 씬 뷰에 그립니다."),
                seg));
            box.Add(row);
            box.Add(note);
            Refresh();
            live.Add(Refresh);
            return box;
        }
    }
}
