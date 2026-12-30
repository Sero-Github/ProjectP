using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 모든 블록(스탯, 스킬, 액티브)이 공통으로 가지는 정보와 동작. 🧱 블록 문서 2장을 따른다.
// 종류마다 다른 정보와 규칙은 StatBlock, SkillBlock, ActiveSkillBlock이 가진다.
// 프리팹에는 붙이지 않으며, BlockManager가 빈 오브젝트에 종류에 맞는 클래스를 붙이고 Build로 조각을 조립한다.
public abstract class Block : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
{
    // 병합 조건 중 블록 종류에 따라 다른 조건이 맞지 않는 이유. 메시지 문구는 MergeResultSlot이 가진다.
    public enum MergeMismatch
    {
        None,               // 병합할 수 있다
        DifferentKind,      // 블록 종류(스탯, 스킬, 액티브)가 다르다
        DifferentStat,      // 스탯 블록끼리 스탯이 다르다
        DifferentElement,   // 스킬 블록끼리 속성이 다르다
        DifferentSkill,     // 스킬 블록끼리 스킬이 다르다
        NotMergeable,       // 병합할 수 없는 종류이다
    }

    // 조각 한 칸의 크기. 그리드마다 다른 칸 크기는 표시 배율로 맞춘다.
    public const float PieceUnit = 50f;
    // 같은 블록 안 조각 사이 점선의 두께(배율 적용 전)와 색. 바깥 실선(조각 프리팹, 1+1)보다 얇고 옅게 둔다.
    private const float InnerEdgeThickness = 1f;
    private static readonly Color InnerEdgeColor = new Color(0f, 0f, 0f, 0.45f);

    // 블록 종류 번호. 🧱 블록 문서의 블록 종류 순서를 따르며, 병합 블록은 0이다.
    private int blockId;
    // 이 블록이 병합된 횟수(합). 0이면 원본 블록이다. 최대 합은 BlockSettings의 maxMergeCount이다.
    [SerializeField, Min(0)] private int mergeCount;
    // 강화하지 않은(0강) 원본 점수. 🧱 블록 강화 4장의 "원본 점수(3합 0강)"이다.
    // 드롭 블록은 칸 수 × 칸당 점수이고, 병합하면 두 블록의 원본 점수를 더한다.
    [SerializeField, Min(0)] private int baseScore;
    // 강화 수치(강).
    [SerializeField, Min(0)] private int enhanceLevel;
    // 최종 블록 점수 = 원본 점수에 강화 공식을 적용한 값. SetScore에서 계산하며, 직접 고치지 않는다.
    [SerializeField, Min(0)] private int score;
    // 즐겨찾기. 즐겨찾기 블록은 분해할 수 없고 병합, 강화 재료로도 쓸 수 없으며, 창고에서 앞쪽에 정렬된다.
    // 칸이 아니라 블록에 붙는 값이므로 가방에 넣었다 빼도 유지된다.
    [SerializeField] private bool isFavorite;
    [SerializeField] private GameObject coreBlock;
    [SerializeField] private List<GameObject> pieces;

    // 어떤 블록이든 즐겨찾기가 바뀌면 호출된다. 창고 정렬과 저장 요청에 쓴다.
    public static event System.Action<Block> FavoriteChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        FavoriteChanged = null;
    }

    private RectTransform rectTransform;
    private Canvas rootCanvas;
    private Camera eventCamera;
    private Vector2 defaultSizeDelta;

    private Transform originalParent;
    private int originalSiblingIndex;
    private Vector2 originalAnchoredPosition;

    private IBlockDropTarget currentTarget;
    private IBlockDropTarget dragOrigin;

    public RectTransform RectTransform => rectTransform;
    public int BlockId => blockId;
    public int BaseScore => baseScore;
    public int EnhanceLevel => enhanceLevel;
    public int Score => score;
    public int PieceCount => pieces != null ? pieces.Count : 0;
    public int MergeCount => mergeCount;
    // 한 번이라도 병합했으면 병합 블록이며, 소모 블록으로 쓸 수 없다.
    public bool IsMerged => mergeCount > 0;
    public bool IsFavorite => isFavorite;
    public IBlockDropTarget CurrentTarget => currentTarget;

    // 코어 조각의 위치(블록 로컬 좌표, 배율 적용 전)와 월드 위치.
    public Vector2 CoreLocalPosition => ((RectTransform)coreBlock.transform).anchoredPosition;
    public Vector3 CoreWorldPosition => coreBlock.transform.position;

    public abstract BlockKind Kind { get; }
    // BlockSettings의 코어 색상 목록에서 이 블록이 쓸 색의 번호. 0은 스탯 블록 색, 1~7은 속성 색이다.
    public abstract int ColorIndex { get; }

    // 병합할 수 있는 종류인지. 액티브 블록은 병합할 수 없다. (🧱 블록 병합 3장)
    public virtual bool IsMergeable => true;

    // 이 블록(병합할 블록)에 material(소모 블록)을 병합할 때, 블록 종류에 따라 다른 조건이 맞는지 본다.
    // 소모 블록이 원본인지, 남은 병합 횟수, 인접 여부처럼 모든 블록에 같은 조건은 MergeResultSlot이 검사한다.
    public abstract MergeMismatch GetMergeMismatch(Block material);
    // 병합 결과 블록에 병합할 블록(source)의 종류별 정보를 복사한다. source는 이 블록과 같은 클래스이다.
    public abstract void CopyKindDataFrom(Block source);
    // 종류별 정보를 저장 정보에 쓰고, 저장 정보에서 읽는다. 공통 정보는 BlockSaveData와 BlockManager가 맡는다.
    public abstract void WriteKindData(BlockSaveData data);
    public abstract void ReadKindData(BlockSaveData data);

    private void Awake()
    {
        rectTransform = (RectTransform)transform;
        defaultSizeDelta = rectTransform.sizeDelta;
        RefreshRootCanvas();
    }

    private void OnTransformParentChanged()
    {
        RefreshRootCanvas();
    }

    // 블록 위에 마우스를 올리면 블록 설명 창을 띄운다. 조각에서 올라온 이벤트도 여기서 받는다.
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (eventData.dragging)
        {
            return;
        }

        BlockTooltip.Show(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        BlockTooltip.Hide(this);
    }

    private void OnDisable()
    {
        BlockTooltip.Hide(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        BlockTooltip.Hide(this);

        // 분해 화면에서는 창고 블록을 옮기지 않고, 드래그를 창고 스크롤로 넘긴다.
        if (currentTarget is Storage storage && storage.IsSelecting)
        {
            storage.ForwardDragToScroll(eventData);
            return;
        }

        // 비활성 계층으로 옮겨진 동안에는 OnTransformParentChanged를 받지 못했을 수 있다.
        RefreshRootCanvas();

        originalParent = transform.parent;
        originalSiblingIndex = transform.GetSiblingIndex();
        originalAnchoredPosition = rectTransform.anchoredPosition;

        dragOrigin = currentTarget;
        currentTarget = null;
        dragOrigin?.Detach(this);

        eventCamera = eventData.pressEventCamera;

        if (rootCanvas != null)
        {
            transform.SetParent(rootCanvas.transform, true);
            transform.SetAsLastSibling();
            ResetLayoutToCenter();
            SetDisplayScale(GetDragScale());
            MoveVisualCenterTo(eventData.position);
        }
    }

    // 드래그 중에는 지금 화면의 그리드(가방 또는 병합 슬롯) 칸과 같은 크기로 보여서,
    // 놓기 전에 들어갈 모양을 그대로 확인할 수 있게 한다.
    private float GetDragScale()
    {
        foreach (var target in BlockDropTargets.All)
        {
            if (target is BlockGrid grid && grid.isActiveAndEnabled && grid.CellSize > 0f)
            {
                return grid.CellSize / PieceUnit;
            }
        }

        return 1f;
    }

    // 블록 모양의 중심이 포인터 위치에 오도록 옮긴다.
    private void MoveVisualCenterTo(Vector2 screenPoint)
    {
        var canvasRect = (RectTransform)rootCanvas.transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, eventCamera, out Vector2 localPoint))
        {
            rectTransform.anchoredPosition = localPoint - GetVisualCenter() * rectTransform.localScale.x;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (rootCanvas == null)
        {
            return;
        }

        MoveVisualCenterTo(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        // TryAccept 안에서 대상 목록이 바뀔 수 있어 복사본으로 순회한다.
        var targets = new List<IBlockDropTarget>(BlockDropTargets.All);
        foreach (var target in targets)
        {
            if (target.TryAccept(this, eventData))
            {
                if (dragOrigin != null && dragOrigin != target)
                {
                    dragOrigin.Release(this);
                }
                return;
            }
        }

        if (dragOrigin != null)
        {
            dragOrigin.Restore(this);
            return;
        }

        transform.SetParent(originalParent, false);
        transform.SetSiblingIndex(originalSiblingIndex);
        rectTransform.anchoredPosition = originalAnchoredPosition;
    }

    public void SetBlockId(int id)
    {
        blockId = id;
    }

    public void SetMergeCount(int count)
    {
        mergeCount = Mathf.Max(0, count);
    }

    // 즐겨찾기를 켜고 끈다. 값이 바뀌었을 때만 FavoriteChanged를 호출한다.
    public void SetFavorite(bool favorite)
    {
        if (isFavorite == favorite)
        {
            return;
        }

        isFavorite = favorite;
        FavoriteChanged?.Invoke(this);
    }

    // 저장 파일에서 불러올 때 쓴다. 불러온 값은 정렬이나 저장 요청이 필요 없으므로 이벤트를 부르지 않는다.
    public void LoadFavorite(bool favorite)
    {
        isFavorite = favorite;
    }

    // 원본 점수와 강을 정하고, 1강당 증가율(%)로 최종 점수를 다시 계산한다.
    // 블록은 설정 에셋을 모르므로 증가율은 BlockManager가 BlockSettings에서 넘겨준다.
    public void SetScore(int blockBaseScore, int blockEnhanceLevel, int enhanceRatePercent)
    {
        baseScore = Mathf.Max(0, blockBaseScore);
        enhanceLevel = Mathf.Max(0, blockEnhanceLevel);
        score = BlockScore.Enhance(baseScore, enhanceLevel, enhanceRatePercent);
    }

    public void AttachTo(IBlockDropTarget target)
    {
        currentTarget = target;
    }

    // 블록 모양을 조각 프리팹으로 조립한다. 드롭, 병합, 불러오기 모두 이 방식으로 만든다.
    // cells는 좌상단이 (0,0)인 칸 좌표이며, coreCell은 그 중 코어 칸이다.
    public void Build(IReadOnlyList<Vector2Int> cells, Vector2Int coreCell, GameObject piecePrefab)
    {
        pieces = new List<GameObject>(cells.Count);

        defaultSizeDelta = new Vector2(PieceUnit, PieceUnit);
        rectTransform.sizeDelta = defaultSizeDelta;

        foreach (var cell in cells)
        {
            GameObject piece = Instantiate(piecePrefab, rectTransform);
            var pieceRect = (RectTransform)piece.transform;
            pieceRect.anchorMin = new Vector2(0.5f, 0.5f);
            pieceRect.anchorMax = new Vector2(0.5f, 0.5f);
            pieceRect.pivot = new Vector2(0.5f, 0.5f);
            pieceRect.sizeDelta = new Vector2(PieceUnit, PieceUnit);

            Vector2Int delta = cell - coreCell;
            pieceRect.anchoredPosition = new Vector2(delta.x * PieceUnit, -delta.y * PieceUnit);

            pieces.Add(piece);
            if (cell == coreCell)
            {
                coreBlock = piece;
            }
        }

        BuildInnerEdges(cells, coreCell);
    }

    // 같은 블록의 조각끼리 맞닿은 변은 실선 테두리 대신 얇은 점선으로 그린다.
    // 바깥 변의 실선은 그대로 두어, 실선은 블록 경계, 점선은 같은 블록 안의 칸 구분으로 읽히게 한다.
    // pieces는 cells와 같은 순서로 만들어져 있어야 한다.
    private void BuildInnerEdges(IReadOnlyList<Vector2Int> cells, Vector2Int coreCell)
    {
        var cellSet = new HashSet<Vector2Int>(cells);

        // 1. 이웃 조각과 맞닿은 변은 fill을 칸 끝까지 늘려 프리팹의 실선(outline)을 가린다.
        for (int i = 0; i < cells.Count; i++)
        {
            RectTransform fill = FindFill(pieces[i]);
            if (fill == null)
            {
                continue;
            }

            Vector2Int cell = cells[i];
            Vector2 offsetMin = fill.offsetMin;
            Vector2 offsetMax = fill.offsetMax;

            // 칸 좌표는 아래쪽이 +y이고, UI 좌표는 위쪽이 +y이다.
            if (cellSet.Contains(cell + Vector2Int.left)) offsetMin.x = 0f;
            if (cellSet.Contains(cell + Vector2Int.right)) offsetMax.x = 0f;
            if (cellSet.Contains(cell + Vector2Int.down)) offsetMax.y = 0f;
            if (cellSet.Contains(cell + Vector2Int.up)) offsetMin.y = 0f;

            fill.offsetMin = offsetMin;
            fill.offsetMax = offsetMax;
        }

        // 2. 점선은 조각들보다 뒤(위)에 그려지도록 별도 오브젝트에 모은다.
        //    조각의 자식으로 두면 뒤에 만들어진 이웃 조각의 fill에 반쯤 가려진다.
        //    같은 변을 두 번 그리지 않도록 오른쪽, 아래쪽 이웃에 대해서만 만든다.
        RectTransform lines = null;
        foreach (var cell in cells)
        {
            Vector2 delta = cell - coreCell;

            if (cellSet.Contains(cell + Vector2Int.right))
            {
                if (lines == null) lines = CreateInnerEdgeRoot();
                CreateInnerEdgeLine(lines, DashedLineSprite.Vertical,
                    new Vector2((delta.x + 0.5f) * PieceUnit, -delta.y * PieceUnit),
                    new Vector2(InnerEdgeThickness, PieceUnit));
            }

            if (cellSet.Contains(cell + Vector2Int.up))
            {
                if (lines == null) lines = CreateInnerEdgeRoot();
                CreateInnerEdgeLine(lines, DashedLineSprite.Horizontal,
                    new Vector2(delta.x * PieceUnit, -(delta.y + 0.5f) * PieceUnit),
                    new Vector2(PieceUnit, InnerEdgeThickness));
            }
        }
    }

    // ApplyColor와 같은 기준으로, 조각 안에서 이름에 "fill"이 들어간 이미지를 찾는다.
    private static RectTransform FindFill(GameObject piece)
    {
        if (piece == null)
        {
            return null;
        }

        foreach (var image in piece.GetComponentsInChildren<Image>(true))
        {
            if (image.name.Contains("fill"))
            {
                return image.rectTransform;
            }
        }

        return null;
    }

    private RectTransform CreateInnerEdgeRoot()
    {
        var go = new GameObject("Inner edges", typeof(RectTransform));
        go.layer = gameObject.layer;

        var rect = (RectTransform)go.transform;
        rect.SetParent(rectTransform, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    private static void CreateInnerEdgeLine(RectTransform parent, Sprite sprite, Vector2 position, Vector2 size)
    {
        var go = new GameObject("Inner edge", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;

        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Tiled;
        image.color = InnerEdgeColor;
        image.raycastTarget = false;
    }

    public void ApplyColor(Color color)
    {
        if (pieces == null)
        {
            return;
        }

        foreach (var piece in pieces)
        {
            if (piece == null)
            {
                continue;
            }

            foreach (var image in piece.GetComponentsInChildren<Image>(true))
            {
                if (image.name.Contains("fill"))
                {
                    image.color = color;
                }
            }
        }
    }

    private void RefreshRootCanvas()
    {
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
    }

    // 코어 칸을 (0,0)으로 하는 각 조각의 칸 오프셋. y는 아래쪽이 +이다.
    public IReadOnlyList<Vector2Int> GetPieceOffsets()
    {
        var offsets = new List<Vector2Int>(pieces.Count);
        Vector2 corePosition = ((RectTransform)coreBlock.transform).anchoredPosition;

        foreach (var piece in pieces)
        {
            Vector2 piecePosition = ((RectTransform)piece.transform).anchoredPosition;
            Vector2 delta = piecePosition - corePosition;

            int dx = Mathf.RoundToInt(delta.x / PieceUnit);
            int dy = Mathf.RoundToInt(-delta.y / PieceUnit);

            offsets.Add(new Vector2Int(dx, dy));
        }

        return offsets;
    }

    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public Vector2 GetFootprintSize()
    // {
    //     var offsets = GetPieceOffsets();
    //
    //     if (offsets.Count == 0)
    //     {
    //         return new Vector2(PieceUnit, PieceUnit);
    //     }
    //
    //     int minX = int.MaxValue, maxX = int.MinValue;
    //     int minY = int.MaxValue, maxY = int.MinValue;
    //
    //     foreach (var offset in offsets)
    //     {
    //         minX = Mathf.Min(minX, offset.x);
    //         maxX = Mathf.Max(maxX, offset.x);
    //         minY = Mathf.Min(minY, offset.y);
    //         maxY = Mathf.Max(maxY, offset.y);
    //     }
    //
    //     float width = (maxX - minX + 1) * PieceUnit;
    //     float height = (maxY - minY + 1) * PieceUnit;
    //     return new Vector2(width, height);
    // }

    public void SetDisplayScale(float scale)
    {
        rectTransform.localScale = new Vector3(scale, scale, 1f);
    }

    // 조각 이미지의 raycast를 끄면 드래그할 수 없는 표시 전용 블록이 된다.
    public void SetInteractable(bool interactable)
    {
        foreach (var image in GetComponentsInChildren<Image>(true))
        {
            image.raycastTarget = interactable;
        }
    }

    // 조각들이 그리는 경계 박스의 중심(블록 로컬 좌표, 배율 적용 전).
    // 코어가 모양의 중앙에 있지 않은 블록을 슬롯 가운데에 맞출 때 쓴다.
    public Vector2 GetVisualCenter()
    {
        if (pieces == null || pieces.Count == 0)
        {
            return Vector2.zero;
        }

        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;

        foreach (var piece in pieces)
        {
            Vector2 piecePosition = ((RectTransform)piece.transform).anchoredPosition;

            minX = Mathf.Min(minX, piecePosition.x);
            maxX = Mathf.Max(maxX, piecePosition.x);
            minY = Mathf.Min(minY, piecePosition.y);
            maxY = Mathf.Max(maxY, piecePosition.y);
        }

        return new Vector2((minX + maxX) / 2f, (minY + maxY) / 2f);
    }

    // BlockGrid와 창고 슬롯의 anchoredPosition 계산(anchorMin=anchorMax=pivot=0.5 가정)과 맞추기 위해
    // anchor/pivot/sizeDelta를 중앙 기준 기본값으로 되돌린다.
    public void ResetLayoutToCenter()
    {
        Vector3 worldPosition = rectTransform.position;

        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.sizeDelta = defaultSizeDelta;

        rectTransform.position = worldPosition;
    }
}