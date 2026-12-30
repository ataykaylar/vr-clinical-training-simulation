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
            xr.selectEntered.AddListener(e=>{if(picked>=0&&pending<0)pending=id;});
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
        if(pending>=0){int id=pending;pending=-1;Attach(id);}
        if(filling>=0)
        {
            tube.transform.position=ports[filling].position+Vector3.up*.03f;
            float t=Mathf.Clamp01((Time.time-fillStart)/1.25f);
            liquid.localScale=new Vector3(.025f,.042f*t+.001f,.025f);liquid.localPosition=Vector3.up*(.006f+.042f*t);
            if(t>=1){filling=-1;tube.SetActive(false);title.text="Kan örnekleri   "+total+" / 3";Show(total>=3?"Örnekleri kontrol edip kaydedin.":"Sonraki tüpü seçin.");}
        }
    }
}