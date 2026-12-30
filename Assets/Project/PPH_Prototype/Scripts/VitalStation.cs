using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using System;

public class VitalStation : MonoBehaviour
{
    public AirwayOxygenFlow previous;
    public TaskMetricTracker connection,record;
    public Transform chest,arm,elbow,finger,monitor;
    public Material guideMaterial,white,blue;
    public int systolic=90,diastolic=50,pulse=128,respiration=28,saturation=92;
    readonly string[] names={"EKG","Manşet","SpO2 probu"};
    readonly string[] sites={"göğüs","üst kol","işaret parmağı"};
    readonly string[] fields={"TA üst","TA alt","Nabız","Solunum","SpO2"};
    readonly string[] keys={"Systolic","Diastolic","HeartRate","Respiration","SpO2"};
    readonly string[] entry={"","","","",""};
    readonly bool[] done=new bool[3];
    readonly GameObject[] targets=new GameObject[3], devices=new GameObject[3];
    readonly Button[] options=new Button[3];
    readonly TMP_Text[] values=new TMP_Text[5];
    RectTransform ui,connectPage,form,display;
    TMP_Text status,notice,readings,wall;
    int selected=-1,field,pending=-1;
    float readyAt=-1;
    bool started,guide,feedback,exam;
    Vector3 anchor;
    Quaternion facing;
    LineRenderer wave;
    readonly Color32 mint=new Color32(84,235,203,255);
    readonly Color32 dark=new Color32(12,34,48,255);
    int[] Expected=>new[]{systolic,diastolic,pulse,respiration,saturation};
    string Report=>"TA "+systolic+"/"+diastolic+"     Nabız "+pulse+"     Solunum "+respiration+"     SpO2 %"+saturation;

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
    void Build()
    {
        ui=Panel(transform,"Monitor control",790,530,true);ui.localScale=Vector3.one*.00081f;
        connectPage=Rect(ui,"Connect",0,0,790,530);
        Text(connectPage,"Hasta monitörü",0,194,730,38).color=mint;
        Text(connectPage,"Ekipmanı seçin, ardından hastadaki noktayı Grip ile tutun.",0,110,750,23);
        for(int i=0;i<3;i++){
            int id=i;
            options[i]=Key(connectPage,names[i],(i-1)*245,0,225,96,()=>Pick(id));
            targets[i]=new GameObject("Sensor site "+i);targets[i].transform.SetParent(transform,false);
            var hit=targets[i].AddComponent<SphereCollider>();hit.radius=i==2?.052f:.071f;
            var xr=targets[i].AddComponent<XRSimpleInteractable>();
            xr.selectEntered.AddListener(e=>{if(selected>=0 && pending<0)pending=id;});
            Part(targets[i].transform,"Site",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.045f,guideMaterial);
            targets[i].SetActive(false);
            devices[i]=new GameObject(names[i]);devices[i].transform.SetParent(transform,false);devices[i].SetActive(false);
        }
        status=Text(connectPage,"0 / 3 bağlantı",0,-132,730,25);
        for(int i=0;i<3;i++){
            var mount=new GameObject("Chest contact").transform;
            mount.SetParent(devices[0].transform,false);
            mount.localPosition=i==0?new Vector3(.03364f,.08395f,.12014f):i==1?new Vector3(-.01454f,.04782f,.14077f):new Vector3(-.05852f,.08770f,.11689f);
            mount.localRotation=Quaternion.FromToRotation(Vector3.up,i==0?new Vector3(.012f,.566f,.823f):i==1?new Vector3(.045f,.402f,.912f):new Vector3(-.065f,.567f,.819f));
            Part(mount,"Electrode",PrimitiveType.Sphere,Vector3.zero,new Vector3(.039f,.009f,.039f),white);
            Part(mount,"Contact",PrimitiveType.Sphere,Vector3.up*.005f,Vector3.one*.012f,blue);
        }
        Part(devices[1].transform,"Cuff",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.153f,.062f,.153f),blue);
        Part(devices[1].transform,"Fastener",PrimitiveType.Cylinder,new Vector3(0,.032f,0),new Vector3(.156f,.009f,.156f),white);
        Part(devices[2].transform,"Clip",PrimitiveType.Cube,Vector3.zero,new Vector3(.033f,.029f,.058f),white);
        Part(devices[2].transform,"Sensor",PrimitiveType.Cube,Vector3.up*.015f,new Vector3(.023f,.006f,.038f),blue);
        form=Rect(ui,"Vital record",0,0,790,530);form.gameObject.SetActive(false);
        readings=Text(form,Report,0,213,770,25);readings.color=mint;
        for(int i=0;i<5;i++){
            int id=i;
            var b=Key(form,fields[i],-211,123-i*65,313,55,()=>Focus(id));
            values[i]=b.GetComponentInChildren<TMP_Text>();
        }
        for(int i=0;i<12;i++){
            int id=i;
            Key(form,i==9?"Sil":i==10?"0":i==11?"İleri":(i+1).ToString(),53+i%3*124,122-i/3*73,110,62,()=>InputKey(id));
        }
        Key(form,"Kaydet",177,-163,358,61,Submit);
        notice=Text(form,"",0,-226,755,21);
        display=Panel(transform,"Bedside vitals",600,400,false);
        display.position=monitor.position+new Vector3(0,.043f,-.087f);
        display.rotation=Quaternion.identity;display.localScale=Vector3.one*.00056f;
        wall=Text(display,"BAĞLANTI BEKLENİYOR",0,0,580,32);wall.color=mint;
        wall.rectTransform.sizeDelta=new Vector2(570,270);
        wave=new GameObject("Simulated ECG").AddComponent<LineRenderer>();
        wave.transform.SetParent(display,false);wave.useWorldSpace=false;wave.positionCount=128;
        wave.widthMultiplier=.002f;wave.sharedMaterial=guideMaterial;wave.enabled=false;
        Place();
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
    public void Pick(int id)
    {
        if(!started||selected>=0||connection.IsCompleted||id<0||id>2||done[id])return;
        selected=id;connection.RegisterFirstAction();ui.gameObject.SetActive(false);
        for(int i=0;i<3;i++)targets[i].SetActive(true);
        previous.hint.text=names[id]+"  •  "+sites[id]+" noktasını Grip ile seçin.";
        previous.card.SetActive(guide);
    }
    int Count()=> (done[0]?1:0)+(done[1]?1:0)+(done[2]?1:0);
    public void Attach(int site)
    {
        if(selected<0||site<0||site>2||connection.IsCompleted)return;
        int id=selected;selected=-1;
        previous.card.SetActive(false);
        for(int i=0;i<3;i++)targets[i].SetActive(false);
        ui.gameObject.SetActive(true);Place();
        bool ok=id==site;
        connection.RecordSpecificMetric("Connection"+(connection.AttemptCount+1),names[id]+" / "+sites[site]);
        if(!ok){
            connection.RegisterAttempt(names[id],false,"WrongSite");
            status.text=feedback?"Bağlantı noktasını tekrar değerlendirin.":"Bağlantıyı tekrarlayın.";
            return;
        }
        done[id]=true;devices[id].SetActive(true);options[id].interactable=false;
        options[id].GetComponentInChildren<TMP_Text>().text=names[id]+"  •  Bağlı";
        status.text=Count()+" / 3 bağlantı";
        if(Count()!=3)return;
        connection.RegisterAttempt("ECG+Cuff+SpO2",true);
        if(!connection.IsCompleted)return;
        record.gameObject.SetActive(true);
        connectPage.gameObject.SetActive(false);form.gameObject.SetActive(true);PanelEase.Install(ui).Reveal();
        wall.text="TA   "+systolic+"/"+diastolic+" mmHg\nNabız   "+pulse+" /dk\nSolunum   "+respiration+" /dk\nSpO2   %"+saturation;
        wall.rectTransform.anchoredPosition=Vector2.down*40;
        wave.enabled=true;Focus(0);
    }
    public void ClearPressureTrend()
    {
        if(wall)wall.text=wall.text.Replace("  (düşüyor)","");
    }
    public void ShowPressureTrend()
    {
        if(wall && !wall.text.Contains("düşüyor"))
            wall.text=wall.text.Replace("mmHg","mmHg  (düşüyor)");
    }
    void Focus(int i)
    {
        field=i;
        for(int j=0;j<5;j++){values[j].text=fields[j]+"    "+(entry[j]==""?"—":entry[j]);values[j].color=j==field?mint:Color.white;}
        notice.text="Değerleri girin. Alan değiştirmek için İleri’ye basın.";
    }
    public void InputKey(int key)
    {
        var record=activeReview?review:this.record;
        if(!record.IsStarted||record.IsCompleted)return;
        record.RegisterFirstAction();
        if(key==11){Focus((field+1)%5);return;}
        if(key==9)entry[field]="";
        else if(entry[field].Length<3)entry[field]+=key==10?"0":(key+1).ToString();
        Focus(field);
    }
    public void Submit()
    {
        var record=activeReview?review:this.record;
        if(!record.IsStarted||record.IsCompleted)return;
        var expected=Expected;
        for(int i=0;i<5;i++)if(entry[i]==""){Focus(i);notice.text="Eksik alanı doldurun.";return;}
        bool ok=true;
        for(int i=0;i<5;i++){
            record.RecordSpecificMetric(keys[i]+"_"+(record.AttemptCount+1),entry[i]);
            if(entry[i]!=expected[i].ToString())ok=false;
        }
        record.RegisterAttempt(string.Join("/",entry),ok,ok?"":"VitalMismatch");
        if(!ok&&!exam){notice.text="Kaydı monitörle karşılaştırıp tekrar deneyin.";return;}
        if(!ok)record.CompleteTask(false);
        if(record.IsCompleted){ui.gameObject.SetActive(false);previous.hint.text=feedback?(ok?"Vital bulgular doğru kaydedildi.":"Kaydedilen değerler monitörle eşleşmedi."):"Kayıt tamamlandı.";previous.card.SetActive(true);Invoke(nameof(Hide),3);}
    }
    void Hide()=>previous.card.SetActive(false);
    void LateUpdate()
    {
        if(!ScenarioStartController.IsScenarioRunning)return;
        if(!started){
            if(!previous.oxygen.IsCompleted)return;
            if(readyAt<0)readyAt=Time.time+3.2f;
            if(Time.time<readyAt)return;
            started=true;
            var mode=(ExperimentConfig.ScenarioMode??"").ToLowerInvariant();
            exam=!ScenarioStartController.IsTestMode&&(mode.Contains("değerlendirme")||mode.Contains("assessment"));
            guide=ScenarioStartController.IsTestMode||(!exam&&ExperimentConfig.GuidanceEnabled);
            feedback=ScenarioStartController.IsTestMode||ExperimentConfig.ImmediateFeedbackEnabled;
            connection.gameObject.SetActive(true);Build();
        }
        if(pending>=0){int id=pending;pending=-1;Attach(id);}
        if(ui.gameObject.activeSelf && ((anchor-previous.eye.position).sqrMagnitude>.16f ||
            Vector3.Dot(previous.eye.forward,facing*Vector3.forward)<.3f)) Place();
        devices[0].transform.SetPositionAndRotation(chest.position,chest.rotation);
        devices[1].transform.position=Vector3.Lerp(arm.position,elbow.position,.54f);
        devices[1].transform.up=arm.position-elbow.position;
        devices[2].transform.SetPositionAndRotation(finger.position, finger.rotation*Quaternion.Euler(90,0,0));
        if(selected>=0)for(int i=0;i<3;i++)targets[i].transform.position=(i==0?devices[0].transform.GetChild(1).position:devices[i].transform.position)+Vector3.up*(i==1?.083f:.026f);
        if(wave.enabled)for(int i=0;i<128;i++){
            float t=Mathf.Repeat(i/32f-Time.time*pulse/60f,1);
            float y=Mathf.Max(0,1-Mathf.Abs(t-.43f)*12)-.32f*Mathf.Max(0,1-Mathf.Abs(t-.54f)*14)+.16f*Mathf.Max(0,1-Mathf.Abs(t-.77f)*6);
            wave.SetPosition(i,new Vector3(-270+i*4.24f,120+y*56,-4));
        }
    }
    public TaskMetricTracker review;
    bool activeReview;
    GameObject check;
    public void BeginReview(){
        if(!review||review.IsStarted||!record.IsCompleted)return;
        review.gameObject.SetActive(true);
        review.RecordSpecificMetric("ScenarioMinutesElapsed","5");
        previous.hint.text="5 dakika sonra • Monitörün altındaki düğmeyi Grip ile seçin.";
        previous.card.SetActive(true);
        check=GameObject.CreatePrimitive(PrimitiveType.Cube);
        check.name="Repeat vitals";check.transform.SetParent(transform,false);
        check.transform.SetPositionAndRotation(display.position+new Vector3(0,-.142f,-.045f),display.rotation);
        check.transform.localScale=new Vector3(.19f,.059f,.032f);
        check.GetComponent<Renderer>().sharedMaterial=guideMaterial;
        var label=Text(display,"TEKRAR ÖLÇ",0,-254,340,27);
        label.rectTransform.localPosition+=Vector3.back*120;
        label.color=new Color(.02f,.12f,.14f);
        check.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>().selectEntered.AddListener(e=>{
            if(activeReview)return;
            activeReview=true;check.SetActive(false);label.gameObject.SetActive(false);
            review.RegisterFirstAction();StartCoroutine(MeasureAgain());
        });
    }
    System.Collections.IEnumerator MeasureAgain(){
        previous.card.SetActive(false);
        string original=wall.text;
        for(int i=0;i<3;i++){
            wall.text="Ölçülüyor"+new string('.',i+1);
            yield return new WaitForSeconds(.65f);
        }
        wall.text=original;
        for(int i=0;i<5;i++)entry[i]="";
        readings.text="5. dakika   /   "+Report;
        readings.fontSize=21;
        connectPage.gameObject.SetActive(false);form.gameObject.SetActive(true);
        Focus(0);ui.gameObject.SetActive(true);Place();
    }
}