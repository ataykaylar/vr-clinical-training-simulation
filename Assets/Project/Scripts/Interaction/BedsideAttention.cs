using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class BedsideAttention : MonoBehaviour
{
    public Transform patient, viewer;
    public TaskMetricTracker callForHelp;
    public bool clinician;
    Animator actor;
    Transform head, neck;
    float yaw, pitch, yawRate, pitchRate;
    float callTime=-100f;
    bool acknowledged;

    void OnEnable()
    {
        actor=GetComponent<Animator>();
        if(actor && actor.isHuman){
            head=actor.GetBoneTransform(HumanBodyBones.Head);
            neck=actor.GetBoneTransform(HumanBodyBones.Neck);
            actor.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        }
        yaw=pitch=yawRate=pitchRate=0;
        acknowledged=false;
        callTime=-100f;
    }

    void LateUpdate()
    {
        if(!head || !patient || !actor.isActiveAndEnabled || !actor.runtimeAnimatorController) return;
        if(!acknowledged && callForHelp && callForHelp.IsCompleted)
        {
            callTime=Time.time;
            acknowledged=true;
        }
        float since=Time.time-callTime;
        float cycle=clinician?Mathf.Repeat(Time.time+2f,10.7f):Mathf.Repeat(Time.time+7f,13.6f);
        bool responding=clinician && since<2.5f;
        bool glance=viewer && (responding || cycle<2.2f) && (viewer.position-head.position).sqrMagnitude<16f;
        Vector3 direction=transform.InverseTransformDirection(patient.position-head.position);
        if(glance){
            var look=transform.InverseTransformDirection(viewer.position-head.position);
            float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0f,.45f,look.normalized.z));
            direction=Vector3.Lerp(direction.normalized,look.normalized,weight);
        }
        float targetYaw=Mathf.Clamp(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-38,38);
        float targetPitch=Mathf.Clamp(-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg,-12,20);
        yaw=Mathf.SmoothDampAngle(yaw,targetYaw,ref yawRate,.34f,65);
        pitch=Mathf.SmoothDampAngle(pitch,targetPitch,ref pitchRate,.4f,42);
        float nod=responding && since>.65f && since<1.45f?6f*Mathf.Pow(Mathf.Sin((since-.65f)*Mathf.PI/.8f),2):0;
        var turn=Quaternion.AngleAxis(yaw,transform.up)*Quaternion.AngleAxis(pitch+nod,transform.right);
        var goal=turn*head.rotation;
        if(neck)neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,.32f)*neck.rotation;
        head.rotation=goal;
    }
}