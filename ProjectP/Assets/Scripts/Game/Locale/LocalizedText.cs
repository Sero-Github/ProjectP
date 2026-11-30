using TMPro;
using UnityEngine;

// 씬에 직접 적는 글자(버튼 이름, 제목 등)를 LocaleTable의 키로 채운다.
// 같은 오브젝트의 TMP_Text에 붙이고 key에 로케일 키를 적는다.
// 오브젝트가 켜질 때(씬 로드 포함)와 언어가 바뀔 때 글자를 바꾼다.
// 씬에 적혀 있는 글자는 에디터에서 보기 위한 것이며, 실행 중에는 표의 문구로 덮어쓴다.
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [Tooltip("LocaleTable.csv의 키 (예: UI_MERGE)")]
    [SerializeField] private string key;

    private TMP_Text text;

    public string Key
    {
        get => key;
        set
        {
            key = value;
            Refresh();
        }
    }

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        LocaleTable.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        LocaleTable.LanguageChanged -= Refresh;
    }

    public void Refresh()
    {
        if (text == null || string.IsNullOrEmpty(key))
        {
            return;
        }

        text.text = LocaleTable.Get(key);
    }
}
