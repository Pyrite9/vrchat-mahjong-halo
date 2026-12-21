using System.Collections.Generic;
using nadena.dev.modular_avatar.core;
using UnityEngine;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 자동 반지름(D15): 링 높이 띠 안에 있는 아바타 메시 정점의 Hips 수직축 기준 수평 최대 거리.
    /// 팔(UpperArm 아래 — 빌드 뒤 뼈대로, Merge Armature 옷 뼈대의 팔·Bone Proxy로 팔에 붙는 것도, D46) 정점과 링 자신은 뺀다 — 내린 손까지 재면 반지름이 손 바깥으로 튀기 때문(R1은 수용).
    /// 16 방향 중 좁게(3 방향 이하) 튀어나온 것(꼬리·가방)도 뺀다(D46) — 링이 그것을 지나 돈다
    /// </summary>
    public static class MahjongHaloMeasure
    {
        public struct Report
        {
            public float ratioRadius, bodyRadius, radius;
            public int vertices;
            /// <summary>반지름에서 뺀 좁은 돌출(D46). 자동 반지름이 꺼져 있으면 null</summary>
            public List<Protrusion> ignored;
        }

        /// <summary>
        /// 링 높이 띠에서 좁게 튀어나온 것(D46 — 꼬리·가방): 16 방향 구역 중 이어진 3개 이하가 양옆 구역보다 0.1h 넘게 멀리 나와 있던 것.
        /// 그 구역들은 양옆 구역 수준(level)으로 낮춰 잰다 — 링이 그것을 지나 돈다(꼬리는 PhysBone으로 흔들리기도 한다)
        /// </summary>
        public struct Protrusion
        {
            public float reach, level;
            public int sectors;
            public string direction;
            public override string ToString() =>
                $"narrow protrusion {direction} ({reach:0.000} m, {sectors} of {Sectors} directions — a tail or a bag?)";
        }

        /// <summary>몸 반지름을 재는 방향 구역 수(Hips 축 둘레 22.5°씩, atan2(z, x) = −180°부터)</summary>
        const int Sectors = 16;
        /// <summary>이만큼(3 구역 = 67.5°) 이하로 이어진 돌출만 '좁다' — 치마·옷자락처럼 빙 둘러 있는 건 넓어서 그대로 센다</summary>
        const int NarrowSectors = 3;
        /// <summary>양옆보다 이만큼(× h) 넘게 나와야 돌출 — 여유 기본값(0.04h) + 물체 반폭(0.0375h)보다 커서, 그 아래 굴곡(가슴·작은 장식)은 지금처럼 피한다</summary>
        const float ProtrusionRise = 0.1f;

        public static MahjongHaloBuilder.OrbitMetrics Compute(MahjongHalo cfg, Transform avatarRoot, Animator animator, Transform hips,
            float h, out Report report)
        {
            float ratio = cfg.radius * h;
            report = new Report { ratioRadius = ratio };
            if (cfg.autoRadius)
            {
                var (ringY, halfBand) = Band(cfg, h);
                var axis = avatarRoot.InverseTransformPoint(hips.position);
                report.bodyRadius = BodyRadius(avatarRoot, animator, cfg.transform, ringY, halfBand,
                    new Vector2(axis.x, axis.z), h, out report.vertices, out report.ignored);
            }
            report.radius = Radius(cfg, h, cfg.autoRadius ? report.bodyRadius : -1f);
            return new MahjongHaloBuilder.OrbitMetrics { h = h, radius = report.radius };
        }

        /// <summary>
        /// 잰 몸 반지름(bodyRadius &lt; 0 = 자동 반지름 끔)에서 링 반지름(배율 포함). 물체가 자전하니 수평 반폭은 폭·두께의 반대각선 — 높이 1 기준 물체라 0.5·itemSize로 근사.
        /// 편집 모드 미리보기(D51)도 이 식 — 몸은 띠가 바뀔 때만 다시 재고(BandKey), 배율·여유는 그대로 따라간다
        /// </summary>
        public static float Radius(MahjongHalo cfg, float h, float bodyRadius)
        {
            float ratio = cfg.radius * h;
            float radius = bodyRadius < 0f ? ratio : Mathf.Max(ratio, bodyRadius + (cfg.radiusMargin + cfg.itemSize * 0.5f) * h);
            return radius * cfg.radiusScale;
        }

        /// <summary>몸 반지름을 재는 띠(링 높이·반폭)가 바뀌었는지 가리는 키 — 이 값이 같으면 BodyRadius도 같다(미리보기 캐시)</summary>
        public static (float ringY, float halfBand) Band(MahjongHalo cfg, float h)
            => (cfg.height * h, cfg.radius * h * Mathf.Sin(cfg.tiltAngle * Mathf.Deg2Rad) + cfg.bobAmplitude * h + cfg.itemSize * h * 0.5f);

        /// <summary>띠 안 정점의 방향 구역별 최대 수평 거리 → 좁은 돌출을 낮춘 뒤(IgnoreNarrow) 최대. 돌출이 없으면 D15와 같은 값</summary>
        static float BodyRadius(Transform avatarRoot, Animator animator, Transform exclude, float ringY, float halfBand,
            Vector2 axis, float h, out int count, out List<Protrusion> ignored)
        {
            var reach = new float[Sectors];
            var seen = new int[Sectors];
            int n = 0;
            ForEachBodyVertex(avatarRoot, animator, exclude, p =>
            {
                if (Mathf.Abs(p.y - ringY) > halfBand) return;
                var v = new Vector2(p.x - axis.x, p.z - axis.y);
                int k = Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(v.y, v.x) + Mathf.PI) / (2f * Mathf.PI / Sectors)), 0, Sectors - 1);
                float d = v.magnitude;
                if (d > reach[k]) reach[k] = d;
                seen[k]++;
                n++;
            });
            count = n;
            ignored = IgnoreNarrow(reach, seen, ProtrusionRise * h);
            float max = 0f;
            foreach (var d in reach) if (d > max) max = d;
            return max;
        }

        /// <summary>
        /// 좁은 돌출 낮추기(D46): 이어진 구역 1~3개(창)의 최대가 창 양옆 구역(둘 다 정점이 있어야)의 큰 쪽보다 rise 넘게 크면 돌출 —
        /// 가장 많이 튀어나온 창부터(같으면 좁은 창) 그 구역들을 양옆 수준으로 낮추고, 더 없을 때까지 되풀이. reach를 고친다
        /// </summary>
        static List<Protrusion> IgnoreNarrow(float[] reach, int[] seen, float rise)
        {
            var ignored = new List<Protrusion>();
            for (int round = 0; round < Sectors; round++)
            {
                float best = rise, level = 0f;
                int start = -1, width = 0;
                for (int w = 1; w <= NarrowSectors; w++)
                    for (int i = 0; i < Sectors; i++)
                    {
                        int left = (i + Sectors - 1) % Sectors, right = (i + w) % Sectors;
                        if (seen[left] == 0 || seen[right] == 0) continue;
                        float flank = Mathf.Max(reach[left], reach[right]), top = 0f;
                        for (int j = 0; j < w; j++) top = Mathf.Max(top, reach[(i + j) % Sectors]);
                        if (top - flank > best) { best = top - flank; level = flank; start = i; width = w; }
                    }
                if (start < 0) break;
                float peak = 0f;
                int over = 0;
                for (int j = 0; j < width; j++)
                {
                    int k = (start + j) % Sectors;
                    if (reach[k] > peak) peak = reach[k];
                    if (reach[k] > level) { over++; reach[k] = level; }
                }
                ignored.Add(new Protrusion { reach = peak, level = level, sectors = over, direction = Direction(start + width * 0.5f) });
            }
            return ignored;
        }

        /// <summary>구역 위치(소수 = 구역 경계 사이) → 아바타 기준 방향 말(+Z 앞, −X 아바타 왼쪽)</summary>
        static string Direction(float sector)
        {
            float a = -Mathf.PI + sector * (2f * Mathf.PI / Sectors);
            float x = Mathf.Cos(a), z = Mathf.Sin(a);
            string fb = z < -0.5f ? "behind" : z > 0.5f ? "in front" : null;
            string lr = x < -0.5f ? "on the avatar's left" : x > 0.5f ? "on the avatar's right" : null;
            return fb != null && lr != null ? fb + ", " + lr : fb ?? lr ?? "";
        }

        /// <summary>
        /// 가슴 본에서 몸 앞면까지 앞(+Z) 거리 — 가슴 높이 ±0.04h, 가운데 ±0.08h 띠 안 정점의 최대 Z. 정점이 없으면 -1.
        /// 모으기 Contact를 몸 앞면에 놓는 데 쓴다(몸통이 두꺼운 아바타는 가슴 본 기준이면 구가 몸에 묻힌다)
        /// </summary>
        public static float ChestFront(Transform avatarRoot, Animator animator, Transform exclude, Transform chest, float h)
        {
            var c = avatarRoot.InverseTransformPoint(chest.position);
            float front = float.NegativeInfinity;
            ForEachBodyVertex(avatarRoot, animator, exclude, p =>
            {
                if (Mathf.Abs(p.y - c.y) > 0.04f * h || Mathf.Abs(p.x - c.x) > 0.08f * h) return;
                if (p.z > front) front = p.z;
            });
            return float.IsNegativeInfinity(front) ? -1f : Mathf.Max(0f, front - c.z);
        }

        /// <summary>
        /// 머리 꼭대기 높이(아바타 루트 로컬 Y) — Head 본 수직축에서 수평 0.3h 안 정점의 최대 Y(머리카락·귀 포함, 팔 제외).
        /// Head 본보다 낮으면(정점이 없으면) -1. 헤일로 높이에 쓴다(D30)
        /// </summary>
        public static float HeadTop(Transform avatarRoot, Animator animator, Transform exclude, Transform head, float h)
        {
            var c = avatarRoot.InverseTransformPoint(head.position);
            float top = float.NegativeInfinity;
            float r = 0.3f * h;
            ForEachBodyVertex(avatarRoot, animator, exclude, p =>
            {
                if (p.y <= c.y || new Vector2(p.x - c.x, p.z - c.z).sqrMagnitude > r * r) return;
                if (p.y > top) top = p.y;
            });
            return float.IsNegativeInfinity(top) ? -1f : top;
        }

        // 머리 반경 HeadRadius(헤일로 왕관 크기, 10-34)는 D37(10-41)에서 뺐다 — 헤일로 크기는 늘 haloRadius

        // ---------------------------------------------------------------- 헤일로 기준 본 자동 맞춤 (D41 · 팔다리 D45)
        /// <summary>
        /// 기준 본에 붙은 메시를 잰 결과. 길이는 아바타 루트 로컬(빌드와 같은 단위), 필드 값(height·forward·right·radius)은 × h.
        /// ToString()은 한 줄 보고 — OrbitRingTest 같은 데서 리플렉션으로 부르고 찍기 좋게
        /// </summary>
        public struct HaloFit
        {
            public bool ok;
            public string error, bone;
            /// <summary>
            /// 쓴 규칙: "up-most axis"(본의 X·Y·Z 축 중 아바타 위에 가장 가까운 것 — D41, 왕관·Neck 등) 또는
            /// "limb axis (…)"(휴머노이드 팔·다리 본과 그 위에 놓인 Twist 같은 본 — 관절에서 관절로, D45)
            /// </summary>
            public string rule;
            /// <summary>잰 정점 수(up-most: 그 본 가중치 합 ≥ 0.5인 스킨 정점 + 그 본 밑 MeshRenderer. limb: 그 구간 본들 합 — 반지름은 그중 ringVertices로 잰다)</summary>
            public int vertices;
            /// <summary>limb axis일 때 반지름을 잰 정점 수(링 자리 근처 띠 안) — up-most면 vertices와 같음</summary>
            public int ringVertices;
            /// <summary>Hips 높이(아바타 루트 로컬)</summary>
            public float h;
            /// <summary>메시 중심·축(아바타 루트 로컬, 축은 단위 벡터 — up-most: 위를 향함, limb: 몸 쪽(아래 관절 → 위 관절)을 향함)</summary>
            public Vector3 centre, axis;
            /// <summary>
            /// 메시 반지름(m) — up-most: 축에서 가장 먼 정점. limb: 축 둘레 16 구역마다 살결(가장 가까운 정점)에서 0.04h 안의 가장 바깥 정점(몸에 붙은 옷까지),
            /// 그 90% 분위수(멀리 뜬 옷자락·헐렁한 소매는 안 셈)·
            /// 축 방향 반길이(m)
            /// </summary>
            public float meshRadius, halfLength;
            /// <summary>필드에 넣을 값: haloHeight·haloForward·haloRight·haloRadius(× h)·haloRotation(도)</summary>
            public float height, forward, right, radius;
            public Vector3 rotation;

            public override string ToString() => !ok
                ? $"halo fit '{bone}': {error}"
                : $"halo fit '{bone}': {rule}, {vertices} vertices{(ringVertices != vertices ? $" ({ringVertices} at the ring)" : "")}, centre ({centre.x:0.0000}, {centre.y:0.0000}, {centre.z:0.0000}), " +
                  $"axis ({axis.x:0.000}, {axis.y:0.000}, {axis.z:0.000}), mesh radius {meshRadius:0.0000} m, half length {halfLength:0.0000} m, h {h:0.000} → " +
                  $"haloRadius {radius:0.0000} ({radius * h:0.0000} m), haloHeight {height:+0.0000;-0.0000;0.0000}, haloForward {forward:+0.0000;-0.0000;0.0000}, " +
                  $"haloRight {right:+0.0000;-0.0000;0.0000}, haloRotation ({rotation.x:0.00}, {rotation.y:0.00}, {rotation.z:0.00})";
        }

        /// <summary>메시 바깥에서 패 안쪽까지 띄우는 여유(× h) — 옛 머리 맞춤 여유(haloFitMargin, 10-34)와 같은 0.01</summary>
        public const float HaloFitMargin = 0.01f;

        /// <summary>cfg.haloAnchor를 잰다(필드는 안 바꾼다)</summary>
        public static HaloFit MeasureHaloAnchor(MahjongHalo cfg) => MeasureHaloBone(cfg, cfg != null ? cfg.haloAnchor : null);

        /// <summary>
        /// 아무 본이나 잰다(필드는 안 바꾼다). 규칙 둘:
        /// <para>limb axis(D45) — 그 본이 휴머노이드 팔·다리 본(UpperArm·LowerArm·Hand·UpperLeg·LowerLeg·Foot, 좌우)이거나 그 구간 위에 놓인 비휴머노이드 본
        /// (Twist 등: 관절선에서 구간 길이의 15% 안, 구간 −10%~110%)일 때. 축 = 관절선(UpperArm → LowerArm처럼 그 본 → 휴머노이드 자식, 끝 본 Hand·Foot는
        /// 부모 → 그 본, 즉 아래팔 → 손·종아리 → 발)을 몸 쪽으로 — 쉬는 자세에서 위를 보고, 패가 바로 선다. 정점: 그 구간 본(그 본 + 그 밑 비휴머노이드 본,
        /// 끝 본은 부모 쪽까지)에 가중치 합 ≥ 0.5인 스킨 정점 + 그 본들에 딸린 MeshRenderer. 중심: 끝 본은 그 관절(본 원점 — 손목·발목 팔찌), 중간 본은 관절선 위,
        /// 축 방향 자리 = 정점 앞뒤 끝의 가운데를 구간 10~90%(Twist는 0~100%)로 묶은 곳. 메시 반지름: 링 자리 근처 띠(끝 본은 관절에서 몸 쪽 구간 85~100% — 손바닥·발등은 안 셈,
        /// 중간 본은 ±12%) 정점을 축 둘레 16 구역으로 나눠 구역마다 살결(가장 가까운 정점)을 잡고, 살결에서 0.04h 안의 가장 바깥 정점(몸에 붙은 소매 커프·부츠·스타킹·반바지)을
        /// 그 구역 반지름으로, 그 90% 분위수 — 치마·헐렁한 소매처럼 멀리 뜬 정점은 세지 않는다(D45b).</para>
        /// <para>up-most axis(D41, 그 밖의 본 — 왕관·모자 같은 장식, Neck, Chest, Toes, 손가락…) — 정점: 아바타의 스킨 메시(꺼진 것도, 이 링 안은 빼고) 중
        /// 그 본 가중치 합 ≥ 0.5인 정점 — 지금 자세로 구워서 — 과 그 본(또는 그 밑) MeshRenderer의 정점. 축 = 본의 X·Y·Z 축 중 아바타 위쪽(루트 +Y)에 가장 가까운 것(위를 향하게).
        /// 중심 = 본 축으로 세운 상자의 가운데(축 방향은 위·아래 끝의 가운데), 메시 반지름 = 축에서 가장 먼 정점.</para>
        /// 필드(둘 다): 높이·앞뒤·좌우 = (중심 − 본 자리) / h(아바타 루트 축), 회전 = 위(+Y) → 축으로 가장 짧게 돌리는 오일러,
        /// 반지름 = (메시 반지름 + 여유 0.01h) / (1 − 0.5 × haloItemSize) — 패가 자전할 때 안쪽으로 패 크기의 반만큼 들어오므로(허리 자동 반지름과 같은 근사)
        /// </summary>
        public static HaloFit MeasureHaloBone(MahjongHalo cfg, Transform bone)
        {
            var fit = new HaloFit { bone = bone != null ? bone.name : "" };
            if (cfg == null || bone == null) { fit.error = "no bone picked"; return fit; }
            var desc = cfg.GetComponentInParent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true);
            var anim = desc != null ? desc.GetComponent<Animator>() : null;
            var hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) { fit.error = "the ring is not on a humanoid avatar"; return fit; }
            var avatarRoot = desc.transform;
            if (bone == avatarRoot || !bone.IsChildOf(avatarRoot) || bone.IsChildOf(cfg.transform))
            {
                fit.error = "the bone is not one of this avatar's bones";
                return fit;
            }
            fit.h = MahjongHaloPlugin.MeasureHipsHeight(avatarRoot, hips);
            if (fit.h < 0.01f) { fit.error = "the Hips height is too small"; return fit; }

            // 옷 뼈대(MA Merge Armature)·Bone Proxy는 빌드 때 붙을 아바타 본으로 읽는다(D45c) — 기준 본이 옷 쪽 본이어도 아바타 쪽 본으로 잰다
            var rig = new Rig(avatarRoot);
            var key = rig.Canon(bone);
            var limb = FindLimb(anim, avatarRoot, key, rig);
            if (limb != null) return MeasureLimb(fit, cfg, avatarRoot, bone, limb);

            fit.rule = "up-most axis";
            var pts = BoneVertices(avatarRoot, cfg.transform, t => rig.Canon(t) == key, t => rig.IsUnder(t, key), false);
            fit.vertices = fit.ringVertices = pts.Count;
            if (pts.Count < 3) { fit.error = "no mesh is weighted to this bone"; return fit; }

            // 본 축(아바타 루트 로컬) — 아바타 위쪽에 가장 가까운 것이 헤일로 축, 나머지 둘로 상자를 세운다
            var toRoot = avatarRoot.worldToLocalMatrix;
            var axes = new[] { toRoot.MultiplyVector(bone.right), toRoot.MultiplyVector(bone.up), toRoot.MultiplyVector(bone.forward) };
            int ai = 0;
            for (int i = 1; i < 3; i++)
                if (Mathf.Abs(Vector3.Dot(axes[i].normalized, Vector3.up)) > Mathf.Abs(Vector3.Dot(axes[ai].normalized, Vector3.up))) ai = i;
            var a = axes[ai].normalized;
            if (Vector3.Dot(a, Vector3.up) < 0f) a = -a;
            var b = Vector3.ProjectOnPlane(axes[(ai + 1) % 3], a).normalized;
            var c = Vector3.Cross(a, b);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var p in pts)
            {
                var q = new Vector3(Vector3.Dot(p, a), Vector3.Dot(p, b), Vector3.Dot(p, c));
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
            var mid = (min + max) * 0.5f;
            fit.centre = a * mid.x + b * mid.y + c * mid.z;
            fit.axis = a;
            fit.halfLength = (max.x - min.x) * 0.5f;
            float r2 = 0f;
            foreach (var p in pts) r2 = Mathf.Max(r2, Vector3.ProjectOnPlane(p - fit.centre, a).sqrMagnitude);
            fit.meshRadius = Mathf.Sqrt(r2);
            return Fields(fit, cfg, avatarRoot, bone);
        }

        /// <summary>중심·축·메시 반지름에서 필드 값(높이·앞뒤·좌우·회전·반지름)을 채우고 ok</summary>
        static HaloFit Fields(HaloFit fit, MahjongHalo cfg, Transform avatarRoot, Transform bone)
        {
            float h = fit.h;
            var off = fit.centre - avatarRoot.InverseTransformPoint(bone.position);
            fit.height = Mathf.Clamp(off.y / h, -0.5f, 0.5f);
            fit.forward = Mathf.Clamp(off.z / h, -0.5f, 0.5f);
            fit.right = Mathf.Clamp(off.x / h, -0.5f, 0.5f);
            var e = Quaternion.FromToRotation(Vector3.up, fit.axis).eulerAngles;
            fit.rotation = new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));
            float inward = Mathf.Max(0.2f, 1f - 0.5f * Mathf.Max(0.05f, cfg.haloItemSize));
            fit.radius = Mathf.Max(0.02f, (fit.meshRadius + HaloFitMargin * h) / inward / h);
            fit.ok = true;
            return fit;
        }

        // ---------------------------------------------------------------- 팔다리 본 (D45)
        /// <summary>팔·다리 구간: 몸 쪽 관절 → 먼 쪽 관절(휴머노이드). Hand·Foot는 끝 본 — 구간 LowerArm → Hand·LowerLeg → Foot의 먼 쪽 관절</summary>
        static readonly HumanBodyBones[] LimbNear =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };
        static readonly HumanBodyBones[] LimbFar =
        {
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };

        /// <summary>반지름을 재는 축 둘레 구역 수 — 구역마다 살결(가장 가까운 정점)과 그 위에 붙은 옷</summary>
        const int LimbSectors = 16;
        /// <summary>
        /// 살결 위 '붙은 옷' 두께(× h, D45b) — 구역마다 살결에서 이만큼 안의 정점은 옷(소매 커프·부츠·스타킹·반바지)으로 보고 링을 그 바깥에 감는다, 더 먼 정점(치마·헐렁한 소매)은 안 셈.
        /// 0.04h = Milfy 3.0 cm · Kaguya 2.9 cm · Lapwing 3.4 cm · Kipfel 1.7 cm. 한 구역이 커질 수 있는 건 이 두께까지라 치마가 허벅지에 닿는 구역이 있어도 링은 그만큼만 커진다
        /// </summary>
        const float LimbClothes = 0.04f;
        /// <summary>구역 값 중 반지름으로 쓰는 분위수</summary>
        const float LimbQuantile = 0.9f;

        sealed class Limb
        {
            /// <summary>몸 쪽 관절·먼 쪽 관절</summary>
            public Transform near, far;
            /// <summary>기준 본이 끝 본(Hand·Foot) — 중심 = 그 관절</summary>
            public bool end;
            /// <summary>기준 본이 구간 위의 비휴머노이드 본(Twist 등)</summary>
            public bool onSegment;
            public string rule;
            /// <summary>잴 본: 스킨 메시의 본, MeshRenderer의 자리</summary>
            public System.Func<Transform, bool> take;
        }

        /// <summary>그 본이 팔·다리 본이거나 그 구간 위에 놓인 비휴머노이드 본이면 구간, 아니면 null(up-most axis)</summary>
        static Limb FindLimb(Animator anim, Transform avatarRoot, Transform bone, Rig rig)
        {
            var human = new Dictionary<Transform, HumanBodyBones>();
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
            {
                var t = anim.GetBoneTransform(b);
                if (t != null && !human.ContainsKey(t)) human[t] = b;
            }
            // 가장 가까운 휴머노이드 조상(자신 포함, 옷 뼈대는 아바타 본으로 바꿔 거슬러 오름) — 없으면 LastBone
            HumanBodyBones OwnerOf(Transform t)
            {
                foreach (var a in rig.Chain(t))
                    if (human.TryGetValue(a, out var hb)) return hb;
                return HumanBodyBones.LastBone;
            }

            bool isHuman = human.TryGetValue(bone, out var self);
            var owner = isHuman ? self : OwnerOf(rig.Up(bone));
            int seg = System.Array.IndexOf(LimbNear, owner);
            bool end = false;
            if (seg < 0)
            {
                seg = System.Array.IndexOf(LimbFar, owner);   // LimbNear에 없는 LimbFar = Hand·Foot
                end = seg >= 0;
            }
            if (seg < 0) return null;
            var near = anim.GetBoneTransform(LimbNear[seg]);
            var far = anim.GetBoneTransform(LimbFar[seg]);
            if (near == null || far == null) return null;
            var p0 = avatarRoot.InverseTransformPoint(near.position);
            var p1 = avatarRoot.InverseTransformPoint(far.position);
            float len = (p1 - p0).magnitude;
            if (len < 1e-4f) return null;

            var limb = new Limb { near = near, far = far };
            if (isHuman)
            {
                limb.end = end;
                var mine = end ? new[] { self, LimbNear[seg] } : new[] { self };
                limb.take = t => System.Array.IndexOf(mine, OwnerOf(t)) >= 0;
                limb.rule = $"limb axis ({near.name} → {far.name}{(end ? ", round the joint" : "")})";
                return limb;
            }
            // 비휴머노이드: 관절선 위에 놓인 것만(Twist 등) — 옆으로 떨어진 장식 본은 up-most axis
            var d = avatarRoot.InverseTransformPoint(bone.position) - p0;
            var u = (p1 - p0) / len;
            float s = Vector3.Dot(d, u);
            if (s < -0.1f * len || s > 1.1f * len || (d - u * s).magnitude > 0.15f * len) return null;
            limb.onSegment = true;
            limb.take = t => rig.IsUnder(t, bone) && OwnerOf(t) == owner;
            limb.rule = $"limb axis (on {near.name} → {far.name})";
            return limb;
        }

        static HaloFit MeasureLimb(HaloFit fit, MahjongHalo cfg, Transform avatarRoot, Transform bone, Limb limb)
        {
            fit.rule = limb.rule;
            var pts = BoneVertices(avatarRoot, cfg.transform, limb.take, limb.take, true);
            fit.vertices = pts.Count;
            if (pts.Count < 3) { fit.error = "no mesh is weighted to this bone"; return fit; }

            var p0 = avatarRoot.InverseTransformPoint(limb.near.position);
            var p1 = avatarRoot.InverseTransformPoint(limb.far.position);
            float len = (p1 - p0).magnitude;
            var outward = (p1 - p0) / len;
            float sMin = float.PositiveInfinity, sMax = float.NegativeInfinity;
            foreach (var p in pts)
            {
                float s = Vector3.Dot(p - p0, outward);
                sMin = Mathf.Min(sMin, s);
                sMax = Mathf.Max(sMax, s);
            }
            float lo, hi;
            if (limb.end)
            {
                fit.centre = p1;   // 관절 그대로 — 필드 높이·앞뒤·좌우 0
                lo = 0.85f * len;
                hi = len;   // 관절에서 몸 쪽만 — 손바닥·발등이 붙은 옷으로 잡히지 않게
            }
            else
            {
                float sc = Mathf.Clamp((sMin + sMax) * 0.5f, (limb.onSegment ? 0f : 0.1f) * len, (limb.onSegment ? 1f : 0.9f) * len);
                fit.centre = p0 + outward * sc;
                lo = sc - 0.12f * len;
                hi = sc + 0.12f * len;
            }
            fit.axis = -outward;
            fit.halfLength = (sMax - sMin) * 0.5f;

            var ring = new List<Vector3>();
            foreach (var p in pts)
            {
                float s = Vector3.Dot(p - p0, outward);
                if (s >= lo && s <= hi) ring.Add(p);
            }
            if (ring.Count < 8) ring = pts;   // 띠 안이 너무 적으면 전부
            fit.ringVertices = ring.Count;
            fit.meshRadius = LimbRadius(ring, fit.centre, fit.axis, LimbClothes * fit.h);
            return Fields(fit, cfg, avatarRoot, bone);
        }

        /// <summary>
        /// 축 둘레 LimbSectors 구역마다: 살결 = 축에서 가장 가까운 정점 거리, 구역 반지름 = 살결 + clothes 안에 있는 정점 중 가장 먼 것(몸에 붙은 옷의 겉 —
        /// 멀리 뜬 치마·헐렁한 소매는 그 밖이라 안 잡힌다). 그 LimbQuantile 분위수. 정점이 든 구역이 4보다 적으면(납작한 띠 메시 등) 정점 거리 전부의 분위수
        /// </summary>
        static float LimbRadius(List<Vector3> pts, Vector3 centre, Vector3 axis, float clothes)
        {
            var b = Vector3.ProjectOnPlane(Vector3.forward, axis);
            if (b.sqrMagnitude < 0.01f) b = Vector3.ProjectOnPlane(Vector3.up, axis);
            b.Normalize();
            var c = Vector3.Cross(axis, b);
            var nearest = new float[LimbSectors];
            for (int k = 0; k < LimbSectors; k++) nearest[k] = float.PositiveInfinity;
            var all = new List<float>(pts.Count);
            var sector = new int[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                var q = pts[i] - centre;
                float x = Vector3.Dot(q, b), y = Vector3.Dot(q, c);
                float r = Mathf.Sqrt(x * x + y * y);
                int k = Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(y, x) + Mathf.PI) / (2f * Mathf.PI) * LimbSectors), 0, LimbSectors - 1);
                if (r < nearest[k]) nearest[k] = r;
                sector[i] = k;
                all.Add(r);
            }
            // 구역마다 살결 위 붙은 옷의 겉
            var outer = (float[])nearest.Clone();
            for (int i = 0; i < pts.Count; i++)
            {
                int k = sector[i];
                if (all[i] <= nearest[k] + clothes && all[i] > outer[k]) outer[k] = all[i];
            }
            var got = new List<float>();
            foreach (var r in outer) if (!float.IsPositiveInfinity(r)) got.Add(r);
            var use = got.Count >= 4 ? got : all;
            use.Sort();
            return use[Mathf.Clamp(Mathf.CeilToInt(LimbQuantile * use.Count) - 1, 0, use.Count - 1)];
        }

        /// <summary>
        /// MeasureHaloAnchor 후 맞으면 필드(haloHeight·haloForward·haloRight·haloRotation·haloRadius)에 넣는다 — Undo 하나("Fit halo to bone").
        /// 인스펙터 '맞추기' 버튼과 같다. 결과를 돌려준다(ok가 false면 아무것도 안 바꿈)
        /// </summary>
        public static HaloFit FitHaloToAnchor(MahjongHalo cfg)
        {
            var fit = MeasureHaloAnchor(cfg);
            if (!fit.ok) return fit;
            UnityEditor.Undo.RecordObject(cfg, "Fit halo to bone");
            cfg.haloHeight = fit.height;
            cfg.haloForward = fit.forward;
            cfg.haloRight = fit.right;
            cfg.haloRotation = fit.rotation;
            cfg.haloRadius = fit.radius;
            UnityEditor.EditorUtility.SetDirty(cfg);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(cfg)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(cfg);
            return fit;
        }

        /// <summary>
        /// 빌드 때 합쳐질 뼈대 읽기(D45c). Booth 옷 대부분은 자기 Armature를 들고 MA Merge Armature로 빌드 때 아바타 뼈대에 합쳐진다 — 씬에선 옷 메시가
        /// 아바타 본과 이름만 같은 다른 Transform에 스킨돼 있어, 그대로 비교하면 옷을 못 센다. 그래서
        /// <list type="bullet">
        /// <item>Merge Armature: 공개 API <c>GetBonesMapping()</c>(MA 1.14.0~)의 (아바타 본, 옷 본) 쌍 + 그 컴포넌트 자리 → mergeTarget — 옷 본은 그 아바타 본과 같은 것(Canon)</item>
        /// <item>Bone Proxy: 그 오브젝트는 <c>target</c> 밑으로 옮겨진다 — 거슬러 오를 때 부모 대신 target(Up)</item>
        /// </list>
        /// 짝이 없는 옷 본(옷에만 있는 PhysBone 등)은 부모를 따라 올라가 짝 있는 본에서 아바타 쪽으로 넘어간다. Merge Armature·Bone Proxy가 없으면 Canon·Up은 그대로(D45b와 같음)
        /// </summary>
        sealed class Rig
        {
            readonly Transform root;
            readonly Dictionary<Transform, Transform> same = new Dictionary<Transform, Transform>();
            readonly Dictionary<Transform, Transform> under = new Dictionary<Transform, Transform>();

            public Rig(Transform avatarRoot)
            {
                root = avatarRoot;
                foreach (var merge in avatarRoot.GetComponentsInChildren<ModularAvatarMergeArmature>(true))
                {
                    var target = merge.mergeTargetObject;
                    if (target == null) continue;
                    if (target.transform != merge.transform) same[merge.transform] = target.transform;
                    var pairs = merge.GetBonesMapping();
                    if (pairs == null) continue;
                    foreach (var (baseBone, mergeBone) in pairs)
                        if (baseBone != null && mergeBone != null && baseBone != mergeBone) same[mergeBone] = baseBone;
                }
                foreach (var proxy in avatarRoot.GetComponentsInChildren<ModularAvatarBoneProxy>(true))
                {
                    var target = proxy.target;
                    if (target != null && target != proxy.transform && !target.IsChildOf(proxy.transform)) under[proxy.transform] = target;
                }
            }

            /// <summary>옷 본이면 짝인 아바타 본(겹 Merge Armature도 따라감), 아니면 그대로</summary>
            public Transform Canon(Transform t)
            {
                for (int i = 0; i < 16 && t != null && same.TryGetValue(t, out var b); i++) t = b;
                return t;
            }

            /// <summary>빌드 뒤의 부모(Canon 한 뒤): Bone Proxy면 target, 아니면 부모</summary>
            public Transform Up(Transform t)
            {
                t = Canon(t);
                if (t == null) return null;
                return under.TryGetValue(t, out var p) ? p : t.parent;
            }

            /// <summary>t부터 아바타 루트 앞까지 빌드 뒤의 조상(자신 포함, 전부 Canon)</summary>
            public IEnumerable<Transform> Chain(Transform t)
            {
                int guard = 0;
                for (t = Canon(t); t != null && t != root && guard++ < 512; t = Canon(Up(t))) yield return t;
            }

            /// <summary>빌드 뒤에 t가 bone이거나 그 밑인가(bone은 Canon 된 본)</summary>
            public bool IsUnder(Transform t, Transform bone)
            {
                foreach (var a in Chain(t)) if (a == bone) return true;
                return false;
            }
        }

        /// <summary>
        /// 고른 본에 붙은 정점(아바타 루트 로컬): 스킨 메시는 skinBone인 본들의 가중치 합 ≥ 0.5(지금 자세로 굽기),
        /// MeshRenderer는 그 자리(Transform)가 meshAt이면 전부. exclude(이 링) 안은 뺀다.
        /// shownOnly: 지금 보이는 렌더러만(켜진 오브젝트·켜진 컴포넌트 — 팔다리, D45c). false면 꺼진 것도(up-most, D41 — 꺼 둔 장식을 기준 본으로 고를 수 있게)
        /// </summary>
        static List<Vector3> BoneVertices(Transform avatarRoot, Transform exclude, System.Func<Transform, bool> skinBone, System.Func<Transform, bool> meshAt, bool shownOnly)
        {
            var pts = new List<Vector3>();
            var toRoot = avatarRoot.worldToLocalMatrix;
            var baked = new Mesh();
            foreach (var renderer in avatarRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.transform.IsChildOf(exclude)) continue;
                if (shownOnly && (!renderer.enabled || !renderer.gameObject.activeInHierarchy)) continue;
                if (renderer is SkinnedMeshRenderer smr)
                {
                    var mesh = smr.sharedMesh;
                    var bones = smr.bones;
                    if (mesh == null || bones == null) continue;
                    var mine = new bool[bones.Length];
                    bool any = false;
                    for (int i = 0; i < bones.Length; i++) any |= mine[i] = bones[i] != null && skinBone(bones[i]);
                    if (!any) continue;
                    var perVertex = mesh.GetBonesPerVertex();
                    var weights = mesh.GetAllBoneWeights();
                    if (perVertex.Length != mesh.vertexCount) continue;
                    smr.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    var m = toRoot * smr.transform.localToWorldMatrix;
                    int w = 0;
                    for (int v = 0; v < perVertex.Length; v++)
                    {
                        float sum = 0f;
                        for (int k = 0; k < perVertex[v]; k++, w++)
                        {
                            var bw = weights[w];
                            if (bw.boneIndex < mine.Length && mine[bw.boneIndex]) sum += bw.weight;
                        }
                        if (sum >= 0.5f && v < verts.Length) pts.Add(m.MultiplyPoint3x4(verts[v]));
                    }
                }
                else if (renderer is MeshRenderer && meshAt(renderer.transform))
                {
                    var mf = renderer.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var m = toRoot * renderer.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
                }
            }
            Object.DestroyImmediate(baked);
            return pts;
        }

        /// <summary>
        /// 켜진 렌더러의 정점(아바타 루트 로컬). 팔(UpperArm 아래) 정점과 exclude 아래는 뺀다.
        /// 팔 판정은 빌드 뒤 뼈대로(Rig, D46): Merge Armature 옷 뼈대의 팔 본에 스킨된 소매, Bone Proxy로 팔에 붙는 것도 팔
        /// </summary>
        static void ForEachBodyVertex(Transform avatarRoot, Animator animator, Transform exclude, System.Action<Vector3> visit)
        {
            var rig = new Rig(avatarRoot);
            var arms = new List<Transform>();
            foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
            {
                var t = animator.GetBoneTransform(b);
                if (t != null) arms.Add(t);
            }

            var toRoot = avatarRoot.worldToLocalMatrix;
            var baked = new Mesh();
            foreach (var renderer in avatarRoot.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled || renderer.transform.IsChildOf(exclude)) continue;

                Vector3[] verts;
                Matrix4x4 m;
                bool[] skip = null;
                if (renderer is SkinnedMeshRenderer smr)
                {
                    if (smr.sharedMesh == null) continue;
                    smr.BakeMesh(baked, true);
                    verts = baked.vertices;
                    m = toRoot * smr.transform.localToWorldMatrix;
                    skip = ArmVertices(smr, rig, arms, verts.Length);
                }
                else if (renderer is MeshRenderer)
                {
                    var mf = renderer.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || OnArm(rig, renderer.transform, arms)) continue;
                    verts = mf.sharedMesh.vertices;
                    m = toRoot * renderer.transform.localToWorldMatrix;
                }
                else continue;

                for (int i = 0; i < verts.Length; i++)
                    if (skip == null || !skip[i]) visit(m.MultiplyPoint3x4(verts[i]));
            }
            Object.DestroyImmediate(baked);
        }

        /// <summary>가장 큰 가중치의 본이 팔(빌드 뒤 UpperArm 아래)인 정점</summary>
        static bool[] ArmVertices(SkinnedMeshRenderer smr, Rig rig, List<Transform> arms, int vertexCount)
        {
            var bones = smr.bones;
            var weights = smr.sharedMesh.boneWeights;
            if (bones == null || bones.Length == 0 || weights.Length != vertexCount)
                return OnArm(rig, smr.transform, arms) ? Filled(vertexCount) : null;

            var armBone = new bool[bones.Length];
            for (int b = 0; b < bones.Length; b++) armBone[b] = bones[b] != null && OnArm(rig, bones[b], arms);
            var skip = new bool[vertexCount];
            for (int i = 0; i < vertexCount; i++) skip[i] = armBone[weights[i].boneIndex0];
            return skip;
        }

        /// <summary>빌드 뒤에 t가 arms 중 하나이거나 그 밑인가 — Merge Armature·Bone Proxy가 없으면 IsChildOf와 같다</summary>
        static bool OnArm(Rig rig, Transform t, List<Transform> arms)
        {
            foreach (var a in rig.Chain(t)) if (arms.Contains(a)) return true;
            return false;
        }

        static bool[] Filled(int n)
        {
            var a = new bool[n];
            for (int i = 0; i < n; i++) a[i] = true;
            return a;
        }
    }
}
