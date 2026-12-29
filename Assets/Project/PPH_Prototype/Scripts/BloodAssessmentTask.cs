using TMPro;
using UnityEngine;

public class BloodAssessmentTask : MonoBehaviour
{
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private TaskMetricTracker metricTracker;
    [SerializeField] private FeedbackManager feedbackManager;

    private void Awake()
    {
        if (metricTracker == null)
            metricTracker = GetComponent<TaskMetricTracker>();
    }

    private void Start()
    {
        if (feedbackText != null)
            feedbackText.text = "";

        if (metricTracker == null)
        {
            Debug.LogError(
                "TaskMetricTracker bulunamadı."
            );
        }
    }

    public void SelectSevere()
    {
        EvaluateAnswer("Şiddetli", true);
    }

    public void SelectModerate()
    {
        EvaluateAnswer("Orta şiddetli", false);
    }

    public void SelectMild()
    {
        EvaluateAnswer("Hafif", false);
    }

    private void EvaluateAnswer(
        string selectedAnswer,
        bool isCorrect)
    {
        if (!ScenarioStartController.IsScenarioRunning ||
            metricTracker == null ||
            !metricTracker.IsStarted ||
            metricTracker.IsCompleted)
        {
            return;
        }

        if (feedbackManager != null)
        {
            feedbackManager.ShowFeedback(
                isCorrect
                    ? "Kanama miktarı doğru değerlendirildi."
                    : "Tekrar değerlendiriniz.",
                isCorrect
            );
        }

        metricTracker.RecordSpecificMetric(
            "SelectedBleedingLevel",
            selectedAnswer
        );

        metricTracker.RegisterAttempt(
            selectedAnswer,
            isCorrect,
            isCorrect ? "" : "Yanlış seçim"
        );
    }
}