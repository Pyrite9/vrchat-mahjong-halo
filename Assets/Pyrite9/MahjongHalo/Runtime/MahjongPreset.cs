using UnityEngine;

namespace Pyrite9.Mahjong
{
    /// <summary>
    /// 패 데이터 에셋(Mahjong Preset 하나, D29): 메시·아틀라스·역만 세트·순환.
    /// MahjongHalo.preset이 이걸 가리키면 물체 데이터는 늘 여기서 복사한다(OnValidate·빌드 직전) — 업데이트로 패 데이터가 바뀌면 씬에도 따라 들어간다(D28).
    /// 프리셋 고르기·직접 만들기는 마작 전용으로 줄이며 뺐다(D29)
    /// </summary>
    public class MahjongPreset : ScriptableObject
    {
        [Header("Items (copied to the ring)")]
        [Range(1, MahjongHalo.MaxCount)] public int count = 14;
        public Mesh sharedMesh;
        public Material[] sharedMaterials = new Material[0];
        public Rect atlasFaceRect = new Rect(0f, 0f, 1f, 1f);
        public int atlasColumns = 4;
        public int atlasRows = 4;
        public int[] slotFaces = new int[0];
        public MahjongFaceSet[] faceSets = new MahjongFaceSet[0];
        public MahjongCycleSlot[] cycleSlots = new MahjongCycleSlot[0];
        [Tooltip("아틀라스의 뒷면 칸(−1 = 없음)")]
        public int atlasBackCell = -1;
        [Tooltip("뒤쪽 층 문양 샘플 '클래식' — 지금까지의 남색·금 뒷면 그림(불투명, 남색과 짝)")]
        public Texture2D backSample;
        [Tooltip("뒤쪽 층 문양 샘플 '새김' — 투명 바탕, 색 위에 겹친다(10-36)")]
        public Texture2D backPatternSample;
        public Texture2D fxSparkTexture;
        // fxGlowTexture(패 후광 그림)는 D40(10-49)에서 뺐다

        /// <summary>물체 데이터를 링에 복사(배열·세트는 새로 만들어 프리셋과 공유하지 않는다)</summary>
        public void ApplyItems(MahjongHalo c)
        {
            c.count = count;
            c.sharedMesh = sharedMesh;
            c.sharedMaterials = Copy(sharedMaterials);
            c.atlasFaceRect = atlasFaceRect;
            c.atlasColumns = atlasColumns;
            c.atlasRows = atlasRows;
            c.slotFaces = Copy(slotFaces);
            c.faceSets = new MahjongFaceSet[faceSets?.Length ?? 0];
            for (int i = 0; i < c.faceSets.Length; i++)
            {
                var f = faceSets[i];
                c.faceSets[i] = f == null ? null : new MahjongFaceSet
                {
                    name = f.name, nameJapanese = f.nameJapanese, nameKorean = f.nameKorean,
                    faces = Copy(f.faces), cycle = Copy(f.cycle), groups = Copy(f.groups),
                };
            }
            c.cycleSlots = new MahjongCycleSlot[cycleSlots?.Length ?? 0];
            for (int i = 0; i < c.cycleSlots.Length; i++)
            {
                var s = cycleSlots[i];
                c.cycleSlots[i] = s == null ? null : new MahjongCycleSlot { slot = s.slot, faces = Copy(s.faces) };
            }
            c.atlasBackCell = atlasBackCell;
            c.backSample = backSample;
            c.backPatternSample = backPatternSample;
            c.fxSparkTexture = fxSparkTexture;
        }

        static T[] Copy<T>(T[] a) => a == null ? new T[0] : (T[])a.Clone();
    }
}
