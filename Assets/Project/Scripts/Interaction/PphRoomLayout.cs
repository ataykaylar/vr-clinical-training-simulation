using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

[DefaultExecutionOrder(180)]
public class PphRoomLayout : MonoBehaviour
{
    public Transform head;
    public Transform[] palms;
    public RectTransform[] panels;
    public Renderer hands;
    public Material glove;
    readonly Vector3[] target=new Vector3[4], origin=new Vector3[4], velocity=new Vector3[4];
    readonly Quaternion[] orientation=new Quaternion[4];
    readonly Vector3[] facingAtPlacement=new Vector3[4];
    readonly bool[] visible=new bool[4];
    Transform[] emitters;
    Vector3 lastSafe;

    void Awake()
    {
        lastSafe=transform.position;
        lastSafe.y=0f;
        if(hands && glove) hands.sharedMaterial=glove;
        emitters=new Transform[2];
        foreach(var caster in GetComponentsInChildren<CurveInteractionCaster>(true))
        {
            var parent=caster.transform.parent;
            if(!parent || !(parent.name=="Left Controller"||parent.name=="Right Controller")) continue;
            int i=parent.name=="Left Controller"?0:1;
            var ray=new GameObject("Palm Ray Origin").transform;
            ray.SetParent(caster.transform,false);
            emitters[i]=ray;
            caster.castOrigin=ray;
            var line=caster.GetComponentInChildren<CurveVisualController>(true);
            if(line){line.lineOriginTransform=ray;line.overrideLineOrigin=true;}
        }
    }

    void LateUpdate()
    {
        if(!head) return;
        // Limit locomotion and teleport displacement, leaving the HMD pose untouched.
        var p=transform.position;
        if(!float.IsFinite(p.sqrMagnitude)) transform.position=lastSafe;
        else
        {
            var eye=head.position;
            if(!float.IsFinite(eye.sqrMagnitude)) return;
            p.x+=Mathf.Clamp(eye.x,-5.40f,5.36f)-eye.x;
            p.z+=Mathf.Clamp(eye.z,-3.39f,3.55f)-eye.z;
            p.y=Mathf.Clamp(p.y,-.04f,.04f);
            if((p-transform.position).sqrMagnitude>.000001f) transform.position=p;
            lastSafe=p;
        }
        for(int i=0;i<2;i++)
        {
            var e=emitters[i];
            if(!e||!palms[i])continue;
            var local=e.parent.InverseTransformPoint(palms[i].position);
            if(local.sqrMagnitude<.16f)e.localPosition=local+Vector3.forward*.018f;
        }
        for(int i=0;i<panels.Length;i++) PositionPanel(i);
    }

    void PositionPanel(int i)
    {
        var panel=panels[i];
        if(!panel||!panel.gameObject.activeInHierarchy){visible[i]=false;return;}
        Vector3 eye=head.position;
        var flat=Vector3.ProjectOnPlane(head.forward,Vector3.up);
        if(flat.sqrMagnitude<.001f)return;
        flat.Normalize();
        if(!visible[i] || (eye-origin[i]).sqrMagnitude>.25f*.25f ||
            Vector3.Dot(flat,facingAtPlacement[i])<.46f)
        {
            origin[i]=eye;
            facingAtPlacement[i]=flat;
            // At a wall, leave the panel on the room side of the boundary.
            Vector3 aim=eye+flat*.95f;
            if(aim.x<-5.47f||aim.x>5.45f||aim.z<-3.48f||aim.z>3.61f)
                flat=new Vector3(-eye.x,0,-eye.z).normalized;
            orientation[i]=Quaternion.LookRotation(flat)*Quaternion.Euler(11,0,0);
            target[i]=eye+orientation[i]*Vector3.forward*.95f;
        }
        if(!visible[i])
        {
            visible[i]=true;
            velocity[i]=Vector3.zero;
            float width=i==0?.48f:.58f;
            if(panel.rect.width<1f) return;
            panel.SetPositionAndRotation(target[i],orientation[i]);
            panel.localScale=Vector3.one;
            Vector3 parentScale=panel.lossyScale;
            float unit=width/panel.rect.width;
            panel.localScale=new Vector3(unit/Mathf.Max(.0001f,parentScale.x),
                unit/Mathf.Max(.0001f,parentScale.y),unit/Mathf.Max(.0001f,parentScale.z));
            return;
        }
        float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
        panel.position=Vector3.SmoothDamp(panel.position,target[i],ref velocity[i],.2f,1.6f,dt);
        panel.rotation=Quaternion.Slerp(panel.rotation,orientation[i],1-Mathf.Exp(-8*dt));
    }
}