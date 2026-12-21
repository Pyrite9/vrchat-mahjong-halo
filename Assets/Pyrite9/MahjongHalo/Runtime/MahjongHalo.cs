using UnityEngine;
using UnityEngine.Serialization;

namespace Pyrite9.Mahjong
{
    /// <summary>자전 축 (D5, 4절). 모두 링의 로컬 기준(D20)</summary>
    public enum MahjongSpinAxis
    {
        /// <summary>링 로컬 위쪽 — 앞·옆·뒤가 번갈아 보인다</summary>
        Vertical,
        /// <summary>앞면 법선 — 앞면이 계속 바깥을 보며 돈다</summary>
        FaceNormal,
        /// <summary>세로축 자전 + 앞뒤로 흔들림</summary>
        Tumble,
        /// <summary>앞면이 계속 바깥을 보다가 아바타 기준 한 지점(flipAngle)을 지날 때만 세로축으로 한 바퀴</summary>
        FaceOutFlip,
    }

    /// <summary>Expression 메뉴 글자의 언어(인스펙터 글자도 따라간다)</summary>
    public enum MahjongMenuLanguage { English = 0, Japanese = 1, Korean = 2 }

    /// <summary>
    /// 뒷면 설정의 형식. Color·Image는 10-35(0.1.1 개발 중)의 옛 값 — 단색 또는 이미지(비우면 샘플)로 뒷면 평면만 칠했다.
    /// Layer(10-36~) = 뒤쪽 층 전체(뒷면 평면 + 옆·위·아래 뒤쪽 띠)를 backColor로, 뒷면 평면에만 backPattern을 겹친다.
    /// 옛 값은 MahjongHalo.MigrateBack()이 Layer로 옮긴다(빌더는 옮기기 전 값도 같은 규칙으로 읽는다)
    /// </summary>
    public enum MahjongBackStyle { Color = 0, Image = 1, Layer = 2 }

    /// <summary>
    /// 처음 위치(D49) — 아바타를 다시 입었을 때(또는 리셋) 링이 어디서 시작하나. 헤일로가 있을 때만 뜻이 있다.
    /// Halo = 헤일로(0.1.0~D48과 같음 — 허리 Bool 저장 안 함, 기본 0) · Waist = 허리(기본 1, 저장 안 함) · Last = 마지막 위치 기억(저장, 기본 0).
    /// 허리 Bool은 원래 동기화 1 bit라 남 화면·늦게 들어온 사람도 같은 자리 — 저장(saved)은 동기화 bit를 늘리지 않는다
    /// </summary>
    public enum MahjongHaloStart { Halo = 0, Waist = 1, Last = 2 }

    /// <summary>
    /// 순환 슬롯: 얼굴 칸 여러 개를 차례로 보여준다(D4 마작 14번째 패). 변형마다 Variant 본을 두고 스케일 0/1로 하나만 보인다.
    /// 얼굴 세트를 쓰면 세트의 cycle이 대신한다
    /// </summary>
    [System.Serializable]
    public class MahjongCycleSlot
    {
        [Tooltip("순환할 슬롯 번호(0부터)")]
        public int slot = 13;
        [Tooltip("차례로 보여줄 얼굴 칸 번호")]
        public int[] faces = new int[0];

        public int VariantCount => faces?.Length ?? 0;
    }

    /// <summary>
    /// 메뉴로 고르는 얼굴 세트(마작 = 역만, 12절). 마지막 물체 = 화료패 — 순환할 수 있고 아치에서 따로 떼어 둔다
    /// </summary>
    [System.Serializable]
    public class MahjongFaceSet
    {
        [Tooltip("메뉴 이름(영어). 일본어·한국어가 비면 이 이름")]
        public string name = "";
        public string nameJapanese = "";
        public string nameKorean = "";
        [Tooltip("물체마다 아틀라스 칸. 길이 = 이 세트의 물체 수")]
        public int[] faces = new int[0];
        [Tooltip("마지막 물체가 차례로 보여줄 칸(2개 이상일 때만 순환, 비면 faces의 마지막 칸)")]
        public int[] cycle = new int[0];
        [Tooltip("모으기 아치에서 앞에서부터 묶음 크기(마작이면 면자). 묶음 사이를 조금 띄운다")]
        public int[] groups = new int[0];

        public int Count => faces?.Length ?? 0;
        public bool Cycles => cycle != null && cycle.Length >= 2;

        /// <summary>메뉴 언어의 이름 — 비면 영어 이름, 그것도 비면 빈 문자열</summary>
        public string Label(MahjongMenuLanguage l) => MahjongHalo.Pick(l, name, nameJapanese, nameKorean);
    }

    /// <summary>
    /// Pyrite9 Mahjong Halo 설정 — 마작패 전용(D29). 길이 값은 전부 Hips 높이 h의 비율(D14).
    /// 패 데이터(메시·아틀라스·역만 세트·순환)는 프리셋 에셋(Mahjong Preset)에서 복사한다.
    /// 계층·클립은 빌드 시 생성하고 이 컴포넌트는 빌드에서 빠진다.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Pyrite9/Pyrite9 Mahjong Halo")]
    public class MahjongHalo : MonoBehaviour, VRC.SDKBase.IEditorOnly
    {
        public const int MaxCount = 32; // D16
        /// <summary>켜기/끄기 Bool(동기화 1 bit, 기본 켜짐 D17). MA Parameters internal이라 빌드 때 고유 이름으로 바뀐다</summary>
        public const string ParameterName = "MahjongHalo_On";
        /// <summary>모으기 Bool(동기화 1 bit, 저장 안 함, 기본 끔). 착용자 쪽 동작 감지가 켜고 일정 시간 뒤 끈다</summary>
        public const string GatherParameterName = "MahjongHalo_Gather";
        /// <summary>가슴 Contact(로컬 전용, 동기화 안 함)</summary>
        public const string ChestLeftParameterName = "MahjongHalo_ChestL";
        public const string ChestRightParameterName = "MahjongHalo_ChestR";
        /// <summary>얼굴 세트 번호 Int(메뉴용, 동기화 안 함, 저장). 착용자 쪽에서 2진수로 나눠 동기화 Bool `MahjongHalo_SetBit0…`에 쓴다(7종이면 3 bit)</summary>
        public const string FaceSetParameterName = "MahjongHalo_Set";
        /// <summary>모으기 고정 Bool(메뉴 토글, 착용자 쪽만 — 동기화 안 함, 저장 안 함). 켜져 있으면 유지 시간이 지나도 모인 채로, 가슴에 주먹을 대거나 끄면 궤도로</summary>
        public const string GatherLockParameterName = "MahjongHalo_GatherLock";
        /// <summary>정렬 버튼 Bool(D43, 메뉴 Button, 착용자 쪽만 — 동기화 안 함, 저장 안 함). 누르면 모으기(제스처와 같은 결과), 모여 있을 때 누르면 풀기. 남 화면은 모으기 Bool로</summary>
        public const string GatherButtonParameterName = "MahjongHalo_GatherButton";
        /// <summary>허리 모드 Bool(D30, 동기화 1 bit, 저장 안 함, 기본 끔 = 헤일로). 착용자 쪽 그랩 판정과 메뉴 토글이 바꾼다</summary>
        public const string WaistParameterName = "MahjongHalo_Waist";
        /// <summary>머리 위 Contact(로컬 전용, 동기화 안 함) — 허리 링을 잡은 손이 머리 위에 있는지(허리 → 헤일로, 10-34)</summary>
        public const string OverHeadLeftParameterName = "MahjongHalo_OverHeadL";
        public const string OverHeadRightParameterName = "MahjongHalo_OverHeadR";
        /// <summary>소리 Bool(D56, 동기화 1 bit, 저장, 기본 켬) — 메뉴 '소리' 토글. 끄면 효과음 AudioSource가 꺼져 모두에게 안 들린다</summary>
        public const string SoundParameterName = "MahjongHalo_Sound";
        /// <summary>
        /// 이펙트 단계 Int(메뉴용, 동기화 안 함, 저장 — fx-menu-design). 0 보통 · 1 화려하게 · 2 금가루 끔 · 3 끔. 착용자 쪽에서 2진수로 나눠
        /// 동기화 Bool `MahjongHalo_FxLevelBit0·1`에 쓴다(2 bit). 비트 00 = 보통 = 빌드 값
        /// </summary>
        public const string FxLevelParameterName = "MahjongHalo_FxLevel";
        public const int FxLevelBits = 2;
        public const int FxLevelNormal = 0, FxLevelLavish = 1, FxLevelNoDust = 2, FxLevelOff = 3;
        public static string FxLevelBitName(int b) => FxLevelParameterName + "Bit" + b;
        // 이펙트 색 메뉴(D33의 색 8가지, 동기화 3 bit)는 D44(10-57, 2026-12-16)에서 뺐다(관리자 "컬러 옵션은 인스펙터로, 단색만") —
        // 색은 인스펙터의 fxColor 하나. 옛 씬·프리팹에 남은 fxMenuColor 값은 Unity가 읽을 때 조용히 버린다

        /// <summary>이펙트 색 기본(따뜻한 금)</summary>
        public static readonly Color DefaultFxColor = new Color32(0xFF, 0xD8, 0x73, 0xFF);

        /// <summary>인스펙터 색 견본 7(D44) — 0 기본(금) · 1~6 은·벚꽃·하늘·보라·비취·주홍. 누르면 fxColor에 넣는다. Additive라 밝은 쪽에서 고른 값</summary>
        public static readonly Color[] FxPresetColors =
        {
            DefaultFxColor, // 0 기본
            new Color32(0xE6, 0xEE, 0xFF, 0xFF), // 1 은
            new Color32(0xFF, 0x9C, 0xC8, 0xFF), // 2 벚꽃
            new Color32(0x86, 0xD4, 0xFF, 0xFF), // 3 하늘
            new Color32(0xB8, 0x97, 0xFF, 0xFF), // 4 보라
            new Color32(0x7F, 0xE8, 0xB0, 0xFF), // 5 비취
            new Color32(0xFF, 0x7A, 0x52, 0xFF), // 6 주홍
        };

        /// <summary>견본 i의 이름(EN / JP / KO) — 인스펙터 툴팁</summary>
        public static readonly string[][] FxColorNames =
        {
            new[] { "Default", "初期色", "기본" }, new[] { "Silver", "銀", "은" }, new[] { "Sakura", "桜", "벚꽃" }, new[] { "Sky", "空", "하늘" },
            new[] { "Violet", "菫", "보라" }, new[] { "Jade", "翡翠", "비취" }, new[] { "Vermilion", "朱", "주홍" },
        };

        /// <summary>단계 j의 메뉴 이름(EN / JP / KO) — 값 순서(0 보통 · 1 화려하게 · 2 금가루 끔 · 3 끔)</summary>
        public static readonly string[][] FxLevelNames =
        {
            new[] { "Normal", "ふつう", "보통" }, new[] { "Lavish", "華やか", "화려하게" }, new[] { "No dust", "金粉なし", "금가루 끔" }, new[] { "Off", "オフ", "끔" },
        };

        /// <summary>메뉴에 놓는 단계 순서(강도 순: 끔 · 금가루 끔 · 보통 · 화려하게)</summary>
        public static readonly int[] FxLevelMenuOrder = { FxLevelOff, FxLevelNoDust, FxLevelNormal, FxLevelLavish };

        [Tooltip("Expression 메뉴 글자의 언어(인스펙터 글자도)")]
        public MahjongMenuLanguage menuLanguage = MahjongMenuLanguage.English;
        /// <summary>
        /// 메뉴 언어를 골랐다(D48) — 거짓이면 인스펙터를 처음 열 때 한 번 에디터·시스템 언어(일본어·한국어)로 고르고 참으로. 사용자가 언어를 누르거나
        /// 이미 영어가 아닌 값이면 그대로 참. 빌드는 이 값을 보지 않는다
        /// </summary>
        [HideInInspector] public bool menuLanguageChosen;

        [Tooltip("패 데이터 프리셋(Mahjong Preset). 아래 물체 데이터(count~cycleSlots)는 늘 이 프리셋 값")]
        public MahjongPreset preset;

        [Range(1, MaxCount)] public int count = 14;

        [Tooltip("높이 1 기준, 앞면 +Z. Read/Write 켠 메시")]
        public Mesh sharedMesh;
        public Material[] sharedMaterials = new Material[0];
        [Tooltip("아틀라스: 얼굴 칸 격자가 차지하는 UV 영역. 칸 0은 왼쪽 위")]
        public Rect atlasFaceRect = new Rect(0f, 0f, 1f, 1f);
        public int atlasColumns = 4;
        public int atlasRows = 4;
        [Tooltip("슬롯 k의 얼굴 칸 번호. 비어 있거나 짧으면 k")]
        public int[] slotFaces = new int[0];
        [Tooltip("비어 있지 않으면 개수·슬롯 얼굴·순환 대신 이 세트들을 쓴다(12절)")]
        public MahjongFaceSet[] faceSets = new MahjongFaceSet[0];
        [Tooltip("Expression 메뉴에서 세트를 고른다(동기화 Bool — 가장 큰 세트 번호의 2진수 자릿수, 7종이면 3 bit). 끄거나 메뉴(installMenu)가 꺼지면 기본 세트 하나만 굽는다(동기화 없음)")]
        public bool faceSetMenu = true;
        [Tooltip("세트 하위 메뉴 이름(영어). 일본어·한국어가 비면 이 이름")]
        public string faceSetMenuName = "Yakuman";
        public string faceSetMenuNameJapanese = "役満";
        public string faceSetMenuNameKorean = "역만";
        [Tooltip("기본 세트 번호(처음 착용·메뉴 끔)")]
        public int faceSetDefault = 0;

        // 내 손패(D49) — 프리셋 세트(역만 7종)는 읽기 전용이라, 인스펙터에서 아틀라스 안의 패 14장(손패 13 + 화료패 1)을 골라 세트 하나를 더한다.
        // SyncPreset이 프리셋 세트 뒤(번호 7)에 붙인다 — 세트 번호 0~7은 여전히 3 bit(동기화 bit 그대로), BlendShape·세트 레이어 상태·메뉴 토글이 하나씩 는다.
        // 끄면 faceSets = 프리셋 그대로(빌드가 D48과 같다)
        [Tooltip("내 손패(D49) — 아래 14장(손패 13 + 화료패 1)을 세트 메뉴(역만 ▸)에 한 세트로 더한다. 동기화 bit는 그대로(세트 8개까지 3 bit)")]
        public bool customHand = false;
        [Tooltip("내 손패의 아틀라스 칸 14개 — 앞 13장 = 손패(빌드 때 理牌 순서로 정렬: 萬·筒·索·字, 같은 무늬끼리 묶음), 마지막 = 화료패(따로 선다). 칸 0~33 = 一~九萬 · 1~9筒 · 1~9索 · 東南西北 · 白發中")]
        public int[] customHandFaces = { 0, 1, 2, 12, 13, 14, 24, 25, 26, 27, 27, 27, 31, 31 };
        /// <summary>내 손패 장 수(손패 13 + 화료패 1)</summary>
        public const int CustomHandCount = 14;
        /// <summary>마작 아틀라스의 패 칸 수(一萬 0 ~ 中 33 — 34·35는 빈 칸·뒷면)</summary>
        public const int MahjongTiles = 34;
        /// <summary>한 패를 쓸 수 있는 최대 장 수(실제 마작패처럼 4장)</summary>
        public const int CustomHandMaxCopies = 4;
        /// <summary>내 손패 세트의 메뉴 이름(EN / JP / KO)</summary>
        public static readonly string[] CustomHandNames = { "My hand", "マイ手牌", "내 손패" };

        /// <summary>칸의 무늬 — 0 萬 · 1 筒 · 2 索 · 3 字</summary>
        public static int TileSuit(int cell) => cell < 27 ? cell / 9 : 3;

        /// <summary>理牌: 앞 13장을 칸 번호순(= 萬·筒·索·字, 숫자순 — 아틀라스 순서)으로, 화료패(마지막)는 그대로. 새 배열</summary>
        public static int[] SortHand(int[] faces)
        {
            if (faces == null) return new int[0];
            var r = (int[])faces.Clone();
            if (r.Length > 1) System.Array.Sort(r, 0, r.Length - 1);
            return r;
        }

        /// <summary>
        /// 내 손패 세트(켜져 있고 14장이 다 아틀라스 패 칸일 때만, 아니면 null). 손패는 理牌 순서, 묶음 = 무늬마다 + 화료패 1(아치에서 무늬 사이를 띄우고
        /// 화료패는 따로 — gatherGroupGap·gatherCycleGap). 순환 없음
        /// </summary>
        public MahjongFaceSet CustomHandSet()
        {
            if (!customHand || customHandFaces == null || customHandFaces.Length != CustomHandCount) return null;
            foreach (int f in customHandFaces) if (f < 0 || f >= MahjongTiles) return null;
            var faces = SortHand(customHandFaces);
            var groups = new System.Collections.Generic.List<int>();
            for (int k = 0; k < faces.Length - 1; k++)
            {
                if (k == 0 || TileSuit(faces[k]) != TileSuit(faces[k - 1])) groups.Add(0);
                groups[groups.Count - 1]++;
            }
            groups.Add(1);
            return new MahjongFaceSet
            {
                name = CustomHandNames[0], nameJapanese = CustomHandNames[1], nameKorean = CustomHandNames[2],
                faces = faces, cycle = new int[0], groups = groups.ToArray(),
            };
        }
        [Tooltip("아틀라스의 뒷면 칸(−1 = 없음 — 뒷면을 바꿀 수 없다). 이 칸에 UV가 든 삼각형을 따로 그린다")]
        public int atlasBackCell = -1;
        [Tooltip("뒤쪽 층 문양 샘플 '클래식'(프리셋) — 지금까지의 남색·금 뒷면 그림")]
        public Texture2D backSample;
        [Tooltip("뒤쪽 층 문양 샘플 '새김'(프리셋) — 투명 바탕")]
        public Texture2D backPatternSample;
        [Tooltip("이펙트 텍스처(프리셋): 반짝이")]
        public Texture2D fxSparkTexture;
        // 패 후광 텍스처(fxGlowTexture)는 D40(10-49)에서 후광째 뺐다 — 꼬리는 빌드 때 단색으로 칠한다

        [Header("뒤쪽 층 (10-35·10-36)")]
        [Tooltip("설정 형식 — 옛 값(Color·Image)은 MigrateBack()이 Layer로 옮긴다. 이 칸이 저장되지 않은 컴포넌트는 처음부터 Layer")]
        [HideInInspector] public MahjongBackStyle backStyle = MahjongBackStyle.Layer;
        [Tooltip("뒤쪽 층 색 — 뒷면 평면과 옆·위·아래의 뒤쪽 띠(실물 마작패의 뒤쪽 색 층). 기본 황철석 금")]
        public Color backColor = DefaultBackColor;
        [Tooltip("뒷면 문양 — 뒷면 평면에만, 평면 전체에 늘려(가로:세로 약 0.69:1) 색 위에 알파로 겹친다. 비우면 문양 없음(색만)")]
        [FormerlySerializedAs("backImage")]
        public Texture2D backPattern;

        public static readonly Color DefaultBackColor = new Color32(0xC4, 0xA2, 0x52, 0xFF);
        /// <summary>'클래식' 샘플(옛 남색·금 뒷면)과 짝인 뒤쪽 층 색 = 그 그림의 바탕 남색</summary>
        public static readonly Color ClassicBackColor = new Color32(0x14, 0x16, 0x20, 0xFF);

        /// <summary>
        /// 뒤쪽 층 해석(10-36) — 옛 값도 같은 규칙: Color = 색만(문양 칸에 남은 옛 이미지는 안 씀), Image = 이미지를 문양으로(비었으면 클래식 샘플 + 남색),
        /// Layer = 칸 그대로
        /// </summary>
        public void ResolveBack(out Color color, out Texture2D pattern)
        {
            color = backColor;
            pattern = backPattern;
            if (backStyle == MahjongBackStyle.Color) pattern = null;
            else if (backStyle == MahjongBackStyle.Image && backPattern == null)
            {
                pattern = backSample;
                color = ClassicBackColor;
            }
            color.a = 1f;
        }

        /// <summary>옛 뒷면 값(10-35의 Color·Image)을 Layer로 옮긴다 — 바뀌었으면 true. 샘플은 프리셋에서 오므로 SyncPreset 뒤에 부른다</summary>
        public bool MigrateBack()
        {
            if (backStyle == MahjongBackStyle.Layer) return false;
            ResolveBack(out backColor, out backPattern);
            backStyle = MahjongBackStyle.Layer;
            return true;
        }

        [Header("이펙트 (10-35) — 메뉴를 켜면 동기화 +2 bit")]
        [Tooltip("패가 지나간 자리에 금가루가 남는다(파티클 1)")]
        public bool fxTrail = true;
        [Tooltip("역만을 바꿀 때·모으기가 끝날 때·헤일로 ↔ 허리 전환·켤 때 패에서 반짝이가 터진다(파티클 1)")]
        public bool fxBurst = true;
        // 화료패 별빛(fxCycleFlash)은 D36(10-40)에서 기능째 뺐다 — 옛 씬·프리팹에 남은 값은 Unity가 읽을 때 조용히 버린다
        // 패 후광(fxHaloGlow, D35)은 D40(10-49)에서 뺐다(관리자 "과하다") — 옛 씬·프리팹에 남은 값은 Unity가 읽을 때 조용히 버린다
        [Tooltip("헤일로일 때 패마다 뒤로 이어지는 꼬리(혜성 꼬리, D39) — 패 면과 같은 면의 가장자리가 또렷한 띠로 공전 길을 따라 붙어 있어 가만히 서 있어도 보인다. 스킨 메시 1")]
        public bool fxHaloTail = true;
        [Tooltip("꼬리 길이 = 패 간격(기본 세트의 360°/패 수) × 이 값")]
        [Range(0.3f, 2f)] public float fxTailLength = 1f;
        [Tooltip("꼬리 진하기(D40) — 꼬리 알파에 곱한다. 기본 0.4(관리자가 시안에서 고름), 1 = D39 그대로(패 쪽 알파 0.9)")]
        [Range(0.1f, 1f)] public float fxTailOpacity = DefaultTailOpacity;
        /// <summary>꼬리 진하기 기본(D40) — 관리자가 시안(1.0·0.6·0.4·0.25)에서 0.4를 고름, 2026-12-16</summary>
        public const float DefaultTailOpacity = 0.4f;
        // 허리 꼬리(D42, 2026-12-16 — 관리자가 시안에서 길이 0.6을 고르고 "이펙트 메뉴 '화려하게'에서만"). 헤일로 꼬리와 같은 메시·꼬리 본에 허리 반지름의 띠를
        // 더하고 두 띠는 BlendShape로 바꾼다 — 스킨드 메시·슬롯·본·Constraint·파티클은 늘지 않고 삼각형만 는다. 이 값은 '빌드에 넣을지'이고,
        // 보이는 건 이펙트 단계 '화려하게' + 허리 모드일 때뿐이다(단계 메뉴가 없으면 빌드하지 않는다 — HasWaistTail)
        [Tooltip("허리 공전에서도 패마다 꼬리(D42) — 이펙트 메뉴 '화려하게'일 때만 보인다. 헤일로 꼬리와 같은 메시·본, 삼각형만 는다. 헤일로가 없어도 된다")]
        public bool fxWaistTail = true;
        [Tooltip("허리 꼬리 길이 = 허리 패 간격(기본 세트의 360°/패 수) × 이 값")]
        [Range(0.3f, 2f)] public float fxWaistTailLength = DefaultWaistTailLength;
        [Tooltip("허리 꼬리 진하기 — 허리 꼬리 알파에 곱한다(1 = 패 쪽 알파 0.9)")]
        [Range(0.1f, 1f)] public float fxWaistTailOpacity = DefaultWaistTailOpacity;
        /// <summary>허리 꼬리 기본 길이·진하기(D42) — 관리자가 시안(0.4·0.6·1.0)에서 0.6을 고름, 진하기는 헤일로 꼬리(D40)와 같은 0.4, 2026-12-16</summary>
        public const float DefaultWaistTailLength = 0.6f, DefaultWaistTailOpacity = 0.4f;
        [Tooltip("반짝이·꼬리의 색(단색) — 인스펙터 견본 7(D44) 또는 직접. 메뉴로는 바꾸지 않는다")]
        public Color fxColor = DefaultFxColor;
        [Tooltip("반짝이 양(배율)")]
        [Range(0.25f, 2f)] public float fxAmount = 1f;
        [Tooltip("메뉴 '이펙트'에 단계(끔·금가루 끔·보통·화려하게)를 낸다 — 동기화 +2 bit. 남에게도 같게 보인다. 보통 = 위의 양")]
        public bool fxMenuLevel = true;

        [Header("크기 (× Hips 높이)")]
        public float itemSize = 0.075f;
        [Tooltip("비율 반지름. 자동이면 몸 메시 폭 + 여유와 비교해 큰 쪽")]
        public float radius = 0.55f;
        [Tooltip("빌드 시 링 높이의 몸 메시 폭을 재서 패가 몸에 박히지 않게 넓힌다(D15)")]
        public bool autoRadius = true;
        [Tooltip("몸 메시 바깥으로 둘 여유 (× h)")]
        public float radiusMargin = 0.04f;
        [Tooltip("최종 반지름에 곱하는 배율")]
        public float radiusScale = 1f;
        public float height = 1.0f;

        [Header("공전")]
        public float orbitPeriod = 30f;
        [Tooltip("위에서 볼 때 시계 방향")]
        public bool clockwise = false;

        [Header("기울기·세차")]
        [Range(0f, 90f)] public float tiltAngle = 15f;
        [Tooltip("기울기 방향(도). 0 = 앞이 낮고 뒤가 높게")]
        public float tiltDirection = 0f;
        public bool precess = true;
        public float precessPeriod = 60f;

        [Header("자전")]
        public MahjongSpinAxis spinAxis = MahjongSpinAxis.Vertical;
        public float spinPeriod = 10f;
        [Tooltip("슬롯마다 자전 시작 각을 엇갈리게")]
        public bool spinStagger = true;
        [Tooltip("Tumble일 때 앞뒤 흔들림 폭(도)")]
        [Range(0f, 60f)] public float tumbleAngle = 20f;
        [Tooltip("FaceOutFlip: 한 바퀴 도는 지점(도). 0 = 아바타 앞, 90 = 아바타 오른쪽(위에서 볼 때 시계 방향으로 잰다)")]
        public float flipAngle = 0f;
        [Tooltip("FaceOutFlip: 한 바퀴에 걸리는 시간(초)")]
        public float flipDuration = 3f;

        [Header("출렁임")]
        [Tooltip("× Hips 높이")]
        public float bobAmplitude = 0.03f;
        public float bobPeriod = 6f;
        [Tooltip("원 한 바퀴에 들어가는 파도 수")]
        public int bobWaves = 1;
        [Tooltip("슬롯마다 고정 높이 차 최대 (× Hips 높이). 고르게 흩어 섞는다")]
        public float heightJitter = 0.025f;
        [Tooltip("슬롯마다 주기·위상이 다른 느린 출렁임을 하나 더 (× Hips 높이)")]
        public float bobJitter = 0.015f;
        [Tooltip("높이 차·느린 출렁임의 배치를 바꾸는 번호")]
        public int jitterSeed = 1;

        [Header("순환")]
        [Tooltip("끄면 순환 슬롯은 첫 변형만 보인다")]
        public bool cycle = true;
        [Tooltip("변형 하나를 보여주는 시간(초)")]
        public float cycleInterval = 2f;
        public MahjongCycleSlot[] cycleSlots = new MahjongCycleSlot[0];

        [Header("모으기 (게더링)")]
        [Tooltip("패가 몸 앞 아치에 차례로 모인다 — 손짓(gatherGesture)이나 메뉴 정렬 버튼(gatherButton)으로. 둘 다 없으면 모으기 없음")]
        public bool gather = true;
        [Tooltip("손짓으로 모으기(D48) — 주먹을 가슴에 모았다가 펴면서 뻗으면(어느 손이든). 끄면 정렬 버튼으로만(가슴 Contact 없음)")]
        public bool gatherGesture = true;
        [Tooltip("아치 반지름 (× Hips 높이). 궤도 반지름보다 작으면 궤도 반지름")]
        public float gatherRadius = 0.6f;
        [Tooltip("아치 높이 (× Hips 높이, Hips = 1)")]
        public float gatherHeight = 1.2f;
        [Tooltip("뒤로 눕히는 각(도). 위끝이 몸 쪽으로 — 정면 사람이 바로 읽는다")]
        [Range(0f, 90f)] public float gatherTilt = 60f;
        [Tooltip("패 사이 간격 (× Hips 높이)")]
        public float gatherGap = 0.003f;
        [Tooltip("순환 슬롯(얼굴 세트는 마지막 물체)을 끝에서 떼어 두는 거리 (× 물체 폭)")]
        public float gatherCycleGap = 0.5f;
        [Tooltip("얼굴 세트: 묶음 사이에 더 띄우는 거리 (× 물체 폭)")]
        public float gatherGroupGap = 0.2f;
        [Tooltip("패 하나가 날아가는 시간(초)")]
        public float gatherMove = 0.6f;
        [Tooltip("다음 패가 출발하기까지(초)")]
        public float gatherStagger = 0.06f;
        [Tooltip("모여 있는 시간(초). 지나면 궤도로 돌아간다")]
        public float gatherHold = 10f;
        [Tooltip("메뉴에 '고정' 토글 — 켜 두면 유지 시간이 지나도 모인 채로 — 가슴에 주먹을 대거나 고정을 끄면 궤도로 돌아간다(착용자 쪽만, 동기화 비트 없음)")]
        public bool gatherLock = true;
        [Tooltip("메뉴에 '정렬' 버튼(D43) — 누르면 손짓 없이 모으기(제스처와 같음, 허리 링일 때), 모여 있을 때 누르면 궤도로(고정 중이어도). 데스크톱·손짓이 어려울 때. 착용자 쪽만, 동기화 비트 없음")]
        public bool gatherButton = true;
        [Tooltip("가슴 판정 반지름 (× Hips 높이)")]
        public float gatherChestRadius = 0.15f;

        [Header("화료 (D55·D58)")]
        [Tooltip("모으기의 끝 — 손짓이든 정렬 버튼이든 모일 때마다, 따로 선 화료패가 튀어 올라 한 바퀴 돌고 내려앉으며 파동·반짝이(남에게도). D58: 화료 버튼·화료 Bool을 없애고 모으기 Bool로 — 동기화 bit 없음. 모으기가 있어야 한다")]
        public bool win = true;

        [Header("소리 (D56)")]
        [Tooltip("효과음 — 패가 내려앉을 때마다 탁(모으기·헤일로 ↔ 허리)·화료(탁 + 실버 벨). 역만 세트 전환은 소리 없음. 남에게도 들린다. AudioSource 1. 메뉴 '소리' 토글이 있으면 동기화 +1 bit")]
        public bool sound = true;
        [Tooltip("효과음 볼륨(AudioSource volume) — D58: 0.5 → 0.7, VRC Spatial 이득 0 → 10 dB(관리자 '소리가 너무 작다'), 10-82: 0.7 → 1 → 0.8(관리자 '여기서 살짝만 줄여보자')")]
        [Range(0.05f, 1f)] public float soundVolume = 0.8f;
        [Tooltip("소리가 들리는 거리(m) — 2 m 안은 그대로, 그 뒤로 줄어 이 거리에서 0(VRC Spatial Audio Source Near 2·Far). 10-82: 6 → 8")]
        [Range(1f, 20f)] public float soundRange = 8f;
        [Tooltip("메뉴에 '소리' 토글 — 끄면 모두에게 꺼진다(동기화 +1 bit, 저장)")]
        public bool soundMenu = true;

        [Header("AudioLink (D57)")]
        [Tooltip("AudioLink가 있는 월드에서 뒤쪽 층(금색)이 저음에 맞춰 빛난다 — 링을 따라 물결처럼. lilToon 자체 기능이라 동기화 bit·렌더러가 늘지 않고, AudioLink가 없으면 아무 변화 없음")]
        public bool audioLink = true;
        [Tooltip("AudioLink 빛 세기 — 1 = 뒤쪽 층 색만큼 더 밝아진다")]
        [Range(0.25f, 3f)] public float audioLinkStrength = 1f;

        [Header("헤일로 (D30)")]
        [Tooltip("평소엔 머리 위 작은 헤일로 — 헤일로를 잡아 아래로 끌어내렸다 놓으면 허리 링, 허리 링(둘레 어디든)을 잡아 머리 위로 올려 놓으면 다시 헤일로(메뉴 토글도). 끄면 늘 허리 링")]
        public bool halo = true;
        [Tooltip("처음 위치(D49) — 다시 입었을 때 헤일로로 시작(기본, 지금까지와 같음) / 허리로 시작 / 마지막 위치 기억(저장 — 동기화 bit는 그대로). 헤일로가 꺼져 있으면 쓰지 않는다")]
        public MahjongHaloStart haloStart = MahjongHaloStart.Halo;
        // 머리 폭 맞춤(haloFitHead·haloFitMargin, 10-34)은 D37(10-41)에서 뺐다 — 헤일로 크기는 늘 haloRadius. 옛 씬·프리팹에 남은 값은 Unity가 읽을 때 버린다
        [Tooltip("헤일로 반지름 (× Hips 높이). 0.15 = 보통 체형에서 머리 폭에 맞춘 왕관 크기쯤(10-41). 치비처럼 머리가 큰 아바타는 올린다. 패 크기는 따로(haloItemSize)")]
        public float haloRadius = 0.15f;
        [Tooltip("헤일로일 때 패 크기 (× 헤일로 반지름) — 0.37이면 마작패 14장이 둘레의 약 60%를 채운다(왕관). 허리 패보다 커지지는 않는다")]
        public float haloItemSize = 0.37f;
        [Tooltip("헤일로 기준 본(D41) — 비우면 머리(머리 꼭대기 위). 고르면 헤일로 중심·회전이 그 본을 따라간다(예: 왕관 본). 높이·앞뒤·좌우·회전은 그 본 자리에서 잰다(축은 아바타 기준). 아바타 밖·아바타 루트·이 링 안은 빌드가 WARN 후 머리로. 인스펙터 '맞추기'가 그 본에 붙은 메시를 재서 중심·축·반지름을 채운다")]
        public Transform haloAnchor;
        [Tooltip("머리 꼭대기에서 헤일로 중심까지 (× Hips 높이). 기준 본을 고르면 그 본 자리에서 위(+)·아래(−)로. 음수도 된다(−0.5까지)")]
        public float haloHeight = 0.03f;
        [Tooltip("헤일로를 앞뒤로 옮김 (× Hips 높이, 머리(기준 본) 기준 — 따라 돈다). + = 얼굴 앞쪽, − = 뒤통수 쪽. 0이면 머리 수직축 위(D38)")]
        public float haloForward = 0f;
        [Tooltip("헤일로를 좌우로 옮김 (× Hips 높이, 머리(기준 본) 기준). + = 오른쪽, − = 왼쪽(Transform의 X축과 같은 방향). 0이면 머리 수직축 위(D38)")]
        public float haloRight = 0f;
        [Tooltip("헤일로 회전(도, 머리(기준 본) 기준 — Transform 회전과 같은 오일러 각, 축은 쉬는 자세의 아바타 축). X + = 앞이 낮게, Z + = 왼쪽이 낮게, Y = 제자리에서 돌림. 0이면 수평. 헤일로는 머리(기준 본) 회전을 따라가고, 허리 링의 기울기·세차는 헤일로에선 쓰지 않는다")]
        public Vector3 haloRotation = Vector3.zero;
        [Tooltip("헤일로 ↔ 허리 전환 시간(초). 한 장씩 옮기기면 첫 패가 떠나서 마지막 패가 닿기까지, 끄면 링째 커지고 나서 내려앉는다(돌아갈 땐 올라가고 나서 줄어든다)")]
        public float haloMove = 1.2f;
        [Tooltip("헤일로 ↔ 허리를 패 한 장씩 차례로 옮긴다(D47) — 패마다 시차를 두고 날아가며 크기가 바뀐다. 끄면 링째 옮긴다(D30)")]
        public bool haloCascade = true;
        [Tooltip("헤일로 → 허리: 잡은 헤일로를 위에서 이 각도(도) 넘게 끌어내린 채 놓으면")]
        [Range(30f, 180f)] public float haloPullAngle = 100f;
        [Tooltip("잡기 신호(D49): 잡은 채 '놓으면 넘어가는' 자리에 들면(헤일로를 판정 각 넘게 끌어내림 / 허리 링을 잡은 손이 머리 위 구 안) 패가 살짝 떠올라 출렁인다 — 착용자에게만(로컬), 동기화 bit·메시·머티리얼 없음")]
        public bool haloGrabCue = true;
        [Tooltip("허리 → 헤일로: 허리 링을 잡은 손을 헤일로 자리 둘레 이 반지름(× Hips 높이) 안에서 놓으면")]
        public float haloLiftRadius = 0.25f;

        [Header("메뉴")]
        [Tooltip("Expression 메뉴(설치 위치 — 비우면 루트)에 켜기/끄기 토글을 넣는다. 끄면 이 오브젝트 밑에 직접 MA Menu Item(파라미터 MahjongHalo_On)을 둘 수 있다")]
        public bool installMenu = true;
        public string menuName = "Mahjong Halo";
        // 메뉴 설치 위치(Kit MenuInstall, 10-33) — 둘 다 비우면 Expression Menu 루트(이 칸이 생기기 전과 같음). 빌드 때 플러그인이 KitMenuBuild.Resolve·Place로 적용.
        //   installTo는 VRCExpressionsMenu 에셋이지만 타입을 ScriptableObject로 둔다 — Runtime asmdef가 VRC SDK3A를 참조하지 않게(참조를 늘리면 덮어 임포트 직후
        //   CS0246이 날 수 있다 — Pulse Watch 0.1.3). 인스펙터 칸은 메뉴 에셋만 받고, 플러그인은 `as VRCExpressionsMenu`로 읽는다
        [Tooltip("메뉴를 넣을 Expression Menu 에셋. 비우면 루트")]
        public ScriptableObject installTo;
        [Tooltip("또는 이 아바타의 MA Menu Item 하위 메뉴 오브젝트(Submenu Source: Children). 있으면 installTo보다 먼저")]
        public GameObject installToObject;

        /// <summary>얼굴 세트를 쓰는가(물체가 있는 세트 하나 이상)</summary>
        public bool UsesFaceSets
        {
            get
            {
                if (faceSets == null) return false;
                foreach (var f in faceSets) if (f != null && f.Count > 0) return true;
                return false;
            }
        }

        /// <summary>메뉴에 정렬 버튼이 들어간다(D43)</summary>
        public bool HasGatherButton => gather && gatherButton && installMenu;

        /// <summary>손짓(가슴에 주먹 → 펴며 뻗기)으로 모은다 — 가슴 Contact·Gesture 레이어의 손짓 상태(D48)</summary>
        public bool HasGatherGesture => gather && gatherGesture;

        /// <summary>모으기가 빌드에 들어간다 — 손짓이나 정렬 버튼 중 하나라도(D48: 둘 다 없으면 모을 길이 없어 아치·파라미터·레이어를 만들지 않는다)</summary>
        public bool HasGather => HasGatherGesture || HasGatherButton;

        /// <summary>메뉴에 모으기 고정 토글이 들어간다</summary>
        public bool HasGatherLock => HasGather && gatherLock && installMenu;

        /// <summary>화료(D55·D58)가 빌드에 들어간다 — 모으기의 끝이라 모으는 길(손짓·정렬 버튼)만 있으면 된다(D58부터 메뉴 버튼 없음)</summary>
        public bool HasWin => HasGather && win;

        /// <summary>메뉴에 '소리' 토글(D56, 동기화 1 bit)이 들어간다. 클립이 있는지는 빌드가 본다(MahjongHaloSounds)</summary>
        public bool HasSoundMenu => sound && soundMenu && installMenu;

        /// <summary>기본 세트 번호 — 비었거나 범위 밖이면 물체가 있는 첫 세트</summary>
        public int DefaultFaceSet
        {
            get
            {
                if (faceSets == null) return -1;
                if (faceSetDefault >= 0 && faceSetDefault < faceSets.Length && faceSets[faceSetDefault]?.Count > 0) return faceSetDefault;
                for (int i = 0; i < faceSets.Length; i++) if (faceSets[i]?.Count > 0) return i;
                return -1;
            }
        }

        /// <summary>세트 하위 메뉴 이름(메뉴 언어) — 다 비면 Sets / セット / 세트</summary>
        public string FaceSetMenuLabel
        {
            get
            {
                var s = Pick(menuLanguage, faceSetMenuName, faceSetMenuNameJapanese, faceSetMenuNameKorean);
                return string.IsNullOrEmpty(s) ? Pick(menuLanguage, "Sets", "セット", "세트") : s;
            }
        }

        /// <summary>언어에 맞는 글자, 비면 영어</summary>
        public static string Pick(MahjongMenuLanguage l, string en, string jp, string ko)
        {
            string s = l == MahjongMenuLanguage.Japanese ? jp : l == MahjongMenuLanguage.Korean ? ko : en;
            return string.IsNullOrEmpty(s) ? en ?? "" : s;
        }

        /// <summary>슬롯 k의 순환 설정(변형 1개 이상일 때만). 같은 슬롯이 여러 번이면 처음 것</summary>
        public MahjongCycleSlot CycleFor(int k)
        {
            if (cycleSlots == null) return null;
            foreach (var c in cycleSlots)
                if (c != null && c.slot == k && c.VariantCount > 0) return c;
            return null;
        }

        /// <summary>
        /// 프리셋이 있으면 물체 데이터를 프리셋 값으로(빌드 직전 플러그인도 부른다). 내 손패(D49)가 켜져 있으면 프리셋 세트 뒤에 한 세트 더 —
        /// 프리셋이 없으면 세트를 덮어쓰지 않으므로 붙이지도 않는다(되풀이해 붙지 않게)
        /// </summary>
        public void SyncPreset()
        {
            if (preset == null) return;
            preset.ApplyItems(this);
            var mine = CustomHandSet();
            if (mine != null && faceSets != null && faceSets.Length > 0)
            {
                System.Array.Resize(ref faceSets, faceSets.Length + 1);
                faceSets[faceSets.Length - 1] = mine;
            }
        }

        /// <summary>내 손패 세트의 번호(faceSets 안 — 붙어 있으면 마지막, 없으면 −1). SyncPreset 뒤의 값</summary>
        public int CustomHandIndex
        {
            get
            {
                if (preset == null || faceSets == null || CustomHandSet() == null) return -1;
                int n = preset.faceSets?.Length ?? 0;
                return faceSets.Length == n + 1 ? n : -1;
            }
        }

        void OnValidate()
        {
            SyncPreset();
            MigrateBack();
            count = Mathf.Clamp(count, 1, MaxCount);
            itemSize = Mathf.Max(0f, itemSize);
            radius = Mathf.Max(0f, radius);
            radiusMargin = Mathf.Max(0f, radiusMargin);
            radiusScale = Mathf.Max(0.1f, radiusScale);
            atlasColumns = Mathf.Max(1, atlasColumns);
            atlasRows = Mathf.Max(1, atlasRows);
            orbitPeriod = Mathf.Max(0.5f, orbitPeriod);
            precessPeriod = Mathf.Max(0.5f, precessPeriod);
            spinPeriod = Mathf.Max(0.5f, spinPeriod);
            flipDuration = Mathf.Max(0.1f, flipDuration);
            bobAmplitude = Mathf.Max(0f, bobAmplitude);
            bobPeriod = Mathf.Max(0.5f, bobPeriod);
            bobWaves = Mathf.Max(0, bobWaves);
            heightJitter = Mathf.Max(0f, heightJitter);
            bobJitter = Mathf.Max(0f, bobJitter);
            cycleInterval = Mathf.Max(0.1f, cycleInterval);
            gatherRadius = Mathf.Max(0f, gatherRadius);
            gatherGap = Mathf.Max(0f, gatherGap);
            gatherCycleGap = Mathf.Max(0f, gatherCycleGap);
            gatherGroupGap = Mathf.Max(0f, gatherGroupGap);
            gatherMove = Mathf.Max(0.05f, gatherMove);
            gatherStagger = Mathf.Max(0f, gatherStagger);
            gatherHold = Mathf.Max(1f, gatherHold);
            gatherChestRadius = Mathf.Max(0.02f, gatherChestRadius);
            haloRadius = Mathf.Max(0.02f, haloRadius);
            haloItemSize = Mathf.Max(0.05f, haloItemSize);
            fxTailLength = Mathf.Clamp(fxTailLength, 0.3f, 2f);
            fxTailOpacity = Mathf.Clamp(fxTailOpacity, 0.1f, 1f);
            fxWaistTailLength = Mathf.Clamp(fxWaistTailLength, 0.3f, 2f);
            fxWaistTailOpacity = Mathf.Clamp(fxWaistTailOpacity, 0.1f, 1f);
            // D41: 하한 0 → −0.5(앞뒤·좌우 ±0.5와 같다) — 기준 본에 붙이면 중심이 본보다 아래일 수 있고, 머리 기준에서도
            // 잰 머리 꼭대기(귀·장식 포함)보다 낮게 둘 수 있게. 머리 기준 게이지는 그대로 0~0.3(음수는 직접 입력)
            haloHeight = Mathf.Max(-0.5f, haloHeight);
            haloForward = Mathf.Clamp(haloForward, -0.5f, 0.5f);
            haloRight = Mathf.Clamp(haloRight, -0.5f, 0.5f);
            haloMove = Mathf.Max(0.1f, haloMove);
            haloLiftRadius = Mathf.Max(0.05f, haloLiftRadius);
            fxAmount = Mathf.Clamp(fxAmount, 0.25f, 2f);
            soundVolume = Mathf.Clamp(soundVolume, 0.05f, 1f);
            soundRange = Mathf.Clamp(soundRange, 1f, 20f);
            audioLinkStrength = Mathf.Clamp(audioLinkStrength, 0.25f, 3f);
        }

        /// <summary>이펙트가 하나라도 켜져 있다</summary>
        // 허리 꼬리(D42)는 세지 않는다 — '화려하게'에 딸린 것이라 이것만으로 이펙트 메뉴(동기화 bit)를 만들지 않는다
        public bool AnyEffect => fxTrail || fxBurst || fxHaloTail && halo;

        /// <summary>허리 꼬리(D42)를 빌드에 넣는다 — 켜져 있고 이펙트 단계 메뉴가 있을 때만(보이는 건 '화려하게'뿐이라 메뉴가 없으면 볼 길이 없다)</summary>
        public bool HasWaistTail => fxWaistTail && HasFxMenuLevel;

        /// <summary>
        /// 메뉴에 이펙트 단계가 들어간다(+2 bit). 빌드 대상과 상관없이 인스펙터 값만으로 정한다 — Android 빌드도 같은 파라미터를 가져야
        /// PC·Quest 동기화가 맞는다(파라미터는 순서·타입으로 동기화된다)
        /// </summary>
        public bool HasFxMenuLevel => installMenu && AnyEffect && fxMenuLevel;
        /// <summary>이펙트 메뉴의 동기화 bit 수(0·2 — 색 메뉴는 D44에서 뺐다)</summary>
        public int FxMenuBits => HasFxMenuLevel ? FxLevelBits : 0;
    }
}
