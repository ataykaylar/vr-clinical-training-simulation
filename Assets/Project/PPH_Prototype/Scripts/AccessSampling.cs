using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using System;

public sealed class AccessSampling : MonoBehaviour
{
    public VitalStation monitor;
    public Transform[] elbows,wrists;
    public GameObject catheterModel;
    public string[] accepted={"Turuncu","Gri"};
    AirwayOxygenFlow previous;
    public TaskMetricTracker access,samples;
    readonly string[] names={"Gri","Mavi","Pembe","Turuncu","Mor","Yeşil","Sarı"};
    readonly string[] palette={"9DAAB4","347EE7","FF97B9","FF862B","A365EA","4AC490","FFDA51"};
    readonly int[] required={6,4,1};
    readonly bool[] taken=new bool[7];
    readonly int[] installed={-1,-1};
    readonly Transform[] sites=new Transform[2],ports=new Transform[2];
    readonly Button[] options=new Button[7];
    RectTransform ui;
    TMP_Text title,instruction,status;
    GameObject finish,tube;
    Transform liquid;
    Material cap,blood;
    bool started,collecting,guide,exam,feedback;
    float ready=-1,fillStart;
    int picked=-1,pending=-1,filling=-1,total;
    Vector3 anchor;
    Quaternion facing;
    readonly Color32 mint=new Color32(84,235,203,255);
    readonly Color32 dark=new Color32(12,34,48,255);
    RectTransform Rect(Transform parent,string n,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(n,typeof(RectTransform)).transform;
        r.SetParent(parent,false);r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x,y);r.gameObject.layer=5;return r;
    }
    RectTransform Panel(Transform p,string n,float w,float h,bool input)
    {
        var r=Rect(p,n,0,0,w,h);
        var c=r.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.WorldSpace;c.worldCamera=Camera.main;
        if(input){r.gameObject.AddComponent<GraphicRaycaster>();r.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();}
        var bg=r.gameObject.AddComponent<Image>();bg.color=dark;bg.raycastTarget=false;
        return r;
    }
    TMP_Text Text(Transform p,string s,float x,float y,float w,int size)
    {
        var t=Rect(p,"Text",x,y,w,size*2.4f).gameObject.AddComponent<TextMeshProUGUI>();
        t.font=previous.readout.font;t.fontSize=size;t.text=s;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;
    }
    Button Key(Transform p,string s,float x,float y,float w,float h,Action action)
    {
        var r=Rect(p,s,x,y,w,h);var im=r.gameObject.AddComponent<Image>();im.color=new Color32(27,85,105,255);
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>action());
        Text(r,s,0,0,w-4,24);return b;
    }
    GameObject Part(Transform p,string label,PrimitiveType type,Vector3 pos,Vector3 scale,Material mat)
    {
        var o=GameObject.CreatePrimitive(type);o.name=label;o.transform.SetParent(p,false);
        o.transform.localPosition=pos;o.transform.localScale=scale;o.GetComponent<Renderer>().sharedMaterial=mat;
        o.GetComponent<Collider>().enabled=false;return o;
    }

    void Place()
    {
        anchor=previous.eye.position;
        Vector3 dir=Vector3.ProjectOnPlane(previous.eye.forward,Vector3.up);
        if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
        Vector3 projected=anchor+dir.normalized*.93f;
        if(projected.z>3.12f || projected.z< -2.86f || Mathf.Abs(projected.x)>4.95f)
            dir=new Vector3(-anchor.x,0,-anchor.z).normalized;
        facing=Quaternion.LookRotation(dir)*Quaternion.Euler(11,0,0);
        PanelEase.Install(ui).Go(anchor+facing*Vector3.forward*.93f,facing);
    }

    Color Tint(int i){ColorUtility.TryParseHtmlString("#"+palette[i],out var c);return c;}
    void Paint(GameObject obj,int id)
    {
        var props=new MaterialPropertyBlock();props.SetColor("_BaseColor",Tint(id));
        obj.GetComponent<Renderer>().SetPropertyBlock(props);
    }
    void Begin()
    {
        started=true;previous=monitor.previous;
        var mode=(ExperimentConfig.ScenarioMode??"").ToLowerInvariant();
        exam=!ScenarioStartController.IsTestMode&&(mode.Contains("değerlendirme")||mode.Contains("assessment"));
        guide=ScenarioStartController.IsTestMode||(!exam&&ExperimentConfig.GuidanceEnabled);
        feedback=ScenarioStartController.IsTestMode||ExperimentConfig.ImmediateFeedbackEnabled;
        access.gameObject.SetActive(true);
        ui=Panel(transform,"Damar yolu ve örnekler",800,580,true);ui.localScale=Vector3.one*.00079f;
        title=Text(ui,"Damar yolu   0 / 2",0,231,750,34);title.color=mint;
        instruction=Text(ui,"İntraket seçin. Koldaki hedefi tetik veya Grip ile tutun.",0,160,758,22);
        for(int j=0;j<7;j++)
        {
            int id=j;
            var b=Key(ui,names[id],(id%4-1.5f)*186+(id>=4?93:0),64-107*(id/4),168,85,()=>Pick(id));
            options[id]=b;
            var swatch=Rect(b.transform,"Renk",0,31,144,10).gameObject.AddComponent<Image>();
            swatch.color=Tint(id);swatch.raycastTarget=false;
        }
        status=Text(ui,"İki ayrı bağlantı gerekli.",0,-139,762,22);
        finish=Key(ui,"Örnekleri kaydet",0,-222,400,64,Submit).gameObject;
        finish.SetActive(false);
        cap=new Material(monitor.white);blood=new Material(monitor.white);blood.color=new Color(.48f,.028f,.055f);
        for(int j=0;j<2;j++)
        {
            int id=j;
            var go=new GameObject("IV site "+id);sites[id]=go.transform;sites[id].SetParent(transform,false);
            go.AddComponent<SphereCollider>().radius=.069f;
            var xr=go.AddComponent<XRSimpleInteractable>();
            xr.selectEntered.AddListener(e=>{if((picked>=0||phase==Phase.Connect)&&pending<0)pending=id;});
            Part(sites[id],"Grip",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.044f,monitor.guideMaterial);
            go.SetActive(false);
            ports[id]=new GameObject("IV port "+id).transform;ports[id].SetParent(transform,false);
            ports[id].gameObject.SetActive(false);
        }
        tube=new GameObject("Sample tube");tube.transform.SetParent(transform,false);
        Part(tube.transform,"Cap",PrimitiveType.Cylinder,Vector3.up*.105f,new Vector3(.032f,.012f,.032f),cap);
        Part(tube.transform,"Base",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.025f,.005f,.025f),monitor.white);
        Part(tube.transform,"Tube",PrimitiveType.Cylinder,Vector3.up*.05f,new Vector3(.024f,.046f,.024f),monitor.white);
        liquid=Part(tube.transform,"Sample",PrimitiveType.Cylinder,Vector3.zero,Vector3.one,blood).transform;
        tube.SetActive(false);Place();
    }
    Material chamberGlass;
    Transform bloodDrop;
    float flowStart;
    void OnDestroy(){if(cap)Destroy(cap);if(blood)Destroy(blood);if(gold)Destroy(gold);if(navy)Destroy(navy);if(red)Destroy(red);if(cloth)Destroy(cloth);if(cover)Destroy(cover);if(chamberGlass)Destroy(chamberGlass);}
    public void Pick(int id)
    {
        if(!started||id<0||id>=7||picked>=0||samples.IsCompleted||taken[id]||!ui.gameObject.activeSelf)return;
        picked=id;(collecting?samples:access).RegisterFirstAction();
        ui.gameObject.SetActive(false);
        foreach(var site in sites)site.gameObject.SetActive(true);
        previous.hint.text=names[id]+(collecting?" tüp • Bir bağlantıyı tetik veya Grip ile seçin.":" intraket • Boş bir hedefi tetik veya Grip ile seçin.");
        previous.card.SetActive(guide);
    }
    void Show(string msg)
    {
        status.text=msg;ui.gameObject.SetActive(true);Place();
    }
    void Attach(int side)
    {
        int id=picked;picked=-1;
        foreach(var site in sites)site.gameObject.SetActive(false);
        previous.card.SetActive(false);
        if(!collecting)
        {
            if(installed[side]>=0){Show("Bu bağlantı dolu. Diğer kolu seçin.");return;}
            installed[side]=id;
            access.RecordSpecificMetric(side==0?"RightIV":"LeftIV",names[id]);
            var p=ports[side];p.gameObject.SetActive(true);
            Part(p,"Dressing",PrimitiveType.Cube,Vector3.zero,new Vector3(.058f,.005f,.037f),monitor.white);
            var model=Instantiate(catheterModel,p,false);
            model.transform.localRotation=Quaternion.identity;
            model.transform.localPosition=Vector3.zero;
            var renderers=model.GetComponentsInChildren<Renderer>();
            Bounds bounds=renderers[0].bounds;
            foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            model.transform.position+=p.position+p.up*.008f-bounds.center;
            Paint(Part(p,"Hub",PrimitiveType.Cylinder,new Vector3(.016f,.016f,0),new Vector3(.021f,.01f,.021f),monitor.white),id);
            title.text="Damar yolu   1 / 2";
            if(installed[1-side]<0){Show(names[id]+" seçildi. İkinci intraketi seçin.");return;}
            bool correct=Array.TrueForAll(installed,i=>Array.IndexOf(accepted,names[i])>=0);
            access.RegisterAttempt(names[installed[0]]+" / "+names[installed[1]],correct,correct?"":"IVSelection");
            if(!correct&&!exam)
            {
                for(int j=0;j<2;j++)
                {
                    installed[j]=-1;
                    foreach(Transform child in ports[j])Destroy(child.gameObject);
                    ports[j].gameObject.SetActive(false);
                }
                title.text="Damar yolu   0 / 2";
                Show("Seçimleri tekrar değerlendirin.");return;
            }
            if(!correct)access.CompleteTask(false);
            if(!access.IsCompleted)return;
            samples.gameObject.SetActive(true);collecting=true;
            title.text="Kan örnekleri   0 / 3";
            instruction.text="Hemogram, kan grubu ve cross-match, koagülasyon, biyokimya";
            finish.SetActive(true);Show("Tüp rengini seçin ve bağlantıdan örnek alın.");return;
        }
        samples.RecordSpecificMetric("Tube"+(total+1),names[id]+(side==0?" / R":" / L"));
        filling=side;fillStart=Time.time;cap.color=Tint(id);tube.SetActive(true);
        taken[id]=true;total++;options[id].interactable=false;
        options[id].GetComponentInChildren<TMP_Text>().text=names[id]+" • Dolu";
    }
    public void Submit()
    {
        if(!collecting||samples.IsCompleted||!ui.gameObject.activeSelf)return;
        bool correct=total==3&&Array.TrueForAll(required,i=>taken[i]);
        samples.RecordSpecificMetric("TubeCount",total.ToString());
        samples.RegisterAttempt("Samples_"+total,correct,correct?"":"TubeSelection");
        if(!correct&&!exam)
        {
            for(int i=0;i<7;i++){taken[i]=false;options[i].interactable=true;options[i].GetComponentInChildren<TMP_Text>().text=names[i];}
            total=0;title.text="Kan örnekleri   0 / 3";Show("Eksik veya farklı tüp var. Yeniden seçin.");return;
        }
        if(!correct)samples.CompleteTask(false);
        if(!samples.IsCompleted)return;
        ui.gameObject.SetActive(false);previous.card.SetActive(true);
        previous.hint.text=feedback?(correct?"Kan örnekleri kaydedildi.":"Tüp seçimi eksik veya hatalı."):"Kayıt tamamlandı.";
        Invoke(nameof(BeginInfusion),3.2f);
        Invoke(nameof(Hide),3f);
    }
    void Hide()=>previous.card.SetActive(false);
    void LateUpdate()
    {
        if(!ScenarioStartController.IsScenarioRunning)return;
        if(!started){
            if(!monitor.record.IsCompleted)return;
            if(ready<0)ready=Time.time+3.2f;
            if(Time.time<ready)return;
            Begin();
        }
        if(ui.gameObject.activeSelf&&(anchor-monitor.previous.eye.position).sqrMagnitude>.16f)Place();
        for(int i=0;i<2;i++){
            // Anchors measured in the patient's forearm bone space.
            var bone=elbows[i];
            var normal=bone.TransformDirection(i==0?new Vector3(-.232f,.17f,-.936f):new Vector3(.448f,.15f,-.828f)).normalized;
            var p=bone.TransformPoint(i==0?new Vector3(-.00306f,.13849f,-.03084f):new Vector3(.01136f,.13395f,-.02901f));
            var axis=Vector3.ProjectOnPlane(wrists[i].position-bone.position,normal).normalized;
            ports[i].SetPositionAndRotation(p,Quaternion.LookRotation(Vector3.Cross(axis,normal),normal));
            sites[i].position=p+normal*.032f;
        }
        if(pending>=0){int id=pending;pending=-1;if(phase==Phase.Connect)ConnectFluid(id);else Attach(id);}
        if(bloodDrop){
            float p24=Mathf.Repeat((Time.time-flowStart)*1.55f,1);
            float fall24=Mathf.Clamp01((p24-.52f)/.44f);
            bloodDrop.localPosition=Vector3.down*(.134f+.025f*fall24*fall24);
            bloodDrop.localScale=Vector3.one*Mathf.SmoothStep(.002f,.007f,Mathf.Min(1,p24*2));
        }
        if(tubing)FollowBlood();
        if(stage20==11&&controls&&(controls.transform.position-previous.eye.position).sqrMagnitude>1.15f){
            Vector3 dir=Vector3.ProjectOnPlane(previous.eye.forward,Vector3.up);
            if(dir.sqrMagnitude>.01f){
                var rot=Quaternion.LookRotation(dir)*Quaternion.Euler(14,0,0);
                PanelEase.Install(controls.transform).Go(previous.eye.position+rot*new Vector3(-.06f,0,.61f),rot);
            }
        }
        if(stage20>=3 && stage20<=6)UpdateUrinary();
        if(line)UpdateLine();
        if(filling>=0)
        {
            tube.transform.position=ports[filling].position+Vector3.up*.03f;
            float t=Mathf.Clamp01((Time.time-fillStart)/1.25f);
            liquid.localScale=new Vector3(.025f,.042f*t+.001f,.025f);liquid.localPosition=Vector3.up*(.006f+.042f*t);
            if(t>=1){filling=-1;tube.SetActive(false);title.text="Kan örnekleri   "+total+" / 3";Show(total>=3?"Örnekleri kontrol edip kaydedin.":"Sonraki tüpü seçin.");}
        }
    }
    public TaskMetricTracker infusion;
    public Renderer pole;
    public GameObject bagTemplate;
    public enum Fluid { Saline, RingerLactate, Dextrose }
    public Fluid prescribed = Fluid.RingerLactate;
    readonly string[] fluids = {"%0,9 NaCl", "Ringer Laktat", "%5 Dekstroz"};
    enum Phase { Waiting, Order, Choose, Connect, Ready, Done }
    Phase phase;
    Transform choices, outlet;
    InfusionVisual visual;
    Button orderButton, flowButton;
    int fluidIndex, lineSide=-1;
    LineRenderer line;

    void BeginInfusion()
    {
        if(!infusion || phase!=Phase.Waiting)return;
        infusion.gameObject.SetActive(true);
        phase=Phase.Order;
        foreach(var b in options)b.gameObject.SetActive(false);
        finish.SetActive(false);
        title.text="18   /   IV sıvı tedavisi";
        instruction.text="Kan örnekleri kaydedildi. Hekim istemini kontrol edin.";
        orderButton=Key(ui,"Hekim istemini aç",0,17,460,84,ReadOrder);
        choices=Rect(ui,"Sıvılar",0,0,780,200);
        for(int i=0;i<fluids.Length;i++)
        {
            int id=i;
            Key(choices,fluids[i],(i-1)*252,15,238,90,()=>ChooseFluid(id));
        }
        choices.gameObject.SetActive(false);
        flowButton=Key(ui,"Akışı başlat",0,12,430,86,StartFlow);
        flowButton.gameObject.SetActive(false);
        Show("İstem bekleniyor");
    }

    void ReadOrder()
    {
        if(phase!=Phase.Order)return;
        infusion.RegisterFirstAction();
        infusion.RecordSpecificMetric("Order",fluids[(int)prescribed]);
        phase=Phase.Choose;
        orderButton.gameObject.SetActive(false);
        instruction.text="HEKİM İSTEMİ     /     "+fluids[(int)prescribed]+"   ·   IV";
        choices.gameObject.SetActive(true);
        status.text="İstemdeki sıvıyı seçin.";
        PanelEase.Install(choices);
    }

    void ChooseFluid(int id)
    {
        if(phase!=Phase.Choose)return;
        fluidIndex=id;
        if(id!=(int)prescribed)
        {
            infusion.RegisterAttempt(fluids[id],false,"FluidMismatch");
            monitor.ShowPressureTrend();
            if(exam){infusion.CompleteTask(false);EndInfusion(false);return;}
            status.text=feedback?"Sıvı istemle uyuşmuyor. Tekrar seçin.":"İstemi tekrar kontrol edin.";
            return;
        }
        phase=Phase.Connect;
        choices.gameObject.SetActive(false);
        ui.gameObject.SetActive(false);
        foreach(var site in sites)site.gameObject.SetActive(true);
        previous.hint.text=fluids[id]+" · Damar yollarından birini tetik veya Grip ile seçin.";
        previous.card.SetActive(guide);
        var bag=Instantiate(bagTemplate,transform);
        bag.name="IV fluid bag";
        foreach(var c in bag.GetComponentsInChildren<Collider>())c.enabled=false;
        bag.transform.rotation=Quaternion.Euler(90,0,0);
        var bounds=bag.GetComponent<Renderer>().bounds;
        var hook=new Vector3(pole.bounds.center.x,pole.bounds.max.y-.025f,pole.bounds.center.z);
        var center=hook+Vector3.right*.115f-Vector3.up*bounds.extents.y;
        bag.transform.position+=center-bounds.center;
        Part(transform,"IV hook",PrimitiveType.Cube,transform.InverseTransformPoint(hook+Vector3.right*.058f),new Vector3(.122f,.008f,.008f),monitor.white);
        var bottom=center-Vector3.up*bounds.extents.y;
        outlet=Part(transform,"Chamber",PrimitiveType.Cylinder,transform.InverseTransformPoint(bottom-Vector3.up*.031f),new Vector3(.019f,.033f,.019f),monitor.white).transform;
        var effects=new GameObject("IV drip set");
        effects.transform.SetParent(transform,false);
        visual=effects.AddComponent<InfusionVisual>();
        visual.Setup(bag,outlet,monitor.white);
    }

    void ConnectFluid(int side)
    {
        if(phase!=Phase.Connect||!ports[side].gameObject.activeSelf)return;
        phase=Phase.Ready;
        lineSide=side;
        infusion.RecordSpecificMetric("IVSite",side==0?"Right":"Left");
        foreach(var site in sites)site.gameObject.SetActive(false);
        previous.card.SetActive(false);
        line=new GameObject("IV line").AddComponent<LineRenderer>();
        line.transform.SetParent(transform,false);
        line.sharedMaterial=monitor.white;line.positionCount=49;
        line.useWorldSpace=true;line.numCornerVertices=3;
        visual.Connect(line);
        flowButton.gameObject.SetActive(true);
        Show(fluids[fluidIndex]+" · "+(side==0?"Sağ":"Sol")+" kol bağlı. Akış henüz başlamadı.");
    }

    void UpdateLine()
    {
        Vector3 from=outlet.position-Vector3.up*.032f;
        Vector3 to=ports[lineSide].TransformPoint(new Vector3(.016f,.026f,0));
        for(int i=0;i<line.positionCount;i++){
            float t=i/(float)(line.positionCount-1),u=1-t;
            Vector3 point=u*u*u*from+3*u*u*t*(from-Vector3.up*.48f)+3*u*t*t*(to+Vector3.up*.19f)+t*t*t*to;
            line.SetPosition(i,point);visual.Point(i,point);
        }
        visual.Animate();
    }

    void StartFlow()
    {
        if(phase!=Phase.Ready)return;
        infusion.RegisterAttempt(fluids[fluidIndex],true);
        if(!infusion.IsCompleted)return;
        monitor.ClearPressureTrend();
        visual.Run();
        EndInfusion(true);
    }

    void EndInfusion(bool ok)
    {
        phase=Phase.Done;
        ui.gameObject.SetActive(false);
        previous.hint.text=feedback?(ok?"IV sıvı akışı başladı.":"İstemle eşleşmedi. Akış başlatılmadı."):"Seçim kaydedildi.";
        previous.card.SetActive(true);
        Invoke(nameof(BeginMedication),3.2f);
        Invoke(nameof(Hide),3f);
    }
    public TaskMetricTracker medication;
    public enum Drug { Oxytocin, Misoprostol, Carbetocin }
    public Drug orderedDrug=Drug.Oxytocin;
    readonly string[] drugs={"Oksitosin","Misoprostol","Karbetosin"};
    enum DrugStep { Waiting, Order, Select, Finished }
    DrugStep step;
    void BeginMedication()
    {
        if(!medication||step!=DrugStep.Waiting||!infusion.IsCompleted)return;
        medication.gameObject.SetActive(true);
        step=DrugStep.Order;
        title.text="19   /   Uterotonik ilaç";
        instruction.text="Hekim istemini kontrol edin.";
        flowButton.gameObject.SetActive(false);
        choices.gameObject.SetActive(false);
        orderButton.onClick.RemoveAllListeners();
        orderButton.onClick.AddListener(ReadMedication);
        orderButton.gameObject.SetActive(true);

        Show("İstem bekleniyor");
    }
    void ReadMedication()
    {
        if(step!=DrugStep.Order)return;
        medication.RegisterFirstAction();
        medication.RecordSpecificMetric("DrugOrder",drugs[(int)orderedDrug]);
        step=DrugStep.Select;
        ui.gameObject.SetActive(false);
        var tray=GameObject.Find("Tray");
        var stand=new GameObject("Task 19 | Medication tray").transform;
        stand.SetParent(transform,false);
        stand.position=tray?tray.GetComponent<Renderer>().bounds.center+Vector3.up*tray.GetComponent<Renderer>().bounds.extents.y:new Vector3(.45f,1.0475f,2.88f);
        var kit=stand.gameObject.AddComponent<MedicationTray>();
        kit.Build(previous.readout.font,monitor.white,drugs,drugs[(int)orderedDrug],guide,ApplyDrug);
        previous.hint.text="İstem: "+drugs[(int)orderedDrug]+"  •  Serum askısının önündeki tepsiye bakın.";
        previous.card.SetActive(true);
        Invoke(nameof(Hide),5f);
    }
    bool ApplyDrug(int selectedDrug)
    {
        if(step!=DrugStep.Select)return false;
        bool ok=selectedDrug==(int)orderedDrug;
        medication.RecordSpecificMetric("DrugAttempt"+(medication.AttemptCount+1),drugs[selectedDrug]);
        if(ok&&selectedDrug==0&&line&&visual&&visual.Remaining>0){
            step=DrugStep.Finished;StartCoroutine(Transfer());return true;
        }
        if(ok&&selectedDrug==0){
            medication.RegisterAttempt("NoActiveIV",false,"NoActiveIV");
            monitor.MedicationResponse(false);
            medication.CompleteTask(false);
            step=DrugStep.Finished;Cue("Aktif IV hattı yok. Oksitosin uygulanmadı.");
            Invoke(nameof(BeginUrinary),3f);return true;
        }
        medication.RegisterAttempt(drugs[selectedDrug],ok,ok?"":"DrugMismatch");
        monitor.MedicationResponse(ok);
        if(!ok){
            var pad=FindFirstObjectByType<BloodPadVisual>();
            if(pad)pad.IncreaseBleeding();
            if(exam)medication.CompleteTask(false);
        }
        CancelInvoke(nameof(Hide));
        previous.hint.text=feedback?(ok?drugs[selectedDrug]+" uygulandı.":"İlaç istemle uyuşmadı. Kanama arttı."):"Seçim kaydedildi.";
        previous.card.SetActive(true);
        Invoke(nameof(Hide),3f);
        if(medication.IsCompleted){step=DrugStep.Finished;Invoke(nameof(BeginUrinary),3.2f);}
        return medication.IsCompleted;
    }
    public TaskMetricTracker urinary;
    public GameObject catheterAsset;
    public Renderer drainage;
    Transform urinaryTool,bedTarget,bagTarget;
    LineRenderer drain;
    int stage20;
    bool gripping;
    float heldTime;
    LineRenderer placementArc;
    void Prompt(string message){
        if(!guide){Hide();return;}
        Cue(message);
    }
    LineRenderer ProgressArc(Transform parent){
        var ring=new GameObject("Hold progress").AddComponent<LineRenderer>();
        ring.transform.SetParent(parent,false);ring.useWorldSpace=false;
        ring.sharedMaterial=monitor.guideMaterial;ring.widthMultiplier=.006f;
        ring.numCapVertices=4;ring.positionCount=0;
        return ring;
    }
    void DrawProgress(LineRenderer ring,float fraction){
        int count=1+Mathf.RoundToInt(48*Mathf.Clamp01(fraction));
        ring.positionCount=count<2?0:count;
        if(count<2)return;
        for(int i=0;i<count;i++){
            float a=i*Mathf.PI/24;
            ring.SetPosition(i,new Vector3(.062f*Mathf.Sin(a),.009f,.062f*Mathf.Cos(a)));
        }
    }
    void Cue(string msg){
        CancelInvoke(nameof(Hide));
        previous.hint.text=msg;
        previous.card.SetActive(true);
    }
    System.Collections.IEnumerator Transfer()
    {
        Cue("Oksitosin • IV hattında temsili geçiş");
        var marker=new GameObject("IV teaching indicator").AddComponent<LineRenderer>();
        marker.transform.SetParent(transform,false);marker.positionCount=10;
        marker.widthMultiplier=.012f;marker.sharedMaterial=monitor.guideMaterial;
        marker.numCapVertices=5;
        for(float time=0;time<3.6f;time+=Time.deltaTime){
            for(int j=0;j<10;j++){
                float x=Mathf.Clamp01(time/3.6f*1.16f-j*.017f)*(line.positionCount-1);
                int k=Mathf.Min((int)x,line.positionCount-2);
                marker.SetPosition(j,Vector3.Lerp(line.GetPosition(k),line.GetPosition(k+1),x-k));
            }
            yield return null;
        }
        Destroy(marker.gameObject);
        medication.RecordSpecificMetric("VisualIVSide",lineSide==0?"Right":"Left");
        medication.RegisterAttempt(drugs[0],true);
        monitor.MedicationResponse(true);
        Cue(feedback?"Oksitosin uygulandı.":"İşlem kaydedildi.");
        Invoke(nameof(BeginUrinary),2.5f);
    }
    void BeginUrinary(){
        if(!medication.IsCompleted||stage20!=0)return;
        var tray=FindFirstObjectByType<MedicationTray>();
        if(tray)tray.gameObject.SetActive(false);
        previous.card.SetActive(false);
        urinary.gameObject.SetActive(true);stage20=1;
        title.text="20   /   Üriner kateter";
        instruction.text="Hekim istemi   /   Üriner kateter takılması";
        orderButton.onClick.RemoveAllListeners();
        orderButton.onClick.AddListener(PrepareUrinary);
        orderButton.GetComponentInChildren<TMP_Text>().text="Seti hazırla";
        orderButton.gameObject.SetActive(true);
        Show("Yerleştirme bu senaryoda temsili olarak gösterilir.");
    }
    XRSimpleInteractable Zone(string label,Vector3 pos,Vector3 scale,bool visible){
        var go=new GameObject(label);go.transform.SetParent(transform,false);go.transform.position=pos;
        go.AddComponent<BoxCollider>().size=scale;
        if(visible)Part(go.transform,"Hedef",PrimitiveType.Sphere,Vector3.zero,new Vector3(.084f,.022f,.084f),monitor.guideMaterial);
        return go.AddComponent<XRSimpleInteractable>();
    }
    void PrepareUrinary(){
        if(stage20!=1)return;
        stage20=2;urinary.RegisterFirstAction();ui.gameObject.SetActive(false);
        var shelf=GameObject.Find("Tray").GetComponent<Renderer>().bounds;
        var pos=shelf.center+Vector3.up*(shelf.extents.y+.034f);
        var pickup=Zone("Catheter kit",pos,new Vector3(.26f,.1f,.14f),false);
        urinaryTool=pickup.transform;
        var model=Instantiate(catheterAsset,urinaryTool,false);
        model.transform.rotation=Quaternion.Euler(5.18f,83.73f,1.67f);

        var r=model.GetComponentInChildren<Renderer>();
        model.transform.localScale*=.23f/r.bounds.size.x;
        model.transform.position+=pos-r.bounds.center;
        foreach(var c in model.GetComponentsInChildren<Collider>())c.enabled=false;
        pickup.selectEntered.AddListener(e=>{if(stage20==2)stage20=3;});
        if(guide)Cue("Serum askısının önündeki tepsiden sondayı tetik veya Grip ile seçin.");
    }
    System.Collections.IEnumerator ReviewVitals(){
        yield return new WaitForSeconds(3.3f);
        if(output.IsCompleted){monitor.BeginReview();StartCoroutine(FinalTasks());}
    }
    public TaskMetricTracker output;
    [Range(1,9)] public int outputSteps=3;
    Transform connector,gauge,level;
    Vector3 origin,port;
    float motion;
    int amount,entry;
    TMP_Text digits;
    GameObject controls;
    Material gold,navy;
    void UpdateUrinary(){
        if(stage20==3){
            stage20=4;urinary.RecordSpecificMetric("Kit","Selected");
            urinaryTool.GetComponent<Collider>().enabled=false;
            origin=urinaryTool.position;motion=0;
            var target=Zone("Covered catheter target",new Vector3(1.42f,1.06f,2.31f),Vector3.one*.16f,true);
            bedTarget=target.transform;placementArc=ProgressArc(bedTarget);
            target.selectEntered.AddListener(e=>gripping=true);
            target.selectExited.AddListener(e=>gripping=false);
            if(guide)Cue("Örtüdeki hedefte tetik veya Grip tuşunu tutun. Ardından hortumu torbaya bağlayın.");
        }
        if(stage20==4){
            motion=Mathf.Min(1,motion+Time.deltaTime/1.1f);
            var rest=new Vector3(1.21f,1.025f,2.21f);
            if(motion<1){
                urinaryTool.position=Vector3.Lerp(origin,rest,Mathf.SmoothStep(0,1,motion))+Vector3.up*.17f*Mathf.Sin(Mathf.PI*motion);
                return;
            }
            heldTime=Mathf.MoveTowards(heldTime,gripping?1:0,Time.deltaTime/1.35f);
            DrawProgress(placementArc,heldTime);
            urinaryTool.position=Vector3.Lerp(rest,new Vector3(1.29f,.98f,2.29f),Mathf.SmoothStep(0,1,heldTime));
            if(heldTime<1)return;
            stage20=5;bedTarget.gameObject.SetActive(false);
            urinary.RecordSpecificMetric("Placement","Simulated");
            StartCoroutine(ExtendDrain());
        }
    }
    Vector3 PointOnTube(float t){
        Vector3 a=new Vector3(1.28f,.977f,2.29f),b=new Vector3(.77f,.842f,1.93f);
        if(t<.6f){
            float s=t/.6f,u=1-s;
            return u*u*u*a+3*u*u*s*new Vector3(1.09f,.949f,2.24f)+3*u*s*s*new Vector3(.88f,.915f,1.93f)+s*s*s*b;
        }
        float v=(t-.6f)/.4f,w=1-v;
        return w*w*w*b+3*w*w*v*new Vector3(.593f,.704f,1.93f)+3*w*v*v*new Vector3(.708f,.38f,1.94f)+v*v*v*port;
    }
    void DrawDrain(float fraction){
        for(int j=0;j<49;j++)drain.SetPosition(j,PointOnTube(fraction*j/48f));
        connector.position=PointOnTube(fraction);
        connector.up=(PointOnTube(Mathf.Max(0,fraction-.015f))-connector.position).normalized;
    }
    System.Collections.IEnumerator ExtendDrain(){
        drain=new GameObject("Drainage tube").AddComponent<LineRenderer>();
        drain.transform.SetParent(transform,false);drain.sharedMaterial=monitor.white;
        drain.widthMultiplier=.011f;drain.numCornerVertices=4;drain.positionCount=49;
        var bounds=drainage.bounds;
        port=bounds.center+Vector3.up*(bounds.extents.y+.017f);
        connector=new GameObject("Drain plug").transform;connector.SetParent(transform,false);
        Part(connector,"Collar",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.028f,.015f,.028f),monitor.blue);
        Part(connector,"Tip",PrimitiveType.Cylinder,Vector3.down*.018f,new Vector3(.013f,.009f,.013f),monitor.white);
        for(float t=0;t<1;t+=Time.deltaTime/1.55f){
            DrawDrain(.005f+.82f*Mathf.SmoothStep(0,1,t));yield return null;
        }
        DrawDrain(.825f);
        var link=Zone("Drain connection",bounds.center+Vector3.up*.045f,new Vector3(.17f,.34f,.21f),false);
        bagTarget=link.transform;
        Part(bagTarget,"Port",PrimitiveType.Sphere,port-bagTarget.position,Vector3.one*.054f,monitor.guideMaterial);
        link.selectEntered.AddListener(e=>{if(stage20==6)stage20=7;});
        stage20=6;
        Cue("Yatağın yanında, aşağıdaki sarı torbayı tetik veya Grip ile seçin.");
        while(stage20==6)yield return null;
        bagTarget.gameObject.SetActive(false);
        for(float t=0;t<1;t+=Time.deltaTime/.75f){
            DrawDrain(Mathf.Lerp(.825f,1,Mathf.SmoothStep(0,1,t)));yield return null;
        }
        DrawDrain(1);
        urinary.RecordSpecificMetric("Drainage","Connected");
        urinary.RegisterAttempt("CatheterAndBag",true);
        Cue("Drenaj bağlandı. Torbadaki sıvı seviyesini izleyin.");
        yield return new WaitForSeconds(1);
        if(urinary.IsCompleted&&output)yield return Measure();
    }
    TMP_Text Mark(Transform parent,string s,float x,float y,float width,float h){
        var o=new GameObject("Mark",typeof(RectTransform));
        o.transform.SetParent(parent,false);o.transform.localPosition=new Vector3(x,y,-.006f);
        o.transform.localScale=Vector3.one*.004f;
        var label=o.AddComponent<TextMeshPro>();label.font=previous.readout.font;label.text=s;
        label.rectTransform.sizeDelta=new Vector2(width,h)*250;label.alignment=TextAlignmentOptions.Center;
        label.enableAutoSizing=true;label.fontSizeMin=9;label.fontSizeMax=56;return label;
    }
    Transform Block(Transform root,string n,float x,float y,float z,float w,float h,float d,Material m){
        return Part(root,n,PrimitiveType.Cube,new Vector3(x,y,z),new Vector3(w,h,d),m).transform;
    }
    System.Collections.IEnumerator Measure(){
        output.gameObject.SetActive(true);stage20=8;
        amount=Mathf.Clamp(outputSteps,1,9)*10;
        gold=new Material(monitor.white);gold.color=new Color(1,.65f,.09f);
        navy=new Material(monitor.white);navy.color=new Color(.022f,.105f,.145f);
        var b=drainage.bounds;
        var read=Zone("Read output",b.center,new Vector3(.16f,.23f,.16f),false);
        gauge=new GameObject("Graduated meter").transform;gauge.SetParent(transform,false);
        gauge.position=b.center-Vector3.right*(b.extents.x+.008f);
        gauge.rotation=Quaternion.Euler(0,90,0);
        Block(gauge,"Scale",0,0,0,.103f,.181f,.006f,navy);
        level=Block(gauge,"Amber level",-.023f,-.073f,-.004f,.042f,.001f,.002f,gold);
        Mark(gauge,"mL",-.025f,.075f,.041f,.019f);
        for(int j=0;j<=10;j++){
            float y=-.073f+j*.0146f;
            Block(gauge,"Tick",.004f,y,-.005f,.017f,.001f,.001f,monitor.white);
            Mark(gauge,(j*10).ToString(),.03f,y,.032f,.0135f);
        }
        read.selectEntered.AddListener(e=>{if(stage20==9)stage20=10;});
        for(float t=0;t<1;t+=Time.deltaTime/5f){
            FillLevel(Mathf.SmoothStep(0,1,t));yield return null;
        }
        FillLevel(1);stage20=9;
        Cue("21 • Yakından okumak için torbayı tetik veya Grip ile seçin.");
        while(stage20==9)yield return null;
        output.RegisterFirstAction();read.gameObject.SetActive(false);
        previous.card.SetActive(false);
        var copy=Instantiate(gauge,transform);copy.name="Meter close-up";
        var direction=Vector3.ProjectOnPlane(previous.eye.forward,Vector3.up).normalized;
        if(direction.sqrMagnitude<.01f)direction=Vector3.forward;
        var rot=Quaternion.LookRotation(direction)*Quaternion.Euler(14,0,0);
        Vector3 pos=previous.eye.position+rot*Vector3.forward*.61f;
        for(float t=0;t<1;t+=Time.deltaTime/.5f){
            copy.SetPositionAndRotation(Vector3.Lerp(gauge.position,pos,t),Quaternion.Slerp(gauge.rotation,rot,t));
            yield return null;
        }
        copy.SetPositionAndRotation(pos,rot);
        controls=copy.gameObject;
        Block(copy,"Record",.125f,0,0,.142f,.181f,.006f,navy);
        digits=Mark(copy,"0 mL",.125f,.056f,.12f,.039f);
        MeterKey(copy,"-10",.091f,.003f,.058f,()=>Adjust(-10));
        MeterKey(copy,"+10",.159f,.003f,.058f,()=>Adjust(10));
        MeterKey(copy,"Kaydet",.125f,-.054f,.126f,SaveOutput);
        stage20=11;
        if(guide)Cue("Ölçeği okuyun. Tetik veya Grip ile miktarı ayarlayıp kaydedin.");
    }
    void FillLevel(float t){
        float h=Mathf.Max(.0001f,.146f*amount/100f*t);
        level.localScale=new Vector3(.042f,h,.002f);
        level.localPosition=new Vector3(-.023f,-.073f+h*.5f,-.004f);
    }
    void MeterKey(Transform root,string s,float x,float y,float width,Action action){
        var key=Block(root,s,x,y,-.009f,width,.042f,.01f,monitor.blue);
        key.GetComponent<Collider>().enabled=true;
        key.gameObject.AddComponent<XRSimpleInteractable>().selectEntered.AddListener(e=>{if(stage20==11)action();});
        var l=Mark(root,s,x,y,width-.004f,.036f);
        l.transform.localPosition+=Vector3.back*.009f;
    }
    void Adjust(int delta){
        entry=Mathf.Clamp(entry+delta,0,100);digits.text=entry+" mL";
    }
    void SaveOutput(){
        bool ok=entry==amount;
        output.RecordSpecificMetric("ObservedML",amount.ToString());
        output.RecordSpecificMetric("EnteredML",entry.ToString());
        output.RegisterAttempt(entry+" mL",ok,ok?"":"ReadingMismatch");
        if(!ok&&!exam){Cue("Ölçeği tekrar okuyun.");return;}
        if(!ok)output.CompleteTask(false);
        stage20=12;controls.SetActive(false);
        StartCoroutine(ReviewVitals());
        Cue(feedback&&!ok?"Ölçüm hatalı kaydedildi.":"İdrar takibi kaydedildi.");
        Invoke(nameof(Hide),3);
    }
    public FundusFlow repeatMassage;
    public TaskMetricTracker transfusion,warmth;
    Material red,cloth;
    Mesh cover;
    int finalStep;
    Transform unit;
    TransfusionTube bloodTube;
    LineRenderer tubing;
    Vector3 outlet24;
    int side24;
    System.Collections.IEnumerator FinalTasks(){
        while(!monitor.review.IsCompleted)yield return null;
        yield return new WaitForSeconds(3.2f);
        repeatMassage.BeginTask23();
        while(!repeatMassage.continuation.IsCompleted)yield return null;
        monitor.MassageResponse();
        yield return new WaitForSeconds(3.2f);
        transfusion.gameObject.SetActive(true);
        title.text="24   /   Kan transfüzyonu";
        instruction.text="Hekim istemi • Kan transfüzyonunu başlatın.";
        orderButton.gameObject.SetActive(true);
        choices.gameObject.SetActive(false);
        flowButton.gameObject.SetActive(false);
        orderButton.onClick.RemoveAllListeners();
        orderButton.onClick.AddListener(()=>{if(finalStep==0)finalStep=1;});
        orderButton.GetComponentInChildren<TMP_Text>().text="İstemi okudum";
        CancelInvoke(nameof(Hide));Hide();
        Show("İstemi onayladıktan sonra kan torbasını tepsiden alın.");
        while(finalStep==0)yield return null;
        transfusion.RegisterFirstAction();
        orderButton.interactable=false;
        yield return PanelEase.Install(ui).FadeOut();
        ui.gameObject.SetActive(false);
        red=new Material(monitor.white);red.color=new Color(.77f,.021f,.044f);
        red.EnableKeyword("_EMISSION");red.SetColor("_EmissionColor",new Color(.15f,.001f,.002f));
        Vector3 shelf=GameObject.Find("Tray").GetComponent<Renderer>().bounds.center+Vector3.up*.05f;
        var pick=Zone("Blood unit",shelf,new Vector3(.16f,.096f,.23f),false);
        unit=pick.transform;unit.rotation=Quaternion.Euler(90,0,0);
        pick.GetComponent<BoxCollider>().size=new Vector3(.16f,.23f,.09f);
        Block(unit,"Seal",0,0,0,.133f,.214f,.025f,monitor.white);
        var bagFill=Block(unit,"Blood",0,-.005f,-.006f,.122f,.175f,.033f,red);
        Block(unit,"Label",0,.019f,-.024f,.104f,.057f,.003f,navy);
        var tag=Mark(unit,"KAN",0,.019f,.1f,.04f);tag.transform.localPosition+=Vector3.back*.022f;
        for(int i=0;i<5;i++)
            Block(unit,"Scale",-.044f,-.022f-i*.014f,-.024f,i%2==0?.02f:.011f,.0016f,.001f,monitor.white);
        Block(unit,"Hanger",0,.094f,-.015f,.031f,.008f,.004f,navy);
        pick.selectEntered.AddListener(e=>{if(finalStep==1)finalStep=2;});
        Prompt("Tepsideki kan torbasını tetik veya Grip ile alın.");
        while(finalStep==1)yield return null;
        Hide();pick.GetComponent<Collider>().enabled=false;
        var hook=pole.bounds.center;hook.y=pole.bounds.max.y-.025f;
        var end=hook+new Vector3(-.125f,-.107f,0);
        Block(transform,"Blood hook",hook.x-.064f-transform.position.x,hook.y-transform.position.y,hook.z-transform.position.z,.14f,.01f,.01f,monitor.white);
        for(float t=0;t<1;t+=Time.deltaTime/2.1f){
            float u=Mathf.SmoothStep(0,1,t);
            float lift=Mathf.Sin(u*Mathf.PI);
            unit.SetPositionAndRotation(Vector3.Lerp(shelf,end,u)+new Vector3(-.08f,.11f,-.13f)*lift,Quaternion.Euler(90*(1-Mathf.SmoothStep(0,1,u)),0,5*lift));
            yield return null;
        }
        unit.SetPositionAndRotation(end,Quaternion.identity);
        outlet24=end-Vector3.up*.174f;
        side24=lineSide==0?1:0;
        var port24=Zone("Blood access",ports[side24].position,Vector3.one*.145f,true);
        port24.selectEntered.AddListener(e=>{if(finalStep==2)finalStep=3;});
        Prompt("İşaretli damar yolunu tetik veya Grip ile seçin.");
        while(finalStep==2){port24.transform.position=ports[side24].position+ports[side24].up*.04f;yield return null;}
        Hide();port24.gameObject.SetActive(false);
        transfusion.RecordSpecificMetric("Side",side24==0?"Right":"Left");
        tubing=new GameObject("Blood line").AddComponent<LineRenderer>();
        tubing.transform.SetParent(transform,false);tubing.widthMultiplier=.006f;tubing.positionCount=40;tubing.sharedMaterial=monitor.white;
        tubing.numCornerVertices=4;tubing.numCapVertices=4;
        Part(unit,"Outlet",PrimitiveType.Cylinder,Vector3.down*.117f,new Vector3(.016f,.014f,.016f),monitor.white);
        chamberGlass=new Material(bagTemplate.GetComponent<Renderer>().sharedMaterial);
        chamberGlass.SetTexture("_BaseMap",Texture2D.whiteTexture);
        foreach(var keyword in new[]{"_ALPHATEST_ON","_EMISSION","_METALLICSPECGLOSSMAP","_NORMALMAP","_OCCLUSIONMAP","_ALPHAPREMULTIPLY_ON"})chamberGlass.DisableKeyword(keyword);
        chamberGlass.SetFloat("_SrcBlend",5);chamberGlass.SetFloat("_DstBlend",10);
        chamberGlass.SetFloat("_AlphaClip",0);chamberGlass.SetFloat("_Metallic",0);
        chamberGlass.SetFloat("_ZWrite",0);chamberGlass.renderQueue=3010;
        chamberGlass.SetColor("_BaseColor",new Color(.75f,.92f,1,.19f));
        chamberGlass.color=new Color(.8f,.95f,1,.2f);
        Part(unit,"Chamber",PrimitiveType.Cylinder,Vector3.down*.151f,new Vector3(.021f,.023f,.021f),chamberGlass);
        Part(unit,"Reservoir",PrimitiveType.Cylinder,Vector3.down*.166f,new Vector3(.017f,.008f,.017f),red);
        tubing.enabled=false;
        bloodTube=tubing.gameObject.AddComponent<TransfusionTube>();
        bloodTube.Init(chamberGlass,red);
        var pulseDrop=Part(unit,"Drop",PrimitiveType.Sphere,new Vector3(0,-.135f,-.011f),Vector3.one*.007f,red);
        pulseDrop.SetActive(false);
        var valve=Zone("Start blood",outlet24+Vector3.up*.02f,Vector3.one*.125f,true);
        valve.selectEntered.AddListener(e=>{if(finalStep==3)finalStep=4;});
        Prompt("Torbanın altındaki turkuaz hedefi seçerek akışı başlatın.");
        while(finalStep==3)yield return null;
        Hide();valve.gameObject.SetActive(false);

        pulseDrop.SetActive(true);bloodDrop=pulseDrop.transform;flowStart=Time.time;
        for(float t=0;t<1;t+=Time.deltaTime/5f){
            bloodTube.fraction=Mathf.Clamp01(t);
            float loss=.007f*t;
            bagFill.localScale=new Vector3(.122f,.175f-loss,.033f);
            bagFill.localPosition=new Vector3(0,-.005f-loss*.5f,-.006f);

            yield return null;
        }
        bloodTube.fraction=1;
        transfusion.RegisterAttempt("BloodFlow",true);
        monitor.BloodResponse();
        if(!transfusion.IsCompleted)yield break;
        if(feedback)Cue("Kan transfüzyonu başladı.");
        yield return new WaitForSeconds(2);Hide();
        warmth.gameObject.SetActive(true);
        cloth=new Material(monitor.white);cloth.color=new Color(.46f,.76f,.79f);
        var folded=Zone("Folded blanket",new Vector3(1.49f,.98f,1.42f),new Vector3(.85f,.16f,.22f),false);
        for(int j=0;j<3;j++)Block(folded.transform,"Fold",0,j*.026f,0,.85f,.024f,.2f,j==1?monitor.white:cloth);
        folded.selectEntered.AddListener(e=>{if(finalStep==4)finalStep=5;});
        Prompt("Yatağın ayak ucundaki pikeyi tetik veya Grip ile alın.");
        while(finalStep==4)yield return null;
        warmth.RegisterFirstAction();folded.gameObject.SetActive(false);
        var obj=new GameObject("Patient blanket");obj.transform.SetParent(transform,true);
        cover=new Mesh();obj.AddComponent<MeshFilter>().sharedMesh=cover;
        obj.AddComponent<MeshRenderer>().sharedMaterial=cloth;
        var vertices=new Vector3[33*49];var tris=new int[32*48*6];int n=0;
        for(int z=0;z<48;z++)for(int x=0;x<32;x++){
            int p=z*33+x;tris[n++]=p;tris[n++]=p+33;tris[n++]=p+1;tris[n++]=p+1;tris[n++]=p+33;tris[n++]=p+34;
        }
        cover.vertices=vertices;cover.triangles=tris;
        var edge=Zone("Blanket edge",Vector3.zero,new Vector3(.86f,.15f,.15f),true);
        bool pull=false;edge.selectEntered.AddListener(e=>pull=true);edge.selectExited.AddListener(e=>pull=false);
        Prompt("Turkuaz kenarda tetik veya Grip tuşunu basılı tutun.");
        var ring=ProgressArc(edge.transform);
        float opened=0;
        do{
            if(pull)opened=Mathf.Min(1,opened+Time.deltaTime/2);
            DrawProgress(ring,opened);
            float length=.22f+1.42f*Mathf.SmoothStep(0,1,opened);
            for(int z=0;z<=48;z++)for(int x=0;x<=32;x++){
                float dx=(x-16)*.034f,ypos=1.26f+length*z/48;
                float y=1.015f+.178f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.65f,2.32f,ypos));
                y-=.30f*Mathf.Pow(Mathf.Abs(dx)/.544f,4);
                y+=.012f*Mathf.Sin(39*dx+2*ypos)+.008f*Mathf.Cos(27*ypos+dx*7);
                vertices[z*33+x]=new Vector3(1.5f+dx,y,ypos);
            }
            cover.vertices=vertices;cover.RecalculateNormals();cover.RecalculateBounds();
            edge.transform.position=vertices[48*33+11]+Vector3.up*.026f;
            yield return null;
        }while(opened<1);
        Hide();edge.gameObject.SetActive(false);
        warmth.RegisterAttempt("Covered",true);
        Cue("Pike örtüldü. Vücut ısısı korundu. Senaryo tamamlandı.");
        yield return new WaitForSeconds(2);Results();
    }
    void FollowBlood(){
        var to=ports[side24].TransformPoint(new Vector3(.016f,.026f,0));
        for(int i=0;i<40;i++){
            float t=i/39f,u=1-t;
            tubing.SetPosition(i,u*u*u*outlet24+3*u*u*t*(outlet24-Vector3.up*.45f)+3*u*t*t*(to+Vector3.up*.3f)+t*t*t*to);
        }
        if(bloodTube)bloodTube.UpdateTube(tubing);
    }
    readonly int[] ids={1,2,3,4,5,6,7,8,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25};
    readonly string[] namesEnd={"Tanışma","Kimlik doğrulama","İşlemi açıklama","Mahremiyet","Kanama değerlendirmesi","Yardım çağrısı","Fundus teması","Fundus değerlendirmesi","Fundus masajı","Hava yolu","Oksijen","Monitör bağlantısı","Vital bulgular","Damar yolu","Kan örnekleri","IV sıvı","Uterotonik","Üriner kateter","İdrar takibi","Tekrar ölçüm","Masaja devam","Kan transfüzyonu","Vücut ısısı"};
    TaskResultRecord[] rows=new TaskResultRecord[26];
    TMP_Text[,] cells=new TMP_Text[6,5];
    TMP_Text pager;
    Button back,next;
    int page;
    void Results(){
        var guidance=FindFirstObjectByType<WardGuidance>();
        if(ui)ui.gameObject.SetActive(false);
        if(guidance)guidance.FinishGuidance();
        previous.card.SetActive(false);
        bool test=ScenarioStartController.IsTestMode;
        string source=test?"Test modu • Veritabanına yazılmadı":"SQLite • Oturum "+ScenarioStartController.ActiveExperimentId;
        if(test){
            foreach(var tracker in FindObjectsByType<TaskMetricTracker>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                var r=tracker.TestResult;if(r!=null&&r.TaskId>0&&r.TaskId<=25)rows[r.TaskId]=r;
            }
        }else try{
            foreach(var r in ExperimentDatabase.GetTaskResults(ScenarioStartController.ActiveExperimentId))
                if(r.TaskId>0&&r.TaskId<=25&&(rows[r.TaskId]==null||rows[r.TaskId].Id<r.Id))rows[r.TaskId]=r;
        }catch(Exception err){source="Kayıtlar okunamadı";Debug.LogWarning(err.Message);}
        int count=0,score=0,first=0,tries=0,extra=0;
        double duration=0;
        foreach(int id in ids){
            var r=rows[id];if(r==null||!r.Completed)continue;
            count++;score+=r.Score;tries+=r.AttemptCount;extra+=r.IrrelevantActionCount;
            if(r.FirstAttemptCorrect)first++;duration+=r.TaskDurationSeconds;
        }
        ui=Panel(transform,"Session results",960,756,true);ui.localScale=Vector3.one*.00079f;
        Text(ui,"Senaryo sonuçları",0,328,910,36).color=mint;
        Text(ui,source+"   •   "+count+" / 23 kayıt   •   8–10 birlikte puanlanır",0,280,935,21);
        string[] stats={"Puan","İlk denemede doğru","Deneme","Görev süreleri toplamı"};
        string[] nums={count>0?score+" / "+count:"—",first.ToString(),tries.ToString(),TimeSpan.FromSeconds(duration).ToString(@"hh\:mm\:ss")};
        for(int i=0;i<4;i++){
            float x=(i-1.5f)*226;
            var tile=Rect(ui,"Stat",x,199,216,90);var bg=tile.gameObject.AddComponent<Image>();bg.raycastTarget=false;bg.color=new Color32(23,64,79,255);
            Text(tile,stats[i],0,19,212,18);Text(tile,nums[i],0,-14,210,30).color=mint;
        }
        for(int i=0;i<6;i+=2){
            var stripe=Rect(ui,"Row",0,65-48*i,908,46).gameObject.AddComponent<Image>();
            stripe.raycastTarget=false;stripe.color=new Color32(255,255,255,12);
        }
        string[] columns={"Görev","Puan","Deneme","Süre","Sonuç"};
        float[] xPos={-252,-6,111,232,371},width={392,80,120,112,150};
        for(int j=0;j<5;j++){
            var h=Text(ui,columns[j],xPos[j],116,width[j],21);h.color=mint;
            if(j==0)h.alignment=TextAlignmentOptions.Left;
            for(int i=0;i<6;i++){
                var c=Text(ui,"",xPos[j],65-48*i,width[j],23);cells[i,j]=c;
                if(j==0)c.alignment=TextAlignmentOptions.Left;
            }
        }
        Text(ui,"Görev dışı etkileşimler   "+extra+"     •     Eksik kayıtlar puana dahil edilmez.",0,-226,910,20);
        back=Key(ui,"Önceki",-366,-304,166,66,()=>ShowResults(page-1));
        next=Key(ui,"Sonraki",366,-304,166,66,()=>ShowResults(page+1));
        pager=Text(ui,"",-175,-304,166,24);
        filter=Key(ui,"Tekrar gerekenler",94,-304,313,66,()=>{reviewOnly=!reviewOnly;ShowResults(0);});
        for(int i=0;i<ids.Length;i++){
            var item=rows[ids[i]];
            if(item!=null && item.Completed && (!item.FinalCorrect || !item.FirstAttemptCorrect || item.TechnicalFlag))needsReview.Add(i);
        }
        filter.interactable=needsReview.Count>0;
        ShowResults(0);Place();
    }
    bool reviewOnly;
    Button filter;
    readonly System.Collections.Generic.List<int> needsReview=new System.Collections.Generic.List<int>();
    void ShowResults(int n){
        int length=reviewOnly?needsReview.Count:ids.Length;
        int pages=Mathf.Max(1,(length+5)/6);
        page=Mathf.Clamp(n,0,pages-1);pager.text=(page+1)+" / "+pages;
        filter.GetComponentInChildren<TMP_Text>().text=reviewOnly?"Tüm görevler":"Tekrar gerekenler ("+needsReview.Count+")";
        back.interactable=page>0;next.interactable=page<pages;
        for(int i=0;i<6;i++){
            int k=page*6+i;
            for(int j=0;j<5;j++)cells[i,j].text="";
            if(k>=length)continue;
            if(reviewOnly)k=needsReview[k];
            int id=ids[k];var r=rows[id];
            cells[i,0].text=(id==8?"08–10":id.ToString("00"))+"   "+namesEnd[k];
            bool ok=r!=null&&r.Completed;
            cells[i,1].text=ok?r.Score.ToString():"—";
            cells[i,2].text=ok?r.AttemptCount.ToString():"—";
            cells[i,3].text=ok?r.TaskDurationSeconds.ToString("0.0")+" sn":"—";
            cells[i,4].text=!ok?"Kayıt yok":r.TechnicalFlag?"Teknik":!r.FinalCorrect?"Hatalı":r.FirstAttemptCorrect?"Doğru":"Düzeltildi";
            cells[i,4].color=ok&&r.FinalCorrect&&r.FirstAttemptCorrect&&!r.TechnicalFlag?mint:new Color32(255,192,128,255);
        }
    }
}