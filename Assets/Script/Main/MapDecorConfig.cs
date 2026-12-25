using UnityEngine;

// 맵 환경 장식 설정 (Resources/MapDecorConfig). 분류별 스프라이트와 수치를 인스펙터에서 조정
// 스프라이트는 Forest_object 시트에서 잘라 둔 것 (Forest_object_0 ~ 60)
[CreateAssetMenu(fileName = "MapDecorConfig", menuName = "MonNyang/Map Decor Config")]
public class MapDecorConfig : ScriptableObject
{
    private static MapDecorConfig instance;

    public static MapDecorConfig Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<MapDecorConfig>("MapDecorConfig");
            }
            return instance;
        }
    }

    // 한 자리에 함께 자라는 묶음 (장면). 가운데 → 중심 풀 → 둘레 풀 순서로, 그림이 서로 겹치지 않게 바깥으로 채움
    [System.Serializable]
    public class Patch
    {
        public string name;
        [Min(0f)] public float weight = 1f;                  // 나올 비율
        public Sprite[] center;                              // 가운데 하나 (바위·통나무·뼈, 비우면 없음)
        public Sprite[] core;                                // 중심 풀 (같은 종류끼리)
        public Vector2Int coreCount = new Vector2Int(3, 6);
        public Sprite[] fringe;                              // 둘레에 섞이는 작은 풀·버섯
        public Vector2Int fringeCount = new Vector2Int(1, 3);
    }

    [Header("# 키 큰 장식 (플레이어·몬스터보다 위에 그림)")]
    public Sprite[] tree;            // 큰 나무 (비우면 씬에 있는 나무만)
    public Sprite[] rock;            // 바위
    public Sprite[] log;             // 쓰러진 통나무
    public Sprite[] bush;            // 키 큰 풀·고사리

    [Header("# 바닥 장식 (캐릭터·몬스터·보스가 위로 지나감)")]
    public Sprite[] smallPlant;      // 풀·꽃·큰 잎 풀·클로버
    public Sprite[] mushroom;        // 버섯
    public Sprite[] bones;           // 뼈·해골
    public Sprite[] randomScatter;   // 작은 돌
    public Sprite[] leaf;            // 낙엽 (나무·숲 가장자리 가까이에 더 많이)
    public Sprite[] tuft;            // 한 포기씩 나는 풀 (길가, 빈 들판)

    [Header("# 장면 (꽃밭·풀숲·바위 자리 …)")]
    public Patch[] patches;
    public Patch underTree;                                   // 나무 밑동 둘레
    public Patch forestEdge;                                  // 숲과 들판이 만나는 가장자리

    [Header("# 개수 (매 판 무작위 위치)")]
    [Min(0)] public int patchCount = 44;                      // 장면 수
    [Min(0)] public int edgeCount = 26;                       // 숲 가장자리 묶음 수
    [Min(0)] public int roadsideCount = 12;                   // 길가 풀 수
    [Min(0)] public int tuftCount = 30;                       // 들판에 한 포기씩
    [Min(0)] public int leafCount = 36;                       // 낙엽
    [Min(0)] public int stoneCount = 14;                      // 작은 돌
    [Min(0)] public int treeCount = 3;                        // 큰 나무 (tree에 그림이 있을 때만)
    [Min(1)] public int maxObjects = 600;

    [Header("# 배치")]
    [Min(1f)] public float patchSpacing = 9.5f;               // 장면 사이 평균 거리
    public Vector2 patchSpacingRange = new Vector2(0.75f, 1.35f);   // 우거진 구역 ~ 트인 구역의 거리 배율
    [Min(1f)] public float sameSpacing = 20f;                 // 같은 장면끼리 최소 거리
    [Min(1f)] public float patchReach = 4.5f;                 // 한 장면이 퍼지는 최대 반경
    [Range(0.4f, 1f)] public float patchFlatten = 0.75f;      // 위아래로 납작한 정도 (비스듬히 내려다보는 화면)
    public Vector2 plantGap = new Vector2(0f, 0.12f);      // 같은 장면 안 그림 사이 빈틈
    [Range(0.8f, 1.5f)] public float plantRoom = 1.12f;       // 둥근 풀끼리 확보하는 거리 (1 = 그림 타원이 막 닿는 거리)
    [Min(0f)] public float looseGap = 1.6f;                   // 한 포기 풀·낙엽·돌이 다른 장식과 떨어지는 거리
    [Min(0.5f)] public float edgeDepth = 2.2f;                // 숲 가장자리로 보는 폭
    [Range(0f, 1f)] public float leafNearTree = 0.75f;        // 낙엽 중 나무·숲 가까이에 떨어지는 비율
    [Min(0f)] public float spawnClearRadius = 3f;             // 시작 위치 주변 비우기
    public string campObjectName = "Center";                 // 가운데 캠프 오브젝트 이름 (이 주변은 식생을 놓지 않음)
    [Min(0f)] public float campClearRadius = 10f;             // 캠프 그림 영역 가운데에서 이 반경 안은 비우기
    [Min(0.001f)] public float noiseScale = 0.045f;           // 우거진 구역·트인 구역의 크기 (작을수록 큼)
    [Min(0f)] public float wallMargin = 0.6f;                 // 벽 안쪽 여유
    [Min(0f)] public float tilePad = 0.12f;                   // 길·캠프 바닥·꽃 타일과의 여유 (겹치면 타일에 네모나게 잘려 보임)
    public string[] roadTileNames = { "길", "path", "Path" };  // 길 타일 이름에 들어가는 말
    public string plantTileName = "TilePlant";               // 씬에 칸 맞춰 칠해 둔 꽃·풀 타일 이름 (시작할 때 조금씩 흩뜨림, 씬은 그대로)
    [Range(0f, 0.5f)] public float plantTileJitter = 0.38f;   // 그 타일을 옮기는 최대 거리 (칸 크기 대비)
    [Range(0f, 1f)] public float treeCanopyFrom = 0.26f;      // 나무 그림에서 이 높이부터 위는 잎이라 비움 (아래는 줄기 옆에 풀이 날 수 있음)

    [Header("# 크기 배율")]
    public Vector2 scaleRange = new Vector2(0.92f, 1.08f);   // 개체마다 조금씩 다르게
    [Range(0.5f, 1f)] public float fringeScale = 0.86f;       // 둘레로 갈수록 작아짐
    [Min(0.1f)] public float treeScale = 2.6f;
    [Min(0.1f)] public float bushScale = 1.6f;
    [Min(0.1f)] public float smallPlantScale = 1.4f;
    [Min(0.1f)] public float propScale = 1.6f;
    [Min(0.1f)] public float mushroomScale = 1.1f;
    [Min(0.1f)] public float boneScale = 1.4f;
    [Min(0.1f)] public float leafScale = 0.7f;
    [Min(0.1f)] public float stoneScale = 1.1f;

    [Header("# 그리는 순서")]
    public string decorLayer = "Tree 3";         // 키 큰 장식: 플레이어·몬스터보다 위 (기존 씬 나무와 같은 레이어)
    public int decorOrder = 0;                   // 이 값부터 아래(화면 아래쪽)에 있는 장식이 앞에 그려짐
    public string groundLayer = "ForeGround";    // 바닥 장식: 몬스터 레이어보다 아래, 경험치 구슬(0)보다 아래
    public int groundOrder = -1;

    [Header("# 앞뒤 정렬 (몬스터가 식생 뒤를 지날 때 식생이 앞에 보이게)")]
    public bool depthSort = true;
    [Min(0f)] public float standMinHeight = 0.8f;             // 풀·버섯 중 이 높이(월드) 이상만 몬스터 앞에 설 수 있음 (낮은 풀·낙엽·뼈는 항상 바닥)
    [Range(0f, 0.8f)] public float standBaseRate = 0.25f;     // 풀·버섯 밑동 높이 (그림 아래 끝에서, 그림 높이 대비). 몬스터 발이 이보다 위면 풀 뒤
    public string sceneTreeLayer = "Shadow";                  // 맵 안에 따로 서 있는 나무(씬에 배치)가 쓰는 층
    [Min(0f)] public float sceneTreeBasePad = 0.4f;           // 그 나무 그림 아래 끝에서 밑동까지
}
