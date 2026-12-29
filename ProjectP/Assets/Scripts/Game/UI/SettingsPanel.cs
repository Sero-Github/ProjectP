using UnityEngine;

// 설정 창. 일시정지 메뉴의 [설정]으로 연다. 패널 루트 오브젝트에 붙이고, 처음에는 꺼 둔다.
// 닫기, 초기화 버튼의 OnClick에 OnClickClose, OnClickReset을 연결한다.
public class SettingsPanel : MonoBehaviour
{
    [Tooltip("초기화 전에 띄울 확인 팝업")]
    [SerializeField] private ConfirmPopup confirmPopup;
    [Tooltip("초기화에 실패하면 띄울 안내 팝업")]
    [SerializeField] private MessagePopup messagePopup;

    public bool IsOpen => gameObject.activeSelf;

    public void Open()
    {
        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    public void OnClickClose()
    {
        Close();
    }

    // [초기화]: 되돌릴 수 없으므로 확인 팝업에서 [예]를 눌러야 모든 저장 데이터를 지운다.
    public void OnClickReset()
    {
        if (confirmPopup == null)
        {
            Debug.LogError($"{name}: 초기화 확인 팝업이 연결되지 않아 초기화하지 않았습니다.", this);
            return;
        }

        confirmPopup.Show(LocaleTable.Get("SYSTEM_RESET_CONFIRM"), ResetProgress);
    }

    // 성공하면 씬을 다시 불러오므로 안내 없이 첫 라운드가 시작된다.
    private void ResetProgress()
    {
        RoundManager round = RoundManager.Instance;
        bool reset = round != null && round.ResetProgress();
        if (!reset && messagePopup != null)
        {
            messagePopup.Show(LocaleTable.Get("SYSTEM_RESET_FAILED"));
        }
    }
}
