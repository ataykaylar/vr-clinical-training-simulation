using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using TMPro;
using System.Globalization;

public sealed class PrivacyScreenTask : MonoBehaviour
{
    public TaskMetricTracker introduction, identity, explanation, metric, pad;
    public GameObject dialogue, hints;
    public TMP_Text prompt;
    public Transform screen;
    public Transform[] sections;
    Vector3[] initial;
    GameObject Card => prompt.transform.parent.gameObject;
    public XRSimpleInteractable grip;
    public Renderer handle;
    public Material highlight;
    public FeedbackManager feedback;

    public float travel=3.12f;
    [Range(.6f,1)] public float snapAt=.84f;
    public float Progress {get;private set;}
    public bool Skipped {get;private set;}
    Vector3 home;
    Transform source;
    Vector3 startPoint;
    float startProgress, reach, velocity, started, first=-1, snapTime, snapFrom;
    bool activeTask, snapped, grabbing, leftHand, closing;
    Material original;
    bool Guided => ScenarioStartController.IsTestMode ||
        (ExperimentConfig.GuidanceEnabled && !(ExperimentConfig.ScenarioMode??"").ToLowerInvariant().Contains("değerlendirme")
           && !(ExperimentConfig.ScenarioMode??"").ToLowerInvariant().Contains("assessment"));
    void Awake()
    {
        home=screen.position;
        initial=new Vector3[sections.Length];
        for(int i=0;i<sections.Length;i++) initial[i]=sections[i].position;
        original=handle.sharedMaterial;
        grip.enabled=false;
        grip.GetComponent<Collider>().enabled=false;
        hints.SetActive(false);
        Card.SetActive(false);
        grip.selectEntered.AddListener(Grab);
        grip.selectExited.AddListener(Release);
    }
    void OnDestroy()
    {
        if(!grip) return;
        grip.selectEntered.RemoveListener(Grab);
        grip.selectExited.RemoveListener(Release);
    }
    void Begin()
    {
        if(!metric.IsStarted) metric.BeginTask();
        activeTask=true;
        started=Time.time;
        grip.GetComponent<Collider>().enabled=true;
        grip.enabled=true;
        hints.SetActive(Guided);
        if(Guided)
        {
            handle.sharedMaterial=highlight;
            prompt.text="Mahremiyeti sağlayın. Mor paravanın turkuaz tutacağını tetik veya Grip ile tutup işaretli yere çekin.";
            Card.SetActive(true);
        }
    }

    void Grab(SelectEnterEventArgs e)
    {
        if(!activeTask || closing || grabbing) return;
        var interactor=e.interactorObject.transform;
        var caster=interactor.GetComponent<CurveInteractionCaster>();
        source=caster && caster.castOrigin?caster.castOrigin:interactor;
        leftHand=interactor.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor>()?.handedness==
            UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Left;
        reach=Vector3.Distance(source.position,handle.bounds.center);
        if(reach<.4f) reach=0;
        startPoint=source.position+source.forward*reach;
        startProgress=Progress;
        grabbing=true;
        metric.RegisterFirstAction();
        if(first<0) first=Time.time-started;
        if(Guided) prompt.text="Paravanı zemin çizgisine doğru kaydırın. Gerekirse bırakıp tekrar tutun.";
    }
    void Release(SelectExitEventArgs e)
    {
        if(!grabbing || !activeTask || closing) return;
        Drag();
        grabbing=false;
        if(!closing)
        {
            metric.RegisterAttempt("ScreenPartial",false,"IncompleteClosure");
            if(Guided) prompt.text="Paravan açık kaldı. Tutacağı yeniden kavrayıp çekin.";
        }
    }
    void Drag()
    {
        if(!source)return;
        float dx=(source.position+source.forward*reach-startPoint).x;
        if(!float.IsFinite(dx)) return;
        Progress=Mathf.Clamp01(startProgress+dx/travel);
        if(Progress>=snapAt)
        {
            closing=true;
            grabbing=false;
            snapFrom=screen.position.x;
            snapTime=Time.time;
        }
    }
    void LateUpdate()
    {
        UpdateTask();
        // The three meshes remain part of the existing room prefab.
        for(int i=0;i<sections.Length;i++)
            sections[i].position=initial[i]+(screen.position-home);
    }
    void UpdateTask()
    {
        if(snapped && pad.IsStarted) { if(Card.activeSelf) HideHint(); return; }
        if(!ScenarioStartController.IsScenarioRunning || snapped || Skipped) return;
        if(pad.IsStarted && !closing)
        {
            if(!metric.IsStarted) metric.BeginTask();
            if(grabbing) metric.RegisterAttempt("ScreenPartial",false,"IncompleteClosure");
            Finish(false);
            return;
        }
        if(!activeTask)
        {
            if(!introduction.IsCompleted || !identity.IsCompleted || !explanation.IsCompleted || dialogue.activeSelf) return;
            Begin();
        }
        if(grabbing) Drag();
        if(closing)
        {
            float t=Mathf.Clamp01((Time.time-snapTime)/.42f);
            screen.position=home+Vector3.right*(Mathf.SmoothStep(snapFrom,home.x+travel,t)-home.x);
            if(t>=1) Finish(true);
            return;
        }
        float x=Mathf.SmoothDamp(screen.position.x,home.x+Progress*travel,ref velocity,.07f,4f);
        screen.position=home+Vector3.right*(x-home.x);
    }
    void Finish(bool success)
    {
        activeTask=false;
        grabbing=false;
        snapped=success;
        Skipped=!success;
        grip.enabled=false;
        grip.GetComponent<Collider>().enabled=false;
        handle.sharedMaterial=original;
        hints.SetActive(false);
        Card.SetActive(false);
        if(success)
        {
            Progress=1;
            screen.position=home+Vector3.right*travel;
        }
        metric.RecordSpecificMetric("PrivacySkipped",success?"0":"1");
        metric.RecordSpecificMetric("ScreenClosurePercent",Mathf.RoundToInt(100*Progress).ToString(),"%");
        if(first>=0)metric.RecordSpecificMetric("FirstGripSeconds",first.ToString("F2",CultureInfo.InvariantCulture),"s");
        metric.SetManualScore(success?1:0);
        if(!success){metric.CompleteTask(false);return;}
        metric.RegisterAttempt("PrivacyClosed",true);
        var controller=InputDevices.GetDeviceAtXRNode(leftHand?XRNode.LeftHand:XRNode.RightHand);
        if(controller.isValid && controller.TryGetHapticCapabilities(out var caps)&&caps.supportsImpulse)
            controller.SendHapticImpulse(0,.35f,.10f);
        if(Guided)
        {
            prompt.text="Mahremiyet sağlandı. Kanamayı değerlendirmek için yatağın yanına geçin.";
            Card.SetActive(true);
            Invoke(nameof(HideHint),3f);
        }
        else if(feedback && ExperimentConfig.ImmediateFeedbackEnabled) feedback.ShowFeedback("Mahremiyet sağlandı.",true);
    }
    void HideHint()=>Card.SetActive(false);
}