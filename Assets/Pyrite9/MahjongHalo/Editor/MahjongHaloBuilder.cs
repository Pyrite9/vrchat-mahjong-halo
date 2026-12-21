using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 설정 → 계층과 움직임 클립 (orbit-ring.md 2·4절). NDMF 패스와 개발 미리보기가 같이 쓴다.
    /// Orbit_Root / Precess / Tilt / Pivot / Slot_00…  — 슬롯 본이 자전·출렁임, 물체는 Slot_xx/Item 밑
    /// </summary>
    public static class MahjongHaloBuilder
    {
        public const string RootName = "Orbit_Root";
        const float GoldenAngle = 137.50776f;
        const int SineKeysPerCycle = 12;

        /// <summary>클립 하나에 굽기 위해 맞춘 주기. 클립 길이 = 가장 긴 주기, 나머지는 그 정수분의 1</summary>
        public struct Timing
        {
            public float length;
            public int orbitCycles, precessCycles, spinCycles, bobCycles;

            public float Period(int cycles) => cycles > 0 ? length / cycles : 0f;

            /// <summary>패 하나가 아바타 기준 같은 지점을 다시 지나기까지(공전 + 세차, 같은 방향)</summary>
            public float PassPeriod => length / (orbitCycles + precessCycles);
        }

        public static Timing ComputeTiming(MahjongHalo cfg)
        {
            float spin = cfg.spinAxis == MahjongSpinAxis.FaceOutFlip ? 0f : cfg.spinPeriod;
            float length = Mathf.Max(cfg.orbitPeriod, spin, cfg.bobPeriod);
            if (cfg.precess) length = Mathf.Max(length, cfg.precessPeriod);
            return new Timing
            {
                length = length,
                orbitCycles = Cycles(length, cfg.orbitPeriod),
                precessCycles = cfg.precess ? Cycles(length, cfg.precessPeriod) : 0,
                spinCycles = Cycles(length, cfg.spinPeriod),
                bobCycles = Cycles(length, cfg.bobPeriod),
            };
        }

        static int Cycles(float length, float period) => Mathf.Max(1, Mathf.RoundToInt(length / period));

        public static string SlotName(int k) => $"Slot_{k:00}";

        /// <summary>굽는 얼굴 세트 번호(faceSets 안, 12절). 세트를 안 쓰면 빈 목록, 세트 메뉴나 메뉴 자체(installMenu)가 꺼지면 기본 세트 하나 —
        /// 메뉴가 없으면 고를 길이 없다(파라미터 이름도 MA가 바꾼다)</summary>
        public static List<int> BakedSets(MahjongHalo cfg)
        {
            var list = new List<int>();
            if (!cfg.UsesFaceSets) return list;
            if (!cfg.faceSetMenu || !cfg.installMenu) { list.Add(cfg.DefaultFaceSet); return list; }
            for (int i = 0; i < cfg.faceSets.Length && i < 256; i++)
                if (cfg.faceSets[i]?.Count > 0) list.Add(i);
            return list;
        }

        static int SetCount(MahjongFaceSet f) => Mathf.Min(f.Count, MahjongHalo.MaxCount);

        /// <summary>슬롯(본) 수: 세트를 쓰면 굽는 세트 중 가장 많은 물체 수, 아니면 count</summary>
        public static int SlotCount(MahjongHalo cfg)
        {
            if (!cfg.UsesFaceSets) return cfg.count;
            int n = 0;
            foreach (int i in BakedSets(cfg)) n = Mathf.Max(n, SetCount(cfg.faceSets[i]));
            return n;
        }

        /// <summary>처음(기본 세트) 보이는 물체 수 — 나머지 슬롯은 Tile 스케일 0</summary>
        public static int DefaultCount(MahjongHalo cfg) => cfg.UsesFaceSets ? SetCount(cfg.faceSets[cfg.DefaultFaceSet]) : cfg.count;

        /// <summary>슬롯 k의 Variant 본 수. 세트면 그 슬롯이 마지막 물체이면서 순환하는 세트 중 가장 긴 순환</summary>
        static int VariantCount(MahjongHalo cfg, int k)
        {
            if (!cfg.UsesFaceSets) return cfg.CycleFor(k)?.VariantCount ?? 0;
            int v = 0;
            foreach (int i in BakedSets(cfg))
            {
                var f = cfg.faceSets[i];
                if (f.Cycles && SetCount(f) - 1 == k) v = Mathf.Max(v, f.cycle.Length);
            }
            return v;
        }

        public static string ShapeName(int set) => $"Set_{set:00}";

        /// <summary>세트 번호를 담는 동기화 Bool 수 = 굽는 세트 중 가장 큰 번호를 2진수로 쓸 자릿수(7종이면 3)</summary>
        public static int SetBits(MahjongHalo cfg)
        {
            int max = 0;
            foreach (int i in BakedSets(cfg)) max = Mathf.Max(max, i);
            int bits = 1;
            while (1 << bits <= max) bits++;
            return bits;
        }

        public static string SetBitName(int b) => MahjongHalo.FaceSetParameterName + "Bit" + b;

        /// <summary>세트 i = 비트 조합 조건(If/IfNot)</summary>
        static (AnimatorConditionMode mode, float threshold, string parameter)[] SetIs(int i, int bits)
        {
            var c = new (AnimatorConditionMode, float, string)[bits];
            for (int b = 0; b < bits; b++)
                c[b] = ((i >> b & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, SetBitName(b));
            return c;
        }

        /// <summary>빌드 시 정해지는 길이. h = Hips 높이, radius = 실제 반지름(비율 또는 자동, 배율 포함)</summary>
        public struct OrbitMetrics
        {
            public float h, radius;

            public static OrbitMetrics FromRatio(MahjongHalo cfg, float h)
                => new OrbitMetrics { h = h, radius = cfg.radius * h * cfg.radiusScale };
        }

        public class Result
        {
            public GameObject root;
            public Transform precess, tilt, pivot;
            public Transform[] slots;
            public Transform tilesRoot, gatherRoot; // gatherRoot는 모으기 끔이면 null
            public Transform[] tiles, anchors;
            public Transform[] sizes; // 한 장씩 옮기기(D47)면 Tiles/Size_k, 아니면 null
            public Transform[][] variants; // 순환 슬롯만, 나머지는 null
            public SkinnedMeshRenderer items; // 공통 모드
            public Material backMaterial;     // 뒤쪽 층을 따로 그리면(10-35·10-36), 아니면 null
            public Texture2D backTexture;     // 문양이 있으면 색 + 문양을 합친 텍스처(10-36), 아니면 null
            public int backPlaneTriangles, backBandTriangles; // 뒤쪽 층 삼각형: 뒷면 평면 / 옆·위·아래 띠(전체 링)
            public bool audioLink;            // 뒤쪽 층에 AudioLink 발광을 걸었다(D57)
        }

        public static string VariantName(int v) => $"Variant_{v:00}";
        public static string TileName(int k) => $"Tile_{k:00}";
        public static string AnchorName(int k) => $"Gather_{k:00}";
        public const string TilesName = "Tiles", GatherName = "Gather";

        // 한 장씩 옮기기(D47): Tiles/Size_k/Tile_k(패마다 크기), 아바타 루트 밑 {root}_HaloRing/Precess/Tilt/Pivot/Slot_k(헤일로 자리에서 늘 같이 도는 슬롯만의 링).
        // D50: 패마다 둘 사이를 고르는 건 Tile_k의 Parent Constraint(소스 0 = 허리 Slot_k, 1 = 유령 Slot_k)가 직접 — D47의 Orbit_Root/Mix/Mix_k는 없앴다.
        // 모으기 아치는 Tile_k의 쉬는 자리(GlobalWeight 0)라 아치 자리 Gather_k가 Tile_k의 조상: Tiles/Gather_k/Size_k/Tile_k
        public static string SizeName(int k) => $"Size_{k:00}";
        public const string HaloRingSuffix = "_HaloRing";
        /// <summary>헤일로 위치 핀(D50) — `{root}_HaloFrame` 밑, 위치 Constraint 소스 = 헤일로 Grip, GlobalWeight 0 = 그 자리(고정)·1 = Grip(잡은 동안)</summary>
        public const string HaloPinName = "HaloPin";

        /// <summary>헤일로 ↔ 허리를 패 한 장씩 옮긴다(D47) — 계층(Size_k)도 여기에 따라 다르다</summary>
        public static bool Cascades(MahjongHalo cfg) => cfg.halo && cfg.haloCascade;

        /// <summary>한 장씩 옮기기에 모으기가 있으면(D50) 아치 자리 Gather_k가 Tiles 밑에서 Size_k·Tile_k의 부모 — 모으기 = Tile_k GlobalWeight 1 → 0</summary>
        public static bool GatherAtRest(MahjongHalo cfg) => Cascades(cfg) && cfg.HasGather;

        /// <summary>
        /// 한 장씩 옮기기(D47)가 더하는 것(D48 — 인스펙터·README가 쓰는 수, 하네스가 실제 빌드와 맞춰 본다). 슬롯 n개(마작 세트 18):
        /// Constraint = 헤일로 링 위치·회전 2(D50 — 패마다 고르기는 Tile_k의 소스 하나 더라 Constraint가 늘지 않는다),
        /// Transform = 헤일로 링 1 + Precess/Tilt/Pivot 3 + Slot_k n + Size_k n
        /// </summary>
        public static (int constraints, int transforms) CascadeCost(MahjongHalo cfg)
        {
            int n = SlotCount(cfg);
            return (2, 2 * n + 4);
        }

        /// <summary>Orbit_Root에서 Tile_k까지 — 한 장씩 옮기기면 Tiles/[Gather_k/]Size_k/Tile_k(D50 — 모으기가 있으면 Gather_k), 아니면 Tiles/Tile_k</summary>
        public static string TilePath(MahjongHalo cfg, int k)
            => TilesName + "/" + (GatherAtRest(cfg) ? AnchorName(k) + "/" : "") + (Cascades(cfg) ? SizeName(k) + "/" : "") + TileName(k);

        /// <summary>Orbit_Root에서 아치 자리 Gather_k까지 — D50 한 장씩이면 Tiles/Gather_k, 아니면 Gather/Gather_k</summary>
        public static string AnchorPath(MahjongHalo cfg, int k) => (GatherAtRest(cfg) ? TilesName : GatherName) + "/" + AnchorName(k);

        /// <summary>
        /// parent 밑에 계층을 만든다. 루트 위치(Hips 따라가기)는 호출하는 쪽이 정하고, 링 높이는 Hips 기준 오프셋 (height − 1)·h를
        /// Precess 로컬 위치로 둔다(아바타 스케일을 따라가게). 각 Transform은 위상 0 자세.
        /// 슬롯 본은 궤도 자리만 나타내는 빈 본이고, 실제 물체는 Tiles/Tile_k(Parent Constraint 소스 0 = Slot_k, 1 = Gather_k) 밑에 둔다(11절)
        /// </summary>
        public static Result BuildHierarchy(MahjongHalo cfg, Transform parent, OrbitMetrics m, string rootName = RootName)
        {
            var r = new Result();
            r.root = new GameObject(rootName);
            r.root.transform.SetParent(parent, false);
            r.precess = NewChild("Precess", r.root.transform);
            r.precess.localPosition = new Vector3(0f, (cfg.height - 1f) * m.h, 0f);
            r.tilt = NewChild("Tilt", r.precess);
            r.tilt.localRotation = TiltRotation(cfg);
            r.pivot = NewChild("Pivot", r.tilt);
            r.tilesRoot = NewChild(TilesName, r.root.transform);
            if (cfg.HasGather) r.gatherRoot = NewChild(GatherName, r.root.transform);

            int n = SlotCount(cfg), n0 = DefaultCount(cfg);
            Vector3[] arcPos = null;
            Quaternion[] arcRot = null;
            if (r.gatherRoot != null) GatherPoses(cfg, m, cfg.UsesFaceSets ? cfg.DefaultFaceSet : -1, out arcPos, out arcRot);
            r.slots = new Transform[n];
            r.tiles = new Transform[n];
            r.anchors = new Transform[n];
            if (Cascades(cfg)) r.sizes = new Transform[n];
            r.variants = new Transform[n][];
            for (int k = 0; k < n; k++)
            {
                var slot = NewChild(SlotName(k), r.pivot);
                slot.localPosition = SlotPosition(cfg, m, n0, k, SlotHeightOffset(cfg, n0, k) * m.h);
                slot.localEulerAngles = SlotEuler(cfg, n0, k, 0f);
                r.slots[k] = slot;

                // 아치 자리: 보통은 Orbit_Root/Gather/Gather_k(Tile_k의 소스 1). 한 장씩 옮기기면(D50) Tiles/Gather_k — Tile_k의 조상이고 Tile_k의 쉬는 자리
                bool atRest = r.sizes != null && r.gatherRoot != null;
                if (r.gatherRoot != null)
                {
                    var anchor = NewChild(AnchorName(k), atRest ? r.tilesRoot : r.gatherRoot);
                    anchor.localPosition = arcPos[k];
                    anchor.localRotation = arcRot[k];
                    r.anchors[k] = anchor;
                }
                var tileParent = atRest ? r.anchors[k] : r.tilesRoot;
                if (r.sizes != null) tileParent = r.sizes[k] = NewChild(SizeName(k), tileParent);
                var tile = NewChild(TileName(k), tileParent);
                tile.SetPositionAndRotation(slot.position, slot.rotation);
                r.tiles[k] = tile;
                if (r.sizes != null) AddCascadeTileConstraint(tile, slot, atRest);
                else AddTileConstraint(tile, slot, r.anchors[k]);

                int vc = VariantCount(cfg, k);
                if (vc > 0)
                {
                    // 변형 본: 첫 변형만 스케일 1(애니메이션이 없어도 하나는 보이게)
                    r.variants[k] = new Transform[vc];
                    for (int v = 0; v < vc; v++)
                    {
                        var variant = NewChild(VariantName(v), tile);
                        variant.localScale = v == 0 ? Vector3.one : Vector3.zero;
                        r.variants[k][v] = variant;
                    }
                }
            }

            if (cfg.sharedMesh != null)
                r.items = BuildSharedRenderer(cfg, r, m);
            // 기본 세트보다 뒤 슬롯은 숨김(세트 레이어가 바꾼다). 바인드포즈를 구한 뒤에 — 스케일 0 본은 특이 행렬
            for (int k = DefaultCount(cfg); k < n; k++) r.tiles[k].localScale = Vector3.zero;
            return r;
        }

        /// <summary>Tile = 소스 위치·회전 그대로(오프셋 0, Locked). 소스 0 = 궤도 자리(가중치 1), 1 = 아치 자리(0, 모으기 클립이 올린다)</summary>
        static void AddTileConstraint(Transform tile, Transform slot, Transform anchor)
        {
            var c = tile.gameObject.AddComponent<VRCParentConstraint>();
            c.Sources.Add(new VRCConstraintSource(slot, 1f));
            if (anchor != null) c.Sources.Add(new VRCConstraintSource(anchor, 0f));
            c.PositionAtRest = tile.localPosition;
            c.RotationAtRest = tile.localEulerAngles;
            c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true;
            c.AffectsRotationX = c.AffectsRotationY = c.AffectsRotationZ = true;
            c.Locked = true;
            c.IsActive = true;
        }

        /// <summary>
        /// 한 장씩 옮기기(D50): 소스 0 = 허리 Slot_k(가중치 1) — 소스 1 = 헤일로 유령 링 Slot_k(0)는 플러그인이 BuildCascade에서 더한다. 두 가중치는 모드 레이어.
        /// atRest(모으기가 있음)면 쉬는 자리 = 로컬 0 = 부모 쪽 Gather_k(아치 자리) — 모으기 레이어가 GlobalWeight 1 → 0으로 아치에 내려놓는다.
        /// 모으기가 없으면 GlobalWeight는 늘 1이라 쉬는 자리는 지금 자리 그대로 둔다
        /// </summary>
        static void AddCascadeTileConstraint(Transform tile, Transform slot, bool atRest)
        {
            var c = tile.gameObject.AddComponent<VRCParentConstraint>();
            c.Sources.Add(new VRCConstraintSource(slot, 1f));
            c.PositionAtRest = atRest ? Vector3.zero : tile.localPosition;
            c.RotationAtRest = atRest ? Vector3.zero : tile.localEulerAngles;
            c.AffectsPositionX = c.AffectsPositionY = c.AffectsPositionZ = true;
            c.AffectsRotationX = c.AffectsRotationY = c.AffectsRotationZ = true;
            c.GlobalWeight = 1f;
            c.Locked = true;
            c.IsActive = true;
        }

        /// <summary>물체 하나의 가로 폭(빌드 크기) — 메시 bounds, 메시가 없으면 크기와 같다고 본다</summary>
        static float ItemWidth(MahjongHalo cfg, OrbitMetrics m)
            => cfg.itemSize * m.h * (cfg.sharedMesh != null ? cfg.sharedMesh.bounds.size.x : 1f);

        /// <summary>아치 반지름: gatherRadius·h, 궤도 반지름보다 작으면 궤도 반지름(자동 반지름이 이미 몸 바깥이라)</summary>
        static float GatherRadius(MahjongHalo cfg, OrbitMetrics m) => Mathf.Max(cfg.gatherRadius * m.h, m.radius);

        /// <summary>
        /// 슬롯마다 아치 자리(Orbit_Root 기준). set < 0이면 순서 = 순환 아닌 슬롯 번호순 + 순환 슬롯(gatherCycleGap만큼 떼어),
        /// 얼굴 세트면 물체 순서대로 묶음 사이 gatherGroupGap, 마지막 물체가 따로 서면(순환하거나 마지막 묶음이 1개 — 화료패) 그 앞 gatherCycleGap.
        /// 묶음이 없으면 고르게. 세트보다 뒤 슬롯(숨김)은 가운데.
        /// 정면 사람이 볼 때 왼쪽(아바타 +X)부터. 앞면 바깥, 뒤로 gatherTilt(위끝이 몸 쪽)
        /// </summary>
        static void GatherPoses(MahjongHalo cfg, OrbitMetrics m, int set, out Vector3[] pos, out Quaternion[] rot)
        {
            var order = new List<int>();
            var extra = new List<float>(); // 앞 간격에 더할 거리(× 폭)
            if (set < 0)
            {
                foreach (int k in GatherOrder(cfg))
                {
                    extra.Add(order.Count > 0 && VariantCount(cfg, k) > 0 && VariantCount(cfg, order[order.Count - 1]) == 0
                        ? cfg.gatherCycleGap : 0f);
                    order.Add(k);
                }
            }
            else
            {
                var f = cfg.faceSets[set];
                int c = SetCount(f), end = 0;
                var breaks = new HashSet<int>();
                if (f.groups != null)
                    foreach (int g in f.groups) breaks.Add(end += Mathf.Max(0, g));
                bool lastApart = f.Cycles || (f.groups != null && f.groups.Length > 1 && f.groups[f.groups.Length - 1] == 1);
                for (int k = 0; k < c; k++)
                {
                    extra.Add(k == 0 ? 0f : k == c - 1 && lastApart ? cfg.gatherCycleGap : breaks.Contains(k) ? cfg.gatherGroupGap : 0f);
                    order.Add(k);
                }
            }

            float w = ItemWidth(cfg, m), gap = cfg.gatherGap * m.h, R = GatherRadius(cfg, m), y = (cfg.gatherHeight - 1f) * m.h;
            var mid = new float[order.Count];
            float total = 0f;
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) total += gap + extra[i] * w;
                mid[i] = total + w / 2f;
                total += w;
            }
            int n = SlotCount(cfg);
            pos = new Vector3[n];
            rot = new Quaternion[n];
            for (int k = 0; k < n; k++)
            {
                pos[k] = new Vector3(0f, y, R);
                rot[k] = Quaternion.Euler(-cfg.gatherTilt, 0f, 0f);
            }
            for (int i = 0; i < order.Count; i++)
            {
                float phi = (total / 2f - mid[i]) / R;
                pos[order[i]] = new Vector3(R * Mathf.Sin(phi), y, R * Mathf.Cos(phi));
                rot[order[i]] = Quaternion.Euler(-cfg.gatherTilt, phi * Mathf.Rad2Deg, 0f);
            }
        }

        /// <summary>아치 순서(= 날아가는 순서): 순환 아닌 슬롯 번호순, 그다음 순환 슬롯. 얼굴 세트면 슬롯 번호순(마지막 물체가 화료패)</summary>
        static List<int> GatherOrder(MahjongHalo cfg)
        {
            var order = new List<int>();
            int n = SlotCount(cfg);
            bool sets = cfg.UsesFaceSets;
            for (int k = 0; k < n; k++) if (sets || VariantCount(cfg, k) == 0) order.Add(k);
            if (!sets) for (int k = 0; k < n; k++) if (VariantCount(cfg, k) > 0) order.Add(k);
            return order;
        }

        /// <summary>
        /// 메시를 슬롯 수만큼 복제해 SkinnedMesh 하나로 합친다. 슬롯 k의 정점은 본 Slot_k에 가중치 1.
        /// 얼굴은 아틀라스(칸 0 UV → 슬롯 칸). bounds는 궤도 전체(R3).
        /// 순환 슬롯은 몸통(얼굴 아닌 삼각형)을 Slot_k에, 얼굴 판을 변형마다 복제해 Variant 본에 붙인다 — 스케일 0이면 판이 본 원점으로 접혀 안 보인다.
        /// 얼굴 세트를 둘 이상 구우면 몸통 + 세트마다 얼굴 판: 판은 제 중심 한 점으로 접어 두고 세트의 BlendShape(Set_xx)가 100이면 펼친다(12절)
        /// </summary>
        static SkinnedMeshRenderer BuildSharedRenderer(MahjongHalo cfg, Result r, OrbitMetrics m)
        {
            var go = new GameObject("Items");
            go.transform.SetParent(r.tilesRoot, false);
            float scale = cfg.itemSize * m.h;
            var back = BackMaterial(cfg);
            var acc = new SharedMeshAccumulator(cfg, go.transform, scale, back);

            var sets = BakedSets(cfg);
            bool shapes = sets.Count > 1;
            for (int k = 0; k < r.tiles.Length; k++)
            {
                var variants = r.variants[k];
                if (sets.Count > 0)
                {
                    acc.Add(r.tiles[k], SharedMeshAccumulator.Part.Body, 0);
                    for (int j = 0; j < sets.Count; j++)
                    {
                        var f = cfg.faceSets[sets[j]];
                        int c = SetCount(f), shape = shapes ? j : -1;
                        if (k >= c) continue;
                        if (k < c - 1 || !f.Cycles)
                        {
                            acc.Add(r.tiles[k], SharedMeshAccumulator.Part.Face, f.faces[k], shape);
                            continue;
                        }
                        for (int v = 0; v < f.cycle.Length; v++)
                        {
                            var rest = variants[v].localScale;
                            variants[v].localScale = Vector3.one;
                            acc.Add(variants[v], SharedMeshAccumulator.Part.Face, f.cycle[v], shape);
                            variants[v].localScale = rest;
                        }
                    }
                    continue;
                }
                if (variants == null)
                {
                    acc.Add(r.tiles[k], SharedMeshAccumulator.Part.Whole, SlotFace(cfg, k));
                    continue;
                }
                var cyc = cfg.CycleFor(k);
                acc.Add(r.tiles[k], SharedMeshAccumulator.Part.Body, 0);
                for (int v = 0; v < variants.Length; v++)
                {
                    // 바인드포즈는 스케일 1 자세로 — 스케일 0 본의 worldToLocalMatrix는 특이 행렬이라 판이 엉뚱한 데 그려진다
                    var rest = variants[v].localScale;
                    variants[v].localScale = Vector3.one;
                    acc.Add(variants[v], SharedMeshAccumulator.Part.Face, cyc.faces[v]);
                    variants[v].localScale = rest;
                }
            }

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = acc.Build(shapes ? sets.ConvertAll(ShapeName).ToArray() : new string[0], out var bones, out var materials);
            if (shapes) smr.SetBlendShapeWeight(sets.IndexOf(cfg.DefaultFaceSet), 100f);
            smr.bones = bones;
            smr.rootBone = r.root.transform;
            smr.sharedMaterials = materials;
            if (acc.BackTriangles > 0)
            {
                r.backMaterial = back;
                r.backPlaneTriangles = acc.BackPlaneTriangles;
                r.backBandTriangles = acc.BackTriangles - acc.BackPlaneTriangles;
                cfg.ResolveBack(out var color, out var pattern);
                if (pattern != null)
                {
                    r.backTexture = BackLayerTexture(color, pattern, acc.BackPlaneRect);
                    SetBackLook(back, r.backTexture, Color.white);
                }
                if (cfg.audioLink) r.audioLink = ApplyAudioLink(back, cfg, m);
            }
            smr.quality = SkinQuality.Bone1;
            smr.updateWhenOffscreen = false;
            smr.skinnedMotionVectors = false;
            smr.localBounds = OrbitBounds(cfg, m, cfg.sharedMesh.bounds, scale, r.precess.localPosition.y);
            if (r.gatherRoot != null)
            {
                // 아치까지 포함 — 루트 기준이라 Items 위치와 상관없다
                var b = smr.localBounds;
                float s = (cfg.sharedMesh.bounds.extents.magnitude + cfg.sharedMesh.bounds.center.magnitude) * scale;
                float R = GatherRadius(cfg, m), y = (cfg.gatherHeight - 1f) * m.h;
                b.Encapsulate(new Bounds(new Vector3(0f, y, 0f), new Vector3(R + s, s, R + s) * 2f));
                smr.localBounds = b;
            }
            return smr;
        }

        /// <summary>
        /// 뒤쪽 층 머티리얼(10-35·10-36): 패 머티리얼(서브메시 0)을 복제해 `_MainTex`·`_Color`만 바꾼다 — 처음엔 텍스처 없이 뒤쪽 층 색.
        /// 문양이 있으면 BuildSharedRenderer가 메시를 모은 뒤 색 + 문양 텍스처(BackLayerTexture)·흰색으로 바꾼다.
        /// 뒷면 칸이 없거나 머티리얼이 없으면 null(뒷면은 아틀라스 그대로). 에셋으로 저장하지 않은 메모리 객체 — NDMF가 빌드 끝에 저장한다
        /// </summary>
        public static Material BackMaterial(MahjongHalo cfg)
        {
            var src = MaterialAt(cfg.sharedMaterials, 0);
            if (src == null || cfg.atlasBackCell < 0) return null;
            var m = new Material(src) { name = "MahjongHalo_Back" };
            cfg.ResolveBack(out var color, out _);
            SetBackLook(m, null, color);
            return m;
        }

        /// <summary>
        /// AudioLink(D57): 뒤쪽 층 머티리얼의 lilToon 발광을 AudioLink 저음(Bass)에 묶는다 — 발광 색 = 흰색 × 세기, 주색(뒤쪽 층 색·문양)을 곱해(Main Color Power 1)
        /// 금색 층이 제 색으로 밝아진다. 지연 = 링 앞쪽 한 점(Orbit_Root 로컬 (0, 링 높이, R))에서 잰 거리(lilToon UV 모드 5 Position) — 앞에서 뒤로 빛이 번진다,
        /// 링 지름(2R)에 AudioLinkDelaySpan. AudioLink가 없는 월드에선 기본값(세기 0)이라 발광 없음.
        /// lilToon 셰이더(프로퍼티 _UseAudioLink)가 아니면 아무것도 안 하고 거짓. 빌드 때 lilToon이 아바타 머티리얼을 보고 셰이더 기능을 켠다(VRChatModule)
        /// </summary>
        public static bool ApplyAudioLink(Material back, MahjongHalo cfg, OrbitMetrics m)
        {
            if (back == null || !back.HasProperty("_UseAudioLink") || !back.HasProperty("_UseEmission")) return false;
            float R = Mathf.Max(1e-3f, m.radius), y = (cfg.height - 1f) * m.h;
            back.SetFloat("_UseEmission", 1f);
            back.SetColor("_EmissionColor", new Color(cfg.audioLinkStrength, cfg.audioLinkStrength, cfg.audioLinkStrength, 1f));
            back.SetFloat("_EmissionMainStrength", 1f);
            back.SetFloat("_EmissionBlend", 1f);
            back.SetFloat("_EmissionBlendMode", 1f); // 더하기
            back.SetVector("_EmissionBlink", new Vector4(0f, 0f, Mathf.PI, 0f)); // 깜빡임 없음
            back.SetFloat("_UseAudioLink", 1f);
            back.SetFloat("_AudioLink2Emission", 1f);
            back.SetFloat("_AudioLinkUVMode", 5f); // Position
            back.SetVector("_AudioLinkUVParams", new Vector4(AudioLinkDelaySpan / (2f * R), 0f, 0f, 0.125f)); // 지연 배율·오프셋·각·대역(Bass)
            back.SetVector("_AudioLinkStart", new Vector4(0f, y, R, 0f));
            back.SetVector("_AudioLinkDefaultValue", new Vector4(0f, 0f, 2f, 0.75f)); // AudioLink 없음 = 0
            return true;
        }

        /// <summary>AudioLink 지연(D57): 링 앞에서 뒤까지(지름) 걸리는 지연 — AudioLink 기록 폭(0~1)에서</summary>
        public const float AudioLinkDelaySpan = 0.25f;

        static void SetBackLook(Material m, Texture2D tex, Color col)
        {
            foreach (var p in new[] { "_MainTex", "_BaseMap" })
                if (m.HasProperty(p))
                {
                    m.SetTexture(p, tex);
                    m.SetTextureScale(p, Vector2.one);
                    m.SetTextureOffset(p, Vector2.zero);
                }
            col.a = 1f;
            foreach (var p in new[] { "_Color", "_BaseColor" })
                if (m.HasProperty(p)) m.SetColor(p, col);
        }

        /// <summary>뒷면 문양(해석 뒤 — 옛 설정 포함, null = 문양 없음)</summary>
        public static Texture2D BackPattern(MahjongHalo cfg)
        {
            cfg.ResolveBack(out _, out var pattern);
            return pattern;
        }

        const int BackLayerMaxSize = 1024;

        /// <summary>문양 밀도에 맞는 2의 거듭제곱 변(64~1024) — 필요한 크기의 60% 아래로 줄지 않게 올리거나 내린다</summary>
        static int PotSide(float need)
        {
            int p = Mathf.NextPowerOfTwo(Mathf.Max(1, Mathf.CeilToInt(need)));
            if (p > 64 && need < p * 0.6f) p /= 2;
            return Mathf.Clamp(p, 64, BackLayerMaxSize);
        }

        /// <summary>
        /// 뒤쪽 층 텍스처(10-36): 뒤쪽 층 색으로 채우고 plane(뒤쪽 층 UV 0..1 안 뒷면 평면 자리)에 문양을 늘려 알파로 겹친다(sRGB 값끼리 —
        /// 그림 도구의 '보통' 겹치기와 같다). 띠 자리는 색만. 크기 = 문양의 픽셀 밀도에 맞춘 2의 거듭제곱(변 64~1024 — 2의 거듭제곱이 아니면
        /// EditorUtility.CompressTexture의 DXT1이 GPU에 깨져 올라갔다, 10-36), 밉맵, 압축(PC DXT1·Android ASTC 6×6)
        /// </summary>
        public static Texture2D BackLayerTexture(Color color, Texture2D pattern, Rect plane)
        {
            var px = ReadPixels(pattern, out int pw, out int ph);
            if (plane.width <= 0f || plane.height <= 0f) plane = new Rect(0f, 0f, 1f, 1f);
            int W = PotSide(pw / plane.width), H = PotSide(ph / plane.height);
            var c = (Color32)color;
            c.a = 255;
            var outPx = new Color32[W * H];
            float x0 = plane.xMin * W, y0 = plane.yMin * H, sw = plane.width * W, sh = plane.height * H;
            // 줄일 때 여러 점 평균
            int ss = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(pw / Mathf.Max(1f, sw), ph / Mathf.Max(1f, sh))), 1, 4);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color32 o = c;
                    if (x + 0.5f >= x0 && x + 0.5f <= x0 + sw && y + 0.5f >= y0 && y + 0.5f <= y0 + sh)
                    {
                        float r = 0f, g = 0f, b = 0f, a = 0f;
                        for (int j = 0; j < ss; j++)
                            for (int i = 0; i < ss; i++)
                            {
                                float u = (x + (i + 0.5f) / ss - x0) / sw, v = (y + (j + 0.5f) / ss - y0) / sh;
                                var s = Bilinear(px, pw, ph, u, v);
                                r += s.r * s.a; g += s.g * s.a; b += s.b * s.a; a += s.a;
                            }
                        int n = ss * ss;
                        float al = a / n;
                        // 미리곱한 평균(가장자리 번짐 없이) → 색 위에 겹치기
                        float pr = a > 0f ? r / a : 0f, pg = a > 0f ? g / a : 0f, pb = a > 0f ? b / a : 0f;
                        o.r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.r, pr, al)), 0, 255);
                        o.g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.g, pg, al)), 0, 255);
                        o.b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(c.b, pb, al)), 0, 255);
                    }
                    outPx[y * W + x] = o;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false)
            {
                name = "MahjongHalo_BackLayer", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            };
            tex.SetPixels32(outPx);
            tex.Apply(true, false);
            bool android = MahjongHaloEffects.AndroidTarget != null && MahjongHaloEffects.AndroidTarget();
            EditorUtility.CompressTexture(tex, android ? TextureFormat.ASTC_6x6 : TextureFormat.DXT1, TextureCompressionQuality.Normal);
            // 밉이 있는 임시 텍스처에 Mip Streaming이 꺼져 있으면 NDMF CheckMipStreamingPass가 경고한다
            var so = new SerializedObject(tex);
            var streaming = so.FindProperty("m_StreamingMipmaps");
            if (streaming != null) { streaming.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            return tex;
        }

        /// <summary>u, v ∈ 0..1, 픽셀 가운데 기준 쌍선형(가장자리는 붙잡음). 값은 0..255 float, a는 0..1</summary>
        static (float r, float g, float b, float a) Bilinear(Color32[] px, int w, int h, float u, float v)
        {
            float fx = Mathf.Clamp(u * w - 0.5f, 0f, w - 1), fy = Mathf.Clamp(v * h - 0.5f, 0f, h - 1);
            int x0 = (int)fx, y0 = (int)fy, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = fx - x0, ty = fy - y0;
            Color32 a = px[y0 * w + x0], b = px[y0 * w + x1], c = px[y1 * w + x0], d = px[y1 * w + x1];
            float L(byte p, byte q, byte s, byte t) => Mathf.Lerp(Mathf.Lerp(p, q, tx), Mathf.Lerp(s, t, tx), ty);
            // 알파 미리곱으로 섞어 투명 픽셀의 RGB가 번지지 않게
            float aa = L(a.a, b.a, c.a, d.a);
            if (aa <= 0f) return (0f, 0f, 0f, 0f);
            float P(byte p, byte pa, byte q, byte qa, byte s, byte sa, byte t, byte ta)
                => Mathf.Lerp(Mathf.Lerp(p * pa, q * qa, tx), Mathf.Lerp(s * sa, t * ta, tx), ty) / aa;
            return (P(a.r, a.a, b.r, b.a, c.r, c.a, d.r, d.a), P(a.g, a.a, b.g, b.a, c.g, c.a, d.g, d.a), P(a.b, a.a, b.b, b.a, c.b, c.a, d.b, d.a), aa / 255f);
        }

        /// <summary>
        /// 텍스처 픽셀(sRGB 바이트 그대로, 밉 0): 읽기 가능하면 그대로, 아니면 원본 PNG·JPG 파일을 읽고(임포트 설정의 크기·압축 무시),
        /// 그것도 안 되면 RenderTexture로 복사. 문양 칸의 그림은 보통 읽기 끔(Read/Write 꺼짐)이라 파일 쪽이 기본
        /// </summary>
        static Color32[] ReadPixels(Texture2D t, out int w, out int h)
        {
            if (t.isReadable)
            {
                w = t.width; h = t.height;
                return t.GetPixels32(0);
            }
            string path = AssetDatabase.GetAssetPath(t);
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            if ((ext == ".png" || ext == ".jpg" || ext == ".jpeg") && System.IO.File.Exists(path))
            {
                var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                try
                {
                    if (tmp.LoadImage(System.IO.File.ReadAllBytes(path)))
                    {
                        w = tmp.width; h = tmp.height;
                        return tmp.GetPixels32();
                    }
                }
                finally { Object.DestroyImmediate(tmp); }
            }
            w = t.width; h = t.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                read.Apply(false, false);
                return read.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(read);
            }
        }

        static int SlotFace(MahjongHalo cfg, int k)
            => cfg.slotFaces != null && k < cfg.slotFaces.Length ? cfg.slotFaces[k] : k;

        static Material MaterialAt(Material[] mats, int i)
            => mats != null && mats.Length > 0 ? mats[Mathf.Min(i, mats.Length - 1)] : null;

        /// <summary>원본 메시 조각을 본마다 옮겨 담는다. 얼굴 삼각형 = 세 정점 UV가 모두 아틀라스 칸 0</summary>
        class SharedMeshAccumulator
        {
            public enum Part { Whole, Body, Face }

            readonly MahjongHalo cfg;
            readonly Transform items;
            readonly float scale;
            readonly Vector3[] sv, sn;
            readonly Vector4[] st;
            readonly Vector2[] suv;
            readonly Color[] sc;
            readonly bool hasN, hasT, hasUV, hasC, atlas;
            readonly bool[] inCell0;
            readonly List<(int sub, int a, int b, int c, bool face, bool back)> tris = new List<(int, int, int, int, bool, bool)>();
            // 뒷면(10-35): UV 세 점이 모두 뒷면 칸인 삼각형은 따로 서브메시(BackKey + 원본 서브메시) — 머티리얼 backMaterial,
            //   UV는 뒷면 삼각형 UV의 bbox를 0..1로 펼친다(칸 가장자리 인셋을 없애 이미지가 평면 전체에 붙게)
            //   뒤쪽 층(10-36) = 뒷면 평면(면 법선이 ±Z — 앞이 +Z인 패 메시 규약) + 옆·위·아래 뒤쪽 띠. 평면 UV 자리(0..1 안)가 BackPlaneRect —
            //   문양은 거기에만, 띠는 색만
            const int BackKey = 1 << 20;
            readonly Material backMaterial;
            readonly Rect backUV;
            readonly List<bool> triPlane = new List<bool>();
            public int BackTriangles { get; private set; }
            public int BackPlaneTriangles { get; private set; }
            public Rect BackPlaneRect { get; private set; } = new Rect(0f, 0f, 1f, 1f);
            readonly float cw, ch;
            readonly int cells;

            readonly List<Vector3> pos = new List<Vector3>(), nor = new List<Vector3>();
            readonly List<Vector4> tan = new List<Vector4>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> col = new List<Color>();
            readonly List<BoneWeight1> weights = new List<BoneWeight1>();
            readonly List<int> shapeOf = new List<int>(); // 접힌 얼굴 판이면 BlendShape 번호, 아니면 −1
            readonly List<Vector3> unfold = new List<Vector3>(); // 접힌 점 → 펼친 자리
            readonly List<Transform> bones = new List<Transform>();
            readonly Dictionary<Transform, int> boneIndexOf = new Dictionary<Transform, int>(); // 같은 본에 조각을 여러 번 붙여도 한 칸
            readonly List<Matrix4x4> bindposes = new List<Matrix4x4>();
            readonly List<List<int>> subTris = new List<List<int>>();
            readonly List<Material> mats = new List<Material>();
            readonly Dictionary<int, int> subIndex = new Dictionary<int, int>();

            public SharedMeshAccumulator(MahjongHalo cfg, Transform items, float scale, Material backMaterial = null)
            {
                this.cfg = cfg;
                this.items = items;
                this.scale = scale;
                this.backMaterial = backMaterial;
                var src = cfg.sharedMesh;
                int vc = src.vertexCount;
                sv = src.vertices;
                sn = src.normals;
                st = src.tangents;
                suv = src.uv;
                sc = src.colors;
                hasN = sn.Length == vc;
                hasT = st.Length == vc;
                hasUV = suv.Length == vc;
                hasC = sc.Length == vc;
                atlas = hasUV;

                cells = Mathf.Max(1, cfg.atlasColumns * cfg.atlasRows);
                var face = cfg.atlasFaceRect;
                cw = face.width / Mathf.Max(1, cfg.atlasColumns);
                ch = face.height / Mathf.Max(1, cfg.atlasRows);
                var cell0 = new Rect(face.xMin, face.yMax - ch, cw, ch);
                const float eps = 1e-4f;
                inCell0 = new bool[vc];
                for (int i = 0; i < vc && hasUV; i++)
                {
                    var u = suv[i];
                    inCell0[i] = u.x >= cell0.xMin - eps && u.x <= cell0.xMax + eps && u.y >= cell0.yMin - eps && u.y <= cell0.yMax + eps;
                }

                bool[] inBack = null;
                int bc = cfg.atlasBackCell;
                if (atlas && backMaterial != null && bc >= 0 && bc < cells && bc != 0)
                {
                    var cell = new Rect(face.xMin + bc % cfg.atlasColumns * cw, face.yMax - ch - bc / cfg.atlasColumns * ch, cw, ch);
                    inBack = new bool[vc];
                    for (int i = 0; i < vc; i++)
                    {
                        var u = suv[i];
                        inBack[i] = u.x >= cell.xMin - eps && u.x <= cell.xMax + eps && u.y >= cell.yMin - eps && u.y <= cell.yMax + eps;
                    }
                }
                float minU = float.MaxValue, minV = float.MaxValue, maxU = float.MinValue, maxV = float.MinValue;
                float pu0 = float.MaxValue, pv0 = float.MaxValue, pu1 = float.MinValue, pv1 = float.MinValue;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var t = src.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        bool isFace = atlas && inCell0[t[i]] && inCell0[t[i + 1]] && inCell0[t[i + 2]];
                        bool isBack = !isFace && inBack != null && inBack[t[i]] && inBack[t[i + 1]] && inBack[t[i + 2]];
                        tris.Add((s, t[i], t[i + 1], t[i + 2], isFace, isBack));
                        bool plane = false;
                        if (isBack)
                        {
                            var n = Vector3.Cross(sv[t[i + 1]] - sv[t[i]], sv[t[i + 2]] - sv[t[i]]);
                            plane = n.sqrMagnitude > 0f && Mathf.Abs(n.normalized.z) > 0.99f;
                        }
                        triPlane.Add(plane);
                        if (!isBack) continue;
                        for (int j = 0; j < 3; j++)
                        {
                            var u = suv[t[i + j]];
                            minU = Mathf.Min(minU, u.x); maxU = Mathf.Max(maxU, u.x);
                            minV = Mathf.Min(minV, u.y); maxV = Mathf.Max(maxV, u.y);
                            if (!plane) continue;
                            pu0 = Mathf.Min(pu0, u.x); pu1 = Mathf.Max(pu1, u.x);
                            pv0 = Mathf.Min(pv0, u.y); pv1 = Mathf.Max(pv1, u.y);
                        }
                    }
                }
                backUV = maxU > minU && maxV > minV ? Rect.MinMaxRect(minU, minV, maxU, maxV) : new Rect(0f, 0f, 1f, 1f);
                if (pu1 > pu0 && pv1 > pv0)
                    BackPlaneRect = Rect.MinMaxRect((pu0 - backUV.xMin) / backUV.width, (pv0 - backUV.yMin) / backUV.height,
                                                    (pu1 - backUV.xMin) / backUV.width, (pv1 - backUV.yMin) / backUV.height);
            }

            /// <param name="cell">아틀라스 칸(Whole·Face)</param>
            /// <param name="shape">0 이상이면 이 조각을 중심 한 점으로 접고 BlendShape shape가 펼친다</param>
            public void Add(Transform bone, Part part, int cell, int shape = -1)
            {
                int start = pos.Count;
                if (!boneIndexOf.TryGetValue(bone, out int boneIndex))
                {
                    boneIndexOf[bone] = boneIndex = bones.Count;
                    bones.Add(bone);
                    bindposes.Add(bone.worldToLocalMatrix * items.localToWorldMatrix);
                }
                var toItems = items.worldToLocalMatrix * bone.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * scale);

                int c = Mathf.Clamp(cell, 0, cells - 1);
                var shift = atlas && part != Part.Body
                    ? new Vector2(c % cfg.atlasColumns * cw, -(c / cfg.atlasColumns) * ch)
                    : Vector2.zero;

                var remap = new Dictionary<int, int>();
                int vcount = sv.Length;
                for (int ti = 0; ti < tris.Count; ti++)
                {
                    var tri = tris[ti];
                    if (part == Part.Body && tri.face || part == Part.Face && !tri.face) continue;
                    bool back = tri.back;
                    var list = SubmeshFor(back ? BackKey + tri.sub : tri.sub);
                    list.Add(Vertex(tri.a, back));
                    list.Add(Vertex(tri.b, back));
                    list.Add(Vertex(tri.c, back));
                    if (!back) continue;
                    BackTriangles++;
                    if (triPlane[ti]) BackPlaneTriangles++;
                }

                if (shape >= 0 && pos.Count > start)
                {
                    var center = Vector3.zero;
                    for (int i = start; i < pos.Count; i++) center += pos[i];
                    center /= pos.Count - start;
                    for (int i = start; i < pos.Count; i++)
                    {
                        unfold[i] = pos[i] - center;
                        pos[i] = center;
                        shapeOf[i] = shape;
                    }
                }

                int Vertex(int i, bool back)
                {
                    // 뒷면 삼각형 정점은 UV가 다르므로 따로 센다(원본에서 정점을 같이 써도)
                    int key = back ? i + vcount : i;
                    if (remap.TryGetValue(key, out int j)) return j;
                    j = pos.Count;
                    remap[key] = j;
                    pos.Add(toItems.MultiplyPoint3x4(sv[i]));
                    if (hasN) nor.Add(toItems.MultiplyVector(sn[i]).normalized);
                    if (hasT)
                    {
                        var t3 = toItems.MultiplyVector(st[i]).normalized;
                        tan.Add(new Vector4(t3.x, t3.y, t3.z, st[i].w));
                    }
                    if (hasUV)
                        uv.Add(back
                            ? new Vector2((suv[i].x - backUV.xMin) / backUV.width, (suv[i].y - backUV.yMin) / backUV.height)
                            : inCell0[i] ? suv[i] + shift : suv[i]);
                    if (hasC) col.Add(sc[i]);
                    weights.Add(new BoneWeight1 { boneIndex = boneIndex, weight = 1f });
                    shapeOf.Add(-1);
                    unfold.Add(Vector3.zero);
                    return j;
                }
            }

            /// <summary>원본 서브메시 그대로(머티리얼도 원본 순서)</summary>
            List<int> SubmeshFor(int sourceSub)
            {
                if (!subIndex.TryGetValue(sourceSub, out int s))
                {
                    s = subTris.Count;
                    subIndex[sourceSub] = s;
                    subTris.Add(new List<int>());
                    mats.Add(sourceSub >= BackKey ? backMaterial : MaterialAt(cfg.sharedMaterials, sourceSub));
                }
                return subTris[s];
            }

            public Mesh Build(string[] shapeNames, out Transform[] boneArray, out Material[] materials)
            {
                var mesh = new Mesh { name = "MahjongHalo_Items" };
                if (pos.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(pos);
                if (hasN) mesh.SetNormals(nor);
                if (hasT) mesh.SetTangents(tan);
                if (hasUV) mesh.SetUVs(0, uv);
                if (hasC) mesh.SetColors(col);
                mesh.subMeshCount = subTris.Count;
                for (int s = 0; s < subTris.Count; s++) mesh.SetTriangles(subTris[s], s);
                var perVertex = new byte[pos.Count];
                for (int i = 0; i < perVertex.Length; i++) perVertex[i] = 1;
                using (var bpv = new Unity.Collections.NativeArray<byte>(perVertex, Unity.Collections.Allocator.Temp))
                using (var bw = new Unity.Collections.NativeArray<BoneWeight1>(weights.ToArray(), Unity.Collections.Allocator.Temp))
                    mesh.SetBoneWeights(bpv, bw);
                mesh.bindposes = bindposes.ToArray();
                for (int s = 0; s < shapeNames.Length; s++)
                {
                    var delta = new Vector3[pos.Count];
                    for (int i = 0; i < delta.Length; i++) if (shapeOf[i] == s) delta[i] = unfold[i];
                    mesh.AddBlendShapeFrame(shapeNames[s], 100f, delta, null, null);
                }
                mesh.RecalculateBounds();
                boneArray = bones.ToArray();
                materials = mats.ToArray();
                return mesh;
            }
        }

        /// <summary>rootBone(Orbit_Root) 기준 궤도 전체: 반지름 + 기울기 높이차 + 출렁임(높이 차·느린 출렁임 포함) + 물체 크기. 세차로 수평은 원 전체</summary>
        static Bounds OrbitBounds(MahjongHalo cfg, OrbitMetrics m, Bounds item, float scale, float centerY)
        {
            float s = (item.extents.magnitude + item.center.magnitude) * scale;
            float horiz = m.radius + s;
            float vert = m.radius * Mathf.Sin(cfg.tiltAngle * Mathf.Deg2Rad)
                + (cfg.bobAmplitude + cfg.heightJitter + cfg.bobJitter) * m.h + s;
            return new Bounds(new Vector3(0f, centerY, 0f), new Vector3(horiz, vert, horiz) * 2f);
        }

        // ---------------------------------------------------------------- 편집 모드 미리보기(D51, 10-68) — MahjongHaloPreview가 쓴다. 빌드는 이 함수들을 쓰지 않는다

        /// <summary>슬롯 k의 쉬는 자세(Pivot 기준) — BuildHierarchy가 Slot_k에 두는 값과 같다(n = 보이는 물체 수)</summary>
        public static void RestSlot(MahjongHalo cfg, OrbitMetrics m, int n, int k, out Vector3 position, out Quaternion rotation)
        {
            position = SlotPosition(cfg, m, n, k, SlotHeightOffset(cfg, n, k) * m.h);
            rotation = Quaternion.Euler(SlotEuler(cfg, n, k, 0f));
        }

        /// <summary>처음 세트(DefaultFaceSet)에서 물체 k의 얼굴 칸 — 순환하는 마지막 물체는 첫 변형(BuildHierarchy가 스케일 1로 두는 것)</summary>
        public static int RestFace(MahjongHalo cfg, int k)
        {
            if (cfg.UsesFaceSets)
            {
                var f = cfg.faceSets[cfg.DefaultFaceSet];
                return k == SetCount(f) - 1 && f.Cycles ? f.cycle[0] : f.faces[k];
            }
            var cyc = cfg.CycleFor(k);
            return cyc != null && cyc.VariantCount > 0 ? cyc.faces[0] : SlotFace(cfg, k);
        }

        /// <summary>
        /// 패 한 장(얼굴 칸 face)의 메시 — 크기 1(높이 1 기준 원본 메시), 원점 = 패 중심. 빌드와 같은 조각(SharedMeshAccumulator, Whole)이라 얼굴 칸·옆면·뒤쪽 층 서브메시가 같다.
        /// back = BackMaterial(cfg)(없으면 뒤쪽 층도 원본 머티리얼). materials = 서브메시 순, backPlane = 문양을 얹을 뒷면 평면 UV(BackLayerTexture에 넘김).
        /// 임시 Transform 하나를 쓰고 바로 지운다(HideAndDontSave — 씬에 남지 않는다)
        /// </summary>
        public static Mesh PreviewTileMesh(MahjongHalo cfg, int face, Material back, out Material[] materials, out Rect backPlane)
        {
            var go = new GameObject("MahjongHalo_PreviewTile") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var acc = new SharedMeshAccumulator(cfg, go.transform, 1f, back);
                acc.Add(go.transform, SharedMeshAccumulator.Part.Whole, face);
                var mesh = acc.Build(new string[0], out _, out materials);
                mesh.name = "MahjongHalo_Preview_" + face;
                mesh.hideFlags = HideFlags.HideAndDontSave;
                backPlane = acc.BackPlaneRect;
                return mesh;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>뒤쪽 층 머티리얼에 색 + 문양 텍스처를 넣는다(빌드의 BuildSharedRenderer와 같은 값) — 미리보기용</summary>
        public static void PreviewBackLook(Material back, Texture2D tex) => SetBackLook(back, tex, Color.white);

        /// <summary>링 기울기: tiltDirection 방향으로 tiltAngle. 방향 0이면 앞(+Z)이 낮고 뒤가 높다</summary>
        public static Quaternion TiltRotation(MahjongHalo cfg)
        {
            var yaw = Quaternion.Euler(0f, cfg.tiltDirection, 0f);
            return yaw * Quaternion.Euler(cfg.tiltAngle, 0f, 0f) * Quaternion.Inverse(yaw);
        }

        static Vector3 SlotPosition(MahjongHalo cfg, OrbitMetrics m, int n, int k, float bobY)
        {
            float theta = SlotTheta(n, k) * Mathf.Deg2Rad;
            return new Vector3(m.radius * Mathf.Sin(theta), bobY, m.radius * Mathf.Cos(theta));
        }

        /// <summary>물체 n개일 때 슬롯 k의 궤도상 각도. 이 각도로 yaw하면 +Z(앞면)가 궤도 바깥을 본다(D2)</summary>
        static float SlotTheta(int n, int k) => 360f * k / n;

        /// <summary>
        /// 슬롯 k의 고정 높이 차 (× h). 단계 −1…1을 N칸 고르게 나눠 seed로 섞어 나눠 준다 — 무작위인데 몰리지 않고 평균 0
        /// </summary>
        static float SlotHeightOffset(MahjongHalo cfg, int n, int k)
        {
            if (n < 2 || k >= n || cfg.heightJitter <= 0f) return 0f;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = Mathf.Min(i, (int)(Hash(cfg.jitterSeed, i, 1) * (i + 1)));
                (order[i], order[j]) = (order[j], order[i]);
            }
            return cfg.heightJitter * (2f * order[k] / (n - 1) - 1f);
        }

        /// <summary>슬롯 k의 느린 출렁임: 주기는 기본 출렁임의 1.4~2.2배(클립 길이의 정수분의 1로 맞춤, 기본과 겹치지 않게), 위상 무작위</summary>
        static (int cycles, float amp, float phase) SlotWobble(MahjongHalo cfg, Timing t, float h, int k)
        {
            if (cfg.bobJitter <= 0f) return (1, 0f, 0f);
            int c = Mathf.Max(1, Mathf.RoundToInt(t.length / (cfg.bobPeriod * (1.4f + 0.8f * Hash(cfg.jitterSeed, k, 2)))));
            if (c == t.bobCycles) c = Mathf.Max(1, c - 1);
            return (c, cfg.bobJitter * h, 2f * Mathf.PI * Hash(cfg.jitterSeed, k, 3));
        }

        /// <summary>정수 해시 → [0, 1). 플랫폼·런타임 상관없이 같은 값</summary>
        static float Hash(int seed, int k, int salt)
        {
            unchecked
            {
                uint x = (uint)(seed * 73856093) ^ (uint)(k * 19349663) ^ (uint)(salt * 83492791);
                x ^= x >> 16; x *= 0x7feb352d;
                x ^= x >> 15; x *= 0x846ca68b;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        static float SpinPhase(MahjongHalo cfg, int k) => cfg.spinStagger ? (GoldenAngle * k) % 360f : 0f;

        static Vector3 SlotEuler(MahjongHalo cfg, int n, int k, float spinDeg)
        {
            float theta = SlotTheta(n, k);
            float phase = SpinPhase(cfg, k);
            switch (cfg.spinAxis)
            {
                case MahjongSpinAxis.FaceNormal:
                    return new Vector3(0f, theta, phase + spinDeg);
                case MahjongSpinAxis.FaceOutFlip:
                    return new Vector3(0f, theta, 0f);
                default:
                    return new Vector3(0f, theta + phase + spinDeg, 0f);
            }
        }

        /// <summary>
        /// 움직임 클립. rootPath = Animator에서 Orbit_Root까지의 경로.
        /// 회전은 localEulerAnglesRaw로 120°마다 키(쿼터니언 최단 경로로 뒤집히지 않게), 출렁임은 sin을 해석적 탄젠트로.
        /// n = 보이는 물체 수(얼굴 세트마다 다를 수 있다). 슬롯 0…n−1만 움직이고 나머지(숨김)는 건드리지 않는다
        /// </summary>
        public static AnimationClip BuildClip(MahjongHalo cfg, OrbitMetrics m, string rootPath) => BuildClip(cfg, m, rootPath, DefaultCount(cfg));

        /// <param name="ghostPath">한 장씩 옮기기(D47)의 헤일로 유령 링({root}_HaloRing) — 있으면 같은 공전·세차·자전·출렁임 곡선을 그 링에도 쓴다(늘 같은 위상)</param>
        /// <param name="tailPaths">꼬리 본(Tile_k/FX_Tail) 경로 — 꼬리를 움직임 클립이 돌리면(D50, MahjongHaloEffects.TailsTurnByClip) 슬롯마다 회전 곡선(AddTailCurves)</param>
        public static AnimationClip BuildClip(MahjongHalo cfg, OrbitMetrics m, string rootPath, int n, string ghostPath = null, IList<string> tailPaths = null)
        {
            var t = ComputeTiming(cfg);
            float L = t.length;
            var clip = new AnimationClip { name = n == DefaultCount(cfg) ? "MahjongHalo_Motion" : $"MahjongHalo_Motion_{n}", frameRate = 60f };
            SetActive(clip, rootPath, L, true);
            AddRingCurves(clip, cfg, m, rootPath, n, t);
            if (ghostPath != null) AddRingCurves(clip, cfg, m, ghostPath, n, t);
            if (tailPaths != null) AddTailCurves(clip, cfg, m, n, t, tailPaths);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// 꼬리 본 회전(D50 — 전엔 꼬리 본마다 VRC Aim Constraint, D39): 꼬리 본은 Tile_k의 자식이고 Tile_k는 쉬는 동안 Slot_k와 위치·회전이 같다(꼬리는 모으기·전환 중엔 숨김).
        /// Aim이 하던 것 = +Z가 링 중심(Pivot 원점)을, +Y가 Pivot 위를 보게 — Pivot 공간에서 LookRotation(−(x, y, z)) = Ry(θ + 180°)·Rx(atan(y / R)).
        /// 슬롯 회전이 Ry(자전)뿐인 자전 축(Vertical·FaceOutFlip)에선 꼬리 본 로컬 = Ry(자전)⁻¹ · 그것 = 오일러 (atan(y / R), θ + 180° − 자전, 0)이 정확하다.
        /// y = 슬롯 높이(높이 흩어짐 + 출렁임, AddRingCurves와 같은 곡선) — 키 시각도 같고 값·탄젠트만 atan으로(키 사이 오차는 키마다 맞는 Hermite 보간 차이뿐).
        /// 숨은 슬롯(k ≥ n)은 곡선이 없다(스케일 0)
        /// </summary>
        static void AddTailCurves(AnimationClip clip, MahjongHalo cfg, OrbitMetrics m, int n, Timing t, IList<string> tailPaths)
        {
            float L = t.length;
            float dir = cfg.clockwise ? 1f : -1f;
            float bobAmp = cfg.bobAmplitude * m.h, R = Mathf.Max(1e-5f, m.radius);
            for (int k = 0; k < n && k < tailPaths.Count; k++)
            {
                float theta = SlotTheta(n, k);
                var spin = cfg.spinAxis == MahjongSpinAxis.FaceOutFlip ? Flips(cfg, t, theta, dir) : Ramp(L, t.spinCycles, theta + SpinPhase(cfg, k), dir);
                var yaw = new AnimationCurve(System.Array.ConvertAll(spin.keys,
                    key => new Keyframe(key.time, theta + 180f - key.value, -key.inTangent, -key.outTangent)));
                float bobPhase = 2f * Mathf.PI * cfg.bobWaves * k / n;
                var y = Waves(L, SlotHeightOffset(cfg, n, k) * m.h, (t.bobCycles, bobAmp, bobPhase), SlotWobble(cfg, t, m.h, k));
                var pitch = new AnimationCurve(System.Array.ConvertAll(y.keys, key =>
                {
                    float d = R / (R * R + key.value * key.value) * Mathf.Rad2Deg;
                    return new Keyframe(key.time, Mathf.Atan2(key.value, R) * Mathf.Rad2Deg, key.inTangent * d, key.outTangent * d);
                }));
                SetEuler(clip, tailPaths[k], pitch, yaw, Const(L, 0f));
            }
        }

        /// <summary>링 하나(base/Precess/Tilt/Pivot/Slot_k)의 공전·세차·자전·출렁임 곡선</summary>
        static void AddRingCurves(AnimationClip clip, MahjongHalo cfg, OrbitMetrics m, string basePath, int n, Timing t)
        {
            float L = t.length;
            float dir = cfg.clockwise ? 1f : -1f;
            string precessPath = basePath + "/Precess";
            string pivotPath = precessPath + "/Tilt/Pivot";

            if (cfg.precess)
                SetEuler(clip, precessPath, Const(L, 0f), Ramp(L, t.precessCycles, 0f, dir), Const(L, 0f));
            SetEuler(clip, pivotPath, Const(L, 0f), Ramp(L, t.orbitCycles, 0f, dir), Const(L, 0f));

            float bobAmp = cfg.bobAmplitude * m.h;
            for (int k = 0; k < n; k++)
            {
                string path = pivotPath + "/" + SlotName(k);
                float theta = SlotTheta(n, k);
                float phase = SpinPhase(cfg, k);

                switch (cfg.spinAxis)
                {
                    case MahjongSpinAxis.FaceNormal:
                        SetEuler(clip, path, Const(L, 0f), Const(L, theta), Ramp(L, t.spinCycles, phase, dir));
                        break;
                    case MahjongSpinAxis.Tumble:
                        SetEuler(clip, path, Sine(L, t.spinCycles, cfg.tumbleAngle, 0f),
                            Ramp(L, t.spinCycles, theta + phase, dir), Const(L, 0f));
                        break;
                    case MahjongSpinAxis.FaceOutFlip:
                        SetEuler(clip, path, Const(L, 0f), Flips(cfg, t, theta, dir), Const(L, 0f));
                        break;
                    default:
                        SetEuler(clip, path, Const(L, 0f), Ramp(L, t.spinCycles, theta + phase, dir), Const(L, 0f));
                        break;
                }

                var p = SlotPosition(cfg, m, n, k, 0f);
                float bobPhase = 2f * Mathf.PI * cfg.bobWaves * k / n;
                var y = Waves(L, SlotHeightOffset(cfg, n, k) * m.h, (t.bobCycles, bobAmp, bobPhase), SlotWobble(cfg, t, m.h, k));
                SetVector(clip, path, "m_LocalPosition", Const(L, p.x), y, Const(L, p.z));
            }
        }

        /// <summary>순환 클립 길이. 순환 슬롯마다 변형 수가 다르면 최소공배수 걸음(너무 길면 가장 큰 변형 수 — 이음매에서 어긋남)</summary>
        public static int CycleSteps(MahjongHalo cfg, out bool seamless)
        {
            seamless = true;
            if (!cfg.cycle || cfg.UsesFaceSets) return 0; // 얼굴 세트는 세트마다 순환 하나(BuildCycleClip·BuildSetClips)
            int steps = 0, maxV = 0;
            for (int k = 0; k < cfg.count; k++)
            {
                var c = cfg.CycleFor(k);
                int v = c != null ? c.VariantCount : 0;
                if (v < 2) continue;
                maxV = Mathf.Max(maxV, v);
                steps = steps == 0 ? v : Lcm(steps, v);
                if (steps > MaxCycleSteps) seamless = false;
            }
            return seamless ? steps : maxV;
        }

        const int MaxCycleSteps = 1024;

        static int Lcm(int a, int b)
        {
            int x = a, y = b;
            while (y != 0) (x, y) = (y, x % y);
            long l = (long)a / x * b;
            return l > int.MaxValue ? int.MaxValue : (int)l;
        }

        /// <summary>
        /// 순환 클립: 변형 본 스케일 0/1 계단(상수 탄젠트). 걸음 s에는 변형 s % V가 보인다. 순환 슬롯이 없으면 null.
        /// 얼굴 세트는 굽는 세트가 하나일 때만(둘 이상이면 세트 클립에 들어간다)
        /// </summary>
        public static AnimationClip BuildCycleClip(MahjongHalo cfg, string rootPath)
        {
            if (cfg.UsesFaceSets)
            {
                var sets = BakedSets(cfg);
                var f = cfg.faceSets[cfg.DefaultFaceSet];
                if (sets.Count != 1 || !cfg.cycle || !f.Cycles) return null;
                var one = new AnimationClip { name = "MahjongHalo_Cycle", frameRate = 60f };
                int last = SetCount(f) - 1;
                AddCycleCurves(one, rootPath + "/" + TilePath(cfg, last), f.cycle.Length, f.cycle.Length, cfg.cycleInterval);
                return Loop(one);
            }

            int steps = CycleSteps(cfg, out _);
            if (steps < 2) return null;
            var clip = new AnimationClip { name = "MahjongHalo_Cycle", frameRate = 60f };
            for (int k = 0; k < cfg.count; k++)
            {
                var c = cfg.CycleFor(k);
                int vc = c != null ? c.VariantCount : 0;
                if (vc >= 2) AddCycleCurves(clip, rootPath + "/" + TilePath(cfg, k), vc, steps, cfg.cycleInterval);
            }
            return Loop(clip);
        }

        /// <summary>슬롯 k의 변형 vc개를 steps걸음(걸음당 I초) 동안 차례로 스케일 1. 화료패 별빛(FX_Flash)은 D36에서 뺐다 — 이 클립엔 이펙트 곡선이 없다</summary>
        static void AddCycleCurves(AnimationClip clip, string tilePath, int vc, int steps, float I)
        {
            float L = steps * I;
            for (int v = 0; v < vc; v++)
            {
                var keys = new List<Keyframe>();
                float last = -1f;
                for (int s = 0; s < steps; s++)
                {
                    float value = s % vc == v ? 1f : 0f;
                    if (value == last) continue;
                    keys.Add(new Keyframe(s * I, value, float.PositiveInfinity, float.PositiveInfinity));
                    last = value;
                }
                keys.Add(new Keyframe(L, last, float.PositiveInfinity, float.PositiveInfinity));
                var curve = new AnimationCurve(keys.ToArray());
                SetVector(clip, tilePath + "/" + VariantName(v), "m_LocalScale", curve, curve, curve);
            }
        }

        static AnimationClip Loop(AnimationClip clip)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>
        /// 세트 클립(얼굴 세트를 둘 이상 구울 때, BakedSets 순서): BlendShape 무게(이 세트만 100), Tile 스케일(세트 물체 수 밖은 0),
        /// 아치 자리, 마지막 물체 순환(순환 끔이면 첫 변형 고정). 길이 = 순환 길이, 순환이 없으면 1프레임 상수
        /// </summary>
        public static AnimationClip[] BuildSetClips(MahjongHalo cfg, OrbitMetrics m, string rootPath)
        {
            var sets = BakedSets(cfg);
            if (sets.Count < 2) return null;
            int n = SlotCount(cfg);
            string tilesPath = rootPath + "/" + TilesName;
            var clips = new AnimationClip[sets.Count];
            for (int j = 0; j < sets.Count; j++)
            {
                var f = cfg.faceSets[sets[j]];
                int c = SetCount(f);
                bool cycles = cfg.cycle && f.Cycles;
                float L = cycles ? f.cycle.Length * cfg.cycleInterval : 1f / 60f;
                var clip = new AnimationClip { name = "MahjongHalo_" + ShapeName(sets[j]), frameRate = 60f };
                if (cfg.sharedMesh != null)
                    for (int i = 0; i < sets.Count; i++)
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(tilesPath + "/Items", typeof(SkinnedMeshRenderer),
                            "blendShape." + ShapeName(sets[i])), Const(L, i == j ? 100f : 0f));
                for (int k = 0; k < n; k++)
                {
                    var scale = Const(L, k < c ? 1f : 0f);
                    SetVector(clip, rootPath + "/" + TilePath(cfg, k), "m_LocalScale", scale, scale, scale);
                }
                if (cfg.HasGather)
                {
                    GatherPoses(cfg, m, sets[j], out var pos, out var rot);
                    for (int k = 0; k < n; k++)
                    {
                        string path = rootPath + "/" + AnchorPath(cfg, k);
                        var e = rot[k].eulerAngles;
                        SetVector(clip, path, "m_LocalPosition", Const(L, pos[k].x), Const(L, pos[k].y), Const(L, pos[k].z));
                        SetEuler(clip, path, Const(L, e.x), Const(L, e.y), Const(L, e.z));
                    }
                }
                if (f.Cycles) AddCycleCurves(clip, rootPath + "/" + TilePath(cfg, c - 1), f.cycle.Length, cycles ? f.cycle.Length : 1, cycles ? cfg.cycleInterval : L);
                clips[j] = Loop(clip);
            }
            return clips;
        }

        /// <summary>
        /// 레이어 `Mahjong Halo`: On(움직임 클립, 기본) ↔ Off(루트 비활성), Bool 파라미터로 전환. 각 상태가 m_IsActive를 직접 써서 WD 꺼짐에서도 맞다.
        /// 얼굴 세트를 메뉴로 고르면 물체 수마다 On 상태(`On 14`·`On 18`)를 두고 세트 비트로 옮겨 간다 — 옮기면 움직임이 처음부터.
        /// 순환 클립이 있으면 레이어 `Mahjong Halo Cycle`(상태 하나)을 더한다 — 길이가 움직임 클립과 달라서 따로.
        /// 세트를 고르면 대신 레이어 `Mahjong Halo Set`(세트마다 상태, Any State에서 비트 조합으로)과
        /// `Mahjong Halo Set Sync`(착용자만: 메뉴 Int → 동기화 Bool 비트, Parameter Driver 로컬 전용). 모으기는 레이어 둘(AddGatherLayers).
        /// 에셋으로 저장하지 않은 메모리 객체 — NDMF가 빌드 끝에 저장하고, 미리보기는 따로 저장한다
        /// </summary>
        /// <summary>
        /// 헤일로 ↔ 허리(D30, 15절) 빌드 결과 — 플러그인이 아바타 본 밑에 핸들을 만들고 경로·이름을 넘긴다.
        /// 경로는 Animator(아바타 루트) 기준. PhysBone 파라미터는 prefix + `_IsGrabbed`·`_Angle`(이름을 바꾸지 않는다)
        /// </summary>
        public class HaloRig
        {
            public string haloHandlePath, waistHandlePath, haloPrefix, waistPrefix;
            /// <summary>헤일로일 때 Orbit_Root 스케일(= 패 크기)·Precess 스케일(= 반지름 보정), 허리일 때 Precess 높이(로컬)</summary>
            public float scale, precessScale = 1f, waistPrecessY;
            /// <summary>허리일 때 Tilt의 localEulerAngles(−180~180). 헤일로는 0 — 기울기는 Orbit_Root 회전(HaloFrame)이 맡는다</summary>
            public Vector3 waistTilt;
            /// <summary>머리 위 Contact가 있다(허리 → 헤일로를 손으로 할 수 있다). 없으면 메뉴로만</summary>
            public bool overHead;
            /// <summary>머리 위 Contact 파라미터 이름(왼손·오른손) — 링마다(D48: 첫 링은 MahjongHalo.OverHeadLeft/RightParameterName 그대로, 다음 링은 _1…)</summary>
            public string overHeadLeft = MahjongHalo.OverHeadLeftParameterName, overHeadRight = MahjongHalo.OverHeadRightParameterName;
            /// <summary>
            /// 한 장씩 옮기기(D47)의 1인칭 숨김 항목 수(D48) — targetBones 0 ~ n−1 = Size_k, 그 뒤 = Tiles의 다른 자식(Items·이펙트). 0이면 링째(D30: 0번 = Tiles 하나)
            /// </summary>
            public int chopBones;
            /// <summary>Orbit_Root에 1인칭 숨김 VRCHeadChop이 있다(헤일로가 Head 또는 그 밑 본에 붙음). 기준 본이 Head 밖이면(D41) 없고, 모드 클립에 그 곡선도 없다</summary>
            public bool headChop = true;
            /// <summary>
            /// 한 장씩 옮기기(D47): 헤일로 유령 링 경로({root}_HaloRing — 움직임 클립이 같이 돌린다), 패마다 Tile_k(Parent Constraint 소스 0 = 허리 Slot_k,
            /// 1 = 유령 링 Slot_k — D50, 전엔 Mix_k)·Size_k(패 크기, HeadChop targetBones[k] — D48) 경로. ghostPath가 null이면 링째 옮기기(D30)
            /// </summary>
            public string ghostPath;
            public string[] tilePaths, sizePaths;
            /// <summary>헤일로 위치 핀(D50) 경로 — `{root}_HaloFrame/HaloPin`. Grab 레이어가 위치 Constraint GlobalWeight를 쓴다(평소 0 = 고정, 헤일로를 잡은 동안 1 = Grip)</summary>
            public string haloPinPath;
            /// <summary>시차를 나누는 패 수(기본 세트의 물체 수) — 그보다 뒤 슬롯은 마지막 패와 같이 간다</summary>
            public int cascadeCount;
            /// <summary>Hips 높이(m, 아바타 루트 로컬) — 전환 중 허리 링 넓힘 같은 길이에</summary>
            public float h;
        }

        public const string GrabbedSuffix = "_IsGrabbed", AngleSuffix = "_Angle";

        public static AnimatorController BuildController(MahjongHalo cfg, OrbitMetrics m, string rootPath, HaloRig halo = null, MahjongHaloEffects.Rig fx = null, SoundRig sound = null)
        {
            const string parameter = MahjongHalo.ParameterName, setParameter = MahjongHalo.FaceSetParameterName;
            var sets = BakedSets(cfg);
            bool select = sets.Count > 1;
            var off = new AnimationClip { name = "MahjongHalo_Off", frameRate = 60f };
            SetActive(off, rootPath, 1f / 60f, false);

            var controller = new AnimatorController { name = "MahjongHalo" };
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = parameter, type = AnimatorControllerParameterType.Bool, defaultBool = true,
            });
            int bits = SetBits(cfg);
            if (select)
            {
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = setParameter, type = AnimatorControllerParameterType.Int, defaultInt = cfg.DefaultFaceSet,
                });
                for (int b = 0; b < bits; b++)
                    controller.AddParameter(new AnimatorControllerParameter
                    {
                        name = SetBitName(b), type = AnimatorControllerParameterType.Bool, defaultBool = (cfg.DefaultFaceSet >> b & 1) == 1,
                    });
                AddParam(controller, "IsLocal", AnimatorControllerParameterType.Bool);
            }
            var sm = new AnimatorStateMachine { name = "Mahjong Halo" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo", stateMachine = sm, defaultWeight = 1f });

            // 물체 수마다 On 상태
            var counts = new List<int>();
            if (select)
                foreach (int i in sets)
                {
                    int c = SetCount(cfg.faceSets[i]);
                    if (!counts.Contains(c)) counts.Add(c);
                }
            else counts.Add(DefaultCount(cfg));
            var onStates = new Dictionary<int, AnimatorState>();
            foreach (int c in counts)
                onStates[c] = AddState(sm, counts.Count == 1 ? "On" : $"On {c}", BuildClip(cfg, m, rootPath, c, halo?.ghostPath, fx != null && fx.tailsByClip ? fx.tailPaths : null));
            var offState = AddState(sm, "Off", off);
            sm.defaultState = onStates[DefaultCount(cfg)];

            foreach (var on in onStates.Values) Go(on, offState, (AnimatorConditionMode.IfNot, 0f, parameter));
            if (!select) Go(offState, onStates[counts[0]], (AnimatorConditionMode.If, 0f, parameter));
            else
                foreach (int i in sets)
                {
                    int c = SetCount(cfg.faceSets[i]);
                    var isSet = SetIs(i, bits);
                    var onAndSet = new List<(AnimatorConditionMode, float, string)>(isSet) { (AnimatorConditionMode.If, 0f, parameter) };
                    Go(offState, onStates[c], onAndSet.ToArray());
                    foreach (var other in counts)
                        if (other != c) Go(onStates[other], onStates[c], isSet);
                }

            if (select)
            {
                var clips = BuildSetClips(cfg, m, rootPath);
                var ssm = new AnimatorStateMachine { name = "Mahjong Halo Set" };
                controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Set", stateMachine = ssm, defaultWeight = 1f });
                var setStates = new AnimatorState[sets.Count];
                for (int j = 0; j < sets.Count; j++)
                {
                    var name = cfg.faceSets[sets[j]].name;
                    var state = AddState(ssm, $"{sets[j]:00} {(string.IsNullOrEmpty(name) ? "Set" : name)}", clips[j]);
                    setStates[j] = state;
                    if (sets[j] == cfg.DefaultFaceSet) ssm.defaultState = state;
                    if (fx?.burstSetPath != null) continue;
                    var t = ssm.AddAnyStateTransition(state);
                    t.hasExitTime = false;
                    t.duration = 0f;
                    t.canTransitionToSelf = false;
                    foreach (var c in SetIs(sets[j], bits)) t.AddCondition(c.mode, c.threshold, c.parameter);
                }
                if (fx?.burstSetPath != null)
                {
                    // 반짝이 터짐(10-35): 세트가 바뀌면 `Switch j`(SwitchLength 0.15 s — 세트 j의 처음 자세 + 터짐) → `Set j`. Any State로는 Switch를 거칠 수 없어서
                    // (Set j에 있는 동안 조건이 계속 참이라 Switch j로 다시 간다) 상태끼리 직접 잇는다: Set i·Switch i → Switch j(i ≠ j)
                    var switches = new AnimatorState[sets.Count];
                    for (int j = 0; j < sets.Count; j++)
                    {
                        switches[j] = AddState(ssm, $"{sets[j]:00} Switch", SwitchClip(clips[j], fx?.burstSetPath, $"MahjongHalo_{ShapeName(sets[j])}_Switch"));
                        After(switches[j], setStates[j]);
                    }
                    for (int i = 0; i < sets.Count; i++)
                        for (int j = 0; j < sets.Count; j++)
                        {
                            if (i == j) continue;
                            var isSet = SetIs(sets[j], bits);
                            Go(setStates[i], switches[j], isSet);
                            Go(switches[i], switches[j], isSet);
                        }
                }

                // 착용자만: 메뉴가 바꾼 Int(동기화 안 함)를 비트로 나눠 동기화 Bool에 쓴다. 남 화면은 비트만 받는다
                var empty = new AnimationClip { name = "MahjongHalo_Empty", frameRate = 60f };
                var ysm = new AnimatorStateMachine { name = "Mahjong Halo Set Sync" };
                controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Set Sync", stateMachine = ysm, defaultWeight = 1f });
                ysm.defaultState = AddState(ysm, "Idle", empty);
                foreach (int i in sets)
                {
                    var state = AddState(ysm, $"Set {i}", empty);
                    var d = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
                    d.localOnly = true;
                    for (int b = 0; b < bits; b++)
                        d.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter
                        {
                            type = VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType.Set, name = SetBitName(b), value = i >> b & 1,
                        });
                    var t = ysm.AddAnyStateTransition(state);
                    t.hasExitTime = false;
                    t.duration = 0f;
                    t.canTransitionToSelf = false;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                    t.AddCondition(AnimatorConditionMode.Equals, i, setParameter);
                }
            }
            else
            {
                var cycle = BuildCycleClip(cfg, rootPath);
                if (cycle != null)
                {
                    var csm = new AnimatorStateMachine { name = "Mahjong Halo Cycle" };
                    controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Cycle", stateMachine = csm, defaultWeight = 1f });
                    csm.defaultState = AddState(csm, "Cycle", cycle);
                }
            }

            var gather = BuildGatherClips(cfg, rootPath, fx);
            if (gather != null) AddGatherLayers(controller, cfg, gather, rootPath, halo);
            if (gather != null && cfg.HasWin) AddWinLayer(controller, cfg, m, rootPath, gather, fx);
            if (halo != null) AddHaloLayers(controller, cfg, rootPath, halo, fx);
            AddFxMenuLayers(controller, cfg, fx);
            if (sound != null) AddSounds(controller, cfg, sound);
            return controller;
        }

        // ---------------------------------------------------------------- sounds (D56)

        /// <summary>
        /// 효과음(D56) — 플러그인이 AudioSource(+ VRC Spatial Audio Source)를 만들고 경로·클립을 넘긴다. 클립이 null인 소리는 빠진다.
        /// menu = 메뉴 '소리' 토글(동기화 Bool MahjongHalo_Sound)이 소리 오브젝트를 켜고 끈다
        /// </summary>
        public class SoundRig
        {
            /// <summary>Animator(아바타 루트)에서 AudioSource 오브젝트까지 — 모으기·화료·헤일로 ↔ 허리 모두 이 소스 하나</summary>
            public string path;
            /// <summary>gather = 탁 ×14(모으기·헤일로 ↔ 허리가 같이 쓴다, 10-80), win = 탁 + 벨</summary>
            public AudioClip gather, win;
            public bool menu;
            /// <summary>소리를 붙인 상태 수(빌드 로그·하네스)</summary>
            public int states;
        }

        /// <summary>
        /// 상태에 들어갈 때(모든 클라이언트) clip을 한 번 — VRC Animator Play Audio. 볼륨은 AudioSource 값(인스펙터 soundVolume), 피치 0.96~1.04.
        /// Play Audio는 들어가는 순간 소스의 클립을 바꾸고 재생만 delay만큼 늦춘다 — 그래서 한 상태(또는 겹치는 두 상태)가 같은 소스에 두 소리를 걸면
        /// 앞 소리가 사라진다(그래서 한 상태엔 한 소리 — 하네스가 막는다). 모으기의 탁 ×14는 마지막이 gatherMove + 0.78 s라 화료 Pop(gatherLength)보다 먼저 끝난다.
        /// stop = 들어갈 때 그 소스의 앞 소리를 멈춘다
        /// </summary>
        static void PlayAudio(AnimatorState s, SoundRig snd, string path, AudioClip clip, float delay, bool stop)
        {
            if (clip == null || path == null) return;
            var p = s.AddStateMachineBehaviour<VRCAnimatorPlayAudio>();
            p.SourcePath = path;
            p.DelayInSeconds = Mathf.Max(0f, delay);
            p.Clips = new[] { clip };
            p.ClipsApplySettings = VRC.SDKBase.VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            p.PlaybackOrder = VRC.SDKBase.VRC_AnimatorPlayAudio.Order.Roundabout;
            p.VolumeApplySettings = VRC.SDKBase.VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
            p.Pitch = new Vector2(0.96f, 1.04f);
            p.PitchApplySettings = VRC.SDKBase.VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            p.Loop = false;
            p.LoopApplySettings = VRC.SDKBase.VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
            p.StopOnEnter = stop;
            p.PlayOnEnter = true;
            snd.states++;
        }

        /// <summary>
        /// 만든 컨트롤러의 상태에 효과음을 단다(D56) — 상태 이름으로 찾는다(기본 상태에는 달지 않는다: 아바타를 불러올 때 울리지 않게).
        /// 모으기 `Gather In`: 첫 패가 아치에 닿을 때(gatherMove)부터 패마다 탁(10-79) · 화료 `Pop k`: 화료패가 내려앉을 때(WinLandAt) 탁 + 벨 ·
        /// 헤일로 ↔ 허리 `To Waist`·`To Halo`(·Lavish): 같은 탁 ×14를 첫 패가 내려앉을 때(CascadeFly × haloMove)부터(10-80 — 패 간격이 모으기와 같다).
        /// 한 장씩 옮기기를 끈 빌드(링째 움직임)는 패가 하나씩 닿지 않아 소리 없음.
        /// 세트 전환은 소리 없음(10-80). 메뉴 토글이 있으면 레이어 `Mahjong Halo Sound`(On ↔ Off — 소리 오브젝트 m_IsActive)
        /// </summary>
        static void AddSounds(AnimatorController controller, MahjongHalo cfg, SoundRig snd)
        {
            foreach (var layer in controller.layers)
                foreach (var cs in layer.stateMachine.states)
                {
                    var st = cs.state;
                    switch (layer.name)
                    {
                        case "Mahjong Halo Gather" when st.name == "Gather In":
                            PlayAudio(st, snd, snd.path, snd.gather, cfg.gatherMove, true);
                            break;
                        case "Mahjong Halo Win" when st.name.StartsWith("Pop "):
                            PlayAudio(st, snd, snd.path, snd.win, WinLandAt, true);
                            break;
                        case "Mahjong Halo Mode" when st.name.StartsWith("To ") && Cascades(cfg):
                            PlayAudio(st, snd, snd.path, snd.gather, CascadeFly * cfg.haloMove, true);
                            break;
                    }
                }
            if (!snd.menu) return;
            const string sp = MahjongHalo.SoundParameterName;
            controller.AddParameter(new AnimatorControllerParameter { name = sp, type = AnimatorControllerParameterType.Bool, defaultBool = true });
            var sm = new AnimatorStateMachine { name = "Mahjong Halo Sound" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Sound", stateMachine = sm, defaultWeight = 1f });
            var onClip = new AnimationClip { name = "MahjongHalo_SoundOn", frameRate = 60f };
            var offClip = new AnimationClip { name = "MahjongHalo_SoundOff", frameRate = 60f };
            SetActive(onClip, snd.path, 1f / 60f, true);
            SetActive(offClip, snd.path, 1f / 60f, false);
            var on = AddState(sm, "On", onClip);
            var off = AddState(sm, "Off", offClip);
            sm.defaultState = on;
            Go(on, off, (AnimatorConditionMode.IfNot, 0f, sp));
            Go(off, on, (AnimatorConditionMode.If, 0f, sp));
        }

        // ---------------------------------------------------------------- the effect menu (fx-menu-design 3-3)

        /// <summary>단계 비트 b·색 비트 b 이름</summary>
        static (AnimatorConditionMode mode, float threshold, string parameter)[] BitsAre(int i, int bits, System.Func<int, string> name)
        {
            var c = new (AnimatorConditionMode, float, string)[bits];
            for (int b = 0; b < bits; b++) c[b] = ((i >> b & 1) == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, name(b));
            return c;
        }

        /// <summary>
        /// 이펙트 메뉴 레이어(fx-menu-design 3-3). 상태만, 블렌드 트리 없음. 상태는 writeDefaultValues 끔(MA가 아바타 WD에 맞춘다) —
        /// 한 레이어의 모든 상태 클립이 같은 바인딩 집합을 써서 WD 켬에서도 어느 상태든 값이 다 정해진다. 다른 레이어와 겹치는 프로퍼티 없음
        /// (기존 레이어는 FX 오브젝트의 GameObject m_IsActive만, 여기는 컴포넌트 프로퍼티만).
        /// `Mahjong Halo FX Sync`(착용자만): 메뉴 Int → 동기화 비트. Any State → `Level j`를 비트마다 하나씩(IsLocal · Int == 값 · 그 비트가 값과 다름) —
        /// Driver가 비트를 맞추면 조건이 다 거짓이 되어 멈춘다.
        /// `Mahjong Halo FX Level`(모두): 비트 조합으로 상태. Android 빌드 대상이면(fx.android) 이것만 뺀다 — 파라미터·메뉴·Sync는
        /// 그대로(PC·Quest 파라미터 목록이 같아야 동기화가 맞는다). 색 메뉴(`Mahjong Halo FX Color`)는 D44(10-57)에서 뺐다 — 색은 빌드 때 fxColor 하나
        /// </summary>
        static void AddFxMenuLayers(AnimatorController controller, MahjongHalo cfg, MahjongHaloEffects.Rig fx)
        {
            if (!cfg.HasFxMenuLevel) return;
            const string lp = MahjongHalo.FxLevelParameterName;
            AddParam(controller, "IsLocal", AnimatorControllerParameterType.Bool);
            AddParam(controller, lp, AnimatorControllerParameterType.Int);
            for (int b = 0; b < MahjongHalo.FxLevelBits; b++) AddParam(controller, MahjongHalo.FxLevelBitName(b), AnimatorControllerParameterType.Bool);

            // ---- FX Sync
            var empty = new AnimationClip { name = "MahjongHalo_Empty", frameRate = 60f };
            var ysm = new AnimatorStateMachine { name = "Mahjong Halo FX Sync" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo FX Sync", stateMachine = ysm, defaultWeight = 1f });
            ysm.defaultState = AddState(ysm, "Idle", empty);
            void Sync(string stateName, string intParam, int value, int bits, System.Func<int, string> bitName)
            {
                var state = AddState(ysm, stateName, empty);
                var d = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
                d.localOnly = true;
                for (int b = 0; b < bits; b++)
                    d.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType.Set, name = bitName(b), value = value >> b & 1,
                    });
                for (int b = 0; b < bits; b++)
                {
                    var t = ysm.AddAnyStateTransition(state);
                    t.hasExitTime = false;
                    t.duration = 0f;
                    // 비트가 다를 때만 참 — Driver가 맞춘 뒤 다시 들어가지 않는다. 다시 들어가도 되게(true) 둔다: 저장된 비트가 어긋나 있으면 바로잡는다
                    t.canTransitionToSelf = true;
                    t.AddCondition(AnimatorConditionMode.If, 0f, "IsLocal");
                    t.AddCondition(AnimatorConditionMode.Equals, value, intParam);
                    t.AddCondition((value >> b & 1) == 1 ? AnimatorConditionMode.IfNot : AnimatorConditionMode.If, 0f, bitName(b));
                }
            }
            for (int j = 0; j < 4; j++) Sync($"Level {j}", lp, j, MahjongHalo.FxLevelBits, MahjongHalo.FxLevelBitName);

            if (fx == null || fx.android || !fx.Any) return;
            const float one = 1f / 60f;

            // ---- FX Level: 0 보통 · 1 화려하게 · 2 금가루 끔 · 3 끔. 클립 = 한 프레임 상수, 네 상태가 같은 바인딩
            var renderers = fx.ParticlePaths.Select(p => EditorCurveBinding.FloatCurve(p, typeof(ParticleSystemRenderer), "m_Enabled")).ToList();
            // 꼬리(메시라 양이 없다)는 끔에서만 꺼진다 — 보통·화려하게·금가루 끔은 그대로.
            // 허리 띠만 든 꼬리 메시(D42 — 헤일로 띠 없음)는 '화려하게'에서만 켠다: 모드 레이어의 m_IsActive(허리에서 켬)와 겹쳐 허리 + 화려하게일 때만 보인다
            // (헤일로 띠도 있으면 모드 레이어가 단계로 나뉜 상태로 맡는다 — AddHaloLayers)
            bool tailLavishOnly = fx.tailMeshPath != null && fx.waistTails && !fx.haloTails;
            var tailRenderer = EditorCurveBinding.FloatCurve(fx.tailMeshPath ?? "", typeof(SkinnedMeshRenderer), "m_Enabled");
            if (fx.tailMeshPath != null) renderers.Add(tailRenderer);
            string[] stateNames = { "Normal", "Lavish", "No Dust", "Off" };
            var lsm = new AnimatorStateMachine { name = "Mahjong Halo FX Level" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo FX Level", stateMachine = lsm, defaultWeight = 1f });
            for (int j = 0; j < 4; j++)
            {
                var clip = new AnimationClip { name = "MahjongHalo_FxLevel_" + stateNames[j].Replace(" ", ""), frameRate = 60f };
                float amount = j == MahjongHalo.FxLevelLavish ? Mathf.Max(cfg.fxAmount, MahjongHaloEffects.LavishAmount) : cfg.fxAmount;
                bool dust = j == MahjongHalo.FxLevelNormal || j == MahjongHalo.FxLevelLavish;
                if (fx.trailPath != null)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(fx.trailPath, typeof(ParticleSystem), "EmissionModule.rateOverTime.scalar"),
                        Const(one, dust ? MahjongHaloEffects.TrailRate(amount) : 0f));
                if (fx.burstPath != null)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(fx.burstPath, typeof(ParticleSystem), "EmissionModule.m_Bursts.Array.data[0].countCurve.scalar"),
                        Const(one, MahjongHaloEffects.BurstCount(amount)));
                foreach (var r in renderers)
                    AnimationUtility.SetEditorCurve(clip, r, Const(one,
                        tailLavishOnly && r == tailRenderer ? (j == MahjongHalo.FxLevelLavish ? 1f : 0f) : j == MahjongHalo.FxLevelOff ? 0f : 1f));
                var state = AddState(lsm, stateNames[j], clip);
                if (j == MahjongHalo.FxLevelNormal) lsm.defaultState = state;
                var t = lsm.AddAnyStateTransition(state);
                t.hasExitTime = false;
                t.duration = 0f;
                t.canTransitionToSelf = false;
                foreach (var c in BitsAre(j, MahjongHalo.FxLevelBits, MahjongHalo.FxLevelBitName)) t.AddCondition(c.mode, c.threshold, c.parameter);
            }
        }

        /// <summary>GameObject를 껐다 켜서 Play On Awake 파티클을 다시 터뜨리는 틈(초) — 낮은 프레임(20~30 fps)에서도 꺼진 프레임이 2~3개 오게</summary>
        internal const float RetriggerGap = 0.1f;
        /// <summary>세트 전환 상태(Switch)의 길이(초) — 꺼진 틈 RetriggerGap + 켜진 프레임</summary>
        internal const float SwitchLength = 0.15f;

        /// <summary>m_IsActive 곡선: off까지 1, off ~ on 0, on부터 1(계단). off가 0이면 처음부터 0. 길이 L</summary>
        static AnimationCurve Retrigger(float L, float off, float on)
        {
            var keys = new List<Keyframe>();
            if (off > 1e-4f) keys.Add(new Keyframe(0f, 1f));
            keys.Add(new Keyframe(off, 0f));
            keys.Add(new Keyframe(on, 1f));
            if (L > on + 1e-4f) keys.Add(new Keyframe(L, 1f));
            var c = new AnimationCurve(keys.ToArray());
            StepTangents(c);
            return c;
        }

        static void SetRetrigger(AnimationClip clip, string path, AnimationCurve c)
            => AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive"), c);

        /// <summary>세트 전환 클립(10-35): 세트 클립의 곡선을 처음 값 그대로 SwitchLength(0.15 s) + 반짝이 터짐</summary>
        static AnimationClip SwitchClip(AnimationClip set, string burstPath, string name)
        {
            const float L = SwitchLength;
            var clip = new AnimationClip { name = name, frameRate = 60f };
            foreach (var b in AnimationUtility.GetCurveBindings(set))
            {
                var c = AnimationUtility.GetEditorCurve(set, b);
                if (c != null) AnimationUtility.SetEditorCurve(clip, b, Const(L, c.Evaluate(0f)));
            }
            if (burstPath != null) SetRetrigger(clip, burstPath, Retrigger(L, 0f, RetriggerGap));
            return clip;
        }

        /// <summary>모으기 클립: 궤도(가중치 1/0 고정)·들어가기·나오기, 착용자 쪽 타이머 둘. 날아가는 순서 = GatherOrder</summary>
        public class GatherClips
        {
            public AnimationClip orbit, gatherIn, gatherOut, armTimeout, hold;
            /// <summary>들어가기 클립 길이(마지막 패가 아치에 닿기까지, 초)</summary>
            public float length;
        }

        const float ArmTimeout = 1.5f;

        /// <summary>화료(D58)일 때 화료패가 내려앉은 뒤 적어도 모여 있는 시간(초) — 파동(0.55 s)이 끝나고 조금 더</summary>
        public const float WinHoldMin = 0.8f;

        /// <summary>모여 있는 시간(Hold 상태 길이): 유지(gatherHold), 화료면 모이기 L + 튀기 + WinHoldMin보다 짧지 않게</summary>
        public static float HoldLength(MahjongHalo cfg, float L)
            => cfg.HasWin ? Mathf.Max(cfg.gatherHold, L + WinPopLength + WinHoldMin) : cfg.gatherHold;

        public static GatherClips BuildGatherClips(MahjongHalo cfg, string rootPath, MahjongHaloEffects.Rig fx = null)
        {
            if (!cfg.HasGather) return null;
            var order = GatherOrder(cfg);
            float move = cfg.gatherMove, L = move + cfg.gatherStagger * (order.Count - 1), one = 1f / 60f;
            var g = new GatherClips
            {
                orbit = new AnimationClip { name = "MahjongHalo_GatherIdle", frameRate = 60f },
                gatherIn = new AnimationClip { name = "MahjongHalo_GatherIn", frameRate = 60f },
                gatherOut = new AnimationClip { name = "MahjongHalo_GatherOut", frameRate = 60f },
                armTimeout = new AnimationClip { name = "MahjongHalo_GatherArm", frameRate = 60f },
                hold = new AnimationClip { name = "MahjongHalo_GatherHold", frameRate = 60f },
            };
            for (int i = 0; i < order.Count; i++)
            {
                string path = rootPath + "/" + TilePath(cfg, order[i]);
                float start = cfg.gatherStagger * i;
                if (GatherAtRest(cfg))
                {
                    // 한 장씩 옮기기(D50): 소스 가중치는 모드 레이어 몫(허리 ↔ 헤일로) — 모으기는 GlobalWeight만(1 = 궤도, 0 = 쉬는 자리 = 부모 Gather_k)
                    SetGlobalWeight(g.orbit, path, Const(one, 1f));
                    SetGlobalWeight(g.gatherIn, path, Ease(L, start, move, 1f, 0f));
                    SetGlobalWeight(g.gatherOut, path, Ease(L, start, move, 0f, 1f));
                }
                else
                {
                    SetWeights(g.orbit, path, Const(one, 1f), Const(one, 0f));
                    SetWeights(g.gatherIn, path, Ease(L, start, move, 1f, 0f), Ease(L, start, move, 0f, 1f));
                    SetWeights(g.gatherOut, path, Ease(L, start, move, 0f, 1f), Ease(L, start, move, 1f, 0f));
                }
                // 꼬리(D39, 10-44)는 공전 길을 따르는 모양이라 아치에선 맞지 않는다 — 패가 날아가는 동안 꼬리 본 스케일 1 → 0(나올 때 0 → 1).
                // 꼬리 본 스케일은 이 레이어만 쓴다
                if (fx?.tailPaths != null && order[i] < fx.tailPaths.Count)
                {
                    string tail = fx.tailPaths[order[i]];
                    var on = Const(one, 1f);
                    SetVector(g.orbit, tail, "m_LocalScale", on, on, on);
                    var shrink = Ease(L, start, move, 1f, 0f);
                    SetVector(g.gatherIn, tail, "m_LocalScale", shrink, shrink, shrink);
                    var grow = Ease(L, start, move, 0f, 1f);
                    SetVector(g.gatherOut, tail, "m_LocalScale", grow, grow, grow);
                }
            }
            // 반짝이 터짐(10-35): 마지막 패가 아치에 닿는 순간(끝 RetriggerGap 전 끔 → 끝에 켬 — 끝 프레임은 클립이 멈춘 뒤에도 그대로 1)
            if (fx?.burstGatherPath != null && L > 2f * RetriggerGap)
                SetRetrigger(g.gatherIn, fx.burstGatherPath, Retrigger(L, L - RetriggerGap, L));
            // 타이머: 길이만 필요해서 늘 켜져 있는 Gather 루트의 m_IsActive = 1을 쓴다
            SetActive(g.armTimeout, rootPath + "/" + GatherName, ArmTimeout, true);
            // 화료(D58 — 모일 때마다): 유지가 짧아도 화료패가 내려앉고 파동이 끝날 때까지는 모인 채로(모이기 + 튀기 + WinHoldMin)
            SetActive(g.hold, rootPath + "/" + GatherName, HoldLength(cfg, L), true);
            g.length = L;
            return g;
        }

        static void SetWeights(AnimationClip clip, string path, AnimationCurve w0, AnimationCurve w1)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), "Sources.source0.Weight"), w0);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), "Sources.source1.Weight"), w1);
        }

        /// <summary>Tile_k Parent Constraint의 GlobalWeight(D50 — 한 장씩 옮기기의 모으기: 1 = 소스(궤도), 0 = 쉬는 자리(아치))</summary>
        static void SetGlobalWeight(AnimationClip clip, string path, AnimationCurve w)
            => AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), "GlobalWeight"), w);

        /// <summary>start부터 move 동안 from → to smoothstep(7키 + 도함수 탄젠트), 앞뒤는 상수. 길이 L</summary>
        /// <summary>at까지 from, 그 뒤 to(계단)</summary>
        static AnimationCurve Step(float L, float at, float from, float to)
            => new AnimationCurve(new Keyframe(0f, from), new Keyframe(at, to), new Keyframe(L, to));

        static void StepTangents(AnimationCurve c)
        {
            for (int i = 0; i < c.length; i++)
            {
                AnimationUtility.SetKeyBroken(c, i, true);
                AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Constant);
            }
        }

        static AnimationCurve Ease(float L, float start, float move, float from, float to)
        {
            var keys = new List<Keyframe>();
            if (start > 1e-4f) keys.Add(new Keyframe(0f, from, 0f, 0f));
            for (int i = 0; i <= 6; i++)
            {
                float u = i / 6f;
                float d = (to - from) * 6f * u * (1f - u) / move;
                keys.Add(new Keyframe(start + move * u, from + (to - from) * u * u * (3f - 2f * u), d, d));
            }
            if (start + move < L - 1e-4f) keys.Add(new Keyframe(L, to, 0f, 0f));
            return new AnimationCurve(keys.ToArray());
        }

        /// <summary>
        /// 레이어 `Mahjong Halo Gather`(모두): 궤도 ↔ 들어가기 → (멈춰 있음) → 나오기 → 궤도. 파라미터 MahjongHalo_Gather만 본다.
        /// 레이어 `Mahjong Halo Gesture`(착용자만 진행): 주먹이 가슴 안 → 준비, 가슴 밖으로 나간 뒤 1.5 s 안에 주먹이 풀리면 켜기 →
        /// gatherHold 뒤 끄기(Parameter Driver 로컬 전용). 가슴 안에서 풀면 취소. 손마다 따로(어느 손이든)
        /// </summary>
        static void AddGatherLayers(AnimatorController controller, MahjongHalo cfg, GatherClips g, string rootPath, HaloRig halo = null)
        {
            const string gather = MahjongHalo.GatherParameterName;
            AddParam(controller, gather, AnimatorControllerParameterType.Bool);
            AddParam(controller, "IsLocal", AnimatorControllerParameterType.Bool);
            // 손짓(D48 — 끄면 정렬 버튼으로만): 손짓 파라미터·가슴 Contact·Arm/Away 상태·가슴 주먹으로 고정 풀기는 손짓이 있을 때만
            bool useGesture = cfg.HasGatherGesture;
            if (useGesture)
            {
                AddParam(controller, "GestureLeft", AnimatorControllerParameterType.Int);
                AddParam(controller, "GestureRight", AnimatorControllerParameterType.Int);
                AddParam(controller, MahjongHalo.ChestLeftParameterName, AnimatorControllerParameterType.Bool);
                AddParam(controller, MahjongHalo.ChestRightParameterName, AnimatorControllerParameterType.Bool);
            }

            var vsm = new AnimatorStateMachine { name = "Mahjong Halo Gather" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Gather", stateMachine = vsm, defaultWeight = 1f });
            var orbit = AddState(vsm, "Orbit", g.orbit);
            var gin = AddState(vsm, "Gather In", g.gatherIn);
            var gout = AddState(vsm, "Gather Out", g.gatherOut);
            vsm.defaultState = orbit;
            Go(orbit, gin, (AnimatorConditionMode.If, 0f, gather));
            Go(gin, gout, (AnimatorConditionMode.IfNot, 0f, gather));
            Go(gout, gin, (AnimatorConditionMode.If, 0f, gather));
            After(gout, orbit);

            var empty = new AnimationClip { name = "MahjongHalo_Empty", frameRate = 60f };
            var gsm = new AnimatorStateMachine { name = "Mahjong Halo Gesture" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Gesture", stateMachine = gsm, defaultWeight = 1f });
            var idle = AddState(gsm, "Idle", empty);
            var fire = AddState(gsm, "Fire", empty);
            var hold = AddState(gsm, "Hold", g.hold);
            var release = AddState(gsm, "Release", empty);
            gsm.defaultState = idle;
            Drive(fire, gather, 1f);
            Drive(release, gather, 0f);
            Go(fire, hold, (AnimatorConditionMode.If, 0f, gather));
            // 정렬 버튼(D43): 버튼이 눌린 채로는 Idle로 돌아가지 않는다 — 누른 채로 있어도 모았다 풀었다 반복하지 않게
            const string button = MahjongHalo.GatherButtonParameterName;
            bool hasButton = cfg.HasGatherButton;
            AnimatorState locked = null;
            if (cfg.HasGatherLock)
            {
                // 고정이 켜져 있으면 유지 시간 대신 Locked에서 기다린다 — 가슴에 주먹(어느 손이든)이나 고정 끄기로 궤도로
                const string lockName = MahjongHalo.GatherLockParameterName;
                AddParam(controller, lockName, AnimatorControllerParameterType.Bool);
                locked = AddState(gsm, "Locked", empty);
                Go(hold, locked, (AnimatorConditionMode.If, 0f, lockName));
                var timeout = hold.AddTransition(release);
                timeout.hasExitTime = true;
                timeout.exitTime = 1f;
                timeout.duration = 0f;
                timeout.AddCondition(AnimatorConditionMode.IfNot, 0f, lockName);
                Go(locked, release, (AnimatorConditionMode.IfNot, 0f, lockName));
                // 헤일로로 바뀌면(메뉴) 고정도 푼다 — 헤일로 크기로 아치에 남지 않게
                if (halo != null) Go(locked, release, (AnimatorConditionMode.IfNot, 0f, MahjongHalo.WaistParameterName));
            }
            if (cfg.HasGatherLock && useGesture)
            {
                // 푼 주먹이 그대로 다음 모으기로 이어지지 않게 — 두 손이 다 가슴에서 떨어진 뒤에 Idle
                var unlock = AddState(gsm, "Unlock", empty);
                Drive(unlock, gather, 0f);
                Go(locked, unlock, (AnimatorConditionMode.If, 0f, "IsLocal"),
                    (AnimatorConditionMode.Equals, 1f, "GestureLeft"), (AnimatorConditionMode.If, 0f, MahjongHalo.ChestLeftParameterName));
                Go(locked, unlock, (AnimatorConditionMode.If, 0f, "IsLocal"),
                    (AnimatorConditionMode.Equals, 1f, "GestureRight"), (AnimatorConditionMode.If, 0f, MahjongHalo.ChestRightParameterName));
                var toIdle = new List<(AnimatorConditionMode, float, string)>
                {
                    (AnimatorConditionMode.IfNot, 0f, gather),
                    (AnimatorConditionMode.IfNot, 0f, MahjongHalo.ChestLeftParameterName), (AnimatorConditionMode.IfNot, 0f, MahjongHalo.ChestRightParameterName),
                };
                if (hasButton) toIdle.Add((AnimatorConditionMode.IfNot, 0f, button));
                Go(unlock, idle, toIdle.ToArray());
            }
            if (!cfg.HasGatherLock) After(hold, release);
            if (hasButton) Go(release, idle, (AnimatorConditionMode.IfNot, 0f, gather), (AnimatorConditionMode.IfNot, 0f, button));
            else Go(release, idle, (AnimatorConditionMode.IfNot, 0f, gather));
            if (hasButton)
            {
                // Idle에서 누르면 Fire와 같이 모으기를 켜고, 버튼을 놓은 뒤 Hold(유지 시간은 놓은 때부터) → 그 뒤는 손짓과 같다(Release·Locked).
                // 모여 있을 때(Hold·Locked) 누르면 풀기 — 고정도 메뉴만으로 풀린다. 헤일로가 있으면 손짓처럼 허리 모드에서만, 허리 링을 잡고 있지 않을 때만
                AddParam(controller, button, AnimatorControllerParameterType.Bool);
                var press = AddState(gsm, "Button Gather", empty);
                var off = AddState(gsm, "Button Release", empty);
                Drive(press, gather, 1f);
                Drive(off, gather, 0f);
                var start = new List<(AnimatorConditionMode, float, string)>
                {
                    (AnimatorConditionMode.If, 0f, "IsLocal"), (AnimatorConditionMode.IfNot, 0f, gather), (AnimatorConditionMode.If, 0f, button),
                };
                if (halo != null)
                {
                    start.Add((AnimatorConditionMode.If, 0f, MahjongHalo.WaistParameterName));
                    start.Add((AnimatorConditionMode.IfNot, 0f, halo.waistPrefix + GrabbedSuffix));
                }
                Go(idle, press, start.ToArray());
                Go(press, hold, (AnimatorConditionMode.If, 0f, gather), (AnimatorConditionMode.IfNot, 0f, button));
                Go(hold, off, (AnimatorConditionMode.If, 0f, button));
                if (locked != null) Go(locked, off, (AnimatorConditionMode.If, 0f, button));
                Go(off, idle, (AnimatorConditionMode.IfNot, 0f, gather), (AnimatorConditionMode.IfNot, 0f, button));
            }
            // 화료(D55)의 버튼·Win Fire/Hold/Release는 D58에서 뺐다 — 화료는 모으기의 끝(레이어 Mahjong Halo Win이 모으기 Bool만 본다)

            if (useGesture)
            foreach (var (side, gesture, chest) in new[]
                     {
                         ("L", "GestureLeft", MahjongHalo.ChestLeftParameterName),
                         ("R", "GestureRight", MahjongHalo.ChestRightParameterName),
                     })
            {
                var arm = AddState(gsm, "Arm " + side, empty);
                var away = AddState(gsm, "Away " + side, g.armTimeout);
                var start = new List<(AnimatorConditionMode, float, string)>
                {
                    (AnimatorConditionMode.If, 0f, "IsLocal"), (AnimatorConditionMode.IfNot, 0f, gather),
                    (AnimatorConditionMode.Equals, 1f, gesture), (AnimatorConditionMode.If, 0f, chest),
                };
                if (halo != null)
                {
                    // 모으기는 허리 모드에서만, 핸들을 잡고 있는 동안은 손짓을 안 본다 — 허리 링을 들어 올리는 길에 주먹이 가슴을 지난다(15절)
                    string waistGrab = halo.waistPrefix + GrabbedSuffix;
                    start.Add((AnimatorConditionMode.If, 0f, MahjongHalo.WaistParameterName));
                    start.Add((AnimatorConditionMode.IfNot, 0f, waistGrab));
                    Go(arm, idle, (AnimatorConditionMode.If, 0f, waistGrab));
                    Go(away, idle, (AnimatorConditionMode.If, 0f, waistGrab));
                }
                Go(idle, arm, start.ToArray());
                Go(arm, idle, (AnimatorConditionMode.NotEqual, 1f, gesture), (AnimatorConditionMode.If, 0f, chest));
                Go(arm, away, (AnimatorConditionMode.IfNot, 0f, chest));
                Go(away, fire, (AnimatorConditionMode.NotEqual, 1f, gesture));
                Go(away, arm, (AnimatorConditionMode.If, 0f, chest));
                After(away, idle);
            }
        }

        /// <summary>화료패 튀기(D55) 길이(초) — 튀어 올라 한 바퀴 돌고 WinLandAt에 내려앉고 살짝 한 번 더 튄다</summary>
        public const float WinPopLength = 1.0f;
        /// <summary>화료패가 내려앉는 때(초, 튀기 시작부터) — 반짝 터짐·효과음</summary>
        public const float WinLandAt = 0.76f;

        /// <summary>화료패 슬롯(D55): 세트면 그 세트의 마지막 물체(모으기 아치에서 따로 서는 패), 세트가 없으면 아치 순서의 마지막</summary>
        public static int WinSlot(MahjongHalo cfg, int set)
        {
            if (set >= 0 && cfg.faceSets != null && set < cfg.faceSets.Length && cfg.faceSets[set] != null) return SetCount(cfg.faceSets[set]) - 1;
            var order = GatherOrder(cfg);
            return order.Count > 0 ? order[order.Count - 1] : 0;
        }

        /// <summary>화료 레이어가 쓰는 화료패 슬롯들(겹침 없이, 세트 순서) — 세트를 고르면 굽는 세트마다, 아니면 하나(AddWinLayer와 같은 셈)</summary>
        public static List<int> WinSlots(MahjongHalo cfg)
        {
            var sets = BakedSets(cfg);
            var slots = new List<int>();
            if (sets.Count > 1)
                foreach (int i in sets)
                {
                    int k = WinSlot(cfg, i);
                    if (!slots.Contains(k)) slots.Add(k);
                }
            else slots.Add(WinSlot(cfg, cfg.UsesFaceSets ? cfg.DefaultFaceSet : -1));
            return slots;
        }

        /// <summary>
        /// 화료패 튀기 클립(D55): 패 k만, 아치 자리(쉬는 자리)에서 패 로컬 위(+Y)·바깥(+Z, 보는 사람 쪽)으로 튀어 올라 Y축으로 한 바퀴 돌고 제자리에 내려앉는다.
        /// 한 장씩 옮기기(모으기 = Tile_k Parent Constraint GlobalWeight 0)면 PositionAtRest·RotationAtRest, 아니면 아치 소스(1)의 ParentPositionOffset·ParentRotationOffset —
        /// 둘 다 이 레이어만 쓰는 값이라(기본 0) 세트 레이어의 아치 자리와 겹치지 않는다(WD 켜짐에서도). 단위 = 패 높이 s(itemSize × h).
        /// 내려앉는 때(WinLandAt) 화료 반짝 래퍼(FX_BurstWin)를 껐다 켜고, 화료 파동(10-80, Tile_k/FX_WinRipple — 꺼 둔 채 구움)을 처음부터 끄고 그때 켠다
        /// </summary>
        public static AnimationClip BuildWinPopClip(MahjongHalo cfg, OrbitMetrics m, string rootPath, int k, MahjongHaloEffects.Rig fx)
        {
            const float L = WinPopLength, land = WinLandAt, peak = 0.38f;
            float s = cfg.itemSize * m.h, up = 1.6f * s, outward = 0.9f * s, bounce = 0.12f * s;
            var clip = new AnimationClip { name = $"MahjongHalo_WinPop_{k:00}", frameRate = 60f };
            string path = rootPath + "/" + TilePath(cfg, k);
            bool rest = GatherAtRest(cfg);
            string pos = rest ? "PositionAtRest" : "Sources.source1.ParentPositionOffset";
            string rot = rest ? "RotationAtRest" : "Sources.source1.ParentRotationOffset";
            // 포물선: 오를 때 기울기 2·높이/peak, 내려앉을 때 같은 크기로 떨어지고 작은 튐
            float v = 2f * up / peak, vb = 2f * bounce / 0.1f;
            var y = new AnimationCurve(
                new Keyframe(0f, 0f, v, v), new Keyframe(peak, up, 0f, 0f), new Keyframe(land, 0f, -v, vb),
                new Keyframe(land + 0.1f, bounce, 0f, 0f), new Keyframe(land + 0.2f, 0f, -vb, 0f), new Keyframe(L, 0f, 0f, 0f));
            float vz = 2f * outward / peak;
            var z = new AnimationCurve(new Keyframe(0f, 0f, vz, vz), new Keyframe(peak, outward, 0f, 0f), new Keyframe(land, 0f, -vz, 0f), new Keyframe(L, 0f, 0f, 0f));
            var spin = Ease(L, 0.08f, land - 0.16f, 0f, 360f);
            var zero = Const(L, 0f);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), pos + ".x"), zero);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), pos + ".y"), y);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), pos + ".z"), z);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), rot + ".x"), zero);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), rot + ".y"), spin);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), rot + ".z"), zero);
            if (fx?.burstWinPath != null) SetRetrigger(clip, fx.burstWinPath, Retrigger(L, land - RetriggerGap, land));
            int rs = fx?.RippleSource(k) ?? -1;
            if (rs >= 0)
            {
                SetRetrigger(clip, fx.ripplePath, Retrigger(L, 0f, land));
                RippleWeights(clip, fx, rs, L);
            }
            return clip;
        }

        /// <summary>화료 파동(10-80)이 Parent Constraint로 화료패를 따라가면(슬롯이 여럿) 소스 rs만 가중치 1, 나머지 0 — 길이 L 상수</summary>
        static void RippleWeights(AnimationClip clip, MahjongHaloEffects.Rig fx, int rs, float L)
        {
            if (fx.rippleConstraints == 0 || fx.rippleSlots == null) return;
            for (int j = 0; j < fx.rippleSlots.Count; j++)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(fx.ripplePath, typeof(VRCParentConstraint), $"Sources.source{j}.Weight"),
                    Const(L, j == rs ? 1f : 0f));
        }

        /// <summary>
        /// 레이어 `Mahjong Halo Win`(모두, D55·D58): Idle → (모으기 켜짐) Wait(모이기 길이) → Pop k(세트 비트로 고른 화료패 슬롯) → Shown k → (모으기 꺼짐) Idle.
        /// D58(관리자 "어레인지와 윈을 구분하지 마"): 화료 Bool·버튼 없이 모으기 Bool만 본다 — 손짓·정렬 버튼 어느 쪽으로 모아도, 남 화면도 같다.
        /// 모으기가 꺼지면 어디서든 Idle. 세트마다 물체 수가 달라 화료패 슬롯이 다르다(14장 = 13, 18장 = 17) — 같은 슬롯끼리 Pop·Shown 상태 하나.
        /// Shown k는 그 슬롯의 화료 파동(10-80)을 켠 채로 둔다(Write Defaults 켬이면 빈 상태에서 기본값 '끔'으로 돌아가 파동이 중간에 사라져서)
        /// </summary>
        static void AddWinLayer(AnimatorController controller, MahjongHalo cfg, OrbitMetrics m, string rootPath, GatherClips g, MahjongHaloEffects.Rig fx)
        {
            const string gather = MahjongHalo.GatherParameterName;
            var sm = new AnimatorStateMachine { name = "Mahjong Halo Win" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Win", stateMachine = sm, defaultWeight = 1f });
            var empty = new AnimationClip { name = "MahjongHalo_Empty", frameRate = 60f };
            var waitClip = new AnimationClip { name = "MahjongHalo_WinWait", frameRate = 60f };
            SetActive(waitClip, rootPath + "/" + GatherName, Mathf.Max(1f / 60f, g.length), true);
            var idle = AddState(sm, "Idle", empty);
            var wait = AddState(sm, "Wait", waitClip);
            sm.defaultState = idle;
            Go(idle, wait, (AnimatorConditionMode.If, 0f, gather));
            Go(wait, idle, (AnimatorConditionMode.IfNot, 0f, gather));

            var sets = BakedSets(cfg);
            bool select = sets.Count > 1;
            int bits = SetBits(cfg);
            var pops = new Dictionary<int, AnimatorState>();
            AnimatorState Pop(int k)
            {
                if (pops.TryGetValue(k, out var st)) return st;
                st = AddState(sm, $"Pop {k:00}", BuildWinPopClip(cfg, m, rootPath, k, fx));
                var shownClip = empty;
                int rs = fx?.RippleSource(k) ?? -1;
                if (rs >= 0)
                {
                    shownClip = new AnimationClip { name = $"MahjongHalo_WinShown_{k:00}", frameRate = 60f };
                    SetRetrigger(shownClip, fx.ripplePath, Const(1f / 60f, 1f));
                    RippleWeights(shownClip, fx, rs, 1f / 60f);
                }
                var shown = AddState(sm, $"Shown {k:00}", shownClip);
                After(st, shown);
                Go(st, idle, (AnimatorConditionMode.IfNot, 0f, gather));
                Go(shown, idle, (AnimatorConditionMode.IfNot, 0f, gather));
                return pops[k] = st;
            }
            void Land(AnimatorState to, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions)
            {
                var t = wait.AddTransition(to);
                t.hasExitTime = true;
                t.exitTime = 1f;
                t.duration = 0f;
                foreach (var c in conditions) t.AddCondition(c.mode, c.threshold, c.parameter);
            }
            if (select)
                foreach (int i in sets) Land(Pop(WinSlot(cfg, i)), SetIs(i, bits));
            else Land(Pop(WinSlots(cfg)[0]));
        }

        /// <summary>
        /// 헤일로 ↔ 허리(D30, 15절).
        /// 레이어 `Mahjong Halo Mode`(모두): Halo ↔ To Waist → Waist ↔ To Halo → Halo. 파라미터 MahjongHalo_Waist만 본다.
        /// 클립이 쓰는 것: Orbit_Root 스케일(패 크기)·Position Constraint 가중치(소스 0 = Hips, 1 = 헤일로 HaloPin)·Rotation Constraint 가중치(소스 0 = 머리 회전 10-34, 1 = Hips Y축 회전 D52),
        /// Precess 높이·스케일(반지름 보정), Tilt 회전(헤일로 0 — 사선 기울기는 HaloFrame), 두 핸들의 켜짐,
        /// 1인칭 숨기기(Orbit_Root의 VRCHeadChop — 켜짐과 Tiles의 scaleFactor를 같이: 헤일로면 숨김, 허리면 보임. 전환 중엔 링이 머리 위에 있는 동안만 숨김).
        /// 허리 꼬리(D42)가 헤일로 꼬리와 같이 있으면 To Waist·Waist를 이펙트 단계 '화려하게'로 나눈 두 상태(To Waist (Lavish)·Waist (Lavish))가 더 붙는다.
        /// 헤일로 → 허리는 머리 위에서 먼저 커지고 내려앉는다(작은 링이 얼굴을 뚫지 않게), 거꾸로는 올라가고 나서 줄어든다.
        /// 레이어 `Mahjong Halo Grab`(착용자만 진행): 헤일로 핸들을 잡고 판정 각을 넘긴 채(Armed) 놓으면 / 허리 핸들(둘레 8곳)을 잡은 손이
        /// 머리 위 Contact에 든 채(Armed) 놓으면 MahjongHalo_Waist를 바꾼다(Parameter Driver 로컬 전용).
        /// 놓는 순간의 각 대신 잡고 있는 동안의 상태로 본다 — 놓자마자 뼈가 되돌아가도 판정이 흔들리지 않게
        /// </summary>
        static void AddHaloLayers(AnimatorController controller, MahjongHalo cfg, string rootPath, HaloRig halo, MahjongHaloEffects.Rig fx = null)
        {
            const string waist = MahjongHalo.WaistParameterName, on = MahjongHalo.ParameterName;
            string haloGrab = halo.haloPrefix + GrabbedSuffix, haloAngle = halo.haloPrefix + AngleSuffix;
            string waistGrab = halo.waistPrefix + GrabbedSuffix, waistAngle = halo.waistPrefix + AngleSuffix;
            AddParam(controller, waist, AnimatorControllerParameterType.Bool);
            // 처음 위치(D49) '허리': 컨트롤러의 기본값도 1(Expression 파라미터 기본과 같게) — 첫 프레임부터 Waist 상태
            bool startWaist = cfg.haloStart == MahjongHaloStart.Waist;
            if (startWaist)
            {
                var startParams = controller.parameters;
                foreach (var sp in startParams) if (sp.name == waist) sp.defaultBool = true;
                controller.parameters = startParams;
            }
            AddParam(controller, "IsLocal", AnimatorControllerParameterType.Bool);
            AddParam(controller, haloGrab, AnimatorControllerParameterType.Bool);
            AddParam(controller, waistGrab, AnimatorControllerParameterType.Bool);
            AddParam(controller, haloAngle, AnimatorControllerParameterType.Float);
            AddParam(controller, waistAngle, AnimatorControllerParameterType.Float);

            float T = cfg.haloMove, one = 1f / 60f, s = halo.scale, ps = halo.precessScale, y = halo.waistPrecessY;
            var wt = halo.waistTilt;
            string precess = rootPath + "/Precess", tilt = precess + "/Tilt";
            // size: 0 = 헤일로 크기, 1 = 허리 크기 / place: 0 = 머리 위(머리 회전·사선 기울기), 1 = 허리(Hips, 링 기울기)
            // lavish: 허리 꼬리(D42)의 '화려하게' 쪽 상태(To Waist·Waist를 단계로 나눈 것) — 두 띠가 다 있을 때만 쓴다
            void Pose(AnimationClip clip, float L, AnimationCurve size, AnimationCurve place, bool haloHandle, bool waistHandle, AnimationCurve view, bool lavish = false)
            {
                AnimationCurve Lerp(AnimationCurve c, float a, float b)
                    => new AnimationCurve(System.Array.ConvertAll(c.keys,
                        k => new Keyframe(k.time, a + (b - a) * k.value, (b - a) * k.inTangent, (b - a) * k.outTangent)));
                // view 1 = 1인칭에도 보임, 0 = 숨김. 런타임에 어느 쪽이 먹는지 몰라 컴포넌트 켜짐과 scaleFactor를 둘 다 움직인다(10-32)
                var hide = new AnimationCurve(System.Array.ConvertAll(view.keys, k => new Keyframe(k.time, 1f - k.value, 0f, 0f)));
                StepTangents(hide); StepTangents(view);
                if (halo.headChop)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCHeadChop), "m_Enabled"), hide);
                // 꼬리(D39, 10-44 — 옛 광륜 10-35·패 후광 D35 자리, 후광은 D40에서 뺌)는 링이 머리 위에 있는 동안만 = hide와 같은 계단
                // 허리 꼬리(D42): 헤일로 띠만 = hide, 허리 띠만 = view(+ 단계 레이어가 '화려하게'에서만 렌더러를 켠다),
                // 둘 다 = '화려하게' 쪽 상태만 늘 켬 + BlendShape(0 헤일로 띠 · 100 허리 띠, view와 같은 계단), 나머지 상태는 D41 그대로(hide) + BlendShape 0
                if (fx?.tailMeshPath != null)
                {
                    if (fx.tailShape != null)
                    {
                        SetRetrigger(clip, fx.tailMeshPath, lavish ? Const(L, 1f) : hide);
                        var w = new AnimationCurve(System.Array.ConvertAll(view.keys, k => new Keyframe(k.time, lavish ? 100f * k.value : 0f, 0f, 0f)));
                        StepTangents(w);
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(fx.tailMeshPath, typeof(SkinnedMeshRenderer), "blendShape." + fx.tailShape), w);
                    }
                    else SetRetrigger(clip, fx.tailMeshPath, fx.haloTails ? hide : view);
                }
                if (halo.headChop)
                {
                    // 링째(D30): 0번 = Tiles. 한 장씩(D47·D48): 항목마다(Size_k·Tiles의 다른 자식) 같은 값 — 전환 클립은 CascadeClip이 덮어쓴다
                    int chops = halo.ghostPath != null ? halo.chopBones : 1;
                    for (int i = 0; i < chops; i++)
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCHeadChop), $"targetBones.Array.data[{i}].scaleFactor"), view);
                }
                var scale = Lerp(size, s, 1f);
                SetVector(clip, rootPath, "m_LocalScale", scale, scale, scale);
                var pscale = Lerp(size, ps, 1f);
                SetVector(clip, precess, "m_LocalScale", pscale, pscale, pscale);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCPositionConstraint), "Sources.source0.Weight"), place);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCPositionConstraint), "Sources.source1.Weight"), Lerp(place, 1f, 0f));
                // 회전(10-34·D52): 소스 0 = HaloFrame(머리 회전) 헤일로 1 → 허리 0, 소스 1 = WaistYaw(Hips의 Y축 회전) 0 → 1. GlobalWeight는 늘 1
                // (D51까지는 GlobalWeight 1 → 0 — 허리에선 쉬는 회전 = 아바타 루트라 VR에서 몸만 돌리면 링·모으기 아치가 몸 정면에서 어긋났다)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCRotationConstraint), "Sources.source0.Weight"), Lerp(place, 1f, 0f));
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCRotationConstraint), "Sources.source1.Weight"), place);
                SetVector(clip, precess, "m_LocalPosition", Const(L, 0f), Lerp(place, 0f, y), Const(L, 0f));
                SetEuler(clip, tilt, Lerp(place, 0f, wt.x), Lerp(place, 0f, wt.y), Lerp(place, 0f, wt.z));
                SetActive(clip, halo.haloHandlePath, L, haloHandle);
                SetActive(clip, halo.waistHandlePath, L, waistHandle);
            }
            var haloClip = new AnimationClip { name = "MahjongHalo_Halo", frameRate = 60f };
            Pose(haloClip, one, Const(one, 0f), Const(one, 0f), true, false, Const(one, 0f));
            var waistClip = new AnimationClip { name = "MahjongHalo_Waist", frameRate = 60f };
            Pose(waistClip, one, Const(one, 1f), Const(one, 1f), false, true, Const(one, 1f));
            // 커지기 0 ~ 0.42T, 내려앉기 0.33T ~ T(조금 겹쳐 이어지게)
            var down = new AnimationClip { name = "MahjongHalo_ToWaist", frameRate = 60f };
            float grow = 0.42f * T, drop0 = 0.33f * T, drop = T - drop0;
            Pose(down, T, Ease(T, 0f, grow, 0f, 1f), Ease(T, drop0, drop, 0f, 1f), false, false,
                Step(T, drop0, 0f, 1f));   // 내려앉기 시작하면 보임
            // 올라가기 0 ~ 0.67T, 줄어들기 0.58T ~ T
            var up = new AnimationClip { name = "MahjongHalo_ToHalo", frameRate = 60f };
            float rise = 0.67f * T, shrink0 = 0.58f * T, shrink = T - shrink0;
            Pose(up, T, Ease(T, shrink0, shrink, 1f, 0f), Ease(T, 0f, rise, 1f, 0f), false, false,
                Step(T, rise, 1f, 0f));    // 머리 위에 다 올라가면 숨김
            // 허리 꼬리(D42): 두 띠가 다 있으면 To Waist·Waist를 이펙트 단계로 나눈다 — '화려하게'(Lavish) 쪽만 허리 띠를 보인다. 조건은 이미 동기화되는
            // 단계 bit(동기화 bit 추가 없음, 상태 +2). 헤일로 쪽(Halo·To Halo)은 단계와 상관없이 하나 — To Halo는 D41 그대로라 화려하게여도 허리 띠는 놓는 순간 사라진다.
            // 전환 중(To Waist)에 단계가 바뀌면 전환이 끝나고 Waist ↔ Waist (Lavish)로 맞춘다(클립을 처음부터 다시 틀지 않게)
            bool split = fx?.tailShape != null;
            AnimationClip downLavish = null, waistLavishClip = null;
            if (split)
            {
                downLavish = new AnimationClip { name = "MahjongHalo_ToWaist_Lavish", frameRate = 60f };
                Pose(downLavish, T, Ease(T, 0f, grow, 0f, 1f), Ease(T, drop0, drop, 0f, 1f), false, false, Step(T, drop0, 0f, 1f), true);
                waistLavishClip = new AnimationClip { name = "MahjongHalo_Waist_Lavish", frameRate = 60f };
                Pose(waistLavishClip, one, Const(one, 1f), Const(one, 1f), false, true, Const(one, 1f), true);
            }
            // 한 장씩 옮기기(D47): 전환 클립만 바꾼다 — 헤일로·허리에 머무는 동안은 위(D30) 그대로에 Tile 소스 가중치(D50, 전엔 Mix)·Size·패마다 HeadChop 곡선만 더한다
            if (halo.ghostPath != null)
            {
                down = new AnimationClip { name = "MahjongHalo_ToWaist", frameRate = 60f };
                CascadeClip(down, true, false);
                up = new AnimationClip { name = "MahjongHalo_ToHalo", frameRate = 60f };
                CascadeClip(up, false, false);
                if (split)
                {
                    downLavish = new AnimationClip { name = "MahjongHalo_ToWaist_Lavish", frameRate = 60f };
                    CascadeClip(downLavish, true, true);
                }
                CascadeRest(haloClip);
                CascadeRest(waistClip);
                if (split) CascadeRest(waistLavishClip);
            }

            // 전환 중 Orbit_Root는 줄곧 허리에 있다(헤일로 → 허리는 첫 프레임에 옮겨 가고, 허리 → 헤일로는 끝나고 Halo 상태가 헤일로 자리로).
            // 패(Tile_k의 두 소스 — D50, 전엔 Mix_k)는 유령 링 Slot_k(헤일로 자리, 처음 = 헤일로일 때 Orbit_Root Slot_k와 같은 자리)와 허리 Slot_k 사이를 패마다 시차를 두고 옮기고,
            // Size_k가 헤일로 패 크기 s ↔ 1(Orbit_Root 스케일 1 기준 — 헤일로일 땐 Orbit_Root s × Size 1이라 같은 크기).
            // 허리 링은 패가 어깨를 뚫지 않게 전환 동안 넓어졌다 돌아온다. 꼬리는 전환 중 숨김(유령 링 위 패의 꼬리 본이 허리 링 중심을 보게 되어서).
            // 1인칭(D48): HeadChop 컴포넌트는 켜 두고, 패마다 Size_k(k번)를 머리 근처에 있는 동안만 숨기고, Tiles의 다른 자식(Items·이펙트, n번~)은 보이게.
            // 부모 0 + 자식 1 겹침에 기대지 않는다 — 항목이 다 Tiles의 형제라 서로 덮지 않는다
            void CascadeClip(AnimationClip clip, bool toWaist, bool lavish)
            {
                Pose(clip, T, Const(T, 1f), Const(T, 1f), false, false, Const(T, 1f), lavish);
                if (fx?.tailMeshPath != null) SetRetrigger(clip, fx.tailMeshPath, Const(T, 0f));
                float wide = 1f + CascadeWiden;
                var ring = toWaist ? Ease(T, (1f - CascadeSettle) * T, CascadeSettle * T, wide, 1f) : Ease(T, 0f, CascadeSettle * T, 1f, wide);
                SetVector(clip, precess, "m_LocalScale", ring, ring, ring);
                if (halo.headChop)
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCHeadChop), "m_Enabled"), Const(T, 1f));
                int n = Mathf.Max(1, halo.cascadeCount);
                float fly = CascadeFly * T, gap = n > 1 ? (T - fly) / (n - 1) : 0f;
                for (int k = 0; k < halo.tilePaths.Length; k++)
                {
                    float start = Mathf.Min(k, n - 1) * gap;
                    // w = 허리 Slot_k 쪽 무게(1 = 허리)
                    var w = toWaist ? Ease(T, start, fly, 0f, 1f) : Ease(T, start, fly, 1f, 0f);
                    var g = toWaist ? Ease(T, start, fly, 1f, 0f) : Ease(T, start, fly, 0f, 1f);
                    SetWeights(clip, halo.tilePaths[k], w, g);
                    var size = toWaist ? Ease(T, start, fly, s, 1f) : Ease(T, start, fly, 1f, s);
                    SetVector(clip, halo.sizePaths[k], "m_LocalScale", size, size, size);
                    if (halo.headChop)
                    {
                        var view = toWaist ? Step(T, start + CascadeShow * fly, 0f, 1f) : Step(T, start + (1f - CascadeShow) * fly, 1f, 0f);
                        StepTangents(view);
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCHeadChop), $"targetBones.Array.data[{k}].scaleFactor"), view);
                    }
                }
                // Tiles의 다른 자식(Items·이펙트)은 전환 내내 보이게(D47 때 Tiles 1과 같은 결과)
                if (halo.headChop)
                    for (int i = halo.tilePaths.Length; i < halo.chopBones; i++)
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rootPath, typeof(VRCHeadChop), $"targetBones.Array.data[{i}].scaleFactor"), Const(T, 1f));
            }
            // 머무는 상태: 패는 Orbit_Root Slot_k(Tile 소스 0)·Size 1. 1인칭 숨김은 Pose가 항목마다 같은 값(헤일로 0 · 허리 1)으로 써 두었다(D48)
            void CascadeRest(AnimationClip clip)
            {
                for (int k = 0; k < halo.tilePaths.Length; k++)
                {
                    SetWeights(clip, halo.tilePaths[k], Const(one, 1f), Const(one, 0f));
                    var size = Const(one, 1f);
                    SetVector(clip, halo.sizePaths[k], "m_LocalScale", size, size, size);
                }
            }

            // 반짝이 터짐(10-35): 손을 놓아 전환이 시작될 때
            if (fx?.burstModePath != null)
                foreach (var c in new[] { down, up, downLavish }) if (c != null) SetRetrigger(c, fx.burstModePath, Retrigger(T, 0f, RetriggerGap));

            var msm = new AnimatorStateMachine { name = "Mahjong Halo Mode" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Mode", stateMachine = msm, defaultWeight = 1f });
            var haloState = AddState(msm, "Halo", haloClip);
            var toWaist = AddState(msm, "To Waist", down);
            var waistState = AddState(msm, "Waist", waistClip);
            var toHalo = AddState(msm, "To Halo", up);
            // 처음 위치(D49): '허리'면 Waist에서 시작(전환 없이 허리 자세). '마지막 위치'는 Halo에서 시작 — 저장된 값이 허리면 입는 순간 To Waist를 한 번 탄다
            // (남 화면·늦게 들어온 사람이 동기화 값을 받을 때와 같은 길)
            msm.defaultState = startWaist ? waistState : haloState;
            if (!split)
            {
                Go(haloState, toWaist, (AnimatorConditionMode.If, 0f, waist));
                Go(toWaist, toHalo, (AnimatorConditionMode.IfNot, 0f, waist));
                After(toWaist, waistState);
                Go(waistState, toHalo, (AnimatorConditionMode.IfNot, 0f, waist));
                Go(toHalo, toWaist, (AnimatorConditionMode.If, 0f, waist));
                After(toHalo, haloState);
            }
            else
            {
                var toWaistLavish = AddState(msm, "To Waist (Lavish)", downLavish);
                var waistLavish = AddState(msm, "Waist (Lavish)", waistLavishClip);
                // '화려하게' = 단계 bit가 FxLevelLavish와 같음(bit마다 하나), 아니면 = 어느 bit 하나라도 다름(bit마다 전환 하나)
                var lavishIs = BitsAre(MahjongHalo.FxLevelLavish, MahjongHalo.FxLevelBits, MahjongHalo.FxLevelBitName);
                var waistOn = (AnimatorConditionMode.If, 0f, waist);
                void ToLavish(AnimatorState from, AnimatorState to) => Go(from, to, lavishIs.Prepend(waistOn).ToArray());
                void ToNormal(AnimatorState from, AnimatorState to)
                {
                    foreach (var c in lavishIs)
                        Go(from, to, waistOn, (c.mode == AnimatorConditionMode.If ? AnimatorConditionMode.IfNot : AnimatorConditionMode.If, 0f, c.parameter));
                }
                ToNormal(haloState, toWaist);
                ToLavish(haloState, toWaistLavish);
                foreach (var st in new[] { toWaist, toWaistLavish, waistState, waistLavish }) Go(st, toHalo, (AnimatorConditionMode.IfNot, 0f, waist));
                After(toWaist, waistState);
                After(toWaistLavish, waistLavish);
                ToLavish(waistState, waistLavish);
                ToNormal(waistLavish, waistState);
                ToNormal(toHalo, toWaist);
                ToLavish(toHalo, toWaistLavish);
                After(toHalo, haloState);
            }

            // 착용자 쪽 그랩 판정. 판정 각은 도 → _Angle(0 = 쉬는 방향, 1 = 180°). 되돌아올 땐 3° 여유(경계에서 깜빡이지 않게)
            // 잡기 신호(D49): Armed(놓으면 넘어가는 자리)에서 Precess/Tilt의 위치를 위로 GrabCueLift × h(월드, 헤일로면 두 스케일로 나눔)만큼 띄워 천천히 출렁인다 —
            // 패는 Tilt 밑 Slot_k를 따라가므로 링째 살짝 떠오른다. Tilt 위치는 다른 레이어가 쓰지 않는다(모드 레이어는 Tilt 회전·Precess 위치·스케일,
            // 움직임은 Pivot·Slot). Write Defaults 끔이라 Grab 레이어의 다른 상태는 위치 0을 써서 되돌린다. Grab 레이어는 IsLocal에서만 움직여 착용자만 보인다
            // 헤일로 위치 핀(D50): 링(Orbit_Root·유령 링)의 헤일로 쪽 위치는 HaloFrame 밑 HaloPin — 위치 Constraint(소스 Grip)의 GlobalWeight를 이 레이어가 쓴다.
            // 평소(Idle·허리 쪽 상태) 0 = HaloFrame 자리(머리에 고정 — 전엔 Grip이라 PhysBone 관성으로 늦게 따라왔다), 헤일로를 잡은 동안(Halo Held·Armed·Release) 1 = Grip(손에 끌려옴).
            // 원격은 Held로 못 가니(IsLocal) Halo Follow(IsLocal 아님 + 헤일로 _IsGrabbed — 원격 화면에서도 켜진다고 보고 넣음, 인게임 확인 필요) 1. Idle로 돌아갈 땐 PinEase 동안 이징
            // 잡았다는 표시(D52): 허리 링을 잡은 순간(Waist Held) 링이 GrabHeldLift × h 떠오른 채 있고, 놓으면 넘어가는 자리(Waist Armed)에선 위의 신호(더 높이 + 출렁)로.
            // 잡기 신호를 끄면 둘 다 없다. 착용자만(IsLocal). Idle ↔ Waist Held는 GrabLiftEase로 섞는다(신호가 있을 때만 — 없으면 D51처럼 바로)
            bool cue = cfg.haloGrabCue && halo.h > 0f;
            string pin = halo.haloPinPath;
            AnimationClip GrabClip(string clipName, float? lift, float pinWeight, bool bob = true)
            {
                var c = new AnimationClip { name = clipName, frameRate = 60f };
                float L = one;
                if (cue && lift is float still && !bob)
                    SetVector(c, tilt, "m_LocalPosition", Const(one, 0f), Const(one, still), Const(one, 0f));
                else if (cue && lift is float up)
                {
                    L = GrabCuePeriod;
                    var yc = new AnimationCurve(new Keyframe(0f, up), new Keyframe(0.5f * L, GrabCueDip * up), new Keyframe(L, up));
                    for (int i = 0; i < yc.length; i++) { AnimationUtility.SetKeyLeftTangentMode(yc, i, AnimationUtility.TangentMode.ClampedAuto); AnimationUtility.SetKeyRightTangentMode(yc, i, AnimationUtility.TangentMode.ClampedAuto); }
                    SetVector(c, tilt, "m_LocalPosition", Const(L, 0f), yc, Const(L, 0f));
                    var st = AnimationUtility.GetAnimationClipSettings(c);
                    st.loopTime = true;
                    AnimationUtility.SetAnimationClipSettings(c, st);
                }
                else if (cue) SetVector(c, tilt, "m_LocalPosition", Const(one, 0f), Const(one, 0f), Const(one, 0f));
                if (pin != null)
                    AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve(pin, typeof(VRCPositionConstraint), "GlobalWeight"), Const(L, pinWeight));
                return c;
            }
            AnimationClip rest = GrabClip("MahjongHalo_GrabRest", null, 0f), heldClip = GrabClip("MahjongHalo_HaloHeld", null, 1f);
            AnimationClip haloCue = cue ? GrabClip("MahjongHalo_HaloArmed", GrabCueLift * halo.h / Mathf.Max(1e-4f, s * ps), 1f) : heldClip;
            AnimationClip waistCue = cue ? GrabClip("MahjongHalo_WaistArmed", GrabCueLift * halo.h, 0f) : rest;
            AnimationClip waistHeld = cue ? GrabClip("MahjongHalo_WaistHeld", GrabHeldLift * halo.h, 0f, false) : rest;
            void Soften(AnimatorStateTransition t) { if (pin != null) t.duration = PinEase; }
            var gsm = new AnimatorStateMachine { name = "Mahjong Halo Grab" };
            controller.AddLayer(new AnimatorControllerLayer { name = "Mahjong Halo Grab", stateMachine = gsm, defaultWeight = 1f });
            var idle = AddState(gsm, "Idle", rest);
            gsm.defaultState = idle;
            string overL = halo.overHeadLeft, overR = halo.overHeadRight; // 링마다 이름(D48)
            if (halo.overHead)
            {
                AddParam(controller, overL, AnimatorControllerParameterType.Bool);
                AddParam(controller, overR, AnimatorControllerParameterType.Bool);
            }
            foreach (var (name, grab, angle, deg, toWaistMode) in new[]
                     {
                         ("Halo", haloGrab, haloAngle, cfg.haloPullAngle, true),
                         ("Waist", waistGrab, waistAngle, 0f, false),
                     })
            {
                if (!toWaistMode && !halo.overHead) continue; // 머리 위 Contact가 없으면 허리 → 헤일로는 메뉴로만
                float th = deg / 180f, back = (deg - 3f) / 180f;
                var held = AddState(gsm, name + " Held", toWaistMode ? heldClip : waistHeld);
                var armed = AddState(gsm, name + " Armed", toWaistMode ? haloCue : waistCue);
                var fire = AddState(gsm, name + " Release", toWaistMode ? heldClip : rest);
                var start = new List<(AnimatorConditionMode, float, string)>
                {
                    (AnimatorConditionMode.If, 0f, "IsLocal"), (AnimatorConditionMode.If, 0f, on), (AnimatorConditionMode.If, 0f, grab),
                    (toWaistMode ? AnimatorConditionMode.IfNot : AnimatorConditionMode.If, 0f, waist),
                };
                // 모으기 중엔 허리 → 헤일로를 안 받는다(아치가 궤도로 돌아온 뒤)
                if (!toWaistMode && cfg.HasGather) start.Add((AnimatorConditionMode.IfNot, 0f, MahjongHalo.GatherParameterName));
                var grabbed = Go(idle, held, start.ToArray());
                // 허리 링을 잡은 순간 살짝 떠오르기(D52) — 튀지 않게 섞는다. 헤일로 쪽은 그대로(잡는 순간 Grip = HaloFrame 자리, D50)
                if (!toWaistMode && cue) grabbed.duration = GrabLiftEase;
                if (toWaistMode)
                {
                    Go(held, armed, (AnimatorConditionMode.Greater, th, angle));
                    Go(armed, held, (AnimatorConditionMode.Less, back, angle));
                }
                else
                {
                    // 허리 Grip은 둘레 8곳(가지 여럿)이라 _Angle 대신 손 위치: 잡은 채 손이 머리 위 구에 들어가면 Armed(10-34)
                    Go(held, armed, (AnimatorConditionMode.If, 0f, overL));
                    Go(held, armed, (AnimatorConditionMode.If, 0f, overR));
                    Go(armed, held, (AnimatorConditionMode.IfNot, 0f, overL), (AnimatorConditionMode.IfNot, 0f, overR));
                }
                var letGo = Go(held, idle, (AnimatorConditionMode.IfNot, 0f, grab));
                Go(armed, fire, (AnimatorConditionMode.IfNot, 0f, grab));
                Drive(fire, waist, toWaistMode ? 1f : 0f);
                // Driver가 바꾼 뒤(또는 메뉴가 먼저 바꿨으면 그대로) Idle로
                var done = Go(fire, idle, (toWaistMode ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, waist));
                if (toWaistMode) { Soften(letGo); Soften(done); }
                else if (cue) letGo.duration = GrabLiftEase;
            }
            // 원격(D50): 착용자가 헤일로를 잡은 동안 핀을 Grip으로 — 판정·Driver는 없다(착용자 쪽 몫)
            if (pin != null)
            {
                var follow = AddState(gsm, "Halo Follow", heldClip);
                Go(idle, follow, (AnimatorConditionMode.IfNot, 0f, "IsLocal"), (AnimatorConditionMode.If, 0f, on), (AnimatorConditionMode.If, 0f, haloGrab),
                    (AnimatorConditionMode.IfNot, 0f, waist));
                Soften(Go(follow, idle, (AnimatorConditionMode.IfNot, 0f, haloGrab)));
                Soften(Go(follow, idle, (AnimatorConditionMode.If, 0f, waist)));
            }
            // 모드 레이어가 단계 bit를 보면(D42) 그 파라미터를 여기서 — 이펙트 메뉴 레이어가 넣는 순서(단계 Int → bit)와 같게, 그 앞에
            if (split)
            {
                AddParam(controller, MahjongHalo.FxLevelParameterName, AnimatorControllerParameterType.Int);
                for (int b = 0; b < MahjongHalo.FxLevelBits; b++) AddParam(controller, MahjongHalo.FxLevelBitName(b), AnimatorControllerParameterType.Bool);
            }
        }

        // 한 장씩 옮기기(D47) 모양 — 패 한 장이 나는 시간(× 전환 시간, 나머지가 시차), 허리 링이 넓어지는 비율·되돌아오는 구간(× 전환 시간),
        // 1인칭에서 패가 보이기 시작하는(헤일로로 갈 땐 사라지는) 비행 구간(0 = 출발, 1 = 도착)
        public const float CascadeFly = 0.35f, CascadeWiden = 0.35f, CascadeSettle = 0.45f, CascadeShow = 0.4f;
        /// <summary>잡기 신호(D49): 떠오르는 높이(× Hips 높이, 월드), 출렁임 한 번(초), 출렁임 바닥(× 높이)</summary>
        public const float GrabCueLift = 0.03f, GrabCuePeriod = 0.8f, GrabCueDip = 0.55f;
        /// <summary>잡았다는 표시(D52): 허리 링을 잡고 있는 동안 떠오른 높이(× Hips 높이, 월드 — 허리 자세라 스케일 1), 잡을 때·놓을 때 섞는 시간(초)</summary>
        public const float GrabHeldLift = 0.02f, GrabLiftEase = 0.12f;
        /// <summary>헤일로 위치 핀(D50): 잡은 손을 놓고 Grip(1) → 머리 고정 자리(0)로 돌아가는 시간(초, Grab 레이어 전환 길이)</summary>
        public const float PinEase = 0.25f;

        static void AddParam(AnimatorController c, string name, AnimatorControllerParameterType type)
        {
            foreach (var p in c.parameters) if (p.name == name) return;
            c.AddParameter(new AnimatorControllerParameter { name = name, type = type });
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion)
        {
            var s = sm.AddState(name);
            s.motion = motion;
            s.writeDefaultValues = false;
            return s;
        }

        static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            foreach (var c in conditions) t.AddCondition(c.mode, c.threshold, c.parameter);
            return t;
        }

        /// <summary>클립이 끝나면 넘어간다</summary>
        static void After(AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 1f;
            t.duration = 0f;
        }

        static void Drive(AnimatorState state, string parameter, float value)
        {
            var d = state.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
            d.localOnly = true;
            d.parameters.Add(new VRC.SDKBase.VRC_AvatarParameterDriver.Parameter
            {
                type = VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType.Set, name = parameter, value = value,
            });
        }

        static void SetActive(AnimationClip clip, string path, float L, bool active)
            => AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive"),
                Const(L, active ? 1f : 0f));

        static void SetEuler(AnimationClip clip, string path, AnimationCurve x, AnimationCurve y, AnimationCurve z)
            => SetVector(clip, path, "localEulerAnglesRaw", x, y, z);

        static void SetVector(AnimationClip clip, string path, string prop, AnimationCurve x, AnimationCurve y, AnimationCurve z)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop + ".x"), x);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop + ".y"), y);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop + ".z"), z);
        }

        static AnimationCurve Const(float L, float v)
            => new AnimationCurve(new Keyframe(0f, v, 0f, 0f), new Keyframe(L, v, 0f, 0f));

        /// <summary>start에서 dir 방향으로 cycles 바퀴. 120°마다 키, 탄젠트는 일정 기울기라 정확히 선형</summary>
        static AnimationCurve Ramp(float L, int cycles, float start, float dir)
        {
            int steps = 3 * cycles;
            float slope = dir * 360f * cycles / L;
            var keys = new Keyframe[steps + 1];
            for (int i = 0; i <= steps; i++)
                keys[i] = new Keyframe(L * i / steps, start + dir * 120f * i, slope, slope);
            return new AnimationCurve(keys);
        }

        /// <summary>
        /// FaceOutFlip 자전: 평소엔 theta(앞면 바깥), 아바타 기준 flipAngle을 지날 때마다 dir 방향으로 한 바퀴(smoothstep).
        /// 슬롯의 아바타 기준 각 = theta + dir·360·t / PassPeriod(공전·세차 합) — 정수 번 지나므로 클립 루프에 맞는다.
        /// 한 바퀴를 6조각(조각당 최대 87°)으로 키, 탄젠트는 도함수. 뒤집기 사이는 탄젠트 0 키 둘이라 그대로 멈춰 있다
        /// </summary>
        static AnimationCurve Flips(MahjongHalo cfg, Timing t, float theta, float dir)
        {
            float L = t.length, P = t.PassPeriod;
            int n = t.orbitCycles + t.precessCycles;
            float D = Mathf.Min(cfg.flipDuration, 0.9f * P);
            float center = Mathf.Repeat(dir * (cfg.flipAngle - theta), 360f) / 360f * P;
            float first = center - D / 2f;

            float Value(float time, out float slope)
            {
                float turns = 0f;
                slope = 0f;
                for (int j = -1; j <= n; j++)
                {
                    float u = (time - first - j * P) / D;
                    if (u <= 0f) continue;
                    if (u >= 1f) { turns += 1f; continue; }
                    turns += u * u * (3f - 2f * u);
                    slope += 6f * u * (1f - u) / D;
                }
                slope *= dir * 360f;
                return theta + dir * 360f * turns;
            }

            var times = new List<float> { 0f, L };
            for (int j = -1; j <= n; j++)
                for (int i = 0; i <= 6; i++)
                {
                    float time = first + j * P + D * i / 6f;
                    if (time > 0f && time < L) times.Add(time);
                }
            times.Sort();

            var keys = new List<Keyframe>();
            foreach (float time in times)
            {
                if (keys.Count > 0 && time - keys[keys.Count - 1].time < 1e-4f) continue;
                float v = Value(time, out float s);
                keys.Add(new Keyframe(time, v, s, s));
            }
            return new AnimationCurve(keys.ToArray());
        }

        /// <summary>amp·sin(2π·cycles·t/L + phase). 탄젠트를 도함수로 넣어 키 사이도 거의 정확한 sin</summary>
        static AnimationCurve Sine(float L, int cycles, float amp, float phase)
        {
            int n = SineKeysPerCycle * cycles;
            float w = 2f * Mathf.PI * cycles / L;
            var keys = new Keyframe[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float time = L * i / n;
                float a = w * time + phase;
                float d = amp * w * Mathf.Cos(a);
                keys[i] = new Keyframe(time, amp * Mathf.Sin(a), d, d);
            }
            return new AnimationCurve(keys);
        }

        /// <summary>offset + Σ amp·sin(2π·cycles·t/L + phase). 가장 빠른 항 기준 한 주기 12키, 탄젠트는 도함수</summary>
        static AnimationCurve Waves(float L, float offset, params (int cycles, float amp, float phase)[] terms)
        {
            int maxCycles = 0;
            foreach (var w in terms) if (w.amp > 0f) maxCycles = Mathf.Max(maxCycles, w.cycles);
            if (maxCycles == 0) return Const(L, offset);
            int n = SineKeysPerCycle * maxCycles;
            var keys = new Keyframe[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float time = L * i / n, v = offset, d = 0f;
                foreach (var w in terms)
                {
                    if (w.amp <= 0f) continue;
                    float omega = 2f * Mathf.PI * w.cycles / L;
                    float a = omega * time + w.phase;
                    v += w.amp * Mathf.Sin(a);
                    d += w.amp * omega * Mathf.Cos(a);
                }
                keys[i] = new Keyframe(time, v, d, d);
            }
            return new AnimationCurve(keys);
        }

        static Transform NewChild(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
