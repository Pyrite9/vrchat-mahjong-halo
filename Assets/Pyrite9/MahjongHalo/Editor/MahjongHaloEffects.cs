using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 이펙트(10-35, 동기화 bit 없음) — 전부 Orbit_Root/Tiles 밑(헤일로일 때 1인칭 HeadChop으로 같이 숨는다, 링 크기를 따라간다):
    /// `FX_Trail`(금가루 — 패 표면에서 늘 조금씩, 링 틀(Tiles — 공전하지 않는다)에 남는다), `FX_Burst`(반짝이 터짐 — GameObject를 끄고 켜면 Play On Awake로 다시 터진다:
    /// 역만 전환·모으기 도착·헤일로 ↔ 허리 전환·링을 켤 때),
    /// `FX_HaloTails`(헤일로일 때만 패마다 공전 길을 따라 뒤로 이어지는 꼬리, D39·10-44 — Tile_k/FX_Tail 본에 스킨된 띠.
    /// 같은 메시에 있던 패 후광 판(D35)은 D40·10-49에서 뺐다),
    /// `FX_WinRipple`(화료패가 내려앉을 때 패 면에서 퍼지는 큰 고리 하나, 10-80 — 반짝이 터짐 + 화료일 때 하나. 화료패 슬롯이 하나면 그 Tile_k 밑,
    /// 여럿이면 Tiles 밑에서 VRC Parent Constraint가 화료패를 따라간다).
    /// 파티클은 Trails·Collision·Noise 모듈을 쓰지 않는다(Performance 랭크). 머티리얼은 빌드 때 메모리로(SDK `VRChat/Mobile/Particles/Additive`) —
    /// NDMF가 빌드 끝에 저장한다. 길이는 Orbit_Root 로컬(= 아바타 루트 로컬, Hips 높이 h 단위) — scalingMode Hierarchy라 루트·헤일로 스케일을 따라간다
    /// </summary>
    public static class MahjongHaloEffects
    {
        public const string TrailName = "FX_Trail", BurstName = "FX_Burst", TailMeshName = "FX_HaloTails"; // 화료패 별빛(Tile_k/FX_Flash)은 D36에서, 패 후광(FX_HaloAura)은 D40에서 뺐다
        /// <summary>꼬리 본(D39) — Tiles/…/Tile_k/FX_Tail. 패를 따라가고(자식), 회전은 링 중심(Pivot)을 보게 해서 자전을 따르지 않는다 —
        /// 자전 축이 Vertical·FaceOutFlip이면 움직임 클립의 회전 곡선(D50, TailsTurnByClip), 아니면 Aim Constraint(D39)</summary>
        public const string TailName = "FX_Tail";

        /// <summary>
        /// 꼬리 본을 움직임 클립이 돌린다(D50): 슬롯 회전이 세로축 하나(Ry)뿐인 자전(Vertical·FaceOutFlip)이면 Aim과 같은 회전을 오일러 곡선으로 정확히 쓸 수 있어
        /// Aim Constraint를 두지 않는다(Constraint −슬롯 수). FaceNormal·Tumble은 슬롯 회전이 두 축이라 Aim 그대로
        /// </summary>
        public static bool TailsTurnByClip(MahjongHalo cfg) => cfg.spinAxis == MahjongSpinAxis.Vertical || cfg.spinAxis == MahjongSpinAxis.FaceOutFlip;
        /// <summary>
        /// 반짝이 터짐을 다시 켜는 레이어마다 자기 래퍼(Tiles/FX_BurstSet/FX_BurstGather/FX_BurstMode/FX_Burst) — 아바타가 Write Defaults 켬이면
        /// 한 오브젝트를 여러 레이어가 쓸 때 위 레이어가 기본값(켬)으로 덮어 아래 레이어의 끔→켬이 사라진다. 조상 하나만 껐다 켜도 파티클은 다시 터진다
        /// </summary>
        public const string BurstSetName = "FX_BurstSet", BurstGatherName = "FX_BurstGather", BurstModeName = "FX_BurstMode", BurstWinName = "FX_BurstWin";
        public const string ShaderName = "VRChat/Mobile/Particles/Additive";

        /// <summary>
        /// 화료 파동(10-80, 관리자 "화료시 플립하고 착지하면 파동 생기게"): 파티클 시스템 하나 FX_WinRipple — 패 면(두께 축이 법선)에 놓인 큰 고리 하나가
        /// 패 높이 s의 RippleStart배 지름에서 RippleEnd배로 빠르게 퍼지며 사라진다(RippleLife s, 로컬 시뮬레이션이라 패의 작은 튐을 따라간다).
        /// 화료패 슬롯(세트마다 다르다 — 14장 = 13, 18장 = 17)이 하나면 Tile_k 밑, 여럿이면 Tiles 밑에 두고 VRC Parent Constraint(소스 = 그 슬롯들의 Tile_k)를
        /// Pop k·Shown k가 고른다(소스 가중치) — 슬롯마다 시스템을 두면 파티클·머티리얼 슬롯이 슬롯 수만큼 늘어서.
        /// 오브젝트는 꺼 둔 채로 굽고 화료 Pop k 클립이 내려앉는 때(WinLandAt) 켠다(Play On Awake) — Shown k가 켬을 이어 받는다(Write Defaults 켬에서 끝까지 보이게).
        /// 고리 텍스처는 빌드 때 메모리로 그린다(RippleTexture — 자작, NDMF가 저장)
        /// </summary>
        public const string RippleName = "FX_WinRipple";
        public const float RippleLife = 0.55f, RippleStart = 0.9f, RippleEnd = 7.5f;
        const int RippleMax = 1, RippleTextureSize = 128;

        /// <summary>
        /// Android(Quest) 빌드 대상인가 — 그렇다면 이펙트를 만들지 않는다(Quest 랭크는 파티클 하나로 Poor, 모바일 기본 설정이 Poor를 숨긴다).
        /// 시험은 이 판정을 바꿔 끼운다(EditorUserBuildSettings를 바꾸지 않고)
        /// </summary>
        public static System.Func<bool> AndroidTarget = () => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;

        // 파티클 수(maxParticles) — 빌드와 인스펙터가 같은 식을 쓴다. amount = 양 배율
        /// <summary>메뉴 '화려하게'의 양</summary>
        public const float LavishAmount = 2f;
        internal static float TrailRate(float amount) => 18f * amount;
        static int TrailMax(float amount) => Mathf.CeilToInt(TrailRate(amount) * 1.8f) + 8;
        internal static short BurstCount(float amount) => (short)Mathf.Max(8, Mathf.RoundToInt(60f * amount));
        static int BurstMax(float amount) => BurstCount(amount) + 8;
        /// <summary>
        /// maxParticles를 잡는 양 — 단계 메뉴가 있으면 '화려하게'(양 2)를 담을 자리까지(fx-menu-design 3-2). Performance 랭크는 maxParticles 합을 센다
        /// </summary>
        static float MaxAmount(MahjongHalo cfg) => cfg.HasFxMenuLevel ? Mathf.Max(cfg.fxAmount, LavishAmount) : cfg.fxAmount;

        /// <summary>이 설정이 만드는 파티클 시스템들의 maxParticles 합</summary>
        public static int MaxParticles(MahjongHalo cfg)
            => (cfg.fxTrail ? TrailMax(MaxAmount(cfg)) : 0) + (cfg.fxBurst ? BurstMax(MaxAmount(cfg)) : 0) + RippleCount(cfg) * RippleMax;

        /// <summary>화료 파동 파티클 시스템 수(10-80) — 반짝이 터짐 + 화료가 있으면 1</summary>
        public static int RippleCount(MahjongHalo cfg) => cfg.fxBurst && cfg.HasWin ? 1 : 0;

        // 꼬리(D39, 10-44·10-46) 모양 — 패 면(접선 × 링 법선)과 같은 면의 세로 띠 하나가 공전 호를 따라간다(관리자 "평면 방향 일치" → "또렷하게로 확정"),
        // 길이 방향 TailSegments 마디. 반폭 = 패 반높이 × TailWidth × (1 − u)^TailTaper, 알파 = TailAlpha × fxTailOpacity(D40) × (1 − u)^TailFade(u = 꼬리 위치 0 → 1) —
        // 단면은 가장자리까지 같은 알파(정점 둘, 또렷한 가장자리: 패 실루엣이 늘어난 띠). 패를 지나는 자리(자기 패 중심 = 0, 뒤 패 = 간격의 정수배)에선
        // 패가 자전하며 차지하는 원(반지름 = 패 반폭) 안에서 알파를 0으로 — 꼬리가 패를 뚫고 지나가 패 면 위에 얼룩처럼 그려지지 않게(10-44 둘째 시안).
        // TailClear 안쪽 0, TailClearSoft까지 부드럽게(× 패 반폭)
        public const int TailSegments = 8;
        public const float TailWidth = 1f, TailTaper = 1f, TailAlpha = 0.9f, TailFade = 1.2f, TailClear = 0.6f, TailClearSoft = 1.05f;
        /// <summary>
        /// 허리 꼬리(D42, 2026-12-16): 헤일로 꼬리와 같은 메시(FX_HaloTails)·같은 꼬리 본에 허리 반지름의 띠를 더하고, 헤일로 띠·허리 띠를 둘 다 가진 메시는
        /// 이 BlendShape로 바꾼다 — 0 = 헤일로 띠 펼침·허리 띠 접힘(꼬리 본 원점 한 점), 100 = 거꾸로. 모드 클립(화려하게 쪽 상태)이 쓴다(전환 중엔 m_IsActive처럼 계단)
        /// </summary>
        public const string WaistShapeName = "Waist";

        /// <summary>컨트롤러가 켜고 끄는 경로(Animator = 아바타 루트 기준). 없으면 null·빈 목록</summary>
        public class Rig
        {
            /// <summary>세트 레이어·모으기 레이어·헤일로 모드 레이어가 껐다 켜는 래퍼(셋 다 같은 파티클)</summary>
            public string burstSetPath, burstGatherPath, burstModePath;
            /// <summary>화료 레이어(D55)가 껐다 켜는 래퍼 — 화료가 없으면 null</summary>
            public string burstWinPath;
            /// <summary>화료 파동(10-80): 오브젝트 경로(Tile_k/FX_WinRipple 또는 Tiles/FX_WinRipple). 없으면 null</summary>
            public string ripplePath;
            /// <summary>파동이 따라가는 화료패 슬롯들 — 여럿이면 Parent Constraint 소스 j = rippleSlots[j]</summary>
            public List<int> rippleSlots;
            /// <summary>파동의 Parent Constraint 수(슬롯이 여럿이면 1)</summary>
            public int rippleConstraints;
            /// <summary>슬롯 k의 파동 소스 번호 — 파동이 없거나 그 슬롯이 아니면 −1</summary>
            public int RippleSource(int k) => ripplePath == null || rippleSlots == null ? -1 : rippleSlots.IndexOf(k);
            /// <summary>꼬리 메시(Tiles/FX_HaloTails) — 헤일로 모드 레이어가 켜고 끄고, 단계 '끔'이 렌더러를 끈다. 없으면 null</summary>
            public string tailMeshPath;
            /// <summary>꼬리 메시에 든 띠 — 헤일로 띠(헤일로가 있고 fxHaloTail), 허리 띠(HasWaistTail, D42). 둘 다면 tailShape(BlendShape 이름)로 바꾼다</summary>
            public bool haloTails, waistTails;
            /// <summary>헤일로 띠 ↔ 허리 띠 BlendShape 이름(WaistShapeName) — 두 띠가 다 있을 때만, 아니면 null</summary>
            public string tailShape;
            /// <summary>허리 띠의 삼각형 수(tailTriangles에 들어 있음 — 헤일로 띠와 같이 세는 몫)</summary>
            public int waistTailTriangles;
            /// <summary>꼬리 본 경로(슬롯마다, Tiles/Tile_k/FX_Tail) — 모으기 레이어가 패가 아치로 날아가는 동안 스케일을 0으로. 꼬리가 없으면 null</summary>
            public List<string> tailPaths;
            /// <summary>이펙트 메뉴 레이어가 쓰는 파티클 시스템 경로 — 금가루·터짐(FX_Burst 자체), 없으면 null</summary>
            public string trailPath, burstPath;
            public bool Burst => burstModePath != null;
            /// <summary>파티클 시스템 경로 전부(금가루·터짐) — 단계 메뉴의 렌더러 켜짐</summary>
            public IEnumerable<string> ParticlePaths
            {
                get
                {
                    if (trailPath != null) yield return trailPath;
                    if (burstPath != null) yield return burstPath;
                    if (ripplePath != null) yield return ripplePath;
                }
            }
            /// <summary>이펙트가 하나라도 만들어졌다(Android·텍스처 없음이면 거짓)</summary>
            public bool Any => particleSystems + skinnedMeshes > 0;
            /// <summary>skinnedMeshes = 꼬리 메시(SkinnedMeshRenderer, Performance 랭크의 Skinned Meshes에 +1),
            /// tailTriangles = 그 메시의 삼각형 수, tailConstraints = 꼬리 본의 Aim Constraint 수(D50 — 움직임 클립이 돌리면 0, 아니면 늘어난 본 수)</summary>
            public int particleSystems, skinnedMeshes, maxParticles, tailTriangles, tailConstraints;
            /// <summary>꼬리 본 회전을 움직임 클립이 쓴다(D50, TailsTurnByClip) — 컨트롤러가 tailPaths에 회전 곡선을 넣는다</summary>
            public bool tailsByClip;
            public bool trail;
            /// <summary>Android 빌드 대상이라 뺐다</summary>
            public bool android;
            /// <summary>Performance 랭크의 Material Slots — 렌더러마다 센다(파티클 시스템 하나 = 1, 같은 머티리얼이어도)</summary>
            public int Slots => particleSystems + skinnedMeshes;
            public readonly List<Object> assets = new List<Object>(); // 미리보기가 저장할 메모리 객체(머티리얼·메시)

            public int Materials => assets.FindAll(a => a is Material).Count;
        }

        /// <param name="rootPath">Animator에서 Orbit_Root까지</param>
        /// <param name="haloPrecessScale">헤일로가 있으면 헤일로일 때 Precess 스케일, 없으면 0 — 헤일로 꼬리는 헤일로가 있을 때만(크기는 빌드 때 헤일로 자세에서 잰다).
        /// 허리 꼬리(HasWaistTail, D42)는 헤일로와 상관없이 허리 Precess 스케일 1로</param>
        public static Rig Build(MahjongHalo cfg, MahjongHaloBuilder.Result r, MahjongHaloBuilder.OrbitMetrics m, string rootPath, float haloPrecessScale,
            StringBuilder log)
        {
            var rig = new Rig();
            // 허리 꼬리(D42)는 헤일로가 없어도 되고, 이펙트 단계 메뉴가 있을 때만('화려하게'에서만 보인다)
            bool haloTail = cfg.fxHaloTail && haloPrecessScale > 0f, waistTail = cfg.HasWaistTail;
            bool tail = haloTail || waistTail, ripple = RippleCount(cfg) > 0;
            if (!(cfg.fxTrail || cfg.fxBurst || tail)) return rig;
            if (AndroidTarget != null && AndroidTarget())
            {
                rig.android = true;
                log?.AppendLine($"{cfg.name}: effects left out — Android build target");
                return rig;
            }
            var shader = Shader.Find(ShaderName) ?? Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null)
            {
                log?.AppendLine($"WARN {cfg.name}: shader '{ShaderName}' not found — effects left out");
                return rig;
            }
            string tiles = rootPath + "/" + MahjongHaloBuilder.TilesName;
            float h = m.h;

            Material spark = null;
            if (cfg.fxTrail || cfg.fxBurst)
            {
                if (cfg.fxSparkTexture == null)
                    log?.AppendLine($"WARN {cfg.name}: no spark texture (Mahjong Preset) — the sparkle effects left out");
                else
                {
                    spark = new Material(shader) { name = "MahjongHalo_Spark", mainTexture = cfg.fxSparkTexture };
                    rig.assets.Add(spark);
                }
            }

            if (spark != null && r.items != null)
            {
                if (cfg.fxTrail)
                {
                    Trail(cfg, r, spark, h);
                    rig.trail = true;
                    rig.trailPath = tiles + "/" + TrailName;
                    rig.particleSystems++;
                    rig.maxParticles += TrailMax(MaxAmount(cfg));
                }
                if (cfg.fxBurst)
                {
                    Burst(cfg, r, spark, h);
                    rig.burstSetPath = tiles + "/" + BurstSetName;
                    rig.burstGatherPath = rig.burstSetPath + "/" + BurstGatherName;
                    rig.burstModePath = rig.burstGatherPath + "/" + BurstModeName;
                    // 화료(D55): 래퍼 하나 더(FX_BurstWin) — 화료 레이어가 화료패가 내려앉는 순간 껐다 켠다
                    rig.burstWinPath = cfg.HasWin ? rig.burstModePath + "/" + BurstWinName : null;
                    rig.burstPath = (rig.burstWinPath ?? rig.burstModePath) + "/" + BurstName;
                    rig.particleSystems++;
                    rig.maxParticles += BurstMax(MaxAmount(cfg));
                }
            }
            if (ripple && r.tiles != null)
            {
                var tex = RippleTexture();
                var mat = new Material(shader) { name = "MahjongHalo_WinRipple", mainTexture = tex };
                rig.assets.Add(tex);
                rig.assets.Add(mat);
                var slots = MahjongHaloBuilder.WinSlots(cfg).Where(k => k >= 0 && k < r.tiles.Length && r.tiles[k] != null).ToList();
                if (slots.Count > 0)
                {
                    var go = Ripple(cfg, slots.Select(k => r.tiles[k]).ToList(), r.tilesRoot, mat, cfg.itemSize * h);
                    rig.ripplePath = slots.Count == 1 ? rootPath + "/" + MahjongHaloBuilder.TilePath(cfg, slots[0]) + "/" + RippleName : tiles + "/" + RippleName;
                    rig.rippleSlots = slots;
                    rig.rippleConstraints = go.GetComponent<VRCParentConstraint>() != null ? 1 : 0;
                    rig.particleSystems++;
                    rig.maxParticles += RippleMax;
                }
            }
            if (tail)
            {
                if (cfg.sharedMesh == null || r.tiles == null || r.tiles.Length == 0)
                    log?.AppendLine($"WARN {cfg.name}: no tile mesh — the tails left out");
                else
                {
                    // 셰이더(Additive)에 색 프로퍼티가 없어 색은 정점 색 = fxColor, 텍스처 없음(셰이더 기본 흰색). 색 메뉴(머티리얼 바꿔 끼우기)는 D44에서 뺐다
                    var mat = new Material(shader) { name = "MahjongHalo_HaloTails" };
                    rig.assets.Add(mat);
                    var mesh = Tails(cfg, r, m, Pivot(r), haloTail ? haloPrecessScale : 0f, waistTail, mat, out int tailTriangles, out int waistTriangles);
                    rig.assets.Add(mesh);
                    rig.tailMeshPath = tiles + "/" + TailMeshName;
                    rig.haloTails = haloTail;
                    rig.waistTails = waistTail;
                    rig.tailShape = haloTail && waistTail ? WaistShapeName : null;
                    int n = r.tiles.Length;
                    rig.tailTriangles = tailTriangles;
                    rig.waistTailTriangles = waistTriangles;
                    rig.tailsByClip = TailsTurnByClip(cfg);
                    rig.tailConstraints = rig.tailsByClip ? 0 : n;
                    rig.tailPaths = new List<string>();
                    for (int k = 0; k < n; k++) rig.tailPaths.Add(rootPath + "/" + MahjongHaloBuilder.TilePath(cfg, k) + "/" + TailName);
                    rig.skinnedMeshes++;
                }
            }
            return rig;
        }

        /// <summary>공전만 하는 본(Precess/Tilt/Pivot — 자전·출렁임은 그 밑 Slot_k), 중심 = 링 중심</summary>
        static Transform Pivot(MahjongHaloBuilder.Result r) => r.pivot;

        /// <summary>
        /// 꼬리 본(D39): Tile_k 밑 FX_Tail — 위치는 패를 따라가고(출렁임·세트 자리·숨김 스케일 0·1인칭 HeadChop까지 그대로),
        /// 회전은 VRC Aim Constraint가 +Z를 링 중심(Pivot)으로, +Y를 Pivot의 위(링 법선)로 — 패 자전(FaceOutFlip 뒤집기·Vertical 돌기)을 따르지 않는다.
        /// 지금(빌드 때) 회전도 같은 값으로 둔다(바인드포즈·쉬는 회전).
        /// aim이 거짓이면(D50, TailsTurnByClip) Constraint 없이 — 같은 회전을 움직임 클립이 쓴다(MahjongHaloBuilder.AddTailCurves)
        /// </summary>
        static Transform TailBone(Transform tile, Transform pivot, bool aim)
        {
            var bone = Child(TailName, tile).transform;
            var up = pivot.up;
            var toCentre = Vector3.ProjectOnPlane(pivot.position - tile.position, up);
            if (toCentre.sqrMagnitude < 1e-12f) toCentre = Vector3.ProjectOnPlane(-tile.forward, up);
            bone.rotation = Quaternion.LookRotation(toCentre, up);
            if (!aim) return bone;
            var c = bone.gameObject.AddComponent<VRCAimConstraint>();
            c.Sources.Add(new VRCConstraintSource(pivot, 1f));
            c.AimAxis = Vector3.forward;
            c.UpAxis = Vector3.up;
            c.WorldUp = VRCConstraintBase.WorldUpType.ObjectRotationUp;
            c.WorldUpTransform = pivot;
            c.WorldUpVector = Vector3.up;
            c.RotationAtRest = bone.localEulerAngles;
            c.RotationOffset = Vector3.zero;
            c.AffectsRotationX = c.AffectsRotationY = c.AffectsRotationZ = true;
            c.Locked = true;
            c.IsActive = true;
            return bone;
        }

        static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static ParticleSystem NewSystem(GameObject go, Material mat, bool loop, float duration, int max)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // duration은 멈춘 상태에서만 바꿀 수 있다
            var main = ps.main;
            main.duration = duration;
            main.loop = loop;
            main.playOnAwake = true;
            main.prewarm = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = max;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 0.5f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return ps;
        }

        static ParticleSystem.MinMaxGradient Tint(MahjongHalo cfg)
            => new ParticleSystem.MinMaxGradient(cfg.fxColor, TintLight(cfg.fxColor));

        /// <summary>파티클 두 색 중 밝은 쪽 = 색과 흰색 60% 섞은 것</summary>
        internal static Color TintLight(Color c) => Color.Lerp(c, Color.white, 0.6f);

        static void Fade(ParticleSystem ps, float inAt, float peakUntil)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inAt), new GradientAlphaKey(1f, peakUntil), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        static void Shrink(ParticleSystem ps, params Keyframe[] keys)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
        }

        static void FromItems(ParticleSystem ps, MahjongHaloBuilder.Result r)
        {
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            sh.skinnedMeshRenderer = r.items;
            sh.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            sh.useMeshColors = false;
        }

        /// <summary>
        /// 금가루: 패 표면에서 늘 조금씩, 링 틀에 남아 천천히 떠오르며 사라진다.
        /// 시뮬레이션은 Local(10-91) — World면 뿌려진 입자가 이미터 스케일을 안 따라가서, 헤일로일 때 1인칭 HeadChop(FX_Trail 0)으로 숨지 않고
        /// 착용자 눈앞에 보였다. Local + Hierarchy 스케일이면 HeadChop 0에 입자째 줄어든다. Tiles는 공전하지 않으니(패만 슬롯을 따라 돈다) 패가 지나간 자리에 남는 건 같다
        /// </summary>
        static void Trail(MahjongHalo cfg, MahjongHaloBuilder.Result r, Material mat, float h)
        {
            float rate = TrailRate(cfg.fxAmount);
            var ps = NewSystem(Child(TrailName, r.tilesRoot), mat, true, 5f, TrailMax(MaxAmount(cfg)));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.02f * h);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f * h, 0.012f * h);
            main.startColor = Tint(cfg);
            main.gravityModifier = -0.008f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // 10-91: 1인칭 HeadChop으로 숨게(위 설명)
            var em = ps.emission;
            em.rateOverTime = rate;
            FromItems(ps, r);
            Fade(ps, 0.15f, 0.55f);
            Shrink(ps, new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        }

        /// <summary>반짝이 터짐: 패 표면에서 바깥(법선)으로 튀었다 느려지며 사라진다. 다시 켜면 다시 터진다(Play On Awake)</summary>
        static GameObject Burst(MahjongHalo cfg, MahjongHaloBuilder.Result r, Material mat, float h)
        {
            short n = BurstCount(cfg.fxAmount);
            var wrap = Child(BurstModeName, Child(BurstGatherName, Child(BurstSetName, r.tilesRoot).transform).transform);
            if (cfg.HasWin) wrap = Child(BurstWinName, wrap.transform);
            var go = Child(BurstName, wrap.transform);
            var ps = NewSystem(go, mat, false, 1f, BurstMax(MaxAmount(cfg)));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f * h, 0.25f * h);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f * h, 0.03f * h);
            main.startColor = Tint(cfg);
            main.gravityModifier = -0.01f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // 10-91: 금가루와 같은 까닭(헤일로일 때 1인칭 눈앞에서 터지지 않게)
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, n) });
            FromItems(ps, r);
            var sh = ps.shape;
            sh.randomDirectionAmount = 0.35f;
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.drag = 2.5f;
            Fade(ps, 0.04f, 0.4f);
            Shrink(ps, new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            return go;
        }

        /// <summary>
        /// 화료 파동(10-80), 꺼 둔 채로. 화료패(tiles)가 하나면 그 Tile_k 밑, 여럿이면 tilesRoot 밑에 VRC Parent Constraint(소스 j = tiles[j], 가중치 처음 것만 1 —
        /// 화료 레이어가 고른다). 고리는 패 면에 — 회전 = +Z를 패 메시의 두께 축으로(렌더 정렬 Local; Constraint면 소스 회전 오프셋으로),
        /// 크기 = 패 높이 s 단위. 큰 고리 하나가 지름 RippleStart·s → RippleEnd·s로 처음에 빠르게(ease-out) 퍼지고, 밝기는 금방 올랐다가 끝까지 천천히 사라진다
        /// (처음엔 0.12 s 간격 두 겹·4.2·s·0.6 s였다가 관리자 "파문이 큰 파동 한번"으로 하나로(0.9 s), "디졸브 빠르게"로 0.55 s)
        /// </summary>
        static GameObject Ripple(MahjongHalo cfg, List<Transform> tiles, Transform tilesRoot, Material mat, float s)
        {
            var face = Quaternion.identity;
            if (cfg.sharedMesh != null)
            {
                var e = cfg.sharedMesh.bounds.extents;
                int ax = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2; // 두께 축 = 패 면의 법선
                face = ax == 0 ? Quaternion.Euler(0f, 90f, 0f) : ax == 1 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            }
            var go = Child(RippleName, tiles.Count == 1 ? tiles[0] : tilesRoot);
            go.SetActive(false);
            if (tiles.Count == 1) go.transform.localRotation = face;
            else
            {
                go.transform.SetPositionAndRotation(tiles[0].position, tiles[0].rotation * face);
                var c = go.AddComponent<VRCParentConstraint>();
                for (int j = 0; j < tiles.Count; j++)
                {
                    var src = new VRCConstraintSource(tiles[j], j == 0 ? 1f : 0f);
                    src.ParentPositionOffset = Vector3.zero;
                    src.ParentRotationOffset = face.eulerAngles;
                    c.Sources.Add(src);
                }
                c.PositionAtRest = go.transform.localPosition;
                c.RotationAtRest = go.transform.localEulerAngles;
                c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true;
                c.AffectsRotationX = c.AffectsRotationY = c.AffectsRotationZ = true;
                c.Locked = true;
                c.IsActive = true;
            }
            var ps = NewSystem(go, mat, false, 1f, RippleMax);
            var main = ps.main;
            main.startLifetime = RippleLife;
            main.startSpeed = 0f;
            main.startSize = RippleStart * s;
            main.startRotation = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(TintLight(cfg.fxColor));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var sh = ps.shape;
            sh.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            float k0 = RippleStart / RippleEnd;
            size.size = new ParticleSystem.MinMaxCurve(RippleEnd / RippleStart,
                new AnimationCurve(new Keyframe(0f, k0, 2.4f * (1f - k0), 2.4f * (1f - k0)), new Keyframe(1f, 1f, 0f, 0f)));
            Fade(ps, 0.05f / RippleLife, 0.16f / RippleLife); // 0.05 s에 다 밝아지고 0.16 s부터 끝(0.55 s)까지 사라진다 — 관리자 "디졸브 빠르게"(전엔 0.9 s 중 0.18 s부터)
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.alignment = ParticleSystemRenderSpace.Local;
            rend.maxParticleSize = 2f;
            return go;
        }

        /// <summary>고리 텍스처(10-80): 반지름 0.84(가장자리 = 1)의 밝은 선 + 안쪽으로 옅은 잔광, 바깥은 0. 흰색에 밝기 = 알파(Additive)</summary>
        static Texture2D RippleTexture()
        {
            int n = RippleTextureSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "MahjongHalo_WinRipple", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            const float ring = 0.84f, core = 0.045f, glow = 0.16f, glowAmount = 0.3f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, w = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + w * w);
                    float c = Mathf.Exp(-(d - ring) * (d - ring) / (core * core));
                    if (d < ring) c += glowAmount * Mathf.Exp(-(ring - d) / glow);
                    c *= Mathf.Clamp01((0.99f - d) / 0.04f);
                    byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(c) * 255f);
                    px[y * n + x] = new Color32(b, b, b, b);
                }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            // 밉이 있는 생성 텍스처에 Mip Streaming이 꺼져 있으면 NDMF CheckMipStreamingPass가 빌드마다 경고한다(10-84, 유저 평가 버그 1 — 뒤쪽 층 텍스처와 같은 처리)
            var so = new SerializedObject(tex);
            var streaming = so.FindProperty("m_StreamingMipmaps");
            if (streaming != null) { streaming.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            return tex;
        }

        /// <summary>
        /// 꼬리(D39, 10-44·10-46): SkinnedMesh 하나(Tiles/FX_HaloTails, Items처럼 Tiles 밑 원점)에 패마다 꼬리 띠 하나 — 본 Tile_k/FX_Tail(TailBone)에 가중치 1.
        /// 꼬리 본 로컬: +Z = 링 중심 쪽, +Y = 링 법선, +X = 접선. 링 중심까지 거리 R = 슬롯 Slot_k의 Pivot 로컬 수평 거리 × 헤일로일 때 Precess 스케일
        /// (꼬리 본·패는 Orbit_Root 스케일만, Pivot은 거기에 Precess 스케일을 더 받는다. 빌드 때 자세에서 재면 Precess가 아직 1이라 틀린다 — 꼬리는 헤일로일 때만 보인다),
        /// 공전 방향 dir(시계 +1)일 때 φ만큼 지나온 자리 = (dir·R sin φ, 0, R(1 − cos φ)) — 링 중심을 도는 호라 공전 길과 겹친다.
        /// φ = 0 … fxTailLength × 360°/기본 세트 패 수. 띠 하나(폭 = 본 Y = 링 법선) — 패 면과 같은 면(패 자리의 반지름이 법선)이라 위에서 보면 가는 선.
        /// 단면은 정점 둘(가장자리까지 알파 TailAlpha·fxTailOpacity·(1 − u)^TailFade — 또렷한 가장자리).
        /// UV는 전부 (0.5, 0.5) — 텍스처가 없어(셰이더 기본 흰색) 모양·흐려짐은 정점 위치·알파로.
        /// 패 시작점(u = 0)은 패 중심 — 패 몸통이 가려 패 가장자리에서 나오는 것처럼 보인다. 숨긴 패(스케일 0)는 바인드포즈를 구하는 동안만 스케일 1.
        /// 정점 색 = fxColor. (D35 패 후광 판은 D40·10-49에서 뺐다 — 이 메시는 꼬리만)
        /// 허리 꼬리(D42, 2026-12-16): waist면 같은 꼬리 본에 허리 반지름의 띠를 하나 더 — R = 슬롯 수평 거리 × 1(허리 모드의 Precess 스케일),
        /// 길이·진하기는 fxWaistTailLength·fxWaistTailOpacity. 모양·지움·단면은 헤일로 띠와 같은 식(꼬리 본 단위가 두 모드에서 같아 폭·패 반폭도 같다).
        /// 두 띠가 다 있으면 기본 모양 = 헤일로 띠 펼침 + 허리 띠 접힘(정점 전부 꼬리 본 원점 — 넓이 0이라 안 그려진다), BlendShape WaistShapeName 100 = 거꾸로.
        /// 정점 순서는 패마다 헤일로 띠 → 허리 띠라 허리 꼬리를 끈 빌드는 지금(D41)과 같다
        /// </summary>
        static Mesh Tails(MahjongHalo cfg, MahjongHaloBuilder.Result r, MahjongHaloBuilder.OrbitMetrics m, Transform pivot, float haloPrecessScale, bool waist, Material mat,
            out int tailTriangles, out int waistTriangles)
        {
            var go = Child(TailMeshName, r.tilesRoot);
            var mt = go.transform;
            float scale = cfg.itemSize * m.h;
            var e = cfg.sharedMesh.bounds.extents;
            int ax = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2; // 두께 축
            float hx = e[(ax + 1) % 3], hy = e[(ax + 2) % 3];

            int n = r.tiles.Length;
            bool halo = haloPrecessScale > 0f;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var col = new List<Color>();
            var bw = new List<BoneWeight>();
            var tri = new List<int>();
            var isWaist = new List<bool>();    // 정점이 허리 띠인가(BlendShape용)
            var origin = new List<Vector3>();  // 그 정점의 꼬리 본 원점(메시 공간) — 접힌 띠가 모이는 곳
            var bones = new Transform[n];
            var bindposes = new Matrix4x4[n];
            var c = cfg.fxColor;
            float dir = cfg.clockwise ? 1f : -1f;
            float w0 = TailWidth * hy * scale; // 꼬리 본 = 패 자식(스케일 1)이라 패 로컬과 같은 단위
            float hw = hx * scale;             // 패 반폭(같은 단위) — 자전하는 패가 차지하는 원의 반지름
            int n0 = Mathf.Max(1, MahjongHaloBuilder.DefaultCount(cfg));

            // 띠 하나 — 꼬리 본 k, 링 중심까지 R(꼬리 본 단위), 길이(× 패 간격)·진하기. 돌려주는 값 = 삼각형 수
            int Strip(int k, Matrix4x4 boneToMesh, float R, float length, float opacity, bool waistStrip)
            {
                float arc = length * 2f * Mathf.PI / Mathf.Max(1, MahjongHaloBuilder.DefaultCount(cfg));
                float alpha0 = TailAlpha * Mathf.Clamp(opacity, 0.1f, 1f);
                var at = boneToMesh.MultiplyPoint3x4(Vector3.zero);
                // 꼬리를 따라 자리(호 길이 d): 고르게 TailSegments 마디 + 패를 지나는 자리 앞뒤(지움 가장자리)
                float len = R * arc, sp = R * 2f * Mathf.PI / n0;
                var ds = new List<float>();
                for (int i = 0; i <= TailSegments; i++) ds.Add(len * i / TailSegments);
                for (int j = 0; j * sp < len + TailClearSoft * hw; j++)
                    foreach (float o in new[] { -TailClearSoft, -TailClear, TailClear, TailClearSoft })
                    {
                        float d = j * sp + o * hw;
                        if (d > 0f && d < len) ds.Add(d);
                    }
                ds.Sort();
                for (int i = ds.Count - 1; i > 0; i--) if (ds[i] - ds[i - 1] < 1e-5f * Mathf.Max(len, 1e-4f)) ds.RemoveAt(i);
                float Clear(float d)
                {
                    float a = 1f;
                    for (int j = 0; j * sp < d + TailClearSoft * hw; j++)
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TailClear * hw, TailClearSoft * hw, Mathf.Abs(d - j * sp)));
                    return a;
                }
                int a0 = v.Count;
                foreach (float d in ds)
                {
                    float u = len > 0f ? d / len : 0f, phi = u * arc;
                    var p = new Vector3(dir * R * Mathf.Sin(phi), 0f, R * (1f - Mathf.Cos(phi)));
                    float w = w0 * Mathf.Pow(1f - u, TailTaper);
                    var cj = c;
                    cj.a = alpha0 * Mathf.Pow(1f - u, TailFade) * Clear(d);
                    foreach (float side in new[] { -1f, 1f }) // 링 법선 쪽 위아래 가장자리
                    {
                        v.Add(boneToMesh.MultiplyPoint3x4(p + Vector3.up * (side * w)));
                        uv.Add(new Vector2(0.5f, 0.5f));
                        col.Add(cj);
                        bw.Add(new BoneWeight { boneIndex0 = k, weight0 = 1f });
                        isWaist.Add(waistStrip);
                        origin.Add(at);
                    }
                }
                int t = 0;
                for (int i = 0; i < ds.Count - 1; i++)
                {
                    int q0 = a0 + 2 * i;
                    tri.AddRange(new[] { q0, q0 + 1, q0 + 3, q0, q0 + 3, q0 + 2 });
                    t += 2;
                }
                return t;
            }

            tailTriangles = waistTriangles = 0;
            for (int k = 0; k < n; k++)
            {
                var tile = r.tiles[k];
                var rest = tile.localScale;
                tile.localScale = Vector3.one;
                var bone = TailBone(tile, pivot, !TailsTurnByClip(cfg));
                bones[k] = bone;
                bindposes[k] = bone.worldToLocalMatrix * mt.localToWorldMatrix;
                var boneToMesh = mt.worldToLocalMatrix * bone.localToWorldMatrix;
                // 슬롯(Pivot 자식)의 로컬 자리로 — 편집 중인 빌드에선 Constraint가 돌지 않아 Tile 월드 자리는 헤일로 스케일 전 그대로다
                var slotAt = r.slots[k].localPosition;
                float flat = new Vector2(slotAt.x, slotAt.z).magnitude;
                if (halo) tailTriangles += Strip(k, boneToMesh, flat * haloPrecessScale, cfg.fxTailLength, cfg.fxTailOpacity, false);
                if (waist)
                {
                    int t = Strip(k, boneToMesh, flat, cfg.fxWaistTailLength, cfg.fxWaistTailOpacity, true); // 허리 모드의 Precess 스케일 = 1
                    tailTriangles += t;
                    waistTriangles += t;
                }
                tile.localScale = rest;
            }
            var mesh = new Mesh { name = "MahjongHalo_HaloTails" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(col);
            mesh.SetTriangles(tri, 0);
            mesh.boneWeights = bw.ToArray();
            mesh.bindposes = bindposes;
            mesh.RecalculateNormals(); // 두 띠 다 펼친 모양에서(접힌 띠는 넓이 0이라 법선을 못 구한다 — 셰이더는 법선을 안 쓴다)
            if (halo && waist)
            {
                var basis = new Vector3[v.Count];
                var delta = new Vector3[v.Count];
                for (int i = 0; i < v.Count; i++)
                {
                    basis[i] = isWaist[i] ? origin[i] : v[i];
                    delta[i] = isWaist[i] ? v[i] - origin[i] : origin[i] - v[i];
                }
                mesh.vertices = basis;
                mesh.AddBlendShapeFrame(WaistShapeName, 100f, delta, null, null);
            }
            mesh.RecalculateBounds();

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = r.root.transform;
            smr.sharedMaterial = mat;
            smr.quality = SkinQuality.Bone1;
            smr.updateWhenOffscreen = false;
            smr.skinnedMotionVectors = false;
            // bounds = Items(궤도 전체, 헤일로 Precess 보정까지)를 꼬리 폭만큼 넓힌 것 — 같은 rootBone(Orbit_Root) 기준
            if (r.items != null)
            {
                var ib = r.items.localBounds;
                ib.Expand(2f * w0);
                smr.localBounds = ib;
            }
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.lightProbeUsage = LightProbeUsage.Off;
            smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return mesh;
        }
    }
}
