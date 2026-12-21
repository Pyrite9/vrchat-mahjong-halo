// Pyrite9 Mahjong Halo — inspector: the avatar this ring is on, and the ring drawn in the scene view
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
        // the avatar this ring is on: humanoid Animator with Hips. h in the avatar root's units (as the build measures it)
        static bool Avatar(MahjongHalo c, out Transform avatar, out Transform hips, out float h)
        {
            avatar = null; hips = null; h = 0f;
            var desc = c.GetComponentInParent<VRCAvatarDescriptor>(true);
            var anim = desc != null ? desc.GetComponent<Animator>() : null;
            if (anim == null || !anim.isHuman) return false;
            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return false;
            avatar = desc.transform;
            h = MahjongHaloPlugin.MeasureHipsHeight(avatar, hips);
            return h > 0.01f;
        }

        // ---------------------------------------------------------------- scene view: the ring (03 size, 04 orbit)
        // the build's frame on the rest pose: centre on the Hips' vertical at height x h, the build's radius (ratio x radius scale,
        // widened to clear the body when auto radius is on — measured by the preview, D51), tilted (TiltRotation, at the clip's start —
        // precession turns it later), the items at their size facing out. Hooked on duringSceneGui, not OnSceneGUI: Unity skips
        // OnSceneGUI while the Gizmos button is off. The tiles themselves (D51 scene preview) are drawn on the scene camera's onPreCull
        void OnEnable()
        {
            SceneView.duringSceneGui += DrawRing;
            Camera.onPreCull += DrawPreview;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawRing;
            Camera.onPreCull -= DrawPreview;
            foreach (var p in previews.Values) p.Dispose();
            previews.Clear();
        }

        void DrawRing(SceneView view)
        {
            if (target == null || Application.isPlaying) return;
            var c = Cfg;
            if (!c.isActiveAndEnabled || !Avatar(c, out var avatar, out var hips, out float h)) return;
            float s = avatar.lossyScale.y;
            var centre = hips.position + avatar.up * ((c.height - 1f) * h * s);
            float r = c.radius * h * c.radiusScale * s, size = c.itemSize * h * s;
            // the preview's waist radius = the build's (auto radius included); the rings it draws as tiles get the circle only
            var shown = PreviewShown(c);
            if (Preview(c).Place(MahjongHaloPreview.Pose.Waist, out var lw, EditorApplication.timeSinceStartup)) r = lw.radius;
            var rot = avatar.rotation * MahjongHaloBuilder.TiltRotation(c);
            var prevZ = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            // 헤일로를 쓰면 허리 링은 옅게(내려왔을 때 모습) — 헤일로가 처음 자세
            DrawItems(c, centre, rot, r, size, c.halo ? 0.4f : 1f, false, shown != MahjongHaloPreview.Pose.Waist);
            if (c.halo && HaloPreview(c, out var v)) DrawHalo(c, v, shown != MahjongHaloPreview.Pose.Halo);
            Handles.zTest = prevZ;
        }

        // 링 둘레(옅게)와 물체 자리(사각형, 바깥을 봄) — items false: 패 실물을 미리보기가 그리는 링(둘레만)
        void DrawItems(MahjongHalo c, Vector3 centre, Quaternion rot, float r, float size, float alpha, bool fill = false, bool items = true)
        {
            Handles.color = new Color(Gold.r, Gold.g, Gold.b, 0.35f * alpha);
            Handles.DrawAAPolyLine(2f, Circle(centre, rot, r));
            if (!items) return;
            int n = MahjongHaloBuilder.DefaultCount(c);
            float halfW = c.sharedMesh != null ? c.sharedMesh.bounds.extents.x : 0.37f; // 높이 1 기준(패 0.37)
            for (int k = 0; k < n; k++)
            {
                var yaw = rot * Quaternion.Euler(0f, 360f * k / n, 0f);
                var p = centre + yaw * new Vector3(0f, 0f, r);
                var right = yaw * Vector3.right * (size * halfW);
                var up = yaw * Vector3.up * (size * 0.5f);
                if (fill)
                {
                    Handles.color = new Color(Gold.r, Gold.g, Gold.b, 0.3f * alpha);
                    Handles.DrawAAConvexPolygon(p - right - up, p + right - up, p + right + up, p - right + up);
                }
                Handles.color = new Color(Gold.r, Gold.g, Gold.b, alpha);
                Handles.DrawAAPolyLine(2f, p - right - up, p + right - up, p + right + up, p - right + up, p - right - up);
            }
        }

        static Vector3[] Circle(Vector3 centre, Quaternion rot, float r)
        {
            var pts = new Vector3[65];
            for (int i = 0; i <= 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2f;
                pts[i] = centre + rot * new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
            }
            return pts;
        }

        // ---------------------------------------------------------------- scene view: the halo (04)
        // 빌드와 같은 자리(MahjongHaloPlugin.HaloPlace — 머리 꼭대기는 이 인스펙터가 아바타를 처음 볼 때 한 번 잰다: 스킨 메시를 다 굽기라
        // 300 ms 폴링·다시 그리기마다 재기엔 무겁다). 회전 = 아바타 루트 × haloRotation(빌드 때 HaloFrame과 같음, 쉬는 자세 기준)
        struct HaloView
        {
            public Vector3 centre, axis;   // axis = 앞뒤·좌우로 옮기기 전 자리(머리 수직축 위, D38) — 기준 본이면 본 자리(D41)
            public float radius, tile, h, scale;
            public Quaternion rot, level;
            public bool anchored;          // 기준 본에 붙음(D41) — 잘못된 지정이면 빌드처럼 머리
            public Transform bone;
        }

        Transform measuredAvatar;
        float measuredTop = -1f;

        bool HaloPreview(MahjongHalo c, out HaloView v)
        {
            v = default;
            if (!Avatar(c, out var avatar, out _, out float h)) return false;
            var anim = avatar.GetComponent<Animator>();
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            v.anchored = MahjongHaloPlugin.HaloAnchor(c, avatar, out var anchor) == MahjongHaloPlugin.AnchorState.Bone;
            var bone = v.anchored ? anchor : head;
            if (bone == null) return false;
            v.bone = bone;
            if (!v.anchored && measuredAvatar != avatar)
            {
                measuredAvatar = avatar;
                measuredTop = MahjongHaloMeasure.HeadTop(avatar, anim, c.transform, head, h);
            }
            MahjongHaloPlugin.HaloPlace(c, avatar.InverseTransformPoint(bone.position), v.anchored, h, measuredTop, out var centre, out float radius);
            float s = avatar.lossyScale.y;
            v.h = h; v.scale = s;
            v.centre = avatar.TransformPoint(centre);
            v.axis = v.anchored ? bone.position : avatar.TransformPoint(centre - new Vector3(c.haloRight * h, 0f, c.haloForward * h));
            v.radius = radius * s;
            v.tile = MahjongHaloPlugin.HaloTileScale(c, radius, h) * c.itemSize * h * s;
            v.level = avatar.rotation;
            v.rot = avatar.rotation * MahjongHaloPlugin.HaloTilt(c);
            return true;
        }

        // 금색 = 헤일로(채운 패 자리 + 둘레 + 앞쪽 눈금 + 축), 회색 = 수평일 때 링·축 — 기울기를 한눈에. 각도는 글자로
        void DrawHalo(MahjongHalo c, HaloView v, bool items = true)
        {
            bool tilted = c.haloRotation.x != 0f || c.haloRotation.z != 0f;
            if (tilted)
            {
                Handles.color = new Color(0.85f, 0.85f, 0.85f, 0.7f);
                Handles.DrawAAPolyLine(3f, Circle(v.centre, v.level, v.radius));
                Handles.DrawAAPolyLine(3f, v.centre, v.centre + v.level * Vector3.up * (v.radius * 0.8f));
            }
            DrawItems(c, v.centre, v.rot, v.radius, v.tile, 1f, true, items);
            // 앞뒤·좌우로 옮겼으면(D38) 머리 수직축 위의 원래 자리에서 점선 — 기준 본이면(D41) 늘 본 자리에서
            if (v.anchored || c.haloForward != 0f || c.haloRight != 0f)
            {
                Handles.color = Gold;
                Handles.DrawDottedLine(v.axis, v.centre, 3f);
            }
            Handles.color = Gold;
            Handles.DrawAAPolyLine(4f, Circle(v.centre, v.rot, v.radius));
            var front = v.rot * Vector3.forward;
            Handles.DrawAAPolyLine(4f, v.centre + front * (v.radius + v.tile * 0.6f), v.centre + front * (v.radius * 1.35f + v.tile * 0.6f));
            Handles.DrawAAPolyLine(4f, v.centre, v.centre + v.rot * Vector3.up * (v.radius * 0.8f));
            var e = c.haloRotation;
            if (haloLabel == null) haloLabel = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, normal = { textColor = Gold } };
            Handles.Label(v.centre + v.rot * Vector3.up * v.radius,
                $"X {e.x:0}°  Y {e.y:0}°  Z {e.z:0}°", haloLabel);
        }

        static GUIStyle haloLabel;
    }
}
