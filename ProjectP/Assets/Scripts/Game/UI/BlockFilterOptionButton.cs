using UnityEngine;
using UnityEngine.UI;

// 필터 창의 조건 버튼(속성 색, 스킬, 타격 우선순위, 스탯). 누를 때마다 창고 필터의 조건 하나를 켜고 끈다.
// - 켜져 있으면 버튼 위에 빗금 세 줄을 보여 준다.
// - 속성 버튼과 스탯 블록 버튼은 블록과 같은 색(BlockSettings의 코어 색상)으로 칠한다. 다른 버튼은 씬에 정한 색을 그대로 쓴다.
public class BlockFilterOptionButton : MonoBehaviour
{
    [SerializeField] private Storage storage;
    [SerializeField] private BlockFilterGroup group;
    [Tooltip("묶음에 맞는 enum 번호. Element 1~7(0은 스탯 블록), SkillType 1~3, TargetPriority 0~2, StatType 1~15, 2 제외(속성 공격력은 5 하나로 묶음)")]
    [SerializeField] private int value;
    [Tooltip("버튼 안쪽 바탕. 속성 버튼이면 속성 색으로 칠합니다.")]
    [SerializeField] private Image fill;
    [Tooltip("조건이 켜져 있을 때 보이는 빗금")]
    [SerializeField] private GameObject hatch;

    private void OnEnable()
    {
        storage.Filter.Changed += Refresh;

        if (group == BlockFilterGroup.Element && BlockManager.Instance != null)
        {
            fill.color = BlockManager.Instance.GetColorForCore(value);
        }

        Refresh();
    }

    private void OnDisable()
    {
        storage.Filter.Changed -= Refresh;
    }

    // 버튼 OnClick에 연결한다.
    public void OnClick()
    {
        storage.Filter.Toggle(group, value);
    }

    private void Refresh()
    {
        hatch.SetActive(storage.Filter.IsOn(group, value));
    }
}
