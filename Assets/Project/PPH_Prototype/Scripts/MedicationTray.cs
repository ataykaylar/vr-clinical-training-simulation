using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using TMPro;
using System;

public sealed class MedicationTray : MonoBehaviour
{
    readonly XRGrabInteractable[] packs=new XRGrabInteractable[3];
    readonly Vector3[] home=new Vector3[3];
    readonly bool[] released=new bool[3];
    readonly Vector3 socket=new Vector3(-.085f,.026f,-.089f);
    Material paper,ink,mint,amber,sky;
    XRSimpleInteractable target,press;
    Transform key,bar;
    TMP_Text message;
    string[] labels;
    Func<int,bool> submit;
    bool guide,held,finished;
    int staged=-1,last=-1;
    float progress;
    Material Tint(Material source,Color c){
        var m=new Material(source);m.color=c;return m;
    }
    Transform Block(Transform parent,string n,Vector3 pos,Vector3 size,Material mat,bool interactive=false){
        var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;t.name=n;t.SetParent(parent,false);
        t.localPosition=pos;t.localScale=size;t.GetComponent<Renderer>().sharedMaterial=mat;
        t.GetComponent<Collider>().enabled=interactive;return t;
    }
    TMP_Text Label(Transform parent,string text,Vector3 p,float width,float height,float angle=90){
        var t=new GameObject("Label",typeof(RectTransform)).transform;
        t.SetParent(parent,false);t.localPosition=p;t.localRotation=Quaternion.Euler(angle,0,0);t.localScale=Vector3.one*.004f;
        var tmp=t.gameObject.AddComponent<TextMeshPro>();
        tmp.font=font;tmp.color=Color.white;tmp.text=text;tmp.alignment=TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta=new Vector2(width,height)*250;
        tmp.enableAutoSizing=true;tmp.fontSizeMin=12;tmp.fontSizeMax=48;
        return tmp;
    }
    TMP_FontAsset font;
    public void Build(TMP_FontAsset type,Material source,string[] names,string order,bool guided,Func<int,bool> apply){
        font=type;labels=names;guide=guided;submit=apply;
        paper=Tint(source,new Color(.96f,.97f,.94f));ink=Tint(source,new Color(.035f,.13f,.19f));
        mint=Tint(source,new Color(.1f,.79f,.67f));amber=Tint(source,new Color(.96f,.62f,.22f));sky=Tint(source,new Color(.38f,.58f,.95f));
        var board=new GameObject("Order stand").transform;board.SetParent(transform,false);
        board.localPosition=new Vector3(0,.095f,.146f);board.localRotation=Quaternion.Euler(18,0,0);
        Block(board,"Order",Vector3.zero,new Vector3(.375f,.18f,.01f),ink);
        Label(board,"HEKİM İSTEMİ   /   "+order,new Vector3(0,.043f,-.006f),.35f,.048f,0).color=new Color(.43f,1,.86f);
        message=Label(board,"",new Vector3(0,-.032f,-.006f),.345f,.076f,0);
        for(int i=0;i<3;i++){
            int id=i;
            home[i]=new Vector3((i-1)*.126f,.022f,.044f);
            var t=new GameObject("Pack "+names[i]).transform;t.SetParent(transform,false);t.localPosition=home[i];
            Block(t,"Carton",Vector3.zero,new Vector3(.11f,.044f,.078f),paper);
            Block(t,"Band",new Vector3(0,.0005f,.026f),new Vector3(.111f,.045f,.012f),i==0?sky:i==1?mint:amber);
            Block(t,"Top label",new Vector3(0,.022f,-.009f),new Vector3(.108f,.001f,.044f),ink);
            Label(t,names[i],new Vector3(0,.023f,-.009f),.102f,.036f);
            Label(t,names[i],new Vector3(0,0,-.040f),.104f,.034f,0).color=new Color(.03f,.1f,.16f);
            var hit=t.gameObject.AddComponent<BoxCollider>();hit.size=new Vector3(.115f,.051f,.083f);
            var rb=t.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var grab=t.gameObject.AddComponent<XRGrabInteractable>();packs[i]=grab;
            grab.throwOnDetach=false;grab.movementType=XRBaseInteractable.MovementType.Instantaneous;
            grab.selectEntered.AddListener(e=>Take(id));
            grab.selectExited.AddListener(e=>released[id]=true);
        }
        var slot=Block(transform,"Preparation",new Vector3(socket.x,.002f,socket.z),new Vector3(.166f,.004f,.128f),mint,true);
        target=slot.gameObject.AddComponent<XRSimpleInteractable>();
        target.selectEntered.AddListener(e=>{if(last>=0&&!packs[last].isSelected)Stage(last);});
        Block(transform,"Inset",new Vector3(socket.x,.004f,socket.z),new Vector3(.154f,.001f,.114f),ink);
        Label(transform,"HAZIRLIK",new Vector3(socket.x,.005f,socket.z),.14f,.04f);
        Block(transform,"Base",new Vector3(.093f,.009f,-.09f),new Vector3(.152f,.018f,.126f),ink);
        key=new GameObject("Simulated administration").transform;key.SetParent(transform,false);
        key.localPosition=new Vector3(.093f,.029f,-.09f);
        var cap=Block(key,"Hold Grip",Vector3.zero,new Vector3(.134f,.021f,.076f),sky,true);
        Label(key,"UYGULA",Vector3.up*.011f,.115f,.036f);
        press=cap.gameObject.AddComponent<XRSimpleInteractable>();
        press.selectEntered.AddListener(e=>held=staged>=0);
        press.selectExited.AddListener(e=>held=false);
        bar=Block(transform,"Progress",new Vector3(.03f,.019f,-.143f),new Vector3(.001f,.003f,.009f),mint);
        Refresh();
    }
    void Refresh(){
        message.text=staged>=0?labels[staged]+(guide?"\nUygula üzerinde tetik veya Grip tuşunu basılı tutun.":"  /  Hazır"):
            last>=0?labels[last]+"\nHazırlık alanını tetik veya Grip ile seçin.":
            guide?"Kutuyu tetik veya Grip ile alın. Hazırlık alanına bırakın.":"İlaç hazırlığı";
    }
    void Take(int id){
        if(finished)return;
        if(staged==id)staged=-1;
        held=false;last=id;released[id]=false;
        message.text=labels[id]+"\nHazırlık alanına bırakın.";
    }
    void Place(int id,Vector3 pos){
        var t=packs[id].transform;t.SetPositionAndRotation(transform.TransformPoint(pos),transform.rotation);
    }
    void Stage(int id){
        if(finished||packs[id].isSelected)return;
        if(staged>=0&&staged!=id)Place(staged,home[staged]);
        staged=id;last=-1;held=false;progress=0;Place(id,socket);Refresh();
    }
    void LateUpdate(){
        if(finished)return;
        for(int i=0;i<3;i++){
            if(!released[i]||packs[i].isSelected)continue;
            released[i]=false;
            var d=transform.InverseTransformPoint(packs[i].transform.position)-socket;
            if(Mathf.Abs(d.x)<.087f&&Mathf.Abs(d.z)<.075f&&Mathf.Abs(d.y)<.105f)Stage(i);
            else{Place(i,home[i]);last=i;Refresh();}
        }
        progress=held&&staged>=0?Mathf.Min(1,progress+Time.deltaTime/.85f):0;
        key.localPosition=new Vector3(.093f,.029f-.008f*progress,-.09f);
        bar.localScale=new Vector3(.001f+.125f*progress,.003f,.009f);
        bar.localPosition=new Vector3(.03f+.0625f*progress,.019f,-.143f);
        if(progress<1)return;
        held=false;
        finished=submit(staged);
        if(!finished){Place(staged,home[staged]);staged=last=-1;Refresh();return;}
        message.text="İşlem kaydedildi";
        foreach(var p in packs)p.enabled=false;
        press.enabled=target.enabled=false;
    }
    void OnDestroy(){Destroy(ink);Destroy(paper);Destroy(mint);Destroy(sky);Destroy(amber);}
}