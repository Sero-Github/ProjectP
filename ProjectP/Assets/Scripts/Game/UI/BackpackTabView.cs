using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 가방 탭(가방 1, 가방 2, 가방 3). 📦 가방 3장 "여러 개의 탭으로 1번 가방, 2번 가방 등으로 이동"을 따른다.
// - 고른 탭의 가방만 켠다. 꺼진 가방은 드롭 대상에서 빠지므로 블록은 보이는 가방에만 놓인다.
// - 아직 해금되지 않은 가방의 탭은 꺼서 누를 수 없게 한다. 가방 레벨이 오르면 다시 확인한다.
// - 탭 버튼의 OnClick에는 SelectTab을 가방 번호(0부터) 인자로 연결한다.
public class BackpackTabView : MonoBehaviour
{
    // LocaleTable 서식. {0} 가방 번호(1부터)
    private const string TabLabelKey = "UI_BACKPACK_TAB";

    [Tooltip("가방 번호 순서(가방 1, 2, 3)")]
    [SerializeField] private Backpack[] backpacks;
    [Tooltip("가방 번호 순서의 탭 버튼")]
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private TMP_Text[] tabLabels;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = new Color(0.82f, 0.9f, 1f, 1f);

    private int current;

    // 미사용: 지금은 쓰는 곳이 없어 주석 처리함.
    // public int Current => current;

    private void OnEnable()
    {
        BackpackLevel.Changed += OnLevelChanged;
        Refresh();
    }

    private void OnDisable()
    {
        BackpackLevel.Changed -= OnLevelChanged;
    }

    // 탭 버튼 OnClick에 연결한다. 해금되지 않은 가방은 고르지 않는다.
    public void SelectTab(int index)
    {
        if (!IsUnlocked(index))
        {
            return;
        }

        current = index;
        Refresh();
    }

    private void OnLevelChanged(int level)
    {
        Refresh();
    }

    private bool IsUnlocked(int index)
    {
        if (backpacks == null || index < 0 || index >= backpacks.Length || backpacks[index] == null)
        {
            return false;
        }

        // 한 번도 켜지지 않은 가방은 아직 초기화 전이라 해금 크기가 없다. 먼저 초기화한다.
        backpacks[index].EnsureInitialized();
        return backpacks[index].IsUnlocked;
    }

    private void Refresh()
    {
        if (backpacks == null)
        {
            return;
        }

        if (!IsUnlocked(current))
        {
            current = 0;
        }

        for (int i = 0; i < backpacks.Length; i++)
        {
            bool unlocked = IsUnlocked(i);
            if (backpacks[i] != null)
            {
                backpacks[i].gameObject.SetActive(i == current);
            }

            if (tabButtons != null && i < tabButtons.Length && tabButtons[i] != null)
            {
                tabButtons[i].interactable = unlocked;
                if (tabButtons[i].targetGraphic != null)
                {
                    tabButtons[i].targetGraphic.color = i == current ? selectedColor : normalColor;
                }
            }

            if (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null)
            {
                tabLabels[i].text = LocaleTable.Format(TabLabelKey, i + 1);
            }
        }
    }
}
