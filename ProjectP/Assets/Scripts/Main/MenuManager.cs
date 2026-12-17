using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectP.Main
{
    public class MenuManager : MonoBehaviour
    {
        private string gameplaySceneName = "Game";
        [SerializeField] private GameObject settingsPanel;
        [Tooltip("초기화 전에 띄울 확인 팝업")]
        [SerializeField] private ConfirmPopup confirmPopup;
        [Tooltip("초기화 결과를 알릴 안내 팝업")]
        [SerializeField] private MessagePopup messagePopup;

        // 게임 시작
        public void OnStart()
        {
            SceneManager.LoadScene(gameplaySceneName);
        }

        // [설정] 패널 열기
        public void OnOpenSettings()
        {
            UIManager.Instance.Show(settingsPanel);
        }

        // [설정] 패널 닫기
        public void OnCloseSettings()
        {
            UIManager.Instance.Hide(settingsPanel);
        }

        // [설정] > [초기화]: 되돌릴 수 없으므로 확인 팝업에서 [예]를 눌러야 모든 저장 데이터를 지운다.
        public void OnReset()
        {
            if (confirmPopup == null)
            {
                Debug.LogError($"{name}: 초기화 확인 팝업이 연결되지 않아 초기화하지 않았습니다.", this);
                return;
            }

            confirmPopup.Show(LocaleTable.Get("SYSTEM_RESET_CONFIRM"), ResetSaveData);
        }

        private void ResetSaveData()
        {
            bool deleted = SaveSystem.DeleteAll();
            if (deleted)
            {
                Debug.Log($"설정 > 초기화: 저장 데이터를 삭제했습니다. ({SaveSystem.FilePath})");
            }

            if (messagePopup != null)
            {
                messagePopup.Show(LocaleTable.Get(deleted ? "SYSTEM_RESET_DONE" : "SYSTEM_RESET_FAILED"));
            }
        }

        // 게임 종료
        public void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
