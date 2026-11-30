using TMPro;
using UnityEngine;

// 가지고 있는 큐브 수를 보여준다. 💎 큐브 문서 1장의 "한 눈에 보이도록 표시"를 따른다.
public class CubeView : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [Tooltip("{0}에 큐브 수가 들어갑니다. N0은 천 단위 구분 기호를 넣습니다.")]
    [SerializeField] private string format = "큐브\n{0:N0}";

    private void OnEnable()
    {
        CubeWallet.Changed += Refresh;
        Refresh(CubeWallet.Amount);
    }

    private void OnDisable()
    {
        CubeWallet.Changed -= Refresh;
    }

    private void Refresh(int amount)
    {
        if (text != null)
        {
            text.text = string.Format(format, amount);
        }
    }
}
