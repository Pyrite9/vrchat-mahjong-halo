using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 편집 모드 미리보기(D51, orbit-ring.md 10-68): Play 없이 씬 뷰에 패 실물을 궤도 자리에 그린다 — 빌드와 같은 계산(슬롯 쉬는 자세 RestSlot,
    /// 자동 반지름 MahjongHaloMeasure.Radius, 헤일로 HaloPlace·HaloTileScale·HaloTilt, 패 메시 SharedMeshAccumulator)이라 빌드 직후 자세와 같은 자리.
    /// 그리기는 Graphics.DrawMesh(카메라 지정) 뿐 — 씬에 오브젝트를 만들지 않고, 메시·머티리얼·텍스처는 HideAndDontSave 메모리 객체라 저장되지 않는다.
    /// 인스펙터(MahjongHaloEditor)가 링마다 하나 만들어 씬 뷰 카메라의 onPreCull에서 Draw하고, 인스펙터가 닫히면 Dispose한다.
    /// 무거운 것(몸 반지름 재기 — 스킨 메시 굽기, 머리 꼭대기, 패 메시)은 캐시: 몸은 띠(높이·기울기·출렁임·패 크기)가 0.25 s 동안 그대로일 때만 다시 잰다
    /// </summary>
    public sealed class MahjongHaloPreview : System.IDisposable
    {
        public enum Pose { Start, Halo, Waist, Off }

        /// <summary>실제로 그릴 자세 — Start는 처음 위치(D49: 허리면 허리, 헤일로·마지막은 헤일로), 헤일로를 끈 링은 늘 허리</summary>
        public static Pose Resolve(MahjongHalo c, Pose p)
        {
            if (p == Pose.Off) return Pose.Off;
            if (c == null || !c.halo) return Pose.Waist;
            if (p == Pose.Start) return c.haloStart == MahjongHaloStart.Waist ? Pose.Waist : Pose.Halo;
            return p;
        }

        /// <summary>그릴 자리 — 패마다 월드 행렬(크기 = 패 높이)과 얼굴 칸, 링 중심·회전·반지름(월드)</summary>
        public sealed class Layout
        {
            public readonly List<Matrix4x4> tiles = new List<Matrix4x4>();
            public readonly List<int> faces = new List<int>();
            public Vector3 centre;
            public Quaternion rotation;
            public float radius, tileSize, waistRadius;   // waistRadius = 아바타 루트 로컬 단위(빌드의 metrics.radius)
            public Pose pose;
        }

        readonly MahjongHalo ring;
        readonly Dictionary<int, (Mesh mesh, Material[] mats)> meshes = new Dictionary<int, (Mesh, Material[])>();
        Material back;
        Texture2D backTex;
        string lookKey;

        // 몸 반지름 캐시(자동 반지름) — 띠 키가 바뀐 뒤 0.25 s 그대로면 다시 잰다
        string bandKey, pendingKey;
        double pendingSince;
        float body = -1f;
        // 머리 꼭대기 캐시(헤일로, 기준 본이 없을 때) — 아바타가 바뀔 때만
        Transform topAvatar;
        float top = -1f;

        public const double RemeasureDelay = 0.25;
        /// <summary>몸을 다시 잴 차례를 기다리는 중 — 인스펙터가 씬 뷰를 한 번 더 다시 그리게</summary>
        public bool Pending => pendingKey != null;
        /// <summary>몸을 잰 횟수(하네스 — 슬라이더를 끄는 동안 다시 재지 않는지)</summary>
        public int Measures { get; private set; }

        public MahjongHaloPreview(MahjongHalo ring) { this.ring = ring; }

        /// <summary>그릴 수 있는 링인가 — 켜져 있고(오브젝트·컴포넌트), EditorOnly 밑이 아니고(빌드에서 빠진다), 휴머노이드 아바타 안</summary>
        public static bool Drawable(MahjongHalo c)
        {
            if (c == null || !c.isActiveAndEnabled) return false;
            for (var t = c.transform; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false;
            return true;
        }

        static bool Avatar(MahjongHalo c, out Transform avatar, out Animator anim, out Transform hips, out float h)
        {
            avatar = null; anim = null; hips = null; h = 0f;
            var desc = c.GetComponentInParent<VRCAvatarDescriptor>(true);
            anim = desc != null ? desc.GetComponent<Animator>() : null;
            if (anim == null || !anim.isHuman) return false;
            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return false;
            avatar = desc.transform;
            h = MahjongHaloPlugin.MeasureHipsHeight(avatar, hips);
            return h > 0.01f;
        }

        /// <summary>빌드가 쓸 허리 반지름(아바타 루트 로컬) — 자동 반지름이면 잰 몸(캐시)에서. now = 에디터 시각(디바운스)</summary>
        float WaistRadius(MahjongHalo c, Transform avatar, Animator anim, Transform hips, float h, double now)
        {
            if (!c.autoRadius) { pendingKey = null; return MahjongHaloMeasure.Radius(c, h, -1f); }
            var (y, band) = MahjongHaloMeasure.Band(c, h);
            string key = $"{avatar.GetInstanceID()}|{h:R}|{y:R}|{band:R}";
            if (key != bandKey)
            {
                if (body < 0f || bandKey == null || pendingKey == key && now - pendingSince >= RemeasureDelay)
                {
                    MahjongHaloMeasure.Compute(c, avatar, anim, hips, h, out var report);
                    body = report.bodyRadius;
                    bandKey = key;
                    pendingKey = null;
                    Measures++;
                }
                else if (pendingKey != key) { pendingKey = key; pendingSince = now; }
            }
            else pendingKey = null;
            return MahjongHaloMeasure.Radius(c, h, body);
        }

        /// <summary>
        /// pose(Halo·Waist)로 놓을 자리. 아바타 밖·Hips 없음이면 false. 헤일로는 빌드처럼: 기준 본(D41)이 쓸 수 있으면 그 본, 아니면 머리(머리 꼭대기 + 높이),
        /// 반지름 = haloRadius × h, 패 = HaloTileScale, 회전 = 아바타 루트 × haloRotation, 슬롯은 허리 링을 min(1, 헤일로 반지름 / 허리 반지름)로 줄인 자리(Tilt 0)
        /// </summary>
        public bool Place(Pose pose, out Layout l, double now = 0)
        {
            l = null;
            var c = ring;
            if (pose == Pose.Off || c == null || c.sharedMesh == null) return false;
            if (!Avatar(c, out var avatar, out var anim, out var hips, out float h)) return false;
            float waistR = WaistRadius(c, avatar, anim, hips, h, now);
            var m = new MahjongHaloBuilder.OrbitMetrics { h = h, radius = waistR };
            l = new Layout { pose = pose, waistRadius = waistR };

            Vector3 centreLocal;
            Quaternion rotLocal;
            float slotScale, tileLocal;
            if (pose == Pose.Halo && c.halo && HaloCentre(c, avatar, anim, h, out centreLocal, out float haloR))
            {
                rotLocal = MahjongHaloPlugin.HaloTilt(c);
                slotScale = Mathf.Min(1f, haloR / Mathf.Max(1e-4f, waistR));
                tileLocal = MahjongHaloPlugin.HaloTileScale(c, haloR, h) * c.itemSize * h;
                l.radius = haloR;
            }
            else
            {
                l.pose = Pose.Waist;
                centreLocal = avatar.InverseTransformPoint(hips.position) + Vector3.up * ((c.height - 1f) * h);
                rotLocal = MahjongHaloBuilder.TiltRotation(c);
                slotScale = 1f;
                tileLocal = c.itemSize * h;
                l.radius = waistR;
            }

            var toWorld = avatar.localToWorldMatrix * Matrix4x4.TRS(centreLocal, rotLocal, Vector3.one);
            int n = MahjongHaloBuilder.DefaultCount(c);
            for (int k = 0; k < n; k++)
            {
                MahjongHaloBuilder.RestSlot(c, m, n, k, out var p, out var r);
                l.tiles.Add(toWorld * Matrix4x4.TRS(p * slotScale, r, Vector3.one * tileLocal));
                l.faces.Add(MahjongHaloBuilder.RestFace(c, k));
            }
            float s = MahjongHaloPlugin.WorldScale(avatar);
            l.centre = avatar.TransformPoint(centreLocal);
            l.rotation = avatar.rotation * rotLocal;
            l.radius *= s;
            l.tileSize = tileLocal * s;
            return true;
        }

        bool HaloCentre(MahjongHalo c, Transform avatar, Animator anim, float h, out Vector3 centre, out float radius)
        {
            centre = Vector3.zero; radius = 0f;
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            bool anchored = MahjongHaloPlugin.HaloAnchor(c, avatar, out var anchor) == MahjongHaloPlugin.AnchorState.Bone;
            var bone = anchored ? anchor : head;
            if (bone == null) return false;
            float t = -1f;
            if (!anchored)
            {
                if (topAvatar != avatar) { topAvatar = avatar; top = MahjongHaloMeasure.HeadTop(avatar, anim, c.transform, head, h); }
                t = top;
            }
            MahjongHaloPlugin.HaloPlace(c, avatar.InverseTransformPoint(bone.position), anchored, h, t, out centre, out radius);
            return true;
        }

        /// <summary>머리 꼭대기·몸 반지름을 다음 Place에서 다시 잰다(아바타 메시를 바꿨을 때)</summary>
        public void Remeasure() { topAvatar = null; bandKey = null; body = -1f; pendingKey = null; }

        // ---------------------------------------------------------------- 그리기
        /// <summary>패 메시·머티리얼 — 얼굴 칸마다 한 번 만든다. 뒤쪽 층(색·문양)이나 패 데이터가 바뀌면 다 버리고 다시</summary>
        (Mesh mesh, Material[] mats) TileMesh(int face)
        {
            var c = ring;
            c.ResolveBack(out var color, out var pattern);
            string key = $"{(c.sharedMesh != null ? c.sharedMesh.GetInstanceID() : 0)}|{string.Join(",", System.Array.ConvertAll(c.sharedMaterials ?? new Material[0], x => x != null ? x.GetInstanceID() : 0))}" +
                         $"|{c.atlasColumns}x{c.atlasRows}|{c.atlasFaceRect}|{c.atlasBackCell}|{color}|{(pattern != null ? pattern.GetInstanceID() : 0)}";
            if (key != lookKey) { Release(); lookKey = key; back = MahjongHaloBuilder.BackMaterial(c); if (back != null) back.hideFlags = HideFlags.HideAndDontSave; }
            if (meshes.TryGetValue(face, out var got)) return got;
            var mesh = MahjongHaloBuilder.PreviewTileMesh(c, face, back, out var mats, out var plane);
            if (back != null && pattern != null && backTex == null)
            {
                backTex = MahjongHaloBuilder.BackLayerTexture(color, pattern, plane);
                backTex.hideFlags = HideFlags.HideAndDontSave;
                MahjongHaloBuilder.PreviewBackLook(back, backTex);
            }
            meshes[face] = (mesh, mats);
            return (mesh, mats);
        }

        /// <summary>camera에만 그린다(씬 뷰 카메라의 onPreCull에서 — 그 프레임 렌더에 들어간다). 그린 패 수</summary>
        public int Draw(Camera camera, Layout l)
        {
            if (l == null || camera == null) return 0;
            int layer = ring.gameObject.layer, drawn = 0;
            for (int i = 0; i < l.tiles.Count; i++)
            {
                var (mesh, mats) = TileMesh(l.faces[i]);
                if (mesh == null) continue;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var mat = mats != null && sub < mats.Length ? mats[sub] : null;
                    if (mat == null) continue;
                    Graphics.DrawMesh(mesh, l.tiles[i], mat, layer, camera, sub, null, UnityEngine.Rendering.ShadowCastingMode.Off, false);
                }
                drawn++;
            }
            return drawn;
        }

        void Release()
        {
            foreach (var (mesh, _) in meshes.Values) if (mesh != null) Object.DestroyImmediate(mesh);
            meshes.Clear();
            if (back != null) Object.DestroyImmediate(back);
            if (backTex != null) Object.DestroyImmediate(backTex);
            back = null; backTex = null; lookKey = null;
        }

        public void Dispose() => Release();
    }
}
