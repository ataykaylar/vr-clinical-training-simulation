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
        instruction=Text(ui,"İntraket seçin. Koldaki hedefi Grip ile tutun.",0,160,758,22);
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
    void OnDestroy(){if(cap)Destroy(cap);if(blood)Destroy(blood);}
    public void Pick(int id)
    {
        if(!started||id<0||id>=7||picked>=0||samples.IsCompleted||taken[id]||!ui.gameObject.activeSelf)return;
        picked=id;(collecting?samples:access).RegisterFirstAction();
        ui.gameObject.SetActive(false);
        foreach(var site in sites)site.gameObject.SetActive(true);
        previous.hint.text=names[id]+(collecting?" tüp • Bir bağlantıyı Grip ile seçin.":" intraket • Boş bir hedefi Grip ile seçin.");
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
        previous.hint.text=fluids[id]+" · Damar yollarından birini Grip ile seçin.";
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
            medication.CompleteTask(false);
            step=DrugStep.Finished;Cue("Aktif IV hattı yok. Oksitosin uygulanmadı.");
            Invoke(nameof(BeginUrinary),3f);return true;
        }
        medication.RegisterAttempt(drugs[selectedDrug],ok,ok?"":"DrugMismatch");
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
        if(guide)Cue("Serum askısının önündeki tepsiden sondayı Grip ile seçin.");
    }
    void UpdateUrinary(){
        if(stage20==3){
            stage20=4;urinary.RecordSpecificMetric("Kit","Selected");
            urinaryTool.gameObject.SetActive(false);
            var target=Zone("Covered catheter target",new Vector3(1.42f,1.06f,2.31f),Vector3.one*.16f,true);
            bedTarget=target.transform;
            target.selectEntered.AddListener(e=>gripping=true);
            target.selectExited.AddListener(e=>gripping=false);
            if(guide)Cue("Sonda seçildi. Örtüdeki hedefte Grip tuşunu basılı tutun.");
        }
        if(stage20==4){
            heldTime=gripping?heldTime+Time.deltaTime:0;
            bedTarget.localScale=Vector3.one*(1-.35f*Mathf.Clamp01(heldTime));
            if(heldTime<1)return;
            stage20=5;bedTarget.gameObject.SetActive(false);
            urinary.RecordSpecificMetric("Placement","Simulated");
            var b=drainage.bounds;
            var link=Zone("Drain connection",b.center, b.size+Vector3.one*.09f,false);
            bagTarget=link.transform;
            Part(bagTarget,"Port",PrimitiveType.Sphere,Vector3.up*b.extents.y,Vector3.one*.055f,monitor.guideMaterial);
            link.selectEntered.AddListener(e=>{if(stage20==5)stage20=6;});
            if(guide)Cue("Yatak kenarındaki sarı drenaj torbasını Grip ile bağlayın.");
        }
        if(stage20==6){
            stage20=7;bagTarget.gameObject.SetActive(false);
            drain=new GameObject("Drainage tube").AddComponent<LineRenderer>();
            drain.transform.SetParent(transform,false);drain.sharedMaterial=monitor.white;
            drain.widthMultiplier=.008f;drain.numCornerVertices=6;
            var b=drainage.bounds;
            Vector3[] path={new Vector3(1.48f,.85f,2.04f),new Vector3(1.45f,.81f,1.92f),new Vector3(1.31f,.81f,1.83f),new Vector3(1.05f,.84f,1.83f),new Vector3(.88f,.83f,1.86f),new Vector3(.84f,.75f,1.89f),new Vector3(.85f,.53f,1.92f),b.center+Vector3.up*b.extents.y};
            drain.positionCount=path.Length;drain.SetPositions(path);
            urinary.RecordSpecificMetric("Drainage","Connected");
            urinary.RegisterAttempt("CatheterAndBag",true);
            Cue("Üriner kateter ve drenaj torbası bağlandı.");
            Invoke(nameof(Hide),3f);
        }
    }
}