using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using System.Globalization;

[DefaultExecutionOrder(350)]
public sealed class AirwayOxygenFlow : MonoBehaviour
{
    public FundusFlow fundus;
    public TaskMetricTracker airway,oxygen;
    public Transform neck,head,eye,outlet;
    public XRSimpleInteractable forehead;
    public XRGrabInteractable mask;
    public GameObject marker,faceGuide,trayGuide,card,flowPanel;
    public TMP_Text hint,readout,message;
    public Button minus,plus,confirm;
    public LineRenderer hose;
    [Header("Simulation interaction tuning")]
    [Min(.04f)] public float gestureDistance=.11f;
    [Range(0,35)] public float neckAngle=22,headAngle=20;
    [Min(.04f)] public float snapRadius=.16f;
    public Vector3 maskOffset=new Vector3(0,.024f,.137f);
    enum Phase { Waiting, Position, Mask, Return, Fit, Flow, Complete }
    Phase phase;
    Transform source;
    Vector3 initial,home,from,anchor,uiPosition;
    Quaternion homeRotation,fromRotation,uiRotation;
    float distance,progress,goal,since;
    int rate,misses;
    bool evaluating,guide,feedback,releasePending,engaged;
    Vector3 Face => head.TransformPoint(maskOffset);
    Quaternion FitRotation => head.rotation*Quaternion.Euler(90,0,0);
    void Awake()
    {
        home=mask.transform.position; homeRotation=mask.transform.rotation;
        forehead.selectEntered.AddListener(OnHeadBegin);
        forehead.selectExited.AddListener(OnHeadEnd);
        mask.selectEntered.AddListener(OnPickup);
        mask.selectExited.AddListener(OnDrop);
        minus.onClick.AddListener(()=>Adjust(-1));
        plus.onClick.AddListener(()=>Adjust(1));
        confirm.onClick.AddListener(Confirm);
        flowPanel.SetActive(false);
        card.SetActive(false);
        faceGuide.SetActive(false);
        trayGuide.SetActive(false);
        marker.SetActive(false);
        forehead.gameObject.SetActive(false);
        SetGrab(false);
    }
    void SetGrab(bool value)
    {
        mask.GetComponent<Collider>().enabled=value;
        mask.enabled=value;
    }
    void Hint(string text, bool result=false)
    {
        card.SetActive((result?feedback:guide) && text.Length>0);
        hint.text=text;
    }
    void Begin()
    {
        var mode=(ExperimentConfig.ScenarioMode??"").ToLowerInvariant();
        evaluating=!ScenarioStartController.IsTestMode && (mode.Contains("değerlendirme")||mode.Contains("assessment"));
        guide=ScenarioStartController.IsTestMode || (!evaluating&&ExperimentConfig.GuidanceEnabled);
        feedback=ScenarioStartController.IsTestMode || ExperimentConfig.ImmediateFeedbackEnabled;
        phase=Phase.Position;
        airway.gameObject.SetActive(true);
        forehead.gameObject.SetActive(true);
        marker.SetActive(guide);
        Hint("Alındaki hedefi tetik veya Grip ile tutun. Elinizi yatağın başucuna doğru hareket ettirin.");
    }
    Vector3 Point()=>source.position+source.forward*distance;
    void OnHeadBegin(SelectEnterEventArgs e)
    {
        if(phase!=Phase.Position||goal>=1)return;
        var interactor=e.interactorObject.transform;
        var caster=interactor.GetComponent<CurveInteractionCaster>();
        source=caster && caster.castOrigin?caster.castOrigin:interactor;
        distance=Vector3.Distance(source.position,forehead.transform.position);
        if(distance<.4f) distance=0;
        initial=Point();
        airway.RegisterFirstAction();
    }
    void ReadGesture()
    {
        if(!source||goal>=1)return;
        var delta=Point()-initial;
        if(!float.IsFinite(delta.sqrMagnitude))return;
        goal=Mathf.Clamp01(Vector3.Dot(delta,new Vector3(0,-.3f,.954f))/Mathf.Max(.04f,gestureDistance));
        if(guide) hint.text="Başucuna doğru çekin   •   %"+Mathf.RoundToInt(goal*100);
    }
    void OnHeadEnd(SelectExitEventArgs e)
    {
        if(phase!=Phase.Position||!source)return;
        ReadGesture();
        source=null;
        if(goal>=1)return;
        if(!e.isCanceled) airway.RegisterAttempt("HeadPosition",false,"IncompleteGesture");
        goal=0;
        Hint("Alındaki hedefi yeniden tutun ve başucuna doğru çekin.");
    }
    void BeginOxygen()
    {
        phase=Phase.Mask;
        source=null;
        forehead.gameObject.SetActive(false);
        airway.RecordSpecificMetric("HeadGestureTravel",gestureDistance.ToString("F2",CultureInfo.InvariantCulture),"m");
        airway.RegisterAttempt("HeadPosition",true);
        oxygen.gameObject.SetActive(true);
        SetGrab(true);
        trayGuide.SetActive(guide);
        Hint("Oksijen maskesini yatağın yanındaki tepsiden tetik veya Grip ile alın.");
    }
    void OnPickup(SelectEnterEventArgs e)
    {
        if(phase!=Phase.Mask)return;
        engaged=true;
        releasePending=false;
        oxygen.RegisterFirstAction();
        trayGuide.SetActive(false);faceGuide.SetActive(guide);
        Hint("Maskeyi hastanın ağız ve burnuna yaklaştırıp tuşu bırakın.");
    }
    void OnDrop(SelectExitEventArgs e)
    {
        if(phase!=Phase.Mask||!engaged)return;
        engaged=false;
        releasePending=true;
    }
    void ResolveDrop()
    {
        releasePending=false;
        from=mask.transform.position; fromRotation=mask.transform.rotation;
        float d=Vector3.Distance(from,Face);
        bool fits=d<=snapRadius;
        phase=fits?Phase.Fit:Phase.Return;
        SetGrab(false);
        faceGuide.SetActive(false);
        since=Time.time;
        if(fits)
        {
            oxygen.RecordSpecificMetric("MaskReleaseDistance",d.ToString("F3",CultureInfo.InvariantCulture),"m");
            Hint("");
        }
        else
        {
            misses++;
            oxygen.RegisterAttempt("MaskPlacement",false,"OutsideFaceTarget");
            Hint("Maske tepsiye döndü. Yüzdeki hedefe yaklaştırıp bırakın.");
        }
    }
    void SetPanel(bool immediate)
    {
        if(immediate || (anchor-eye.position).sqrMagnitude>.0625f || Vector3.Dot(eye.forward,uiRotation*Vector3.forward)<.38f)
        {
            anchor=eye.position;
            var flat=Vector3.ProjectOnPlane(eye.forward,Vector3.up);
            if(flat.sqrMagnitude<.01f) flat=Vector3.ProjectOnPlane(head.position-anchor,Vector3.up);
            if(flat.sqrMagnitude<.01f)flat=Vector3.forward;
            uiRotation=Quaternion.LookRotation(flat)*Quaternion.Euler(12,0,0);
            uiPosition=anchor+uiRotation*Vector3.forward*.79f;
            if(uiPosition.z>3.52f)
            {
                uiRotation=Quaternion.LookRotation(new Vector3(anchor.x>head.position.x?-1:1,0,.18f))*Quaternion.Euler(12,0,0);
                uiPosition=anchor+uiRotation*Vector3.forward*.79f;
            }
        }
        var p=flowPanel.transform;
        float k=immediate?1:1-Mathf.Exp(-8*Time.deltaTime);
        p.SetPositionAndRotation(Vector3.Lerp(p.position,uiPosition,k),Quaternion.Slerp(p.rotation,uiRotation,k));
    }
    public void Adjust(int amount)
    {
        if(phase!=Phase.Flow)return;
        rate=Mathf.Clamp(rate+amount,0,15);
        readout.text=rate+" L/dk";
        minus.interactable=rate>0;
        plus.interactable=rate<15;
        message.text="Debiyi seçip onaylayın.";
    }
    public void Confirm()
    {
        if(phase!=Phase.Flow || !ScenarioStartController.IsScenarioRunning)return;
        bool ok=rate>=10 && rate<=15;
        oxygen.RecordSpecificMetric("FlowAttempt"+(oxygen.AttemptCount+1),rate.ToString(),"L/dk");
        if(!ok && !evaluating)
        {
            oxygen.RegisterAttempt("Flow_"+rate,false,"FlowOutsideScenarioRange");
            message.text=feedback?"Debiyi tekrar değerlendirin.":"Seçiminizi gözden geçirin.";
            return;
        }
        phase=Phase.Complete;
        oxygen.RecordSpecificMetric("MaskMisses",misses.ToString());
        oxygen.RecordSpecificMetric("OxygenFlow",rate.ToString(),"L/dk");
        oxygen.RegisterAttempt("Flow_"+rate,ok,ok?"":"FlowOutsideScenarioRange");
        if(!ok)oxygen.CompleteTask(false);
        flowPanel.SetActive(false);
        Hint(ok?"Maske yerleştirildi. Oksijen debisi: "+rate+" L/dk":"Debi senaryodaki aralığın dışında.",true);
        since=Time.time;
        Invoke(nameof(EndFeedback),3f);
    }
    void EndFeedback()=>card.SetActive(false);
    void DrawHose()
    {
        var a=outlet.position;
        var b=mask.transform.TransformPoint(new Vector3(0,.01f,.062f));
        for(int i=0;i<hose.positionCount;i++)
        {
            float t=i/(hose.positionCount-1f);
            var p=Vector3.Lerp(a,b,t);
            float curve=4*t*(1-t);
            p.y-=.08f*curve;
            p.z-=Mathf.Min(.26f,Vector3.Distance(a,b)*.28f)*curve;
            hose.SetPosition(i,p);
        }
    }
    void LateUpdate()
    {
        if(phase==Phase.Waiting)
        {
            DrawHose();
            if(ScenarioStartController.IsScenarioRunning && fundus.massage.IsCompleted && !fundus.canvas.activeSelf) Begin();
            else return;
        }
        if(!ScenarioStartController.IsScenarioRunning)return;
        if(phase==Phase.Position)ReadGesture();
        progress=Mathf.MoveTowards(progress,goal,Time.deltaTime*2.5f);
        // Applied after the existing patient animation, preserving its breathing.
        neck.localRotation*=Quaternion.Euler(-neckAngle*progress,0,0);
        head.localRotation*=Quaternion.Euler(-headAngle*progress,0,0);
        if(phase==Phase.Position)
        {
            forehead.transform.position=head.TransformPoint(new Vector3(0,.137f,.122f));
            if(progress>=1)BeginOxygen();
        }
        faceGuide.transform.position=Face;
        if(releasePending)ResolveDrop();
        if(phase==Phase.Fit||phase==Phase.Return)
        {
            bool fit=phase==Phase.Fit;
            float t=Mathf.SmoothStep(0,1,(Time.time-since)/.32f);
            mask.transform.SetPositionAndRotation(Vector3.Lerp(from,fit?Face:home,t),Quaternion.Slerp(fromRotation,fit?FitRotation:homeRotation,t));
            if(t>=1)
            {
                if(fit){phase=Phase.Flow;flowPanel.SetActive(true);SetPanel(true);Adjust(0);}
                else {phase=Phase.Mask;trayGuide.SetActive(guide);SetGrab(true);}
            }
        }
        if(phase==Phase.Flow||phase==Phase.Complete)
        {
            mask.transform.SetPositionAndRotation(Face,FitRotation);
            if(phase==Phase.Flow)SetPanel(false);
        }
        DrawHose();
    }
}