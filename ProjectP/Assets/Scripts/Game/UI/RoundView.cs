using System.Collections;
using TMPro;
using UnityEngine;

// 현재 스테이지와 라운드를 "스테이지 - 라운드" 형식으로 보여준다. (Ex. 1 - 1)
// 라운드가 시작될 때마다(다음 라운드로 넘어갔을 때, 패배해 라운드를 다시 시작할 때) 잠깐 보였다가
// 글자의 알파값을 줄여 fadeDuration초에 걸쳐 천천히 사라진다.
public class RoundView : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [Tooltip("완전히 보이는 시간(초)")]
    [Min(0f)]
    [SerializeField] private float holdDuration = 1f;
    [Tooltip("사라지는 데 걸리는 시간(초)")]
    [Min(0f)]
    [SerializeField] private float fadeDuration = 2f;

    private Coroutine fade;

    private void Awake()
    {
        // 첫 라운드가 시작되기 전에는 보이지 않게 한다.
        if (text != null)
        {
            text.alpha = 0f;
        }
    }

    private void OnEnable()
    {
        RoundManager.RoundStarted += Refresh;
    }

    private void OnDisable()
    {
        RoundManager.RoundStarted -= Refresh;
        fade = null;
        if (text != null)
        {
            text.alpha = 0f;
        }
    }

    private void Refresh(int stage, int round)
    {
        if (text == null)
        {
            return;
        }

        text.text = $"{stage} - {round}";

        if (fade != null)
        {
            StopCoroutine(fade);
        }

        fade = StartCoroutine(ShowAndFade());
    }

    private IEnumerator ShowAndFade()
    {
        text.alpha = 1f;
        if (holdDuration > 0f)
        {
            yield return new WaitForSeconds(holdDuration);
        }

        for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
        {
            text.alpha = 1f - t / fadeDuration;
            yield return null;
        }

        text.alpha = 0f;
        fade = null;
    }
}
