using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PatientDialogueController : MonoBehaviour
{
    [Header("Dialogue UI")]
    [SerializeField] private GameObject dialogueCanvas;
    [SerializeField] private GameObject dialoguePanel;

    [Header("Identity Options")]
    [SerializeField] private GameObject identityOptions;
    [SerializeField] private float collapsedHeight = 510f;
    [SerializeField] private float expandedHeight = 800f;
    [SerializeField] private string correctPatientName = "Elif";

    [Header("Buttons")]
    [SerializeField] private Button introduceSelfButton;
    [SerializeField] private Button verifyIdentityButton;
    [SerializeField] private Button explainProcedureButton;

    [Header("Completed Icons")]
    [SerializeField] private GameObject introduceSelfIcon;
    [SerializeField] private GameObject verifyIdentityIcon;
    [SerializeField] private GameObject explainProcedureIcon;

    [Header("Task Metrics")]
    [SerializeField] private TaskMetricTracker introductionTracker;
    [SerializeField] private TaskMetricTracker identityTracker;
    [SerializeField] private TaskMetricTracker explanationTracker;

    [Header("Feedback")]
    [SerializeField] private FeedbackManager feedbackManager;

    [Header("Colors")]
    [SerializeField]
    private Color completedColor =
        new Color32(32, 77, 64, 255);

    [SerializeField]
    private Color neutralColor =
        new Color32(57, 73, 81, 255);

    private void Awake()
    {
        introduceSelfIcon.SetActive(false);
        verifyIdentityIcon.SetActive(false);
        explainProcedureIcon.SetActive(false);

        SetIdentityOptionsVisible(false);

        dialogueCanvas.SetActive(false);
    }

    public void OpenDialogue()
    {
        if (!ScenarioStartController.IsScenarioRunning)
            return;

        BeginTracker(introductionTracker);
        BeginTracker(identityTracker);
        BeginTracker(explanationTracker);

        dialogueCanvas.SetActive(true);
        dialoguePanel.SetActive(true);
    }

    private void BeginTracker(TaskMetricTracker tracker)
    {
        if (tracker == null)
        {
            Debug.LogError("Dialogue task tracker eksik!", this);
            return;
        }

        if (!tracker.IsStarted)
            tracker.BeginTask();
    }

    private bool CanPerformTask(TaskMetricTracker tracker)
    {
        return ScenarioStartController.IsScenarioRunning &&
               tracker != null &&
               tracker.IsStarted &&
               !tracker.IsCompleted;
    }

    // TASK 01 - Kendini tanitma

    public void IntroduceSelf()
    {
        CompleteOption(
            introductionTracker,
            introduceSelfButton,
            introduceSelfIcon,
            "Kendini tanıttı",
            "Kendinizi tanıttınız."
        );
    }

    // TASK 02 - Kimlik seceneklerini ac / kapat

    public void VerifyIdentity()
    {
        if (!CanPerformTask(identityTracker))
            return;

        if (identityOptions == null)
            return;

        identityTracker.RegisterFirstAction();

        SetIdentityOptionsVisible(
            !identityOptions.activeSelf
        );
    }

    // TASK 02 - Isim secimi

    public void SelectIdentity(string selectedName)
    {
        if (!CanPerformTask(identityTracker))
            return;

        if (identityOptions == null ||
            !identityOptions.activeSelf)
            return;

        bool isCorrect =
            string.Equals(
                selectedName.Trim(),
                correctPatientName.Trim(),
                System.StringComparison.OrdinalIgnoreCase
            );

        if (!isCorrect)
        {
            identityTracker.RegisterAttempt(
                selectedName,
                false,
                "IncorrectPatientName"
            );

            if (feedbackManager != null)
            {
                feedbackManager.ShowFeedback(
                    "Tekrar değerlendiriniz.",
                    false
                );
            }

            return;
        }

        CompleteOption(
            identityTracker,
            verifyIdentityButton,
            verifyIdentityIcon,
            selectedName,
            "Hastanın kimliğini doğruladınız."
        );

        if (identityTracker.IsCompleted)
        {
            SetIdentityOptionsVisible(false);
        }
    }

    private void SetIdentityOptionsVisible(bool visible)
    {
        if (identityOptions != null)
            identityOptions.SetActive(visible);

        RectTransform panelRect =
            dialoguePanel.GetComponent<RectTransform>();

        if (panelRect != null)
        {
            panelRect.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                visible ? expandedHeight : collapsedHeight
            );

            LayoutRebuilder.ForceRebuildLayoutImmediate(
                panelRect
            );
        }
    }

    // TASK 03 - Islemi aciklama

    public void ExplainProcedure()
    {
        CompleteOption(
            explanationTracker,
            explainProcedureButton,
            explainProcedureIcon,
            "Yapılacak işlemi açıkladı",
            "Yapılacak işlemi açıkladınız."
        );
    }

    private void CompleteOption(
        TaskMetricTracker tracker,
        Button button,
        GameObject completedIcon,
        string action,
        string message)
    {
        if (!CanPerformTask(tracker))
            return;

        tracker.RegisterFirstAction();
        tracker.RegisterAttempt(action, true);

        if (!tracker.IsCompleted)
            return;

        bool feedbackEnabled =
            ExperimentConfig.ImmediateFeedbackEnabled;

        ColorBlock colors = button.colors;

        colors.disabledColor = feedbackEnabled
            ? completedColor
            : neutralColor;

        button.colors = colors;
        button.interactable = false;

        completedIcon.SetActive(feedbackEnabled);

        if (feedbackManager != null)
        {
            feedbackManager.ShowFeedback(message, true);
        }

        CheckDialogueCompletion();
    }

    private void CheckDialogueCompletion()
    {
        if (introductionTracker == null ||
            identityTracker == null ||
            explanationTracker == null)
            return;

        if (introductionTracker.IsCompleted &&
            identityTracker.IsCompleted &&
            explanationTracker.IsCompleted)
        {
            StartCoroutine(CloseAfterDelay());
        }
    }

    private IEnumerator CloseAfterDelay()
    {
        yield return new WaitForSecondsRealtime(0.6f);

        dialogueCanvas.SetActive(false);
    }
}