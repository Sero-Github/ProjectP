using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectP.Game
{
    // ESC 키로 일시정지 메뉴(반투명 검은 화면 + 버튼)를 열고 닫는다.
    // 팝업이나 설정 창이 열려 있으면 ESC는 맨 위에 있는 것부터 하나씩 닫는다.
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private SettingsPanel settingsPanel;
        [SerializeField] private ConfirmPopup confirmPopup;
        [SerializeField] private MessagePopup messagePopup;

        public bool IsPaused => pausePanel != null && pausePanel.activeSelf;

        private void Start()
        {
            SetPaused(false);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                OnEscape();
            }
        }

        private void OnEscape()
        {
            if (messagePopup != null && messagePopup.IsOpen)
            {
                messagePopup.OnClickOk();
            }
            else if (confirmPopup != null && confirmPopup.IsOpen)
            {
                confirmPopup.OnClickNo();
            }
            else if (settingsPanel != null && settingsPanel.IsOpen)
            {
                settingsPanel.Close();
            }
            else
            {
                SetPaused(!IsPaused);
            }
        }

        // [돌아가기] 검은 화면 해제
        public void OnResume()
        {
            SetPaused(false);
        }

        // [설정] 설정 창 열기. 닫으면 일시정지 메뉴로 돌아온다.
        public void OnOpenSettings()
        {
            if (settingsPanel != null)
            {
                settingsPanel.Open();
            }
        }

        // [게임종료]
        public void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetPaused(bool paused)
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(paused);
            }
        }
    }
}
