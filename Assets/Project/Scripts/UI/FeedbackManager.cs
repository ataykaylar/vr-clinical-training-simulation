using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FeedbackManager : MonoBehaviour
{
    [Header("Connections")]
    [SerializeField] private GameObject notificationPanel;
    [SerializeField] private TMP_Text notificationText;
    [SerializeField] private Image statusIcon;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Icons")]
    [SerializeField] private Sprite successIcon;
    [SerializeField] private Sprite errorIcon;

    [Header("Timing")]
    [SerializeField] private float displayDuration = 3f;
    [SerializeField] private float fadeDuration = 0.2f;

    [Header("Colors")]
    [SerializeField]
    private Color successColor =
        new Color32(101, 220, 176, 255);

    [SerializeField]
    private Color errorColor =
        new Color32(241, 132, 132, 255);

    [SerializeField]
    private Color textColor =
        new Color32(241, 245, 249, 255);

    private Coroutine notificationCoroutine;

    private void Awake()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (notificationPanel != null)
            notificationPanel.SetActive(false);
    }

    public void ShowFeedback(
        string message,
        bool isCorrect)
    {
        if (!ExperimentConfig.ImmediateFeedbackEnabled)
        {
            return;
        }

        if (notificationPanel == null ||
            notificationText == null ||
            statusIcon == null ||
            canvasGroup == null)
        {
            Debug.LogWarning(
                "FeedbackManager: Inspector bağlantıları eksik.",
                this
            );

            return;
        }

        if (notificationCoroutine != null)
            StopCoroutine(notificationCoroutine);

        notificationText.text = message;
        notificationText.color = textColor;

        statusIcon.sprite = isCorrect
            ? successIcon
            : errorIcon;

        statusIcon.color = isCorrect
            ? successColor
            : errorColor;

        statusIcon.enabled = statusIcon.sprite != null;

        notificationPanel.SetActive(true);

        notificationCoroutine =
            StartCoroutine(NotificationRoutine());
    }

    private IEnumerator NotificationRoutine()
    {
        canvasGroup.alpha = 0f;

        yield return Fade(0f, 1f);

        yield return new WaitForSecondsRealtime(
            Mathf.Max(0f, displayDuration)
        );

        yield return Fade(1f, 0f);

        notificationPanel.SetActive(false);
        notificationCoroutine = null;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;

        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / fadeDuration
            );

            canvasGroup.alpha = Mathf.Lerp(
                from,
                to,
                progress
            );

            yield return null;
        }

        canvasGroup.alpha = to;
    }

    [ContextMenu("Test Success Feedback")]
    private void TestSuccess()
    {
        if (!Application.isPlaying)
            return;

        ShowFeedback(
            "Kanama miktarı doğru değerlendirildi.",
            true
        );
    }

    [ContextMenu("Test Error Feedback")]
    private void TestError()
    {
        if (!Application.isPlaying)
            return;

        ShowFeedback(
            "Tekrar değerlendiriniz.",
            false
        );
    }
}