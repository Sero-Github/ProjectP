using TMPro;
using UnityEngine;

// 확인 버튼 하나만 있는 안내 팝업. 팝업 루트 오브젝트에 붙이고, 처음에는 꺼 둔다.
// 확인 버튼의 OnClick에 OnClickOk를 연결한다. 생김새는 ConfirmPopup과 같은 틀을 쓴다.
public class MessagePopup : MonoBehaviour
{
    [SerializeField] private TMP_Text messageText;

    public bool IsOpen => gameObject.activeSelf;

    public void Show(string message)
    {
        if (messageText != null)
        {
            messageText.text = message;
        }

        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    public void OnClickOk()
    {
        Close();
    }
}
