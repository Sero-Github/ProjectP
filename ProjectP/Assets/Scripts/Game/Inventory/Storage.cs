using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 창고(인벤토리). ScrollRect의 Content에 붙인다. 🎒 인벤토리 문서를 따른다.
// 블록마다 슬롯(StorageSlot)을 하나씩 만들어 가로 columns칸 격자로 배치하고, 행 수에 맞춰 Content 높이를 늘린다.
// - 최대 칸(Capacity)은 새로 얻는 블록에만 적용한다. 창고가 가득 차 있으면 드롭 블록은 BlockDropper가 자동 분해한다.
//   가방이나 병합 칸에서 되돌리는 블록, 저장 파일에서 불러온 블록, 제작한 블록은 최대 칸을 넘어도 받는다. 이미 가진 블록을 임의로 없애지 않기 위해서다.
//   이때는 플레이어가 직접 분해해 칸에 여유가 생길 때까지 드롭 블록이 자동 분해된다.
// - 분해 화면에서는 선택 모드가 된다. 블록을 드래그로 옮기는 대신 슬롯을 클릭해 분해할 블록을 고르고, 드래그는 스크롤로 넘긴다.
//   즐겨찾기 블록은 분해할 수 없으므로 선택 모드에서 잠긴 색으로 보인다. 선택을 막는 것은 BlockDisassemblePanel이 맡는다.
// - 즐겨찾기 블록은 앞쪽에 모아 둔다. 즐겨찾기 블록끼리는 즐겨찾기한 순서, 나머지는 들어온 순서이다.
//   즐겨찾기를 켜면 즐겨찾기 묶음의 맨 뒤로, 끄면 즐겨찾기하지 않은 묶음의 맨 앞으로 바로 옮긴다.
// - 표시 필터를 걸면 조건에 맞는 블록의 슬롯만 보이고 앞으로 당겨 배치한다. 숨긴 블록도 보유 블록으로 센다. 두 필터는 함께 적용한다.
//   Filter: 플레이어가 필터 창에서 고른 조건(속성, 스킬, 타격 우선순위). 화면을 옮겨도 유지한다.
//   SetMaterialFilter: 병합 화면에서 병합할 블록 슬롯(MergeSlot)이 재료로 쓸 수 있는 블록만 보이도록 건다.
[RequireComponent(typeof(RectTransform))]
public class Storage : MonoBehaviour, IBlockDropTarget
{
    public static Storage Instance { get; private set; }

    [SerializeField] private int columns = 4;
    [SerializeField] private float slotLength = 135f;
    [SerializeField] private float spacing = 20f;
    [SerializeField] private float padding = 20f;
    [SerializeField] private float pieceDisplaySize = 30f;
    [SerializeField] private float slotOutlineThickness = 3f;
    [SerializeField] private Color slotOutlineColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] private Color slotFillColor = new Color(1f, 1f, 1f, 0.3f);

    [Header("최대 칸")]
    [Tooltip("기본 칸, 확장 1회당 칸, 확장 CSV")]
    [SerializeField] private StorageSettings settings;

    [Header("분해 선택")]
    [SerializeField] private Color selectedOutlineColor = new Color(0.86f, 0.27f, 0.27f, 1f);
    [SerializeField] private Color selectedFillColor = new Color(1f, 0.82f, 0.82f, 0.8f);
    [Tooltip("분해할 수 없는 즐겨찾기 블록 슬롯의 색")]
    [SerializeField] private Color lockedOutlineColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
    [SerializeField] private Color lockedFillColor = new Color(0.25f, 0.25f, 0.25f, 0.45f);

    [Header("즐겨찾기 별")]
    [SerializeField] private float starSize = 36f;
    [Tooltip("슬롯 오른쪽 위 모서리에서 별까지의 거리")]
    [SerializeField] private float starMargin = 6f;
    [Tooltip("즐겨찾기가 아닐 때(마우스를 올렸을 때) 별 테두리 색")]
    [SerializeField] private Color emptyStarOutlineColor = new Color(0.15f, 0.15f, 0.15f, 0.85f);
    [SerializeField] private Color favoriteStarFillColor = new Color(1f, 0.8f, 0.15f, 1f);
    [SerializeField] private Color favoriteStarOutlineColor = new Color(0.73f, 0.46f, 0.09f, 1f);

    private RectTransform dropArea;
    private ScrollRect scrollRect;

    private RectTransform rectTransform;
    private readonly List<StorageSlot> slots = new List<StorageSlot>();
    private readonly Dictionary<Block, StorageSlot> slotByBlock = new Dictionary<Block, StorageSlot>();

    private Block detachedBlock;
    // 병합 재료 필터. null이면 걸지 않는다.
    private Predicate<Block> materialFilter;

    // 블록이 들어오거나 빠질 때 호출된다.
    public event Action BlocksChanged;
    // 블록이 창고를 떠났을 때(다른 곳으로 옮기거나 분해) 호출된다.
    public event Action<Block> BlockRemoved;
    // 선택 모드에서 블록이 든 슬롯을 클릭했을 때 호출된다.
    public event Action<Block> BlockClicked;
    // 보이는 블록이 바뀌었을 수 있을 때(필터, 블록 추가·제거, 정렬) 호출된다.
    public event Action ShownChanged;

    public RectTransform RectTransform => rectTransform;
    public int BlockCount => slots.Count;
    // 필터에 걸리지 않고 보이는 블록 수. 드래그로 꺼낸 블록의 빈 슬롯도 센다.
    public int ShownCount { get; private set; }
    // 플레이어가 고른 필터. 창고가 초기화되기 전에도 쓸 수 있다.
    public BlockFilter Filter { get; } = new BlockFilter();
    // 설정 에셋이 없을 때 쓰는 기본 칸. 🎒 인벤토리 2장 기준 50칸이다.
    public const int DefaultCapacity = 50;

    // 최대 칸 = 기본 칸 + 확장 1회당 칸 × 확장 횟수.
    public int Capacity
    {
        get
        {
            if (settings == null)
            {
                return DefaultCapacity;
            }

            long capacity = settings.BaseCapacity + (long)settings.SlotsPerExpansion * ExpansionCount;
            return capacity > int.MaxValue ? int.MaxValue : (int)capacity;
        }
    }

    // 적용 중인 확장 횟수. 저장된 횟수가 CSV의 최대 확장 횟수보다 크면(CSV 변경 등) 최대 확장 횟수까지만 쓴다.
    public int ExpansionCount => Mathf.Min(InventoryExpansion.Count, MaxExpansions);
    public int MaxExpansions => settings != null ? settings.Expansions.MaxExpansions : 0;
    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public bool IsMaxExpanded => ExpansionCount >= MaxExpansions;
    // 다음 확장의 필요 큐브. 더 확장할 수 없으면 -1이다.
    public int NextExpansionCost => settings != null && settings.Expansions.TryGetCost(ExpansionCount + 1, out int cubes) ? cubes : -1;
    public int SlotsPerExpansion => settings != null ? settings.SlotsPerExpansion : 0;
    public bool CanExpand => NextExpansionCost >= 0 && CubeWallet.CanAfford(NextExpansionCost);

    // 보유 블록 수. 최대 칸과 비교하는 개수로, 창고 슬롯, 가방, 병합 칸에 있는 블록을 모두 센다. (🎒 인벤토리 2장)
    // 병합 칸을 빼고 세면 병합 칸에 올린 사이 드롭으로 창고가 차서, 병합 칸의 블록이 돌아올 자리가 없어진다.
    public int HeldCount => BlockCount + BackpackBlockCount + MergeSlotBlockCount;
    public int BackpackBlockCount => Backpack.TotalHeldBlockCount;
    public int MergeSlotBlockCount => MergeSlot.TotalHeldBlockCount;
    // 가득 차 있으면 드롭 블록을 자동 분해한다. 불러온 블록 때문에 최대 칸을 넘은 상태도 가득 찬 것으로 본다.
    public bool IsFull => HeldCount >= Capacity;

    // 큐브를 써서 인벤토리를 한 번 확장한다. 최대로 확장했거나 큐브가 모자라면 아무것도 바꾸지 않고 false를 반환한다.
    // 큐브가 줄면 RoundManager가 저장한다.
    public bool TryExpand()
    {
        int cost = NextExpansionCost;
        if (cost < 0 || !CubeWallet.CanAfford(cost))
        {
            return false;
        }

        // 저장된 횟수가 최대를 넘어 잘려 있던 경우에도 적용 중인 횟수 + 1로 맞춘다.
        InventoryExpansion.Load(ExpansionCount);
        InventoryExpansion.Increase();
        CubeWallet.TrySpend(cost);
        return true;
    }
    public bool IsSelecting { get; private set; }

    // 슬롯 순서대로의 블록 목록. 드래그 중이라 슬롯에서 빠져 있는 블록도 포함한다.
    public List<Block> GetBlocks()
    {
        var blocks = new List<Block>(slots.Count);
        foreach (var slot in slots)
        {
            if (slot.Block != null)
            {
                blocks.Add(slot.Block);
            }
        }

        return blocks;
    }

    // 필터에 걸리지 않고 지금 보이는 블록 목록.
    public List<Block> GetShownBlocks()
    {
        var blocks = GetBlocks();
        blocks.RemoveAll(block => !IsShown(block));
        return blocks;
    }

    private void Awake()
    {
        Instance = this;
        EnsureInitialized();
        Relayout();
    }

    // 인벤토리 패널이 꺼져 있으면 Awake가 아직 불리지 않았을 수 있어,
    // 그 상태에서 AddBlock이 호출돼도 동작하도록 초기화를 따로 둔다.
    private void EnsureInitialized()
    {
        if (rectTransform != null)
        {
            return;
        }

        rectTransform = (RectTransform)transform;
        scrollRect = GetComponentInParent<ScrollRect>(true);
        // 인벤토리 패널이 꺼져 있어도 즐겨찾기 정렬이 맞도록, 켜고 끄는 것과 관계없이 구독한다.
        Block.FavoriteChanged += OnBlockFavoriteChanged;
        Filter.Changed += OnFilterChanged;

        if (dropArea == null)
        {
            dropArea = scrollRect != null ? (RectTransform)scrollRect.transform : rectTransform;
        }
    }

    private void OnDestroy()
    {
        Block.FavoriteChanged -= OnBlockFavoriteChanged;
        Filter.Changed -= OnFilterChanged;
    }

    private void OnEnable()
    {
        BlockDropTargets.Register(this);
    }

    private void OnDisable()
    {
        BlockDropTargets.Unregister(this);
    }

    private void Start()
    {
        // 씬에 미리 배치해 둔 블록도 슬롯으로 옮긴다.
        var initialBlocks = new List<Block>();
        for (int i = 0; i < rectTransform.childCount; i++)
        {
            var block = rectTransform.GetChild(i).GetComponent<Block>();
            if (block != null)
            {
                initialBlocks.Add(block);
            }
        }

        foreach (var block in initialBlocks)
        {
            AddBlock(block);
        }
    }

    public bool ContainsScreenPoint(Vector2 screenPoint, Camera camera)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(dropArea, screenPoint, camera);
    }

    // 최대 칸과 관계없이 블록을 넣는다. 드롭 블록의 최대 칸 검사는 BlockDropper가 맡는다.
    // 즐겨찾기 블록(가방에서 되돌아오거나 저장 파일에서 불러온 블록)은 즐겨찾기 묶음의 맨 뒤, 나머지는 맨 뒤에 넣는다.
    // 저장 파일에는 슬롯 순서대로 저장하므로, 불러올 때도 즐겨찾기한 순서가 그대로 유지된다.
    public void AddBlock(Block block)
    {
        EnsureInitialized();

        StorageSlot slot = CreateSlot();
        slots.Insert(block.IsFavorite ? CountFavoriteSlots() : slots.Count, slot);
        slotByBlock[block] = slot;
        slot.Block = block;

        PutInSlot(block, slot);
        ApplySlotColors(slot);
        Relayout();
        BlocksChanged?.Invoke();
    }

    // 블록의 슬롯을 없애고 남은 슬롯을 앞으로 당긴다. 블록 자체의 처리(이동/파괴)는 호출자가 맡는다.
    public void RemoveBlock(Block block)
    {
        if (!slotByBlock.TryGetValue(block, out StorageSlot slot))
        {
            return;
        }

        if (block.transform.parent == slot.transform)
        {
            block.transform.SetParent(rectTransform, false);
        }

        slotByBlock.Remove(block);
        slots.Remove(slot);
        Destroy(slot.gameObject);

        if (detachedBlock == block)
        {
            detachedBlock = null;
        }

        Relayout();
        BlockRemoved?.Invoke(block);
        BlocksChanged?.Invoke();
    }

    // 선택 모드를 켜고 끈다. 끄면 선택 표시를 모두 지운다. 선택 목록은 BlockDisassemblePanel이 가진다.
    public void SetSelecting(bool selecting)
    {
        IsSelecting = selecting;

        foreach (var slot in slots)
        {
            if (!selecting)
            {
                slot.Selected = false;
            }

            ApplySlotColors(slot);
        }
    }

    public void SetSelected(Block block, bool selected)
    {
        if (block == null || !slotByBlock.TryGetValue(block, out StorageSlot slot))
        {
            return;
        }

        slot.Selected = selected;
        ApplySlotColors(slot);
    }

    // 선택 모드의 즐겨찾기 블록은 잠긴 색, 선택한 블록은 선택 색, 그 밖에는 기본 색이다.
    private void ApplySlotColors(StorageSlot slot)
    {
        if (IsSelecting && slot.Block != null && slot.Block.IsFavorite)
        {
            slot.SetColors(lockedOutlineColor, lockedFillColor);
        }
        else if (slot.Selected)
        {
            slot.SetColors(selectedOutlineColor, selectedFillColor);
        }
        else
        {
            slot.SetColors(slotOutlineColor, slotFillColor);
        }
    }

    // 즐겨찾기가 바뀐 블록의 슬롯을 옮긴다. 슬롯을 뺀 뒤 남은 즐겨찾기 슬롯 수가 곧 넣을 자리이다.
    // 켰으면 즐겨찾기 묶음의 맨 뒤(즐겨찾기한 순서), 껐으면 즐겨찾기하지 않은 묶음의 맨 앞이 된다.
    private void OnBlockFavoriteChanged(Block block)
    {
        if (block == null || !slotByBlock.TryGetValue(block, out StorageSlot slot))
        {
            return;
        }

        slots.Remove(slot);
        slots.Insert(CountFavoriteSlots(), slot);

        slot.RefreshStar();
        ApplySlotColors(slot);
        Relayout();
    }

    private int CountFavoriteSlots()
    {
        int count = 0;
        foreach (var slot in slots)
        {
            if (slot.Block != null && slot.Block.IsFavorite)
            {
                count++;
            }
        }

        return count;
    }

    public void NotifySlotClicked(StorageSlot slot)
    {
        if (IsSelecting && slot.Block != null)
        {
            BlockClicked?.Invoke(slot.Block);
        }
    }

    // 선택 모드에서 블록을 드래그하면 블록을 옮기지 않고 창고를 스크롤한다. Block.OnBeginDrag에서 부른다.
    // 드래그 대상을 ScrollRect로 바꾸면 이후 드래그 이벤트는 ScrollRect가 받는다.
    public void ForwardDragToScroll(PointerEventData eventData)
    {
        if (scrollRect == null)
        {
            eventData.pointerDrag = null;
            return;
        }

        GameObject target = scrollRect.gameObject;
        eventData.pointerDrag = target;
        ExecuteEvents.Execute(target, eventData, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(target, eventData, ExecuteEvents.beginDragHandler);
    }

    private void PutInSlot(Block block, StorageSlot slot)
    {
        block.transform.SetParent(slot.transform, false);
        block.ResetLayoutToCenter();

        float scale = pieceDisplaySize / Block.PieceUnit;
        block.SetDisplayScale(scale);
        block.RectTransform.anchoredPosition = -block.GetVisualCenter() * scale;

        block.AttachTo(this);

        slot.SetBlockDetached(false);
        slot.BringStarToFront();
    }

    private StorageSlot CreateSlot()
    {
        var go = new GameObject("Slot", typeof(RectTransform), typeof(Image), typeof(StorageSlot));
        var slotRect = (RectTransform)go.transform;
        slotRect.SetParent(rectTransform, false);
        slotRect.anchorMin = new Vector2(0f, 1f);
        slotRect.anchorMax = new Vector2(0f, 1f);
        slotRect.pivot = new Vector2(0f, 1f);
        slotRect.sizeDelta = new Vector2(slotLength, slotLength);

        // 블록 사이 여백을 눌러도 슬롯 클릭이 되도록 테두리 이미지는 raycast를 받는다.
        var outline = go.GetComponent<Image>();
        outline.color = slotOutlineColor;
        outline.raycastTarget = true;

        var fillGo = new GameObject("fill", typeof(RectTransform), typeof(Image));
        var fillRect = (RectTransform)fillGo.transform;
        fillRect.SetParent(slotRect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = new Vector2(-slotOutlineThickness * 2f, -slotOutlineThickness * 2f);

        var fill = fillGo.GetComponent<Image>();
        fill.color = slotFillColor;
        fill.raycastTarget = false;

        var slot = go.GetComponent<StorageSlot>();
        FavoriteStar star = FavoriteStar.Create(slot, starSize, starMargin,
            emptyStarOutlineColor, favoriteStarFillColor, favoriteStarOutlineColor);
        slot.Initialize(this, outline, fill, star);
        return slot;
    }

    // 병합 재료 필터를 바꾼다. null이면 해제한다.
    public void SetMaterialFilter(Predicate<Block> newFilter)
    {
        EnsureInitialized();

        materialFilter = newFilter;
        OnFilterChanged();
    }

    // 보이는 블록이 바뀌므로 스크롤을 맨 위로 올린다.
    private void OnFilterChanged()
    {
        Relayout();

        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    // 드래그로 꺼낸 블록의 슬롯은 드롭에 실패하면 돌아와야 하므로 필터와 관계없이 보인다.
    private bool IsShown(Block block)
    {
        return block == null || block == detachedBlock
            || (Filter.Matches(block) && (materialFilter == null || materialFilter(block)));
    }

    // 보이는 슬롯만 순서대로 가로 columns칸씩 배치하고, 행 수에 맞춰 Content 높이를 조정한다.
    private void Relayout()
    {
        int shownCount = 0;
        foreach (var slot in slots)
        {
            bool shown = IsShown(slot.Block);
            if (slot.gameObject.activeSelf != shown)
            {
                slot.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                continue;
            }

            int column = shownCount % columns;
            int row = shownCount / columns;

            slot.RectTransform.anchoredPosition = new Vector2(
                padding + column * (slotLength + spacing),
                -(padding + row * (slotLength + spacing)));
            shownCount++;
        }

        int rowCount = Mathf.CeilToInt(shownCount / (float)columns);
        float height = padding * 2f + rowCount * slotLength + Mathf.Max(0, rowCount - 1) * spacing;

        rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, height);

        ShownCount = shownCount;
        ShownChanged?.Invoke();
    }

    public bool TryAccept(Block block, PointerEventData eventData)
    {
        if (!ContainsScreenPoint(eventData.position, eventData.pressEventCamera))
        {
            return false;
        }

        // 창고에서 꺼낸 블록을 다시 창고에 놓으면 원래 슬롯으로 돌려보낸다.
        if (block == detachedBlock)
        {
            Restore(block);
            return true;
        }

        AddBlock(block);
        return true;
    }

    // 드래그 중에는 빈 슬롯을 남겨둬서, 드롭에 실패하면 같은 자리로 돌아올 수 있게 한다.
    public void Detach(Block block)
    {
        detachedBlock = block;

        if (slotByBlock.TryGetValue(block, out StorageSlot slot))
        {
            slot.SetBlockDetached(true);
        }
    }

    public void Restore(Block block)
    {
        if (detachedBlock != block)
        {
            return;
        }

        if (slotByBlock.TryGetValue(block, out StorageSlot slot))
        {
            PutInSlot(block, slot);
        }

        detachedBlock = null;

        // 드래그하는 동안 필터가 바뀌었을 수 있어, 돌아온 블록의 슬롯도 필터에 맞춘다.
        Relayout();
    }

    public void Release(Block block)
    {
        RemoveBlock(block);
    }
}
