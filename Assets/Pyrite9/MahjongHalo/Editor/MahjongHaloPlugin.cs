using System.IO;
using System.Linq;
using System.Text;
using nadena.dev.modular_avatar.core;
using nadena.dev.ndmf;
using Pyrite9.Mahjong.Kit;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;

[assembly: ExportsPlugin(typeof(Pyrite9.Mahjong.MahjongHaloPlugin))]

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 빌드 시 MahjongHalo마다: 아바타 루트 밑에 Orbit_Root 계층 + Hips 위치 Constraint, 움직임 컨트롤러를 MA Merge Animator로,
    /// 켜기/끄기·모으기 파라미터·메뉴를 MA 컴포넌트로 붙인다(모으기 동작 감지 Contact는 가슴 본에). MA보다 먼저 돌아 MA가 병합·이름 바꾸기·메뉴 설치를 맡는다.
    /// 빌드 로그는 Logs/Pyrite9_MahjongHalo_build.txt(영어), 인스펙터 '마지막 빌드'는 KitBuildRecord&lt;MhBuildEntry&gt;(둘 다 Kit)
    /// </summary>
    public class MahjongHaloPlugin : Plugin<MahjongHaloPlugin>
    {
        public override string QualifiedName => "pyrite9.mahjong-halo";
        public override string DisplayName => "Pyrite9 Mahjong Halo";

        protected override void Configure()
        {
            InPhase(BuildPhase.Generating)
                .BeforePlugin("nadena.dev.modular-avatar")
                .Run("Build mahjong halos", ctx => Process(ctx));
            // MA가 메뉴를 만든 뒤: Mahjong Halo 메뉴가 고른 곳에 한 번 들어갔나(Kit KitMenuBuild.CheckMenu / CheckControl)
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("nadena.dev.modular-avatar")
                .Run("Check where the menu went", ctx => CheckMenus(ctx));
        }

        /// <summary>빌드 하나 동안 패스 사이에 넘기는 값(NDMF가 BuildContext마다 새로 만든다) — 메뉴를 넣은 링마다 놓은 곳·형태</summary>
        sealed class MenuState
        {
            public readonly System.Collections.Generic.List<(string place, bool submenu, string title)> menus =
                new System.Collections.Generic.List<(string, bool, string)>();
            /// <summary>만든 링 수, 이펙트 메뉴 동기화 bit 합 — MA 뒤 아바타 전체 bit 확인(256)</summary>
            public int rings, fxBits;
        }

        static void Process(BuildContext ctx)
        {
            var rings = ctx.AvatarRootObject.GetComponentsInChildren<MahjongHalo>(true);
            if (rings.Length == 0) return;

            var log = new StringBuilder();
            log.AppendLine($"[{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}] Pyrite9 Mahjong Halo {MahjongHaloConst.Version} — {ctx.AvatarRootObject.name}");
            var rec = new MhBuildEntry
            {
                avatar = ctx.AvatarRootObject.name, time = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), version = MahjongHaloConst.Version,
                scene = ctx.AvatarRootObject.scene.path ?? "",
            };
            try
            {
                BuildAll(ctx, rings, log, rec);
            }
            catch (System.Exception e)
            {
                // 링마다 잡으니(BuildAll) 여기 오는 건 링을 만들기 전의 예외뿐 — NDMF 빌드 창에도(업로드는 막힌다)
                log.AppendLine("EXCEPTION " + e);
                ErrorReport.ReportException(e);
            }
            // 다 만들었으면 설정 컴포넌트는 빌드 사본에서 뺀다 — 남아 있으면 AAO가 "알 수 없는 컴포넌트"로 경고한다(10-27). MA 컴포넌트는 같은 오브젝트에 그대로
            foreach (var r in rings)
                if (r != null) Object.DestroyImmediate(r);
            // Logs/Pyrite9_MahjongHalo_build.txt; past 512 KB the log starts over, the previous one stays as .old (one generation)
            KitBuildLog.Write(log.ToString());
            // inspector 'Last build': WARN lines without the tag, and the first line of an exception
            var lines = log.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            foreach (var line in lines)
            {
                if (line.StartsWith("WARN ")) rec.warnings.Add(line.Substring(5));
                else if (line.StartsWith("EXCEPTION ")) rec.warnings.Add("Build error: " + line.Substring(10).Split('\n')[0]);
            }
            KitBuildRecord<MhBuildEntry>.Put(rec);
            Debug.Log("[Pyrite9 Mahjong Halo] " + log.ToString().TrimEnd());
            foreach (var line in lines.Where(l => l.StartsWith("WARN ")))
                Debug.LogWarning("[Pyrite9 Mahjong Halo] " + line.Substring(5));
        }

        static void BuildAll(BuildContext ctx, MahjongHalo[] rings, StringBuilder log, MhBuildEntry rec)
        {
            var avatarRoot = ctx.AvatarRootTransform;
            var animator = ctx.AvatarRootObject.GetComponent<Animator>();
            var hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null)
            {
                log.AppendLine("WARN No humanoid Hips bone — Mahjong Halo not built");
                return;
            }
            float h = MeasureHipsHeight(avatarRoot, hips);
            log.AppendLine($"Hips height h = {h:0.000} m");
            // 길이가 다 h 비율이라 h가 0 가까이·음수면(Hips가 발밑·아래 — 깨진 리그) 링이 한 점으로 접히거나 뒤집힌다(D48)
            if (h <= MinHipsHeight)
            {
                log.AppendLine($"WARN The Hips bone is {h:0.000} m above the avatar root (at most {MinHipsHeight:0.00} m) — Mahjong Halo not built; check the avatar's Hips and root");
                return;
            }
            WarnShader(rings, log);

            foreach (var cfg in rings)
            {
                if (!cfg.gameObject.activeInHierarchy)
                {
                    log.AppendLine($"{cfg.name}: switched off — left out");
                    continue;
                }
                // 링 하나 단위로(D48): 예외가 나면 그 링이 만든 것을 다 치우고(반쯤 만든 링이 업로드되지 않게) NDMF 빌드 창에 에러, 다음 링은 계속
                var undo = RingUndo.Take(ctx, avatarRoot, cfg, rec);
                try
                {
                    BuildRing(ctx, cfg, avatarRoot, animator, hips, h, log, rec);
                }
                catch (System.Exception e)
                {
                    int removed = undo.Revert(ctx, avatarRoot, cfg, rec);
                    log.AppendLine($"EXCEPTION {cfg.name}: {e}");
                    log.AppendLine($"WARN {cfg.name}: failed to build — left out ({removed} objects it made removed); see the build log");
                    // 그 링은 깨끗이 빠졌으니 아바타 업로드는 막지 않는다(master 결정, D48) — NDMF 빌드 창에 NonFatal로만
                    ErrorReport.ReportError(new RingFailedError(cfg.name, e));
                }
            }
            if (rec.rings > 1) log.AppendLine($"{rec.rings} rings — {rec.syncedBits} synced bits in all");
        }

        /// <summary>
        /// 링 하나 실패(D48) — NDMF 빌드 창에 NonFatal(업로드는 됨, 그 링만 빠짐). 링을 만들기 전 예외(Process의 catch)는 ReportException(InternalError) 그대로.
        /// 문구는 NDMF 언어 설정(en·ja·ko)을 따른다
        /// </summary>
        sealed class RingFailedError : SimpleError
        {
            const string Key = "pyrite9.mahjonghalo.ring_failed";
            static readonly System.Collections.Generic.Dictionary<string, string> En = new System.Collections.Generic.Dictionary<string, string>
            {
                [Key] = "Mahjong Halo: '{0}' failed to build — left out",
                [Key + ":description"] = "This ring was removed from the build; the rest of the avatar is built and can be uploaded without it. Error: {1}",
                [Key + ":hint"] = "Send Logs/Pyrite9_MahjongHalo_build.txt with your report.",
            };
            static readonly System.Collections.Generic.Dictionary<string, string> Ja = new System.Collections.Generic.Dictionary<string, string>
            {
                [Key] = "Mahjong Halo：「{0}」の作成に失敗 — 外しました",
                [Key + ":description"] = "このリングはビルドから外しました。アバターの残りは作られ、リングなしでアップロードできます。エラー：{1}",
                [Key + ":hint"] = "Logs/Pyrite9_MahjongHalo_build.txt を添えてお知らせください。",
            };
            static readonly System.Collections.Generic.Dictionary<string, string> Ko = new System.Collections.Generic.Dictionary<string, string>
            {
                [Key] = "Mahjong Halo: '{0}' 링을 만들지 못해 뺐습니다",
                [Key + ":description"] = "이 링만 빠지고 나머지는 빌드됩니다. 오류: {1}",
                [Key + ":hint"] = "문의할 때는 Logs/Pyrite9_MahjongHalo_build.txt가 필요합니다.",
            };
            static nadena.dev.ndmf.localization.Localizer localizer;
            readonly string[] subst;

            public RingFailedError(string ring, System.Exception e) => subst = new[] { ring, e.GetType().Name + ": " + e.Message };

            public override nadena.dev.ndmf.localization.Localizer Localizer => localizer ??= new nadena.dev.ndmf.localization.Localizer("en-us", () =>
                new System.Collections.Generic.List<(string, System.Func<string, string>)>
                {
                    ("en-us", k => En.TryGetValue(k, out var s) ? s : null),
                    ("ja-jp", k => Ja.TryGetValue(k, out var s) ? s : null),
                    ("ko-kr", k => Ko.TryGetValue(k, out var s) ? s : null),
                });
            public override ErrorSeverity Severity => ErrorSeverity.NonFatal;
            public override string TitleKey => Key;
            public override string[] TitleSubst => subst;
            public override string[] DetailsSubst => subst;
        }

        /// <summary>Hips 높이 하한(m, 아바타 루트 로컬) — 이하면 빌드하지 않는다(D48)</summary>
        internal const float MinHipsHeight = 0.01f;

        /// <summary>시험이 링 빌드 중간에 예외를 넣는 자리(D48) — 평소엔 null. 헤일로 리그·이펙트를 만든 뒤, 컨트롤러 앞에서 부른다</summary>
        public static System.Action<MahjongHalo> FaultForTest;

        /// <summary>
        /// 패 머티리얼 셰이더(lilToon)가 없거나 Android 빌드 대상일 때 WARN 한 줄씩(D48) — 빌드는 계속. 인스펙터도 같은 판정(TileShaderMissing·AndroidTarget)
        /// </summary>
        static void WarnShader(MahjongHalo[] rings, StringBuilder log)
        {
            var missing = rings.Where(r => r != null && r.gameObject.activeInHierarchy).SelectMany(TileShaderMissing).Distinct().ToList();
            if (missing.Count > 0)
                log.AppendLine($"WARN The tile material{(missing.Count > 1 ? "s" : "")} {string.Join(", ", missing.Select(m => $"'{m}'"))} " +
                               "can't find its shader — import lilToon (see the README), or the tiles show pink");
            if (MahjongHaloEffects.AndroidTarget != null && MahjongHaloEffects.AndroidTarget())
                log.AppendLine("WARN Android (Quest) build target — Mahjong Halo is PC only; Quest and cross-platform avatars are not supported (the tiles use lilToon, which the SDK blocks or swaps, and the effects are left out)");
        }

        /// <summary>패 머티리얼 중 셰이더가 없는(지워졌거나 못 읽은 — 분홍 에러 셰이더) 것의 이름 — 인스펙터·빌드 로그</summary>
        internal static System.Collections.Generic.IEnumerable<string> TileShaderMissing(MahjongHalo cfg)
        {
            if (cfg.sharedMaterials == null) yield break;
            foreach (var m in cfg.sharedMaterials)
                if (m != null && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.isSupported))
                    yield return m.name;
        }

        /// <summary>
        /// 링 하나가 만든 것을 되돌리는 기록(D48): 빌드 전 아바타의 Transform 전부·링 오브젝트의 컴포넌트·아바타 PhysBone ignore 수·마지막 빌드 기록·메뉴 상태.
        /// Revert = 그 뒤 생긴 오브젝트(새 것 중 맨 위)·컴포넌트를 지우고 ignore에 더한 것을 빼고 기록을 되돌린다
        /// </summary>
        sealed class RingUndo
        {
            System.Collections.Generic.HashSet<Transform> transforms;
            System.Collections.Generic.HashSet<Component> components;
            System.Collections.Generic.List<(VRCPhysBone pb, int count)> ignores;
            string record;
            int menus, rings, fxBits;

            public static RingUndo Take(BuildContext ctx, Transform avatarRoot, MahjongHalo cfg, MhBuildEntry rec)
            {
                var st = ctx.GetState<MenuState>();
                return new RingUndo
                {
                    transforms = new System.Collections.Generic.HashSet<Transform>(avatarRoot.GetComponentsInChildren<Transform>(true)),
                    components = new System.Collections.Generic.HashSet<Component>(cfg.GetComponents<Component>()),
                    ignores = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true).Select(pb => (pb, pb.ignoreTransforms?.Count ?? 0)).ToList(),
                    record = JsonUtility.ToJson(rec),
                    menus = st.menus.Count, rings = st.rings, fxBits = st.fxBits,
                };
            }

            /// <summary>되돌리고 지운 오브젝트 수</summary>
            public int Revert(BuildContext ctx, Transform avatarRoot, MahjongHalo cfg, MhBuildEntry rec)
            {
                int n = 0;
                foreach (var (pb, count) in ignores)
                    if (pb != null && pb.ignoreTransforms != null && pb.ignoreTransforms.Count > count)
                        pb.ignoreTransforms.RemoveRange(count, pb.ignoreTransforms.Count - count);
                var made = avatarRoot.GetComponentsInChildren<Transform>(true)
                    .Where(t => !transforms.Contains(t) && (t.parent == null || transforms.Contains(t.parent))).ToList();
                foreach (var t in made) { Object.DestroyImmediate(t.gameObject); n++; }
                if (cfg != null)
                    foreach (var c in cfg.GetComponents<Component>())
                        if (c != null && !components.Contains(c)) Object.DestroyImmediate(c);
                JsonUtility.FromJsonOverwrite(record, rec);
                var st = ctx.GetState<MenuState>();
                if (st.menus.Count > menus) st.menus.RemoveRange(menus, st.menus.Count - menus);
                st.rings = rings;
                st.fxBits = fxBits;
                return n;
            }
        }

        static void BuildRing(BuildContext ctx, MahjongHalo cfg, Transform avatarRoot, Animator animator, Transform hips, float h, StringBuilder log, MhBuildEntry rec)
        {
            // 메뉴 언어(10-85, 유저 평가): 인스펙터를 한 번도 안 열어 언어를 정하지 않은 링(menuLanguageChosen 꺼짐·English 기본)은
            // 인스펙터가 처음 열 때와 같은 추측(에디터 → OS 언어)으로 빌드한다 — 빌드 사본만 바꾸고 씬의 값은 그대로
            if (!cfg.menuLanguageChosen && cfg.menuLanguage == MahjongMenuLanguage.English)
            {
                var guess = MahjongHaloEditor.GuessLanguage();
                if (guess != MahjongMenuLanguage.English)
                {
                    cfg.menuLanguage = guess;
                    log.AppendLine($"{cfg.name}: menu language {guess} (from this PC — not picked in the inspector yet)");
                }
            }
            {
                string rootName = UniqueChildName(avatarRoot, MahjongHaloBuilder.RootName);
                // 프리셋 에셋이 씬보다 새것일 수 있다(업데이트 임포트) — 빌드 사본에 지금 프리셋 값을
                cfg.SyncPreset();
                log.AppendLine($"{cfg.name}: preset {(cfg.preset != null ? cfg.preset.name : "none")}");
                if (cfg.preset == null)
                    log.AppendLine($"WARN {cfg.name}: no tile data preset — the ring uses whatever item data is on the component");

                // 링을 만들기 전에 잰다 — 링 메시가 측정에 들어가지 않게
                var metrics = MahjongHaloMeasure.Compute(cfg, avatarRoot, animator, hips, h, out var report);
                log.AppendLine($"{cfg.name}: radius {report.ratioRadius:0.000} m by ratio" +
                               (cfg.autoRadius ? $", body {report.bodyRadius:0.000} m ({report.vertices} vertices)" : ", auto radius off") +
                               $" -> {report.radius:0.000} m");
                if (cfg.autoRadius && report.vertices == 0)
                    log.AppendLine($"WARN {cfg.name}: no body mesh at the ring's height — the ratio radius is used");
                if (cfg.autoRadius && report.ignored != null)
                    foreach (var p in report.ignored)
                        log.AppendLine($"{cfg.name}: ignored a {p} — the ring passes through it; raise Radius scale to clear it");
                if (cfg.UsesFaceSets)
                    foreach (var f in cfg.faceSets)
                        if (f != null && f.Count > MahjongHalo.MaxCount)
                            log.AppendLine($"WARN {cfg.name}: face set '{f.name}' has {f.Count} items — only the first {MahjongHalo.MaxCount} are used");
                // 내 손패(D49): 프리셋 세트 뒤에 붙었는지, 안 붙었으면 왜(14장이 아님·아틀라스 밖 칸·프리셋 없음)
                if (cfg.customHand)
                {
                    int mine = cfg.CustomHandIndex;
                    if (mine >= 0)
                        log.AppendLine($"{cfg.name}: my hand added as set {mine} — {string.Join(" ", cfg.faceSets[mine].faces)} (groups {string.Join("+", cfg.faceSets[mine].groups)})" +
                                       (cfg.faceSetMenu && cfg.installMenu ? "" : mine == cfg.DefaultFaceSet ? " — the only set (no set picker)" : " — not built: no set picker and not the set at first"));
                    else
                        log.AppendLine($"WARN {cfg.name}: my hand is on but left out — " +
                                       (cfg.preset == null ? "no tile data preset" : $"it needs {MahjongHalo.CustomHandCount} tiles from the atlas (has {cfg.customHandFaces?.Count(f => f >= 0 && f < MahjongHalo.MahjongTiles) ?? 0})"));
                }

                // 헤일로 자리도 링을 만들기 전에 잰다(머리 꼭대기 = 몸 메시). 기준 본(D41)을 골랐으면 그 본 자리에서 — 잘못된 지정은 WARN 후 머리
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform haloBone = head;
                bool anchored = false;
                if (cfg.halo)
                {
                    var state = HaloAnchor(cfg, avatarRoot, out var anchor);
                    if (state == AnchorState.Bone) { haloBone = anchor; anchored = true; }
                    else if (state != AnchorState.Head)
                        log.AppendLine($"WARN {cfg.name}: {AnchorWarning(state, anchor)} — the halo sits over the head instead");
                }
                if (cfg.halo && haloBone == null)
                    log.AppendLine($"WARN {cfg.name}: no Head bone — the halo is left out, the ring stays at the waist");
                Vector3 haloCenter = Vector3.zero;
                float haloRadius = cfg.haloRadius * h;
                if (cfg.halo && haloBone != null)
                {
                    float top = -1f;
                    if (!anchored)
                    {
                        top = MahjongHaloMeasure.HeadTop(avatarRoot, animator, cfg.transform, head, h);
                        if (top < 0f) log.AppendLine($"WARN {cfg.name}: no head mesh found — the halo sits 0.25 × Hips height above the Head bone");
                    }
                    // 크기는 늘 haloRadius × h(D37 — 머리 폭 맞춤은 뺐다). 높이는 머리 꼭대기(머리 기준) 또는 본 자리(기준 본)에서
                    HaloPlace(cfg, avatarRoot.InverseTransformPoint(haloBone.position), anchored, h, top, out haloCenter, out haloRadius);
                }

                var built = MahjongHaloBuilder.BuildHierarchy(cfg, avatarRoot, metrics, rootName);
                built.root.transform.position = hips.position;
                MahjongHaloBuilder.HaloRig halo = null;
                Transform haloPin = null, haloFrame = null;
                if (cfg.halo && haloBone != null)
                {
                    halo = BuildHaloRig(cfg, avatarRoot, animator, haloBone, head, hips, h, metrics, haloCenter, haloRadius, rootName, built, log, out haloPin, out haloFrame);
                    if (anchored)
                        log.AppendLine($"{cfg.name}: halo on bone '{UnityEditor.AnimationUtility.CalculateTransformPath(haloBone, avatarRoot)}', " +
                                       $"{(halo.headChop ? "hidden in first person (under Head)" : "seen in first person too (not under Head)")}" +
                                       $", height {cfg.haloHeight * h:+0.000;-0.000;0.000} m from the bone");
                    log.AppendLine($"{cfg.name}: halo radius {haloRadius:0.000} m (× {halo.scale * halo.precessScale:0.000}), tiles {cfg.itemSize * halo.scale * h:0.000} m, " +
                                   $"rotation ({cfg.haloRotation.x:0}°, {cfg.haloRotation.y:0}°, {cfg.haloRotation.z:0}°), {haloCenter.y:0.000} m above the feet" +
                                   (cfg.haloForward != 0f || cfg.haloRight != 0f
                                       ? $", moved {cfg.haloForward * h:+0.000;-0.000;0.000} m forward / {cfg.haloRight * h:+0.000;-0.000;0.000} m right" : "") + " — " +
                                   $"pull {cfg.haloPullAngle:0}° / lift within {cfg.haloLiftRadius * h:0.000} m over the head" + StartText(cfg));
                    // 한 장씩 옮기기(D47): 패 한 장 비행·시차(전환 시간 안에서 — 첫 패가 떠나서 마지막 패가 닿기까지)
                    if (halo.ghostPath != null)
                    {
                        int cn = Mathf.Max(1, halo.cascadeCount);
                        float fly = MahjongHaloBuilder.CascadeFly * cfg.haloMove, gap = cn > 1 ? (cfg.haloMove - fly) / (cn - 1) : 0f;
                        log.AppendLine($"{cfg.name}: halo ↔ waist tiles one by one over {cfg.haloMove:0.00} s — each flies {fly:0.00} s, {gap:0.000} s apart, " +
                                       $"the waist ring {MahjongHaloBuilder.CascadeWiden:+0%} wider meanwhile");
                    }
                }
                // 허리 링 방향(D52) = Hips의 Y축 회전만 — VR에서 몸·머리를 돌리면 아바타 루트보다 Hips가 먼저 돈다(앉기·숙이기는 안 따름)
                var waistYaw = BuildWaistYaw(cfg, avatarRoot, hips, rootName, log);
                AddRootConstraint(built.root, hips, haloPin, haloFrame, waistYaw);

                // 뒷면(10-35)
                string back = BackLog(cfg, built, log);
                // 이펙트(10-35) — 헤일로 리그 뒤(꼬리는 헤일로가 있을 때만, 바인드포즈는 헤일로 자세 그대로), 컨트롤러 앞(켜고 끄는 경로)
                var fx = MahjongHaloEffects.Build(cfg, built, metrics, rootName, halo != null ? halo.precessScale : 0f, log);
                var fxParts = new System.Collections.Generic.List<string>();
                if (fx.trail) fxParts.Add("trail");
                if (fx.Burst) fxParts.Add("burst");
                if (fx.ripplePath != null) // 10-80
                    fxParts.Add(fx.rippleConstraints > 0 ? $"win ripple (follows {fx.rippleSlots.Count} winning-tile spots, 1 parent constraint)" : "win ripple");
                if (fx.tailTriangles > 0)
                    // 꼬리 본(D50): 공전 방향이 정해진 자전(Vertical·FaceOutFlip)은 움직임 클립의 회전 곡선이 돌린다 — Aim Constraint 0
                    fxParts.Add($"tails ({fx.tailTriangles} tris, " +
                                (fx.tailConstraints > 0 ? $"{fx.tailConstraints} aim constraints" : "turned by the motion clip") +
                                (fx.haloTails ? $", length {cfg.fxTailLength:0.00} × spacing, opacity {cfg.fxTailOpacity:0.00}" : "") +
                                // 허리 꼬리(D42): 같은 메시·꼬리 본의 허리 띠 — 두 띠가 다 있으면 BlendShape로 바꾼다. 이펙트 단계 '화려하게'에서만 보인다
                                (fx.waistTails ? $"; waist {fx.waistTailTriangles} tris, length {cfg.fxWaistTailLength:0.00} × spacing, opacity {cfg.fxWaistTailOpacity:0.00}" +
                                                 (fx.tailShape != null ? $", blend shape '{fx.tailShape}'" : "") + ", Lavish only" : "") + ")");
                int itemSlots = built.items != null ? built.items.sharedMaterials.Length : 0;
                if (!fx.android)
                    log.AppendLine(fxParts.Count == 0
                        ? $"{cfg.name}: effects off"
                        : $"{cfg.name}: effects {string.Join(", ", fxParts)} — {fx.particleSystems} particle systems (max {fx.maxParticles} particles), " +
                          $"{fx.skinnedMeshes} skinned mesh{(fx.skinnedMeshes == 1 ? "" : "es")}, {fx.Slots} material slots (ring total {itemSlots + fx.Slots})");
                // 한 장씩 옮기기(D47)의 1인칭 숨김은 이펙트까지 만든 뒤 — Tiles 밑 오브젝트마다 항목 하나(D48, AddCascadeHeadChop)
                if (halo != null && halo.headChop && built.sizes != null) AddCascadeHeadChop(built, halo);
                FaultForTest?.Invoke(cfg);

                // 효과음(D56): Orbit_Root 밑 AudioSource 하나 — 컨트롤러가 상태마다 VRC Animator Play Audio로 울린다(모두에게)
                var sound = BuildSound(cfg, built, rootName, log);
                var controller = MahjongHaloBuilder.BuildController(cfg, metrics, rootName, halo, fx, sound);
                if (sound != null)
                    log.AppendLine($"{cfg.name}: sound on {sound.states} states, volume {cfg.soundVolume:0.00}, heard within {cfg.soundRange:0.#} m" +
                                   (sound.menu ? ", menu toggle (+1 bit)" : ", no menu toggle"));
                var sets = MahjongHaloBuilder.BakedSets(cfg);

                var merge = cfg.gameObject.AddComponent<ModularAvatarMergeAnimator>();
                merge.animator = controller;
                merge.layerType = VRCAvatarDescriptor.AnimLayerType.FX;
                merge.pathMode = MergeAnimatorPathMode.Absolute;
                merge.matchAvatarWriteDefaults = true;
                merge.deleteAttachedAnimator = false;

                var parameters = cfg.gameObject.AddComponent<ModularAvatarParameters>();
                parameters.parameters.Add(new ParameterConfig
                {
                    nameOrPrefix = MahjongHalo.ParameterName,
                    syncType = ParameterSyncType.Bool,
                    internalParameter = true, // 링이 여럿이어도 이름이 겹치지 않게
                    saved = true,
                    defaultValue = 1f,
                    hasExplicitDefaultValue = true,
                });
                if (sets.Count > 1)
                {
                    // 메뉴 Int는 착용자 쪽에만(동기화 안 함), 남 화면은 2진수 비트 Bool로(7종이면 3 bit)
                    parameters.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = MahjongHalo.FaceSetParameterName,
                        syncType = ParameterSyncType.Int,
                        localOnly = true,
                        internalParameter = true,
                        saved = true,
                        defaultValue = cfg.DefaultFaceSet,
                        hasExplicitDefaultValue = true,
                    });
                    for (int b = 0; b < MahjongHaloBuilder.SetBits(cfg); b++)
                        parameters.parameters.Add(new ParameterConfig
                        {
                            nameOrPrefix = MahjongHaloBuilder.SetBitName(b),
                            syncType = ParameterSyncType.Bool,
                            internalParameter = true,
                            saved = true,
                            defaultValue = cfg.DefaultFaceSet >> b & 1,
                            hasExplicitDefaultValue = true,
                        });
                }
                int bits = 1 + (sets.Count > 1 ? MahjongHaloBuilder.SetBits(cfg) : 0);
                if (cfg.HasGather)
                {
                    bits++;
                    parameters.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = MahjongHalo.GatherParameterName,
                        syncType = ParameterSyncType.Bool,
                        internalParameter = true,
                        saved = false,
                        defaultValue = 0f,
                        hasExplicitDefaultValue = true,
                    });
                    // 가슴 Contact는 손짓으로 모을 때만(D48 — 정렬 버튼만이면 없음)
                    if (cfg.HasGatherGesture) AddChestReceivers(cfg, avatarRoot, animator, h, log);
                    if (cfg.HasGatherLock)
                        parameters.parameters.Add(new ParameterConfig
                        {
                            nameOrPrefix = MahjongHalo.GatherLockParameterName,
                            syncType = ParameterSyncType.Bool,
                            localOnly = true, // 착용자 쪽 Gesture 레이어만 읽는다 — 남 화면은 모으기 Bool로
                            internalParameter = true,
                            saved = false,
                            defaultValue = 0f,
                            hasExplicitDefaultValue = true,
                        });
                    if (cfg.HasGatherButton)
                        parameters.parameters.Add(new ParameterConfig
                        {
                            nameOrPrefix = MahjongHalo.GatherButtonParameterName,
                            syncType = ParameterSyncType.Bool,
                            localOnly = true, // 정렬 버튼(D43)도 고정과 같이 — 남 화면은 모으기 Bool로
                            internalParameter = true,
                            saved = false,
                            defaultValue = 0f,
                            hasExplicitDefaultValue = true,
                        });
                    // 화료(D55)는 D58부터 모으기의 끝 — 따로 파라미터·bit가 없다(남 화면도 모으기 Bool로 화료패가 튄다)
                }

                if (sound != null && sound.menu)
                {
                    bits++;
                    parameters.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = MahjongHalo.SoundParameterName,
                        syncType = ParameterSyncType.Bool,
                        internalParameter = true,
                        saved = true,
                        defaultValue = 1f,
                        hasExplicitDefaultValue = true,
                    });
                }

                if (halo != null)
                {
                    bits++;
                    // 처음 위치(D49): 헤일로 = 저장 안 함·0(D30 그대로) / 허리 = 저장 안 함·1 / 마지막 위치 = 저장·0. 동기화 bit는 그대로(저장은 bit를 쓰지 않는다)
                    parameters.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = MahjongHalo.WaistParameterName,
                        syncType = ParameterSyncType.Bool,
                        internalParameter = true,
                        saved = WaistSaved(cfg), // 헤일로로 시작이면 다시 입으면 헤일로
                        defaultValue = WaistDefault(cfg),
                        hasExplicitDefaultValue = true,
                    });
                }

                // 이펙트 메뉴(fx-menu-design): 메뉴 Int 로컬 + 동기화 비트 Bool, 저장. 빌드 대상과 상관없이 같은 파라미터·같은 순서(PC·Quest 동기화)
                void FxParameters(string intName, int bitCount, System.Func<int, string> bitName)
                {
                    parameters.parameters.Add(new ParameterConfig
                    {
                        nameOrPrefix = intName,
                        syncType = ParameterSyncType.Int,
                        localOnly = true,
                        internalParameter = true,
                        saved = true,
                        defaultValue = 0f,
                        hasExplicitDefaultValue = true,
                    });
                    for (int b = 0; b < bitCount; b++)
                        parameters.parameters.Add(new ParameterConfig
                        {
                            nameOrPrefix = bitName(b),
                            syncType = ParameterSyncType.Bool,
                            internalParameter = true,
                            saved = true,
                            defaultValue = 0f,
                            hasExplicitDefaultValue = true,
                        });
                    bits += bitCount;
                }
                if (cfg.HasFxMenuLevel) FxParameters(MahjongHalo.FxLevelParameterName, MahjongHalo.FxLevelBits, MahjongHalo.FxLevelBitName);
                string fxMenu = FxMenuText(cfg);
                if (fxMenu.Length > 0)
                    log.AppendLine($"{cfg.name}: effects menu: {fxMenu}" + (fx.android ? " — kept for the Android build (the effects are not)" : ""));
                ctx.GetState<MenuState>().fxBits += cfg.FxMenuBits;
                ctx.GetState<MenuState>().rings++;

                if (cfg.installMenu)
                {
                    var menu = AddMenu(cfg, sets, halo != null, out bool submenu);
                    // 설치 위치(Kit MenuInstall): MA Menu Item 하위 메뉴(installToObject)면 그 밑에 MA Menu Install Target, 메뉴 에셋(installTo)이면 인스톨러의
                    //   Install to 메뉴, 둘 다 비면 그대로(루트). 쓸 수 없는 대상·지워진 대상(IsMissing — EditorOnly 밑이라 빌드 때 사라진 것 포함)은 WARN 후 대체
                    var asset = cfg.installTo as VRCExpressionsMenu;
                    if (cfg.installTo != null && asset == null)
                        log.AppendLine($"WARN Install to ('{cfg.installTo.name}') is not an Expression Menu — the root used");
                    var dest = KitMenuBuild.Resolve(avatarRoot, cfg.transform, asset, cfg.installToObject,
                        KitMenuBuild.IsMissing(cfg, nameof(MahjongHalo.installToObject)));
                    string place = KitMenuBuild.Place(dest, menu.transform, menu.GetComponent<ModularAvatarMenuInstaller>(), menu.name, null, log) ?? "";
                    log.AppendLine($"{cfg.name}: menu install to {(place.Length == 0 ? "the root" : place)}");
                    ctx.GetState<MenuState>().menus.Add((place, submenu, menu.name));
                    if (rec.menus == 0) rec.menuPlace = place;
                    rec.menus++;
                }

                int items = MahjongHaloBuilder.DefaultCount(cfg);
                log.AppendLine($"{cfg.name}: {items} items, size {cfg.itemSize * h:0.000} m, ring at {cfg.height * h:0.000} m" +
                               (sets.Count > 1 ? $", {sets.Count} face sets in the menu" : "") +
                               $", {controller.layers.Length} FX layers, {bits} synced bits" + (cfg.installMenu ? "" : ", no menu") + (cfg.HasGatherLock ? ", hold toggle" : "") + (cfg.HasGatherButton ? ", arrange button" : "") + (cfg.HasWin ? ", win at the end of the gather" : "") +
                               // 손짓만 끈 모으기·둘 다 없어 빠진 모으기(D48)
                               (cfg.HasGather && !cfg.HasGatherGesture ? ", no gather gesture" : cfg.gather && !cfg.HasGather ? ", gather left out (no gesture, no arrange button)" : "") +
                               (halo != null ? ", halo" : ""));
                if (rec.rings == 0)
                {
                    // 기록은 월드 길이(10-84): h·반지름은 아바타 루트 로컬이라 루트를 키운 아바타(Kipfel 1.12)에서 인스펙터 상태 줄(월드)과 숫자가 달랐다 — 루트 스케일을 곱해 맞춘다
                    float world = Mathf.Abs(avatarRoot.lossyScale.y);
                    rec.hips = h * world;
                    rec.radius = report.radius * world;
                    rec.bodyRadius = cfg.autoRadius ? report.bodyRadius * world : 0f;
                    rec.itemSize = cfg.itemSize * h * world;
                    rec.ringHeight = cfg.height * h * world;
                    rec.items = items;
                    rec.sets = sets.Count;
                    rec.back = back;
                    rec.effects = fx.android ? "android" : string.Join(", ", fxParts);
                    rec.effectsMenu = fxMenu;
                }
                rec.particleSystems += fx.particleSystems;
                rec.maxParticles += fx.maxParticles;
                rec.materialSlots += itemSlots + fx.Slots;
                rec.rings++;
                rec.built = true;
                rec.syncedBits += bits;
                rec.fxLayers += controller.layers.Length;
            }
        }

        /// <summary>효과음 오브젝트 이름(D56) — Orbit_Root/FX_Sound(소스 하나 — 10-79에서 모으기 끝 탁 전용 FX_SoundLand를 뺐다). 메뉴 토글은 이것을 끈다</summary>
        public const string SoundObjectName = "FX_Sound";
        /// <summary>VRC Spatial Audio Source: 2 m 안은 그대로(Near 2, 10-82), 이득 10 dB(VRChat 아바타 기본·상한 — D58, 0 dB는 관리자 "소리가 너무 작다") — 거리는 인스펙터 soundRange</summary>
        // Near 0 → 2 m(10-82): 0이면 0 m부터 줄어들어 내 귀(허리·아치까지 0.6~1 m)에서도 작게 들렸다(관리자 "아바타 볼륨 80%인데 아직도 잘 안 들린다") — 2 m 안은 그대로, 2 m → Far에서 0
        public const float SoundGain = 10f, SoundNear = 2f;

        /// <summary>
        /// 효과음(D56): 소리를 켰고 클립이 하나라도 있으면 Orbit_Root/FX_Sound(AudioSource + VRC Spatial Audio Source)와 SoundRig, 아니면 null.
        /// 메뉴 토글은 메뉴를 넣을 때만(HasSoundMenu) — 없으면 늘 켜짐
        /// </summary>
        static MahjongHaloBuilder.SoundRig BuildSound(MahjongHalo cfg, MahjongHaloBuilder.Result built, string rootName, StringBuilder log)
        {
            if (!cfg.sound) return null;
            var rig = new MahjongHaloBuilder.SoundRig
            {
                path = rootName + "/" + SoundObjectName,
                gather = MahjongHaloSounds.Load(MahjongHaloSounds.Gather),
                win = MahjongHaloSounds.Load(MahjongHaloSounds.Win),
                menu = cfg.HasSoundMenu,
            };
            if (rig.gather == null && rig.win == null)
            {
                log.AppendLine($"WARN {cfg.name}: sound is on but no sound clips were found (Sounds folder) — no sound");
                return null;
            }
            var go = new GameObject(SoundObjectName);
            go.transform.SetParent(built.root.transform, false);
            AddSoundSource(go, cfg);
            // 탁 ×14(10-79)는 기본 시각(14장, 패 간격 0.06 s)에 맞춘 소리 — 다르면 어긋난다고 알린다(첫 탁은 늦춤이 따라간다).
            // 패 간격: 모으기 = gatherStagger, 헤일로 ↔ 허리(10-80, 한 장씩일 때만 소리) = (1 − CascadeFly) × haloMove / (장수 − 1)
            bool halo = MahjongHaloBuilder.Cascades(cfg), gathers = cfg.HasGather;
            if (rig.gather != null && (gathers || halo))
            {
                int n = MahjongHaloBuilder.DefaultCount(cfg);
                const int clacks = MahjongHaloSounds.GatherClacks;
                bool gap = gathers && Mathf.Abs(cfg.gatherStagger - MahjongHaloSounds.GatherClackGap) > 1e-3f;
                float cascadeGap = (1f - MahjongHaloBuilder.CascadeFly) * cfg.haloMove / Mathf.Max(1, clacks - 1);
                bool move = halo && Mathf.Abs(cascadeGap - MahjongHaloSounds.GatherClackGap) > 1e-3f;
                if (gap || move || n != clacks)
                    log.AppendLine($"WARN {cfg.name}: the tile sound clicks {clacks} times {MahjongHaloSounds.GatherClackGap:0.00} s apart" +
                                   (gap ? $" — tiles here gather {cfg.gatherStagger:0.00} s apart" : "") +
                                   (move ? $" — tiles here move to the waist {cascadeGap:0.00} s apart (halo move {cfg.haloMove:0.0#} s, default 1.2)" : "") +
                                   (n != clacks ? $" — {n} items here" : "") + ", so the clicks and the tiles will not line up");
            }
            return rig;
        }

        static void AddSoundSource(GameObject go, MahjongHalo cfg)
        {
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.volume = cfg.soundVolume;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            var spatial = go.AddComponent<VRCSpatialAudioSource>();
            spatial.Gain = SoundGain;
            spatial.Near = Mathf.Min(SoundNear, cfg.soundRange * 0.5f); // 들리는 거리를 아주 짧게 줄였을 때도 Near < Far
            spatial.Far = cfg.soundRange;
            spatial.EnableSpatialization = true;
        }

        /// <summary>처음 위치(D49) — 허리 Bool을 저장하나(마지막 위치 기억)</summary>
        internal static bool WaistSaved(MahjongHalo cfg) => cfg.haloStart == MahjongHaloStart.Last;

        /// <summary>처음 위치(D49) — 허리 Bool의 기본값(허리로 시작 = 1)</summary>
        internal static float WaistDefault(MahjongHalo cfg) => cfg.haloStart == MahjongHaloStart.Waist ? 1f : 0f;

        /// <summary>처음 위치 로그 조각(헤일로로 시작이면 "" — D48 로그 그대로)</summary>
        static string StartText(MahjongHalo cfg)
            => cfg.haloStart == MahjongHaloStart.Waist ? ", starts at the waist"
             : cfg.haloStart == MahjongHaloStart.Last ? ", starts where it was last (halo / waist saved)" : "";

        /// <summary>이펙트 메뉴 한 줄("level (+2 bits)", 없으면 "") — 빌드 로그·마지막 빌드. 색 메뉴("colour")는 D44에서 뺐다</summary>
        internal static string FxMenuText(MahjongHalo cfg)
            => cfg.HasFxMenuLevel ? $"level (+{cfg.FxMenuBits} bits)" : "";

        /// <summary>
        /// 뒤쪽 층 로그 한 줄(10-35·10-36)과 마지막 빌드에 적을 짧은 글: "#RRGGBB" 또는 "#RRGGBB + 문양 이름"("" = 아틀라스 그대로).
        /// 띠가 0이면(뒷면 평면만 있는 옛 메시) 옆면은 아틀라스 그대로라고 WARN
        /// </summary>
        static string BackLog(MahjongHalo cfg, MahjongHaloBuilder.Result built, StringBuilder log)
        {
            if (built.backMaterial == null)
            {
                if (cfg.atlasBackCell >= 0 && built.items != null)
                    log.AppendLine($"WARN {cfg.name}: no back faces found in atlas cell {cfg.atlasBackCell} — the back stays as the atlas draws it");
                return "";
            }
            cfg.ResolveBack(out var color, out var pattern);
            string hex = "#" + ColorUtility.ToHtmlStringRGB(color);
            string parts = $"{built.backPlaneTriangles} back + {built.backBandTriangles} side triangles";
            if (built.backBandTriangles == 0)
                log.AppendLine($"WARN {cfg.name}: the tile mesh has no back-layer band on its sides — only the flat back takes the back colour");
            // AudioLink(D57): 뒤쪽 층 발광 — lilToon이 아니면 못 건다
            if (built.audioLink)
                log.AppendLine($"{cfg.name}: AudioLink — the back layer glows with the bass (strength {cfg.audioLinkStrength:0.00}, front to back over {MahjongHaloBuilder.AudioLinkDelaySpan:0.00} of the history)");
            else if (cfg.audioLink)
                log.AppendLine($"WARN {cfg.name}: AudioLink is on but the tile material is not lilToon — no glow");
            if (pattern == null || built.backTexture == null)
            {
                log.AppendLine($"{cfg.name}: back layer {hex}, no pattern ({parts})");
                return hex;
            }
            var t = built.backTexture;
            log.AppendLine($"{cfg.name}: back layer {hex}, pattern '{pattern.name}' {pattern.width}×{pattern.height} → {t.width}×{t.height} {t.format} ({parts})");
            return hex + " + " + pattern.name;
        }

        /// <summary>h = 아바타 루트 로컬 기준 Hips 높이. 계층이 아바타 루트 밑에 있어 루트 스케일은 따로 곱하지 않는다</summary>
        public static float MeasureHipsHeight(Transform avatarRoot, Transform hips)
            => avatarRoot.InverseTransformPoint(hips.position).y;

        /// <summary>
        /// 허리 링 방향(D52): Hips의 Y축 회전(yaw)만 담은 프레임 — Orbit_Root 회전 Constraint의 허리 쪽 소스(모으기 아치·잡는 점도 이걸 따라 돈다).
        /// `Hips/{root}_WaistAxes`(빈 본 — 빌드 자세에서 회전 = 아바타 루트 × Y 90°라 +Z가 몸 오른쪽) →
        /// `{root}_WaistFrame`(아바타 루트 밑, VRCRotationConstraint 소스 WaistAxes, Y축만 — 나머지 축은 쉬는 값 0) → 자식 `WaistYaw`(로컬 Y −90°, 다시 몸 정면).
        /// VRC Constraint의 축 고정은 로컬 오일러(ZXY)에서 Y만 쓰는 것(batchmode로 풀어 확인, D52 하네스) — Y = 그 프레임 +Z의 수평 방향.
        /// +Z를 몸 오른쪽에 둔 건 앞으로 숙이기·뒤로 눕기(몸 오른쪽 축 둘레 회전 = 오일러 Z)가 짐벌(오일러 X ±90°)에 걸리지 않게 —
        /// 정면을 +Z로 두면 누운 자세에서 yaw가 튄다. 옆으로 눕기(정면 축 둘레 90°)만 짐벌에 걸린다(인게임 확인 필요).
        /// 쉬는 자세(빌드 때)는 아바타 루트 방향이 기준 — Hips 본 축이 리그마다 달라도 yaw 0 = 빌드 때 정면
        /// </summary>
        internal static Transform BuildWaistYaw(MahjongHalo cfg, Transform avatarRoot, Transform hips, string rootName, StringBuilder log)
        {
            var axes = new GameObject(rootName + WaistAxesSuffix).transform;
            axes.SetParent(hips, false);
            axes.rotation = avatarRoot.rotation * Quaternion.Euler(0f, 90f, 0f);
            var frame = new GameObject(rootName + WaistFrameSuffix).transform;
            frame.SetParent(avatarRoot, false);
            frame.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var c = frame.gameObject.AddComponent<VRCRotationConstraint>();
            c.Sources.Add(new VRCConstraintSource(axes, 1f));
            c.RotationAtRest = Vector3.zero;
            c.RotationOffset = Vector3.zero;
            c.AffectsRotationX = false;
            c.AffectsRotationY = true;
            c.AffectsRotationZ = false;
            c.Locked = true;
            c.IsActive = true;
            var yaw = new GameObject(WaistYawName).transform;
            yaw.SetParent(frame, false);
            yaw.localRotation = Quaternion.Euler(0f, -90f, 0f);
            // Hips 밑에 둔 빈 본 — root = Hips인 치마 PhysBone이면 체인에 끼어 흔들린다(D48과 같은 이유)
            KeepOutOfPhysBones(cfg, avatarRoot, new[] { axes }, "the waist axes", log);
            return yaw;
        }

        /// <summary>허리 링 방향 프레임 이름(D52) — `Hips/{root}_WaistAxes`, `{root}_WaistFrame/WaistYaw`</summary>
        public const string WaistAxesSuffix = "_WaistAxes", WaistFrameSuffix = "_WaistFrame", WaistYawName = "WaistYaw";

        /// <summary>
        /// 위치: 소스 0 = Hips(허리), 1 = 헤일로 HaloPin(헤일로가 있을 때 — D50, 전엔 Grip). 가중치는 모드 레이어가 바꾸고, 처음엔 헤일로.
        /// 회전: 소스 0 = HaloFrame(헤일로 — 머리 회전, 10-34), 1 = WaistYaw(허리 — Hips의 Y축 회전만, D52; 전엔 GlobalWeight 0 = 아바타 루트).
        /// 헤일로가 없으면 회전 소스는 WaistYaw 하나. 허리 높이 오프셋은 Precess에 있다
        /// </summary>
        static void AddRootConstraint(GameObject root, Transform hips, Transform haloPin, Transform haloFrame, Transform waistYaw)
        {
            var c = root.AddComponent<VRCPositionConstraint>();
            c.Sources.Add(new VRCConstraintSource(hips, haloPin != null ? 0f : 1f));
            if (haloPin != null)
            {
                c.Sources.Add(new VRCConstraintSource(haloPin, 1f));
                root.transform.position = haloPin.position;
            }
            c.PositionAtRest = root.transform.localPosition;
            c.PositionOffset = Vector3.zero;
            c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true;
            c.Locked = true;
            c.IsActive = true;

            // 헤일로는 머리 회전도 따라간다(10-34): 소스 0 = Head 밑 HaloFrame(빌드 때 haloRotation을 담은 빈 오브젝트), 오프셋 0.
            // 허리는 Hips의 Y축 회전(D52): 소스 1 = WaistYaw — 모드 클립이 두 소스 가중치를 움직인다(헤일로 1/0, 허리 0/1). GlobalWeight는 늘 1.
            // 전엔 GlobalWeight 0 = 쉬는 회전(아바타 루트)이라 VR에서 몸만 돌리면 링·아치가 몸 정면에서 어긋났다
            var r = root.AddComponent<VRCRotationConstraint>();
            if (haloFrame != null) r.Sources.Add(new VRCConstraintSource(haloFrame, 1f));
            r.Sources.Add(new VRCConstraintSource(waistYaw, haloFrame != null ? 0f : 1f));
            r.RotationAtRest = Vector3.zero;
            r.RotationOffset = Vector3.zero;
            r.AffectsRotationX = r.AffectsRotationY = r.AffectsRotationZ = true;
            r.GlobalWeight = 1f;
            r.Locked = true;
            r.IsActive = true;
            root.transform.rotation = haloFrame != null ? haloFrame.rotation : waistYaw.rotation;
        }

        /// <summary>헤일로 회전(머리 기준, 아바타 루트 축의 오일러 각 — Transform 회전과 같은 잣대): X + = 앞이 낮게, Z + = 왼쪽이 낮게, Y = 링을 제자리에서 돌림</summary>
        internal static Quaternion HaloTilt(MahjongHalo cfg) => Quaternion.Euler(cfg.haloRotation);

        /// <summary>
        /// 헤일로 자리(아바타 루트 로컬) — 빌드와 씬 미리보기가 같이 쓴다. 머리 기준: 중심 = Head 수직축, 머리 꼭대기(top, 못 쟀으면 Head + 0.25h) + haloHeight.
        /// 기준 본(anchored, D41): 중심 = 본 자리 + haloHeight(top은 쓰지 않는다).
        /// 반지름 = haloRadius × h(D37 — 머리 폭 맞춤은 뺐다). 앞뒤·좌우 옮김(D38) = 아바타 루트 축(쉬는 자세의 머리 방향 = 아바타 정면 +Z, 오른쪽 +X)으로
        /// haloRight·haloForward × h — 손잡이·HaloFrame·머리 위 Contact가 다 이 중심을 쓰고 Head(기준 본) 밑이라 그 본을 따라 돈다
        /// </summary>
        internal static void HaloPlace(MahjongHalo cfg, Vector3 boneLocal, bool anchored, float h, float top, out Vector3 centre, out float radius)
        {
            float baseY = anchored ? boneLocal.y : top < 0f ? boneLocal.y + 0.25f * h : top;
            centre = new Vector3(boneLocal.x + cfg.haloRight * h, baseY + cfg.haloHeight * h, boneLocal.z + cfg.haloForward * h);
            radius = cfg.haloRadius * h;
        }

        /// <summary>헤일로 기준 본(D41) 판정 — 빌드·인스펙터·자동 맞춤이 같이 쓴다</summary>
        internal enum AnchorState { Head, Bone, Missing, AvatarRoot, NotInAvatar, InRing }

        /// <summary>
        /// Head = 비어 있음(머리 기준), Bone = 쓸 수 있음. 나머지는 빌드가 WARN 후 머리로: Missing(골랐는데 지워짐 — EditorOnly 밑이라 빌드 때 사라진 것 포함),
        /// AvatarRoot(아바타 루트 자체 — 머리를 따라가지 않는 바닥 기준이라), NotInAvatar(다른 아바타·씬의 다른 오브젝트), InRing(이 링 자신·안 — 빌드가 만드는 계층)
        /// </summary>
        internal static AnchorState HaloAnchor(MahjongHalo cfg, Transform avatarRoot, out Transform bone)
        {
            bone = cfg.haloAnchor;
            if (bone == null)
                return KitMenuBuild.IsMissing(cfg, nameof(MahjongHalo.haloAnchor)) ? AnchorState.Missing : AnchorState.Head;
            if (avatarRoot == null) return AnchorState.NotInAvatar;
            if (bone == avatarRoot) return AnchorState.AvatarRoot;
            if (!bone.IsChildOf(avatarRoot)) return AnchorState.NotInAvatar;
            if (bone.IsChildOf(cfg.transform)) return AnchorState.InRing;
            return AnchorState.Bone;
        }

        internal static string AnchorWarning(AnchorState s, Transform bone) => s switch
        {
            AnchorState.Missing => "the halo anchor bone is gone (deleted, or EditorOnly)",
            AnchorState.AvatarRoot => "the halo anchor is the avatar root",
            AnchorState.NotInAvatar => $"the halo anchor '{(bone != null ? bone.name : "")}' is not inside this avatar",
            AnchorState.InRing => $"the halo anchor '{(bone != null ? bone.name : "")}' is inside the ring itself",
            _ => "",
        };

        /// <summary>머리 위 Contact 파라미터 이름(D48) — 첫 링(rootName = Orbit_Root)은 baseName 그대로, 다음 링은 rootName의 꼬리(Orbit_Root_1 → _1)를 붙인다</summary>
        internal static string OverHeadName(string baseName, string rootName)
            => rootName.StartsWith(MahjongHaloBuilder.RootName) ? baseName + rootName.Substring(MahjongHaloBuilder.RootName.Length) : baseName + "_" + rootName;

        /// <summary>
        /// 빌드가 아바타 본 밑에 둔 것(added — 헤일로 손잡이·HaloFrame, 머리 위 Contact, 허리 손잡이, 가슴 Contact)이 아바타 PhysBone 체인 안이면
        /// (체인 루트가 그 부모거나 그 위, 그 자리가 체인에서 빠져 있지 않음) 그 PhysBone의 ignoreTransforms에 넣는다 — 안 넣으면 체인의 뼈로 들어가 흔들리고,
        /// 본래 체인 끝도 바뀐다(왕관 본에 PhysBone(D41), root = Hips인 치마·root = Chest인 가슴 PhysBone(D48)). what = 로그에 쓸 이름
        /// </summary>
        static void KeepOutOfPhysBones(MahjongHalo cfg, Transform avatarRoot, Transform[] added, string what, StringBuilder log)
        {
            if (added == null || added.Length == 0) return;
            foreach (var pb in avatarRoot.GetComponentsInChildren<VRCPhysBone>(true))
            {
                var root = pb.rootTransform != null ? pb.rootTransform : pb.transform;
                if (root == null) continue;
                // 우리가 만든 것의 PhysBone(손잡이 자신·다른 링의 손잡이)은 건드리지 않는다
                if (System.Array.IndexOf(added, pb.transform) >= 0 || pb.transform.name.StartsWith(MahjongHaloBuilder.RootName)) continue;
                int n = 0;
                foreach (var t in added)
                {
                    if (t == null || !t.IsChildOf(root)) continue;
                    if (pb.ignoreTransforms != null && pb.ignoreTransforms.Any(x => x != null && t.IsChildOf(x))) continue; // 이미 빠진 자리
                    if (pb.ignoreTransforms == null) pb.ignoreTransforms = new System.Collections.Generic.List<Transform>();
                    pb.ignoreTransforms.Add(t);
                    n++;
                }
                if (n > 0) log.AppendLine($"{cfg.name}: {what} kept out of PhysBone '{pb.name}' ({n} ignored)");
            }
        }

        /// <summary>헤일로 패 크기 배율(× 허리 패) = 헤일로 반지름 × haloItemSize / 허리 패 — 허리보다 크게는 안 함</summary>
        internal static float HaloTileScale(MahjongHalo cfg, float haloRadius, float h)
            => Mathf.Clamp(cfg.haloItemSize * haloRadius / Mathf.Max(1e-4f, cfg.itemSize * h), 0.01f, 1f);

        /// <summary>
        /// 헤일로 리그(D30, 15절 · 10-34): Head 밑 `{root}_HaloHandle`(PhysBone, 헤일로 중심 0.06h 아래) → `Grip`(헤일로 중심),
        /// Head 밑 `{root}_HaloFrame`(헤일로 중심, 회전 = 아바타 루트 × haloRotation — Orbit_Root 회전 소스),
        /// `Orbit_Root/Precess/Tilt/{root}_WaistHandle`(PhysBone, 허리 링 중심 — D52, 전엔 Hips 밑 수평면) → `Grip_00…11`(보이는 링 둘레 12곳, 세로 끝 뼈 — AddWaistHandle).
        /// 둘 다 자기만 잡기·포즈 끔·Grab Movement 1.
        /// 허리 → 헤일로 판정용 머리 위 Contact 둘(Neck 밑, AddOverHeadReceivers).
        /// 크기: Orbit_Root 스케일 = 패 크기(HaloTileScale — 헤일로 반지름 × haloItemSize / 허리 패), Precess 스케일 = 반지름 보정(헤일로 반지름 / 허리 반지름 / 루트 스케일) —
        /// 패(Tiles 밑)는 슬롯의 위치·회전만 따라가므로 반지름과 패 크기가 따로 놀고, HeadChop 대상인 Tiles는 애니메이션하지 않는다.
        /// 처음 자세 = 헤일로(두 스케일, Precess 높이 0, Tilt 0, 허리 핸들 꺼짐) — 모드 레이어가 이어서 쓴다.
        /// 길이는 아바타 루트 로컬 — TransformPoint로 월드로(루트 스케일 반영)
        /// </summary>
        /// 기준 본(D41): haloBone = 그 본(아니면 Head) — 손잡이·HaloFrame이 그 밑. 1인칭 숨김(HeadChop)은 haloBone이 Head거나 그 밑일 때만
        /// (1인칭에서 Head 밑이 머리 쪽으로 오그라들어 링이 눈앞에 오는 게 이유라 — 손·어깨 같은 본이면 착용자에게도 보이는 게 맞다).
        /// 머리 위 Contact는 Head 밑이면 지금처럼 Neck 밑, 아니면 haloBone 밑. haloBone이 아바타 PhysBone 체인 안이면 우리 것을 그 체인에서 뺀다
        static MahjongHaloBuilder.HaloRig BuildHaloRig(MahjongHalo cfg, Transform avatarRoot, Animator animator, Transform haloBone, Transform head, Transform hips, float h,
            MahjongHaloBuilder.OrbitMetrics metrics, Vector3 haloCenter, float haloRadius, string rootName, MahjongHaloBuilder.Result built, StringBuilder log,
            out Transform haloPin, out Transform haloFrame)
        {
            bool underHead = head != null && haloBone.IsChildOf(head);
            float waistY = built.precess.localPosition.y;
            float radiusScale = Mathf.Min(1f, haloRadius / Mathf.Max(1e-4f, metrics.radius));
            // 패 크기 = 헤일로 반지름 × haloItemSize(왕관 둘레를 일정 비율로 채운다) — 허리 패(itemSize·h)보다 크게는 안 함
            float tileScale = HaloTileScale(cfg, haloRadius, h);
            var tilt = MahjongHaloBuilder.TiltRotation(cfg).eulerAngles;
            var rig = new MahjongHaloBuilder.HaloRig
            {
                haloPrefix = rootName + "_HaloGrab",
                waistPrefix = rootName + "_WaistGrab",
                scale = tileScale,
                precessScale = radiusScale / tileScale,
                waistPrecessY = waistY,
                h = h, // 잡기 신호(D49)의 떠오름 높이에도 쓴다(한 장씩이면 아래에서 같은 값을 다시 넣는다)
                waistTilt = new Vector3(Mathf.DeltaAngle(0f, tilt.x), Mathf.DeltaAngle(0f, tilt.y), Mathf.DeltaAngle(0f, tilt.z)),
                headChop = underHead,
            };
            var haloHandle = AddHandle(avatarRoot, haloBone, rootName + "_HaloHandle", haloCenter - Vector3.up * (0.06f * h),
                new[] { haloCenter }, 0.06f * h, rig.haloPrefix, out var haloGrips);
            var haloGrip = haloGrips[0];
            var frame = new GameObject(rootName + "_HaloFrame").transform;
            frame.SetParent(haloBone, false);
            frame.position = avatarRoot.TransformPoint(haloCenter);
            frame.rotation = avatarRoot.rotation * HaloTilt(cfg);
            haloFrame = frame;
            // D50: Orbit_Root·유령 링의 위치 소스는 Grip이 아니라 HaloFrame 밑 HaloPin — Grip은 PhysBone 끝이라 고개를 돌리면 늦게 따라온다(10-67).
            // HaloPin = 위치 Constraint(소스 Grip), GlobalWeight 0이면 쉬는 자리(로컬 0 = 헤일로 중심, 기준 본에 딱 붙음), 1이면 Grip.
            // 잡혀 있는 동안만 Grab 레이어가 1로 올린다(놓으면 0.25 s에 걸쳐 0 — Grip이 돌아오는 동안 튀지 않게)
            var pin = new GameObject(MahjongHaloBuilder.HaloPinName).transform;
            pin.SetParent(frame, false);
            var pinC = pin.gameObject.AddComponent<VRCPositionConstraint>();
            pinC.Sources.Add(new VRCConstraintSource(haloGrip, 1f));
            pinC.PositionAtRest = Vector3.zero;
            pinC.PositionOffset = Vector3.zero;
            pinC.AffectsPositionX = pinC.AffectsPositionY = pinC.AffectsPositionZ = true;
            pinC.GlobalWeight = 0f;
            pinC.Locked = true;
            pinC.IsActive = true;
            haloPin = pin;

            // 허리 손잡이(D52): 보이는 링 위 — Orbit_Root/Precess/Tilt 밑이라 링의 기울기·세차·방향(Hips Y축 회전)을 그대로 따라간다(전엔 Hips 밑 수평면이라
            // 기운 링(15°)과 링 반지름 × sin 15°(약 11~13 cm)까지 어긋나고, 몸을 돌리면 링과 따로 돌았다). 둘레 12곳(30°), 반지름은 이웃 Grip 뼈까지 현의 1.2배
            // (최소 0.12h — WaistGrabRadius) — 보이는 링 어디를 잡아도 걸린다. D53: Grip마다 세로 끝 뼈(endpointPosition) — 이게 없으면 아무 데도 안 잡혔다(10-72).
            // 가지가 여럿이라 _Angle 대신 머리 위 Contact로 판정(_Angle은 파라미터만 있고 판정에 안 쓴다)
            var waistHandle = AddWaistHandle(avatarRoot, built.tilt, rootName + "_WaistHandle", metrics.radius, h, SlotHeightReach(cfg) * h, rig.waistPrefix, out float waistGrab, out float waistSpan);
            log.AppendLine($"{cfg.name}: waist grips {WaistGrips} on the ring (tilted, turning with the Hips), grab radius {waistGrab:0.000} m, end bones ±{waistSpan:0.000} m");
            rig.haloHandlePath = UnityEditor.AnimationUtility.CalculateTransformPath(haloHandle, avatarRoot);
            rig.waistHandlePath = UnityEditor.AnimationUtility.CalculateTransformPath(waistHandle, avatarRoot);
            rig.haloPinPath = UnityEditor.AnimationUtility.CalculateTransformPath(pin, avatarRoot);
            // 머리 위 Contact 파라미터는 링마다(D48) — 첫 링(Orbit_Root)은 옛 이름 그대로, 다음 링은 루트 이름의 꼬리(_1…)를 붙인다
            rig.overHeadLeft = OverHeadName(MahjongHalo.OverHeadLeftParameterName, rootName);
            rig.overHeadRight = OverHeadName(MahjongHalo.OverHeadRightParameterName, rootName);
            rig.overHead = AddOverHeadReceivers(cfg, avatarRoot, animator, underHead ? null : haloBone, h, haloCenter, rig.overHeadLeft, rig.overHeadRight, log, out var overHeads);
            if (!rig.overHead)
                log.AppendLine($"WARN {cfg.name}: no Neck, Chest or Spine bone for the over-head contact — the waist ring goes back up only from the menu");
            // 기준 본이 아바타 PhysBone 체인 안이면(왕관·장식 본) 우리가 그 밑에 둔 것을 체인에서 뺀다(D41).
            // Hips 밑 허리 손잡이·Neck 밑 머리 위 Contact도 — 치마·머리카락 PhysBone의 root가 Hips·Neck면 체인에 끼어든다(D48)
            KeepOutOfPhysBones(cfg, avatarRoot, new[] { haloHandle, frame }, "halo parts", log);
            KeepOutOfPhysBones(cfg, avatarRoot, overHeads.ToArray(), "over-head contacts", log);
            // 허리 손잡이는 D52부터 링(Orbit_Root) 밑 — 아바타 PhysBone 체인에 들 일이 없다(Hips 밑 빈 본은 BuildWaistYaw가 뺀다)

            // 반지름을 패보다 더 줄이지 않는 경우(Precess 스케일 > 1)엔 bounds를 그만큼 넓힌다(루트 기준이라 패 크기는 그대로)
            if (built.items != null && rig.precessScale > 1f)
            {
                var b = built.items.localBounds;
                b.extents *= rig.precessScale;
                built.items.localBounds = b;
            }

            // 1인칭에선 헤일로를 숨긴다(10-32): 착용자 화면에선 Head 자식이 머리 쪽으로 오그라들어, Grip을 따라가는 링이 눈앞 한복판에 온다.
            // Tiles(패 본·Items 메시의 부모, 애니메이션 안 됨)를 Head Chop으로 0 — 거울·카메라·남 화면은 그대로. 켜고 끄는 건 모드 클립.
            // 기준 본이 Head 밑이 아니면(D41) 오그라들지 않으니 숨기지 않는다 — 컴포넌트도, 모드 클립의 곡선도 없음(rig.headChop)
            // 한 장씩 옮기기(D47)면 이펙트까지 만든 뒤 AddCascadeHeadChop(BuildRing)이 — 여기선 링째(D30)만
            if (underHead && built.sizes == null) AddHeadChop(built);

            built.root.transform.localScale = Vector3.one * rig.scale;
            var p = built.precess.localPosition;
            built.precess.localPosition = new Vector3(p.x, 0f, p.z);
            built.precess.localScale = Vector3.one * rig.precessScale;
            built.tilt.localRotation = Quaternion.identity;
            waistHandle.gameObject.SetActive(false);
            if (built.sizes != null) BuildCascade(cfg, avatarRoot, h, metrics, haloCenter, haloRadius, rootName, built, rig, pin, frame);
            return rig;
        }

        /// <summary>
        /// 한 장씩 옮기기(D47): 헤일로 자리에서 늘 같이 도는 슬롯만의 유령 링 `{root}_HaloRing`(아바타 루트 밑 — 위치 = HaloPin(D50, 전엔 Grip), 회전 = HaloFrame,
        /// 스케일 = 헤일로 패 크기, 그 밑은 지금(헤일로 자세)의 Precess/Tilt/Pivot/Slot_k 복사 — 헤일로일 때 Orbit_Root 슬롯과 같은 자리).
        /// Tile_k의 Parent Constraint에 소스 1 = 유령 Slot_k(가중치 0)를 더한다 — 모드 레이어가 두 소스 가중치(허리 ↔ 헤일로)를 쓴다.
        /// 모으기(Gather_k 쪽)는 같은 Constraint의 GlobalWeight(0 = 쉬는 자리 = Gather_k 밑)라 두 레이어가 겹치지 않는다(D50 — 전엔 Orbit_Root/Mix/Mix_k가 따로).
        /// Items bounds는 Orbit_Root가 허리에 있는 채로 패가 헤일로에 있을 수 있어 헤일로 자리까지 넓힌다
        /// </summary>
        static void BuildCascade(MahjongHalo cfg, Transform avatarRoot, float h, MahjongHaloBuilder.OrbitMetrics metrics, Vector3 haloCenter, float haloRadius,
            string rootName, MahjongHaloBuilder.Result built, MahjongHaloBuilder.HaloRig rig, Transform haloPin, Transform haloFrame)
        {
            var ghost = new GameObject(rootName + MahjongHaloBuilder.HaloRingSuffix).transform;
            ghost.SetParent(avatarRoot, false);
            ghost.SetPositionAndRotation(haloPin.position, haloFrame.rotation);
            ghost.localScale = Vector3.one * rig.scale;
            var pc = ghost.gameObject.AddComponent<VRCPositionConstraint>();
            pc.Sources.Add(new VRCConstraintSource(haloPin, 1f));
            pc.PositionAtRest = ghost.localPosition;
            pc.PositionOffset = Vector3.zero;
            pc.AffectsPositionX = pc.AffectsPositionY = pc.AffectsPositionZ = true;
            pc.Locked = true;
            pc.IsActive = true;
            var rc = ghost.gameObject.AddComponent<VRCRotationConstraint>();
            rc.Sources.Add(new VRCConstraintSource(haloFrame, 1f));
            rc.RotationAtRest = ghost.localEulerAngles;
            rc.RotationOffset = Vector3.zero;
            rc.AffectsRotationX = rc.AffectsRotationY = rc.AffectsRotationZ = true;
            rc.Locked = true;
            rc.IsActive = true;

            // 헤일로 자세(Precess 높이 0·반지름 보정·Tilt 0)를 그대로 복사 — 슬롯 본은 빈 본이라 Precess 밑은 Tilt/Pivot/Slot_k와 허리 손잡이(D52)뿐(이펙트는 이 뒤에 붙는다).
            // 허리 손잡이(Tilt/{root}_WaistHandle, PhysBone)는 Orbit_Root 쪽 하나만 — 복사본은 지운다(남기면 PhysBone·Transform이 두 배)
            var precess = Object.Instantiate(built.precess.gameObject, ghost, false).transform;
            precess.name = built.precess.name;
            precess.localPosition = built.precess.localPosition;
            precess.localRotation = built.precess.localRotation;
            precess.localScale = built.precess.localScale;
            var ghostWaist = precess.Find("Tilt/" + rootName + "_WaistHandle");
            if (ghostWaist != null) Object.DestroyImmediate(ghostWaist.gameObject);
            var ghostPivot = precess.Find("Tilt/Pivot");

            int n = built.tiles.Length;
            rig.ghostPath = ghost.name;
            rig.tilePaths = new string[n];
            rig.sizePaths = new string[n];
            rig.cascadeCount = MahjongHaloBuilder.DefaultCount(cfg);
            rig.h = h;
            for (int k = 0; k < n; k++)
            {
                // Tile_k: 소스 0 = 허리 Slot_k 1(BuildHierarchy), 소스 1 = 유령 Slot_k 0 — 모드 레이어가 두 가중치를, 모으기 레이어가 GlobalWeight를 쓴다
                var tc = built.tiles[k].GetComponent<VRCParentConstraint>();
                tc.Sources.Add(new VRCConstraintSource(ghostPivot.Find(built.slots[k].name), 0f));
                rig.tilePaths[k] = UnityEditor.AnimationUtility.CalculateTransformPath(built.tiles[k], avatarRoot);
                rig.sizePaths[k] = UnityEditor.AnimationUtility.CalculateTransformPath(built.sizes[k], avatarRoot);
            }

            // Items bounds(rootBone = Orbit_Root, 허리 자리·스케일 1 기준): 헤일로 원 + 고개 돌림·Grip 끌림 여유까지
            if (built.items != null)
            {
                var hipsLocal = built.root.transform.parent.InverseTransformPoint(built.root.transform.position);
                var b = built.items.localBounds;
                float reach = haloRadius + cfg.itemSize * h + 0.15f * h;
                var c = haloCenter - hipsLocal;
                b.Encapsulate(new Bounds(c, Vector3.one * (2f * reach)));
                built.items.localBounds = b;
            }
        }

        /// <summary>링째 옮기기(D30): Tiles 하나를 0 — 헤일로면 패·이펙트가 다 숨는다(모드 클립이 켜짐·scaleFactor를 바꾼다)</summary>
        static void AddHeadChop(MahjongHaloBuilder.Result built)
        {
            var chop = built.root.AddComponent<VRCHeadChop>();
            chop.targetBones = new[]
            {
                new VRCHeadChop.HeadChopBone
                {
                    transform = built.tilesRoot, scaleFactor = 0f, applyCondition = VRCHeadChop.HeadChopBone.ApplyCondition.AlwaysApply,
                },
            };
        }

        /// <summary>
        /// 한 장씩 옮기기(D47)의 1인칭 숨김(D48): 부모(Tiles) 0 + 자식(Size_k) 1을 겹치지 않는다(모으기면 Tiles/Gather_k/Size_k — Gather_k도 항목에 넣지 않는다, D50) — VRCHeadChop은 자식 항목의 1이 부모의 0을 덮어
        /// 그 부분을 다시 보이게 하는 용도라, D47처럼 Tiles 0 · Size_k 1이면 헤일로에 머무는 동안 패가 1인칭 눈앞에 다시 보인다(10-32 회귀).
        /// 그래서 Tiles 자체는 항목에서 빼고 Tiles의 자식마다 항목 하나: 0 ~ n−1 = Size_k(패마다 — 전환 중 계단), n ~ = 그 밖의 자식(Items·금가루·
        /// 터짐·꼬리 — 파티클은 Hierarchy 스케일이라 0이면 안 보인다). 처음(헤일로) 다 0, 모드 클립이 Halo 0 · Waist 1 · 전환 중 패마다 계단 / 나머지 1.
        /// halo.chopBones = 항목 수(컨트롤러가 곡선을 그만큼 만든다)
        /// </summary>
        static void AddCascadeHeadChop(MahjongHaloBuilder.Result built, MahjongHaloBuilder.HaloRig halo)
        {
            // D50: 모으기가 켜져 있으면 Size_k는 Tiles/Gather_k 밑 — Gather_k는 항목에서 뺀다(Gather_k 1이 Size_k 0과 부모·자식으로 겹치지 않게, D48)
            var targets = new System.Collections.Generic.List<Transform>(built.sizes);
            foreach (Transform t in built.tilesRoot)
                if (System.Array.IndexOf(built.sizes, t) < 0 && (built.anchors == null || System.Array.IndexOf(built.anchors, t) < 0)) targets.Add(t);
            var chop = built.root.AddComponent<VRCHeadChop>();
            chop.targetBones = targets.Select(t => new VRCHeadChop.HeadChopBone
            {
                transform = t, scaleFactor = 0f, applyCondition = VRCHeadChop.HeadChopBone.ApplyCondition.AlwaysApply,
            }).ToArray();
            halo.chopBones = targets.Count;
        }

        /// <summary>허리 Grip 반지름 하한 (× Hips 높이) — 10-34에서 0.06 → 0.12(잡기 어렵다는 인게임 의견). D52부터는 링 간격으로 정한 값과 큰 쪽</summary>
        public const float WaistGripRadius = 0.12f;

        /// <summary>
        /// 허리 손잡이 점 수(D52 — 8 → 12, 30° 간격)와 덮는 배율.
        /// 잡히는 뼈(D53): PhysBone은 자식이 여럿인 Transform을 무시한다(multiChildType 기본 Ignore — SDK 툴팁 "By default those transforms are ignored").
        /// 그래서 루트(손잡이) → Grip 가지는 뼈가 아니고, Grip은 길이 0인 끝이라 잡을 선분이 없었다 — D52 전(Hips 밑 8곳)부터 허리 손잡이는 아예 못 잡는 구조(10-72).
        /// endpointPosition으로 Grip마다 끝 뼈(가상)를 하나씩 붙인다: Grip을 링 면 아래 WaistGripHalfSpan에 두고 끝을 위로 그 두 배 — 뼈 = 링 면을 가운데에 둔 세로 선분.
        /// 링 위 한 점에서 가장 가까운 뼈까지는 수평 현 길이로 많아야 2R × sin(180° / 24) = 2R × sin 7.5°, 높이는 뼈가 패의 위아래 폭을 덮는다.
        /// 잡기 반지름 = max(0.12h, 1.2 × 2R × sin 7.5°) — 1.2배면 두 뼈 한가운데에서도 뼈 끝 위아래로 0.66 × 현(R 0.5 m면 약 8.6 cm) 더 걸린다
        /// </summary>
        public const int WaistGrips = 12;
        internal const float WaistGripCover = 1.2f;

        /// <summary>허리 잡기 반지름(아바타 루트 로컬 길이) — 빌드와 하네스가 같이 쓴다. 가장 가까운 Grip 뼈까지 수평 현 2R sin(180° / 2N)의 1.2배, 하한 0.12h</summary>
        public static float WaistGrabRadius(float ringRadius, float h)
        {
            float chord = 2f * ringRadius * Mathf.Sin(Mathf.PI / (2f * WaistGrips));
            return Mathf.Max(WaistGripRadius * h, WaistGripCover * chord);
        }

        /// <summary>
        /// Grip 끝 뼈의 반 길이(아바타 루트 로컬, D53) — 패가 링 면에서 벗어나는 최대 높이(slotHeight)와 0.03h 중 큰 것.
        /// 뼈는 링 면 −반 길이 ~ +반 길이(Grip을 아래에 두고 endpointPosition = (0, 2 × 반 길이, 0))
        /// </summary>
        public static float WaistGripHalfSpan(float h, float slotHeight) => Mathf.Max(WaistGripMinHalfSpan * h, slotHeight);
        internal const float WaistGripMinHalfSpan = 0.03f;

        /// <summary>패가 링 면에서 벗어나는 최대 높이(× h 전, OrbitBounds와 같은 식) — 출렁임 + 높이 차 + 느린 출렁임</summary>
        public static float SlotHeightReach(MahjongHalo cfg) => Mathf.Max(0f, cfg.bobAmplitude) + Mathf.Max(0f, cfg.heightJitter) + Mathf.Max(0f, cfg.bobJitter);

        /// <summary>
        /// 허리 → 헤일로 판정: 헤일로 자리(머리 위)에 Contact Receiver 둘(태그 HandL·HandR, 자기 손만, 로컬, Constant, 반지름 haloLiftRadius).
        /// Head 밑이면 1인칭에서 head chop으로 오그라들 수 있어 Neck 밑에 둔다(없으면 Chest). 파라미터는 가슴 Contact처럼 이름을 바꾸지 않는다.
        /// onBone(D41 — Head 밑이 아닌 기준 본): 그 본 밑에 둔다(헤일로를 따라가게). added = 이번에 만든 Contact 오브젝트
        /// </summary>
        static bool AddOverHeadReceivers(MahjongHalo cfg, Transform avatarRoot, Animator animator, Transform onBone, float h, Vector3 haloCenter,
            string left, string right, StringBuilder log, out System.Collections.Generic.List<Transform> added)
        {
            added = new System.Collections.Generic.List<Transform>();
            var bone = onBone != null ? onBone : animator.GetBoneTransform(HumanBodyBones.Neck) ?? animator.GetBoneTransform(HumanBodyBones.Chest)
                ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            if (bone == null) return false;
            var center = avatarRoot.TransformPoint(haloCenter);
            // 링마다 자기 이름(D48) — 링이 여럿이고 기준 본·자리가 다르면 판정이 섞이지 않게(예전엔 같은 이름이면 첫 링 것을 같이 썼다)
            foreach (var (tag, parameter) in new[] { ("HandL", left), ("HandR", right) })
            {
                if (bone.Find(parameter) != null) continue; // 같은 이름이 이미 있으면(다시 빌드 등) 그것을 쓴다
                var go = new GameObject(parameter);
                go.transform.SetParent(bone, false);
                go.transform.position = center;
                added.Add(go.transform);
                var r = go.AddComponent<VRCContactReceiver>();
                r.shapeType = ContactBase.ShapeType.Sphere;
                r.radius = cfg.haloLiftRadius * h * WorldScale(avatarRoot) / WorldScale(go.transform);
                r.collisionTags = new System.Collections.Generic.List<string> { tag };
                r.allowSelf = true;
                r.allowOthers = false;
                r.localOnly = true;
                r.receiverType = ContactReceiver.ReceiverType.Constant;
                r.parameter = parameter;
            }
            log.AppendLine($"{cfg.name}: over-head contact on {bone.name}, radius {cfg.haloLiftRadius * h:0.000} m");
            return true;
        }

        /// <summary>
        /// Transform의 월드 배율(D48) — 세 축 절댓값 중 가장 큰 것(하한 1e-4). 반지름(Contact·PhysBone)을 월드 길이로 맞출 때 나누는 값.
        /// 예전엔 lossyScale.x를 그대로 써서 미러 리그(왼쪽 본 (−1, 1, 1))에선 1e-4로 잘려 반지름이 만 배가 됐다
        /// </summary>
        internal static float WorldScale(Transform t)
        {
            var s = t.lossyScale;
            return Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z))));
        }

        /// <summary>bone 밑에 PhysBone 루트(rootPos) + 끝 Grip(gripPos마다 하나, 여럿이면 Grip_00…). 위치는 아바타 루트 로컬, radius는 월드로 바꿔 루트 Transform 스케일로 나눈다</summary>
        static Transform AddHandle(Transform avatarRoot, Transform bone, string name, Vector3 rootPos, Vector3[] gripPos, float radius, string prefix,
            out Transform[] grips)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bone, false);
            go.transform.position = avatarRoot.TransformPoint(rootPos);
            go.transform.rotation = avatarRoot.rotation;
            grips = new Transform[gripPos.Length];
            for (int i = 0; i < gripPos.Length; i++)
            {
                var g = new GameObject(gripPos.Length == 1 ? "Grip" : $"Grip_{i:00}");
                g.transform.SetParent(go.transform, false);
                g.transform.position = avatarRoot.TransformPoint(gripPos[i]);
                g.transform.rotation = avatarRoot.rotation;
                grips[i] = g.transform;
            }
            AddGrabBone(go, radius * WorldScale(avatarRoot) / WorldScale(go.transform), prefix);
            return go.transform;
        }

        /// <summary>
        /// 허리 손잡이(D52): 링 프레임(Tilt — 빌드 때 허리 자세, Orbit_Root·Precess·Tilt 스케일 1이라 로컬 길이 = 아바타 루트 로컬) 밑 원점에 PhysBone 루트,
        /// Tilt 평면 위 반지름 ringRadius 원에 Grip_00…(정면 +Z부터 WaistGrips곳). radius = 잡기 반지름(아바타 루트 로컬).
        /// D53: Grip은 링 면 아래 반 길이(WaistGripHalfSpan — slotHeight = 패가 링 면에서 벗어나는 최대 높이)에, endpointPosition = 위로 두 배 —
        /// Grip마다 링 면을 가로지르는 세로 끝 뼈가 생겨 그게 잡힌다(루트는 자식이 여럿이라 PhysBone이 무시한다). 잡으면(Grab Movement 1) Grip이 돌 뿐 — Grip엔 아무것도 안 달렸다
        /// </summary>
        static Transform AddWaistHandle(Transform avatarRoot, Transform tilt, string name, float ringRadius, float h, float slotHeight, string prefix, out float radius, out float halfSpan)
        {
            var go = new GameObject(name);
            go.transform.SetParent(tilt, false);
            halfSpan = WaistGripHalfSpan(h, slotHeight);
            for (int i = 0; i < WaistGrips; i++)
            {
                float a = i * Mathf.PI * 2f / WaistGrips;
                var g = new GameObject($"Grip_{i:00}").transform;
                g.SetParent(go.transform, false);
                g.localPosition = new Vector3(Mathf.Sin(a) * ringRadius, -halfSpan, Mathf.Cos(a) * ringRadius);
            }
            radius = WaistGrabRadius(ringRadius, h);
            var pb = AddGrabBone(go, radius * WorldScale(avatarRoot) / WorldScale(go.transform), prefix);
            // 끝 뼈는 Grip 로컬(= Tilt 로컬, 스케일 1·회전 0)
            pb.endpointPosition = new Vector3(0f, 2f * halfSpan, 0f);
            return go.transform;
        }

        /// <summary>잡기 전용 PhysBone(자기만 잡기·포즈 끔·충돌 끔·Grab Movement 1·중력 0). localRadius = 그 Transform 스케일 기준 반지름</summary>
        static VRCPhysBone AddGrabBone(GameObject go, float localRadius, string prefix)
        {
            var pb = go.AddComponent<VRCPhysBone>();
            pb.version = VRCPhysBoneBase.Version.Version_1_1;
            pb.integrationType = VRCPhysBoneBase.IntegrationType.Simplified;
            pb.pull = 0.2f;
            pb.spring = 0.2f;
            pb.stiffness = 0.3f;
            pb.gravity = 0f;
            pb.immobile = 0f;
            pb.limitType = VRCPhysBoneBase.LimitType.None;
            pb.radius = localRadius;
            pb.allowCollision = VRCPhysBoneBase.AdvancedBool.False;
            pb.allowGrabbing = VRCPhysBoneBase.AdvancedBool.True;
            pb.allowPosing = VRCPhysBoneBase.AdvancedBool.False;
            pb.grabFilter = new VRCPhysBoneBase.PermissionFilter { allowSelf = true, allowOthers = false };
            pb.grabMovement = 1f;
            pb.maxStretch = 1f;
            pb.snapToHand = false;
            pb.parameter = prefix;
            return pb;
        }

        /// <summary>
        /// 모으기 동작 감지: 가슴 높이 몸 앞면(메시로 잰다, 0.08h~0.3h — 못 재면 0.08h)에 Contact Receiver 둘
        /// (태그 HandL·HandR, 자기 손만, 로컬, Constant). 구의 반이 몸 밖에 나와 몸통이 두꺼워도 주먹이 닿는다.
        /// 파라미터는 동기화하지 않고 이름도 바꾸지 않는다 — 링이 여럿이어도 뜻이 같다
        /// </summary>
        static void AddChestReceivers(MahjongHalo cfg, Transform avatarRoot, Animator animator, float h, StringBuilder log)
        {
            var chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            if (chest == null)
            {
                log.AppendLine($"WARN {cfg.name}: no Chest or Spine bone — the gather gesture can't be detected");
                return;
            }
            float front = MahjongHaloMeasure.ChestFront(avatarRoot, animator, cfg.transform, chest, h);
            float ahead = front < 0f ? 0.08f * h : Mathf.Clamp(front, 0.08f * h, 0.3f * h);
            if (chest.Find(MahjongHalo.ChestLeftParameterName) == null)
                log.AppendLine($"{cfg.name}: chest contact {ahead:0.000} m in front of the chest bone" + (front < 0f ? " (no body mesh there)" : "") +
                               $", radius {cfg.gatherChestRadius * h:0.000} m");
            // h·ahead는 아바타 루트 로컬 — 루트 스케일(Kipfel 1.12)을 곱해 월드로
            var center = avatarRoot.TransformPoint(avatarRoot.InverseTransformPoint(chest.position) + Vector3.forward * ahead);
            var added = new System.Collections.Generic.List<Transform>();
            foreach (var (tag, parameter) in new[]
                     {
                         ("HandL", MahjongHalo.ChestLeftParameterName), ("HandR", MahjongHalo.ChestRightParameterName),
                     })
            {
                if (chest.Find(parameter) != null) continue; // 링이 여럿이면 하나만
                var go = new GameObject(parameter);
                go.transform.SetParent(chest, false);
                go.transform.position = center;
                added.Add(go.transform);
                var r = go.AddComponent<VRCContactReceiver>();
                r.shapeType = ContactBase.ShapeType.Sphere;
                r.radius = cfg.gatherChestRadius * h * WorldScale(avatarRoot) / WorldScale(go.transform);
                r.collisionTags = new System.Collections.Generic.List<string> { tag };
                r.allowSelf = true;
                r.allowOthers = false;
                r.localOnly = true;
                r.receiverType = ContactReceiver.ReceiverType.Constant;
                r.parameter = parameter;
            }
            // 가슴 PhysBone(root = Chest)이 있으면 체인에서 뺀다(D48)
            KeepOutOfPhysBones(cfg, avatarRoot, added.ToArray(), "chest contacts", log);
        }

        /// <summary>
        /// 항목마다 아이콘(D51 — MahjongHaloIcons: 루트·켜기·허리·정렬·고정·역만·세트마다·내 손패·이펙트·단계마다).
        /// 켜기/끄기 토글 하나를 메뉴 루트에. 얼굴 세트를 고르거나 모으기 고정이 있으면 루트에 하위 메뉴(menuName) — 안에 토글 "On",
        /// 정렬 버튼 "Arrange"(D43, 로컬, 저장 안 함), 모으기 고정 토글 "Hold"(로컬, 저장 안 함), 하위 메뉴(FaceSetMenuLabel, 세트마다 Int 토글). 글자는 menuLanguage. 항목이 많으면 MA가 다음 페이지로 나눈다
        /// </summary>
        static GameObject AddMenu(MahjongHalo cfg, System.Collections.Generic.List<int> sets, bool halo, out bool submenu)
        {
            string title = string.IsNullOrEmpty(cfg.menuName) ? "Mahjong Halo" : cfg.menuName;
            var root = new GameObject(title);
            root.transform.SetParent(cfg.transform, false);
            root.AddComponent<ModularAvatarMenuInstaller>();
            bool fxLevel = cfg.HasFxMenuLevel;
            bool soundMenu = cfg.HasSoundMenu && MahjongHaloSounds.Any;
            submenu = !(sets.Count < 2 && !cfg.HasGatherLock && !cfg.HasGatherButton && !halo && !fxLevel && !soundMenu);
            if (!submenu)
            {
                AddToggle(root, title, MahjongHalo.ParameterName, 1f, true, icon: MahjongHaloIcons.Menu);
                return root;
            }
            AddSubmenu(root, title, MahjongHaloIcons.Menu);
            string on = MahjongHalo.Pick(cfg.menuLanguage, "On", "オン", "켜기");
            AddToggle(NewChild(on, root.transform), on, MahjongHalo.ParameterName, 1f, true, icon: MahjongHaloIcons.On);
            if (halo)
            {
                // 그랩과 같은 Bool — 데스크톱·확실하게 바꾸고 싶을 때. 저장·기본은 처음 위치(D49)대로 — 파라미터 선언(MA Parameters)과 같게
                string waist = MahjongHalo.Pick(cfg.menuLanguage, "Waist", "腰", "허리");
                AddToggle(NewChild(waist, root.transform), waist, MahjongHalo.WaistParameterName, 1f, WaistDefault(cfg) > 0.5f, saved: WaistSaved(cfg), icon: MahjongHaloIcons.Waist);
            }
            if (cfg.HasGatherButton)
            {
                // 정렬 버튼(D43) — 누르는 동안 1. 손짓 모으기와 같은 결과, 모여 있을 때 누르면 풀기(로컬, 저장 안 함)
                string arrange = MahjongHalo.Pick(cfg.menuLanguage, "Arrange", "理牌", "정렬");
                AddButton(NewChild(arrange, root.transform), arrange, MahjongHalo.GatherButtonParameterName, MahjongHaloIcons.Arrange);
            }
            // 화료 버튼(D55)은 D58에서 뺐다 — 정렬·손짓으로 모을 때마다 화료로 끝난다
            if (cfg.HasGatherLock)
            {
                string hold = MahjongHalo.Pick(cfg.menuLanguage, "Hold", "固定", "고정");
                AddToggle(NewChild(hold, root.transform), hold, MahjongHalo.GatherLockParameterName, 1f, false, synced: false, saved: false, icon: MahjongHaloIcons.Hold);
            }
            if (sets.Count >= 2)
            {
                var setMenu = NewChild(cfg.FaceSetMenuLabel, root.transform);
                AddSubmenu(setMenu, setMenu.name, MahjongHaloIcons.Yakuman);
                foreach (int i in sets)
                {
                    string name = cfg.faceSets[i].Label(cfg.menuLanguage);
                    if (string.IsNullOrEmpty(name)) name = $"Set {i}";
                    AddToggle(NewChild(name, setMenu.transform), name, MahjongHalo.FaceSetParameterName, i, i == cfg.DefaultFaceSet, synced: false, icon: MahjongHaloIcons.SetGuid(cfg, i));
                }
            }
            if (fxLevel) AddFxMenu(cfg, root.transform);
            if (soundMenu)
            {
                // 소리(D56) — 동기화 Bool, 저장, 기본 켬. 끄면 효과음 AudioSource가 꺼져 모두에게 안 들린다
                string sound = MahjongHalo.Pick(cfg.menuLanguage, "Sound", "サウンド", "소리");
                AddToggle(NewChild(sound, root.transform), sound, MahjongHalo.SoundParameterName, 1f, true, icon: MahjongHaloIcons.Sound);
            }
            return root;
        }

        /// <summary>
        /// 이펙트 ▸(fx-menu-design 3-4): 단계 토글 4개(끔 · 금가루 끔 · 보통 · 화려하게, 값 3·2·0·1). 토글은 메뉴 Int(로컬) — 기본 토글 = 값 0(보통).
        /// 색 ▸(8가지)는 D44(10-57)에서 뺐다 — 색은 인스펙터에서만
        /// </summary>
        static void AddFxMenu(MahjongHalo cfg, Transform parent)
        {
            var l = cfg.menuLanguage;
            var fxMenu = NewChild(MahjongHalo.Pick(l, "Effects", "エフェクト", "이펙트"), parent);
            AddSubmenu(fxMenu, fxMenu.name, MahjongHaloIcons.Effects);
            foreach (int j in MahjongHalo.FxLevelMenuOrder)
            {
                var n = MahjongHalo.FxLevelNames[j];
                string name = MahjongHalo.Pick(l, n[0], n[1], n[2]);
                AddToggle(NewChild(name, fxMenu.transform), name, MahjongHalo.FxLevelParameterName, j, j == MahjongHalo.FxLevelNormal, synced: false, icon: MahjongHaloIcons.FxLevelGuid(j));
            }
        }

        /// <summary>
        /// MA 뒤(Transforming): 만들어진 Expression Menu에서 Mahjong Halo 메뉴가 어디 들어갔나 — 켜기 토글(파라미터 MahjongHalo_On, MA가 internal 이름
        /// `MahjongHalo_On$해시`로 바꾼다)로 찾는다. 링 하나: 하위 메뉴형은 KitMenuBuild.CheckMenu, 토글 하나형은 CheckControl(없거나 두 번이면 WARN).
        /// 링이 여럿이면 켜기 토글 수 = 메뉴를 넣은 링 수인지만 본다(링마다 이름이 달라 어느 것이 어느 링인지는 가리지 않는다).
        /// 결과는 빌드 로그에 이어 쓰고 마지막 빌드 기록(menuPaths·경고)에 더한다
        /// </summary>
        static void CheckMenus(BuildContext ctx)
        {
            var st = ctx.GetState<MenuState>();
            if (st.menus.Count == 0 && st.rings == 0) return;
            var log = new StringBuilder();
            log.AppendLine($"[{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}] Pyrite9 Mahjong Halo {MahjongHaloConst.Version} — {ctx.AvatarRootObject.name}: " +
                           (st.menus.Count > 0 ? "menu check (after Modular Avatar)" : "synced bits check (after Modular Avatar)"));
            var paths = new System.Collections.Generic.List<string>();
            bool ran = false;
            try
            {
                var desc = ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
                // 아바타 전체 동기화 bit(MA가 파라미터를 다 넣은 뒤) — 256을 넘으면 업로드가 막힌다. 이펙트 메뉴를 끄면 줄어드는 만큼을 같이(fx-menu-design 2-3)
                var ep = desc != null ? desc.expressionParameters : null;
                if (ep != null)
                {
                    int cost = ep.CalcTotalCost();
                    if (cost > VRCExpressionParameters.MAX_PARAMETER_COST)
                        log.AppendLine($"WARN The avatar syncs {cost} bits — over {VRCExpressionParameters.MAX_PARAMETER_COST}." +
                                       (st.fxBits > 0 ? $" Turning off the Mahjong Halo effects menu (Effects: In the menu, Level) saves {st.fxBits} bits." : ""));
                }
                var root = desc != null ? desc.expressionsMenu : null;
                if (st.menus.Count == 0) { }
                else if (root == null) log.AppendLine("menu check: no Expression Menu — skipped");
                else
                {
                    bool OnToggle(VRCExpressionsMenu.Control c) =>
                        c.type == VRCExpressionsMenu.Control.ControlType.Toggle && c.parameter != null && c.parameter.name != null
                        && (c.parameter.name == MahjongHalo.ParameterName || c.parameter.name.StartsWith(MahjongHalo.ParameterName + "$"));
                    if (st.menus.Count == 1)
                    {
                        var (place, submenu, title) = st.menus[0];
                        paths = submenu
                            ? KitMenuBuild.CheckMenu(root, m => m.controls != null && m.controls.Any(c => c != null && OnToggle(c)), place, $"the '{title}' submenu", log)
                            : KitMenuBuild.CheckControl(root, OnToggle, place, $"the '{title}' toggle", log);
                    }
                    else
                    {
                        paths = KitMenuBuild.FindControl(root, OnToggle);
                        int n = KitMenuBuild.CountControls(root, OnToggle);
                        string At(string p) => p.Length == 0 ? "the root" : $"'{p}'";
                        if (paths.Count > 0) log.AppendLine($"menu (built): {string.Join(", ", paths.Select(At))} ({st.menus.Count} rings)");
                        if (n < st.menus.Count)
                            log.AppendLine($"WARN {st.menus.Count - n} of {st.menus.Count} Mahjong Halo menus are not in the built Expression Menu — check Install to");
                        else if (n > st.menus.Count)
                            log.AppendLine($"WARN the Mahjong Halo on / off toggle is in the built Expression Menu {n} times for {st.menus.Count} rings");
                    }
                    ran = true;
                }
            }
            catch (System.Exception e)
            {
                log.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            var lines = log.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            bool menus = st.menus.Count > 0;
            // 메뉴를 넣은 링이 없으면 bit 확인만 — 할 말(WARN·EXCEPTION)이 없으면 로그도 기록도 그대로
            if (!menus && !lines.Any(l => l.StartsWith("WARN ") || l.StartsWith("EXCEPTION "))) return;
            KitBuildLog.Write(log.ToString());
            var rec = KitBuildRecord<MhBuildEntry>.Get(ctx.AvatarRootObject.name);
            if (rec != null)
            {
                if (menus)
                {
                    rec.menuChecked = ran;
                    rec.menuPaths = paths;
                }
                foreach (var line in lines)
                {
                    if (line.StartsWith("WARN ")) rec.warnings.Add(line.Substring(5));
                    else if (line.StartsWith("EXCEPTION ")) rec.warnings.Add("Build error: " + line.Substring(10).Split('\n')[0]);
                }
                KitBuildRecord<MhBuildEntry>.Put(rec);
            }
            foreach (var line in lines.Where(l => l.StartsWith("WARN ")))
                Debug.LogWarning("[Pyrite9 Mahjong Halo] " + line.Substring(5));
        }

        static GameObject NewChild(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        // 아이콘(D51): icon = MahjongHaloIcons의 guid — 파일이 없으면 아이콘 없이
        static void AddSubmenu(GameObject go, string name, string icon = null)
        {
            var item = go.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control { name = name, type = VRCExpressionsMenu.Control.ControlType.SubMenu, icon = MahjongHaloIcons.Load(icon) };
            item.MenuSource = SubmenuSource.Children;
        }

        static void AddToggle(GameObject go, string name, string parameter, float value, bool isDefault, bool synced = true, bool saved = true, string icon = null)
        {
            var item = go.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                name = name,
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                icon = MahjongHaloIcons.Load(icon),
                value = value,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = parameter },
            };
            item.isSynced = synced;
            item.isSaved = saved;
            item.isDefault = isDefault;
            item.automaticValue = false;
        }

        static void AddButton(GameObject go, string name, string parameter, string icon = null)
        {
            var item = go.AddComponent<ModularAvatarMenuItem>();
            item.Control = new VRCExpressionsMenu.Control
            {
                name = name,
                type = VRCExpressionsMenu.Control.ControlType.Button,
                icon = MahjongHaloIcons.Load(icon),
                value = 1f,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = parameter },
            };
            item.isSynced = false;
            item.isSaved = false;
            item.isDefault = false;
            item.automaticValue = false;
        }

        static string UniqueChildName(Transform parent, string baseName)
        {
            string name = baseName;
            for (int i = 1; parent.Find(name) != null; i++) name = $"{baseName}_{i}";
            return name;
        }
    }
}
