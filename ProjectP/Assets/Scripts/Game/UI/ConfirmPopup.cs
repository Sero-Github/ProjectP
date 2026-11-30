using System;
using TMPro;
using UnityEngine;

// 예/아니오를 고르는 확인 팝업. 팝업 루트 오브젝트에 붙이고, 처음에는 꺼 둔다.
// 예, 아니오 버튼의 OnClick에 OnClickYes, OnClickNo를 연결한다.
public class ConfirmPopup : MonoBehaviour
{
    [SerializeField] private TMP_Text messageText;

    private Action onYes;
    private Action onNo;

    public bool IsOpen => gameObject.activeSelf;

    public void Show(string message, Action yes, Action no = null)
    {
        if (messageText != null)
        {
            messageText.text = message;
        }

        onYes = yes;
        onNo = no;
        gameObject.SetActive(true);
    }

    // 고르지 않고 닫는다. 콜백은 부르지 않는다.
    public void Close()
    {
        onYes = null;
        onNo = null;
        gameObject.SetActive(false);
    }

    public void OnClickYes()
    {
        Action callback = onYes;
        Close();
        callback?.Invoke();
    }

    public void OnClickNo()
    {
        Action callback = onNo;
        Close();
        callback?.Invoke();
    }
}
