using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

[DefaultExecutionOrder(-120)]
public sealed class WardGuidance : MonoBehaviour
{
    public PphRoomLayout room;
    public PrivacyScreenTask privacy;
    public AirwayOxygenFlow oxygen;
    public BloodPadVisual pad;
    public FundusFlow fundus;
    Button start,help;
    TMP_Text title,description,label;
    RectTransform page;
    public void FinishGuidance(){
        announced=true;
        if(cue)cue.SetActive(false);
        if(privacy.dialogue)privacy.dialogue.SetActive(false);
    }
    GameObject cue;
    bool showing,announced;
    System.Collections.IEnumerator Start(){
        yield return null;
        WardControls.EnsureBindings();
    }
    void Awake()
    {
        foreach(var panel in room.panels) PanelEase.Install(panel);
        PanelEase.Install(fundus.canvas.transform);
        PanelEase.Install(fundus.GetComponentInChildren<FundusContactUI>(true).transform);
        PanelEase.Install(oxygen.flowPanel.transform);
        PanelEase.Install(oxygen.card.transform);
        PanelEase.Install(privacy.prompt.transform.parent);
        page=room.panels[0];
        var p=page.Find("StartPanel");
        title=p.Find("TitleText").GetComponent<TMP_Text>();
        description=p.Find("DescriptionText").GetComponent<TMP_Text>();
        start=p.Find("Button_StartScenario").GetComponent<Button>();
        help=Instantiate(start,p,false);help.name="HowToPlay";
        help.onClick=new Button.ButtonClickedEvent();
        help.onClick.AddListener(()=>{showing=!showing;Layout();});
        label=help.GetComponentInChildren<TMP_Text>(true);
        help.image.color=new Color32(35,85,106,255);
        label.color=Color.white;
        Layout();
        cue=Instantiate(privacy.prompt.transform.parent.gameObject,room.head,false);
        cue.name="Pad guidance";cue.SetActive(false);
        cue.GetComponentInChildren<TMP_Text>(true).text="Ped ıslandı. Kanamayı değerlendirmek için ışını pede yöneltin ve tetik veya Grip tuşuna basın.";
        PanelEase.Install(cue.transform);
    }
    void Layout()
    {
        page.sizeDelta=new Vector2(600,showing?630:450);
        title.text=showing?"Nasıl oynanır?":"Başlangıç";
        title.rectTransform.anchoredPosition=new Vector2(0,showing?257:158);
        description.rectTransform.sizeDelta=new Vector2(530,showing?398:85);
        description.rectTransform.anchoredPosition=new Vector2(0,showing?12:65);
        description.fontSize=showing?23:26;
        description.alignment=showing?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;
        description.text=showing?
        "<color=#68E6D4><b>Hareket</b></color>\nSol çubukla yürü. Sağ çubukla sağa veya sola dön.\n\n<color=#68E6D4><b>Tetik veya Grip</b></color>\nHer iki elde de işaret parmağınla tetiğe veya orta parmağınla Grip'e basabilirsin. İkisi de menülerde ve nesnelerde çalışır.\n\n<color=#68E6D4><b>Taşıma</b></color>\nTuşu basılı tut, hedefte bırak. Avuç temasında tuşa basma.":
        "Hazır olduğunuzda senaryoyu başlatın.";
        start.gameObject.SetActive(!showing);
        ((RectTransform)start.transform).anchoredPosition=new Vector2(0,-44);
        label.text=showing?"Geri":"Nasıl oynanır?";
        ((RectTransform)help.transform).anchoredPosition=new Vector2(0,showing?-246:-145);
        PanelEase.Install(page).Reveal();
    }
    void Update()
    {
        if(announced || !ScenarioStartController.IsScenarioRunning || !pad.Filled)return;
        if(privacy.pad.IsStarted){announced=true;return;}
        var mode=(ExperimentConfig.ScenarioMode??"").ToLowerInvariant();
        if(!ScenarioStartController.IsTestMode && (!ExperimentConfig.GuidanceEnabled||mode.Contains("değerlendirme")||mode.Contains("assessment")))return;
        if(privacy.dialogue.activeSelf || privacy.prompt.transform.parent.gameObject.activeInHierarchy)return;
        announced=true;
        StartCoroutine(ShowCue());
    }
    IEnumerator ShowCue()
    {
        cue.SetActive(true);
        float until=Time.time+7f;
        while(Time.time<until && !privacy.pad.IsStarted && !privacy.dialogue.activeSelf && !privacy.prompt.transform.parent.gameObject.activeInHierarchy)yield return null;
        yield return cue.GetComponent<PanelEase>().FadeOut();
        cue.SetActive(false);
    }
}

[DefaultExecutionOrder(800)]
public sealed class PanelEase : MonoBehaviour
{
    CanvasGroup group;
    Vector3 goal,velocity;
    Quaternion rotation;
    float elapsed;
    bool placed,exiting;
    public static PanelEase Install(Transform t)
    {
        var e=t.GetComponent<PanelEase>();
        return e?e:t.gameObject.AddComponent<PanelEase>();
    }
    void OnEnable(){placed=false;Reveal();}
    public void Reveal()
    {
        if(!group && !TryGetComponent(out group))group=gameObject.AddComponent<CanvasGroup>();
        elapsed=0;exiting=false;group.alpha=0;group.blocksRaycasts=false;
    }
    public void Go(Vector3 pos,Quaternion rot)
    {
        goal=pos;rotation=rot;
        if(!placed)
        {
            transform.SetPositionAndRotation(pos,rot);
            velocity=Vector3.zero;placed=true;
        }
    }
    void LateUpdate()
    {
        float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
        if(!exiting && elapsed<.28f)
        {
            elapsed+=dt;
            group.alpha=Mathf.SmoothStep(0,1,elapsed/.28f);
            group.blocksRaycasts=elapsed>.15f;
        }
        if(!placed)return;
        transform.position=Vector3.SmoothDamp(transform.position,goal,ref velocity,.21f,1.65f,dt);
        transform.rotation=Quaternion.Slerp(transform.rotation,rotation,1-Mathf.Exp(-8*dt));
    }
    public IEnumerator FadeOut()
    {
        exiting=true;group.blocksRaycasts=false;
        float alpha=group.alpha;
        for(float t=0;t<.2f;t+=Time.unscaledDeltaTime)
        {group.alpha=Mathf.SmoothStep(alpha,0,t/.2f);yield return null;}
        group.alpha=0;
    }
}