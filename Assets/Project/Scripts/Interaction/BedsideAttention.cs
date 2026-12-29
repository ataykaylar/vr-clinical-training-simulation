using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class BedsideAttention : MonoBehaviour
{
    public Transform patient, viewer;
    public TaskMetricTracker callForHelp;
    public bool clinician;
    Animator actor;
    Transform head;
    float yaw, pitch, yawRate, pitchRate;
    float callTime=-100f;
    bool acknowledged;

    void OnEnable()
    {
        actor=GetComponent<Animator>();
        if(actor && actor.isHuman) head=actor.GetBoneTransform(HumanBodyBones.Head);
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
        Vector3 direction=transform.InverseTransformDirection((glance?viewer:patient).position-head.position);
        float targetYaw=Mathf.Clamp(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-38,38);
        float targetPitch=Mathf.Clamp(-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg,-12,20);
        yaw=Mathf.SmoothDampAngle(yaw,targetYaw,ref yawRate,.34f,65);
        pitch=Mathf.SmoothDampAngle(pitch,targetPitch,ref pitchRate,.4f,42);
        float nod=responding && since>.65f && since<1.45f?6f*Mathf.Sin((since-.65f)*Mathf.PI/.8f):0;
        // The humanoid Animator writes the base pose before LateUpdate.
        head.rotation=Quaternion.AngleAxis(yaw,transform.up)*Quaternion.AngleAxis(pitch+nod,transform.right)*head.rotation;
    }
}