using System;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectP.Game
{
    // 인벤토리 화면 전환. 오른쪽 위 패널 자리에 가방, 병합, 분해, 제작 화면 중 하나를 띄운다.
    // 지금 띄운 화면의 버튼은 꺼서 누를 수 없게 한다. 분해·제작 화면은 아래 스킬 패널 자리까지 쓰므로 스킬 패널도 숨긴다.
    public class UIManager : MonoBehaviour
    {
        private enum InventoryScreen
        {
            Backpack,
            Merge,
            Disassemble,
            Craft,
        }

        public static UIManager Instance { get; private set; }

        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private GameObject backpackPanel;
        [SerializeField] private GameObject mergePanel;
        [SerializeField] private GameObject mergeButton;
        [SerializeField] private GameObject disassemblePanel;
        [SerializeField] private GameObject disassembleButton;
        [SerializeField] private GameObject craftPanel;
        [SerializeField] private GameObject craftButton;
        [Tooltip("분해·제작 화면에서는 숨기고, 그 패널이 이 자리까지 늘어난다.")]
        [SerializeField] private GameObject skillPanel;

        private void Awake()
        {
            Instance = this;
        }

        public void OnClickBackpack()
        {
            inventoryPanel.SetActive(true);
            Show(InventoryScreen.Backpack);
        }

        public void OnClickBack()
        {
            bool inSubScreen = mergePanel.activeInHierarchy
                || (disassemblePanel != null && disassemblePanel.activeInHierarchy)
                || (craftPanel != null && craftPanel.activeInHierarchy);

            if (inSubScreen)
            {
                Show(InventoryScreen.Backpack);
            }
            else
            {
                inventoryPanel.SetActive(false);
            }
        }

        public void OnClickMerge()
        {
            Show(InventoryScreen.Merge);
        }

        public void OnClickDisassemble()
        {
            Show(InventoryScreen.Disassemble);
        }

        public void OnClickCraft()
        {
            Show(InventoryScreen.Craft);
        }

        private void Show(InventoryScreen screen)
        {
            // 병합 화면을 끄기 전에 병합 칸의 블록을 창고로 돌려보낸다. 병합 화면이 아니었다면 돌려보낼 블록이 없다.
            if (screen != InventoryScreen.Merge)
            {
                MergeSlot.ReturnAllToStorage();
            }

            // 분해 화면이 꺼질 때 선택을 지우므로, 켜는 화면보다 먼저 끈다.
            if (disassemblePanel != null)
            {
                disassemblePanel.SetActive(screen == InventoryScreen.Disassemble);
            }

            if (craftPanel != null)
            {
                craftPanel.SetActive(screen == InventoryScreen.Craft);
            }

            mergePanel.SetActive(screen == InventoryScreen.Merge);
            backpackPanel.SetActive(screen == InventoryScreen.Backpack);
            if (skillPanel != null)
            {
                skillPanel.SetActive(screen != InventoryScreen.Disassemble && screen != InventoryScreen.Craft);
            }

            SetButtonInteractable(mergeButton, screen != InventoryScreen.Merge);
            SetButtonInteractable(disassembleButton, screen != InventoryScreen.Disassemble);
            SetButtonInteractable(craftButton, screen != InventoryScreen.Craft);
        }

        // 지금 화면을 여는 버튼은 숨기지 않고 꺼 둔다. 숨기면 왼쪽 버튼 줄에 빈자리가 생겨 어색하다.
        private static void SetButtonInteractable(GameObject buttonObject, bool interactable)
        {
            if (buttonObject == null)
            {
                return;
            }

            buttonObject.SetActive(true);
            if (buttonObject.TryGetComponent(out Button button))
            {
                button.interactable = interactable;
            }
        }
    }
}
