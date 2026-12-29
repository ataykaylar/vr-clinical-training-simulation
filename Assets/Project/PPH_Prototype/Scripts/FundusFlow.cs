using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Globalization;

[DefaultExecutionOrder(250)]
public sealed class FundusFlow : MonoBehaviour
{
    public FundusContactTask contact;
    public Transform left, right;
    public GameObject guide, canvas;
    public TaskMetricTracker assessment, massage, continuation;
    public TMP_Text title, body, status;
    public Button[] choices;
    public Image fill;
    [Min(0.5f)] public float startTurns = 2, finishTurns = 1;
    public float radius = .06f;
    enum Stage { Contact, Choose, Start, Pause, Resume, Done }
    Stage stage;
    readonly Rotation motion = new Rotation(), otherMotion = new Rotation();
    LineRenderer cursor;
    Transform hand;
    float turns, feedbackUntil;
    bool feedback => ScenarioStartController.IsTestMode || ExperimentConfig.ImmediateFeedbackEnabled;
    bool guidance => ScenarioStartController.IsTestMode || ExperimentConfig.GuidanceEnabled;

    public sealed class Rotation
    {
        Vector2 last;
        float pending;
        bool ready;
        public void Reset() { ready=false; pending=0; }
        public float Sample(Vector3 offset, float dt, float limit)
        {
            Vector2 v=new Vector2(offset.x,offset.z);
            if (v.magnitude < .009f || v.magnitude>limit || Mathf.Abs(offset.y)>.075f || dt<=0 || dt>.12f)
            { ready=false; return 0; }
            if (!ready) { ready=true; last=v; return 0; }
            float angle=Vector2.SignedAngle(last,v);
            last=v;
            if (Mathf.Abs(angle)>Mathf.Min(60,dt*900+4)) { Reset(); return 0; }
            pending+=angle;
            // Only credit continuous arcs. Reversals cancel small tremors.
            if (Mathf.Abs(pending)<44.9f) return 0;
            pending-=Mathf.Sign(pending)*45f;
            return .125f;
        }
    }

    Transform contactPanel;
    Vector3 anchorEye;
    Stage placedStage;
    bool placed;
    LineRenderer ring, marker;
    const float PathRadius = .05f;
    float CaptureRadius => Mathf.Max(radius,PathRadius+.035f);
    Vector3 destination, velocity;
    Quaternion facing;
    Transform currentPanel;
    float targetScale;
    void EasePanel(Transform panel)
    {
        float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
        float blend=1f-Mathf.Exp(-9f*dt);
        panel.position=Vector3.SmoothDamp(panel.position,destination,ref velocity,.18f,1.8f,dt);
        panel.rotation=Quaternion.Slerp(panel.rotation,facing,blend);
        float now=Mathf.Max(.000001f,panel.lossyScale.x);
        panel.localScale*=Mathf.Lerp(now,targetScale,blend)/now;
    }

    // Anchor in world space. Looking around must not drag the UI along.
    void PlacePanel()
    {
        var cam=Camera.main;
        if(!cam) return;
        var eye=cam.transform.position;
        var panel=stage==Stage.Contact?contactPanel:canvas.transform;
        if(!panel || !panel.gameObject.activeInHierarchy) return;
        if(placed && placedStage==stage && (eye-anchorEye).sqrMagnitude<.22f*.22f)
        {
            EasePanel(panel);
            return;
        }
        var toTarget=contact.transform.position-eye;
        var flat=Vector3.ProjectOnPlane(toTarget,Vector3.up);
        float down=Mathf.Atan2(-toTarget.y,flat.magnitude)*Mathf.Rad2Deg;
        if(flat.magnitude<.12f) flat=Vector3.ProjectOnPlane(cam.transform.forward,Vector3.up);
        if(flat.sqrMagnitude<.0001f) flat=Vector3.forward;
        bool choose=stage==Stage.Choose;
        float tilt=choose?14:Mathf.Clamp(down-(stage==Stage.Contact?24:18),-7,30);
        var dir=Quaternion.AngleAxis(tilt,Vector3.Cross(Vector3.up,flat.normalized))*flat.normalized;
        destination=eye+dir*.84f;
        facing=Quaternion.LookRotation(dir,Vector3.up);
        targetScale=choose?.00075f:.00059f;
        if(currentPanel!=panel || (stage==Stage.Resume && placedStage==Stage.Pause))
        {
            currentPanel=panel;
            velocity=Vector3.zero;
            panel.SetPositionAndRotation(destination,facing);
            panel.localScale*=targetScale/Mathf.Max(.000001f,panel.lossyScale.x);
        }
        else EasePanel(panel);
        placed=true; anchorEye=eye; placedStage=stage;
    }

    LineRenderer Line(string label,int count,float width,Color color)
    {
        var go=new GameObject(label);
        go.transform.SetParent(transform,false);
        var line=go.AddComponent<LineRenderer>();
        line.useWorldSpace=true;
        line.positionCount=count;
        line.widthMultiplier=width;
        line.numCapVertices=8;
        line.sharedMaterial=guide.GetComponent<Renderer>().sharedMaterial;
        var props=new MaterialPropertyBlock();
        props.SetColor("_BaseColor",color);
        line.SetPropertyBlock(props);
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }

    Vector3 PathPoint(float angle) => contact.transform.position+
        new Vector3(Mathf.Cos(angle)*PathRadius,.008f,Mathf.Sin(angle)*PathRadius);

    void DrawPath()
    {
        if(!guidance) return;
        if(!ring)
        {
            ring=Line("Palm path",64,.005f,new Color(.08f,1,.86f,.92f));
            ring.loop=true;
            marker=Line("Follow dot",2,.016f,new Color(1,.75f,.12f,1));
        }
        ring.enabled=marker.enabled=true;
        for(int i=0;i<64;i++) ring.SetPosition(i,PathPoint(i*Mathf.PI/32));
        var point=PathPoint(Time.time*Mathf.PI*1.25f)+Vector3.up*.005f;
        marker.SetPosition(0,point);
        marker.SetPosition(1,point+Vector3.up*.002f);
    }

    void CompactPanel()
    {
        ((RectTransform)canvas.transform).sizeDelta=new Vector2(700,220);
        ((RectTransform)title.transform.parent).sizeDelta=new Vector2(700,220);
        title.rectTransform.anchoredPosition=new Vector2(0,72);
        title.fontSize=28;
        body.rectTransform.anchoredPosition=new Vector2(0,26);
        ((RectTransform)fill.transform.parent).anchoredPosition=new Vector2(0,-14);
        status.rectTransform.anchoredPosition=new Vector2(0,-66);
        status.fontSize=24;
        foreach(var graphic in canvas.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget=false;
    }

    void Awake()
    {
        contactPanel=GetComponentInChildren<FundusContactUI>(true)?.transform;
        for(int i=0;i<choices.Length;i++)
        {
            int index=i;
            choices[i].onClick.AddListener(()=>Choose(index));
        }
    }

    void LateUpdate()
    {
        if(!ScenarioStartController.IsScenarioRunning) return;
        PlacePanel();
        if(stage==Stage.Contact && contact.IsTaskCompleted)
        {
            stage=Stage.Choose;
            assessment.gameObject.SetActive(true);
            canvas.SetActive(true);
            PlacePanel();
            title.text="Fundus değerlendirmesi";
            body.text="Fundus zor hissediliyor. Konum sağda.\nYükseklik umblikus düzeyinde. Kıvam yumuşak.";
            status.text=feedback?"Uterus palpasyonu yapıldı.":"Bir seçenek işaretleyin.";
            return;
        }
        if(stage!=Stage.Start && stage!=Stage.Resume) return;
        DrawPath();
        var tracker=stage==Stage.Start?massage:continuation;
        var center=contact.transform.position;
        bool l=Near(left,center), r=Near(right,center);
        if(!l) motion.Reset();
        if(!r) otherMotion.Reset();
        float dl=l?motion.Sample(left.position-center,Time.deltaTime,CaptureRadius):0;
        float dr=r?otherMotion.Sample(right.position-center,Time.deltaTime,CaptureRadius):0;
        if(dl>0 || dr>0) hand=dl>=dr?left:right;
        else if(!Near(hand,center)) hand=l?left:r?right:null;
        if(hand)
        {
            tracker.RegisterFirstAction();
            turns+=Mathf.Max(dl,dr);
        }
        if(guidance)
        {
            if(!cursor) cursor=Line("Palm position",2,.012f,Color.white);
            cursor.enabled=hand!=null;
            if(hand)
            {
                Vector3 point=hand.position;
                point.y=center.y+.017f;
                cursor.SetPosition(0,point);
                cursor.SetPosition(1,point+Vector3.up*.002f);
            }
        }
        bool first=stage==Stage.Start;
        float goal=Mathf.Max(.5f,first?startTurns:finishTurns);
        float progress=Mathf.Clamp01(turns/goal);
        float stiffness=Mathf.Lerp(first?.3f:.9f,first?.9f:1f,progress);
        fill.fillAmount=stiffness;
        if(Time.time>=feedbackUntil)
            status.text=guidance?(hand==null?"Avucunuzu turkuaz halkaya getirin.":(hand==left?"Sol avuç":"Sağ avuç")+"   •   %"+Mathf.RoundToInt(progress*100)+" tamamlandı"):"";
        body.text="Uterus sertliği  %"+Mathf.RoundToInt(100*stiffness);
        if(progress<1) return;
        tracker.RecordSpecificMetric("FundusTurns",turns.ToString("F2",CultureInfo.InvariantCulture),"turn");
        tracker.RecordSpecificMetric("StiffnessPercent",first?"90":"100","%");
        tracker.RegisterAttempt("FundusMassage",true);
        if(!tracker.IsCompleted) return;
        stage=first?Stage.Pause:Stage.Done;
        guide.SetActive(false);
        status.text=feedback?(first?"Fundus masajı uygulandı.":"Uterus kontrakte oldu."):"Görev tamamlandı.";
        if(cursor) cursor.enabled=false;
        if(ring) ring.enabled=marker.enabled=false;
        Invoke(nameof(Hide),3f);
    }

    bool Near(Transform palm,Vector3 center) =>
        palm && palm.gameObject.activeInHierarchy && Mathf.Abs(palm.position.y-center.y)<=.075f &&
        Vector3.ProjectOnPlane(palm.position-center,Vector3.up).magnitude<=CaptureRadius;

    public void Choose(int index)
    {
        if(stage!=Stage.Choose || index<0 || index>2 || !ScenarioStartController.IsScenarioRunning) return;
        bool correct=index==0;
        assessment.RecordSpecificMetric("FundusChoice",new[]{"Atony","RetainedPlacenta","Inversion"}[index]);
        assessment.RegisterAttempt("ABC"[index].ToString(),correct,correct?"":"Fundus değerlendirmesi hatalı");
        if(!correct) assessment.CompleteTask(false);
        if(!assessment.IsCompleted) return;
        foreach(var b in choices) b.gameObject.SetActive(false);
        StartMovement(false);
        status.text=feedback?(correct?"Fundus atonik olarak doğru değerlendirildi.":"Fundus durumu hatalı değerlendirildi."):"";
        feedbackUntil=Time.time+2.5f;
    }

    void Hide() => canvas.SetActive(false);
    public void BeginTask23()
    {
        if(stage==Stage.Pause && ScenarioStartController.IsScenarioRunning) StartMovement(true);
    }

    void StartMovement(bool resume)
    {
        CancelInvoke(nameof(Hide));
        stage=resume?Stage.Resume:Stage.Start;
        (resume?continuation:massage).gameObject.SetActive(true);
        turns=0; motion.Reset(); otherMotion.Reset(); hand=null;
        canvas.SetActive(true);
        guide.SetActive(false);
        CompactPanel();
        PlacePanel();
        DrawPath();
        title.text=guidance?"Beyaz noktayı halka üzerinde gezdirin":"Fundus masajı";
        fill.transform.parent.gameObject.SetActive(true);
        fill.fillAmount=resume?.9f:.3f;
        body.text=resume?"Uterus sertliği  %90":"Uterus sertliği  %30";
        status.text="";
    }
}