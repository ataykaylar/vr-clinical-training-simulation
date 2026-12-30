using UnityEngine;

// Visual timing only. No clinical flow rate or dose is inferred from the animation.
public sealed class InfusionVisual : MonoBehaviour
{
    Material glass,water,highlight,tube;
    Transform drip,pool,ripple,clamp,roller;
    LineRenderer lumen;
    Mesh reservoir;
    const int Rings=13, Sides=24;
    readonly Vector3[] vertices=new Vector3[Rings*Sides+2];
    float started=-1,nextLevel;
    public float Remaining {get;private set;}=1;
    Material Clear(Material source,Color color,int queue)
    {
        var m=new Material(source);
        m.SetTexture("_BaseMap",Texture2D.whiteTexture);
        m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.75f);
        m.SetFloat("_Cull",2);m.SetFloat("_ZWrite",0);
        m.color=color;m.renderQueue=queue;
        return m;
    }
    Transform Piece(string label,PrimitiveType type,Transform parent,Vector3 offset,Vector3 size,Material m)
    {
        var go=GameObject.CreatePrimitive(type);
        go.name=label;go.GetComponent<Collider>().enabled=false;
        go.GetComponent<Renderer>().sharedMaterial=m;
        var t=go.transform;t.SetParent(parent,false);t.localPosition=offset;t.localScale=size;
        return t;
    }
    public void Setup(GameObject bag,Transform chamber,Material trim)
    {
        var shell=bag.GetComponent<Renderer>();
        glass=Clear(shell.sharedMaterial,new Color(.79f,.96f,1,.21f),3004);
        water=Clear(shell.sharedMaterial,new Color(.61f,.85f,.92f,.59f),3001);
        highlight=Clear(shell.sharedMaterial,new Color(.9f,1,1,.87f),3002);
        tube=Clear(shell.sharedMaterial,new Color(.81f,.93f,.97f,.42f),3003);
        var liquid=bag.transform.GetChild(0);
        liquid.GetComponent<Renderer>().sharedMaterial=water;
        reservoir=new Mesh{name="IV fluid level"};
        liquid.GetComponent<MeshFilter>().sharedMesh=reservoir;
        Level(1);
        var indices=new System.Collections.Generic.List<int>();
        for(int i=0;i<Sides;i++)
        {
            int j=(i+1)%Sides;
            for(int k=0;k<Rings-1;k++)
            {
                int a=k*Sides+i,b=k*Sides+j;
                indices.AddRange(new[]{a,b,a+Sides,b,b+Sides,a+Sides});
            }
            int end=(Rings-1)*Sides;
            indices.AddRange(new[]{Rings*Sides,j,i,Rings*Sides+1,end+i,end+j});
        }
        reservoir.triangles=indices.ToArray();reservoir.RecalculateNormals();
        chamber.GetComponent<Renderer>().sharedMaterial=glass;
        transform.position=chamber.position;transform.rotation=Quaternion.identity;
        foreach(int s in new[]{-1,1})
            Piece("Seal",PrimitiveType.Cylinder,transform,Vector3.up*.031f*s,new Vector3(.021f,.0025f,.021f),trim);
        Piece("Outlet adapter",PrimitiveType.Cylinder,transform,Vector3.up*.037f,new Vector3(.011f,.006f,.011f),trim);
        clamp=Piece("Flow regulator",PrimitiveType.Cube,transform,Vector3.zero,new Vector3(.014f,.043f,.011f),trim);
        roller=Piece("Roller",PrimitiveType.Cylinder,transform,Vector3.zero,new Vector3(.013f,.008f,.013f),water);
        clamp.gameObject.SetActive(false);roller.gameObject.SetActive(false);
        Piece("Nozzle",PrimitiveType.Cylinder,transform,Vector3.up*.026f,new Vector3(.0045f,.0045f,.0045f),trim);
        pool=Piece("Reservoir",PrimitiveType.Cylinder,transform,Vector3.down*.021f,new Vector3(.016f,.009f,.016f),water);
        drip=Piece("Drop",PrimitiveType.Sphere,transform,Vector3.zero,Vector3.zero,water);
        ripple=Piece("Meniscus",PrimitiveType.Sphere,transform,Vector3.down*.012f,new Vector3(.016f,.001f,.016f),highlight);
    }
    void Level(float amount)
    {
        // The bag's local +Z points down. Hold the outlet end fixed as the surface falls.
        float top=.066f-.132f*amount;
        for(int k=0;k<Rings;k++)
        {
            float z=Mathf.Lerp(top,.066f,k/(Rings-1f));
            float taper=Mathf.Abs(z/.066f);
            for(int i=0;i<Sides;i++){
                float angle=i*2*Mathf.PI/Sides;
                vertices[k*Sides+i]=new Vector3(.041f*Mathf.Cos(angle)*(1-.08f*taper),.014f*Mathf.Sin(angle)*(1-.7f*taper*taper),z);
            }
        }
        vertices[Rings*Sides]=Vector3.forward*top;
        vertices[Rings*Sides+1]=Vector3.forward*.066f;
        reservoir.vertices=vertices;reservoir.RecalculateBounds();if(reservoir.subMeshCount>0 && reservoir.GetIndexCount(0)>0)reservoir.RecalculateNormals();
    }
    public void Connect(LineRenderer outer)
    {
        clamp.gameObject.SetActive(true);roller.gameObject.SetActive(true);
        outer.sharedMaterial=tube;outer.widthMultiplier=.0055f;
        lumen=new GameObject("Fluid column").AddComponent<LineRenderer>();
        lumen.transform.SetParent(outer.transform,false);lumen.useWorldSpace=true;
        lumen.sharedMaterial=water;lumen.widthMultiplier=.0033f;lumen.positionCount=outer.positionCount;
        lumen.numCornerVertices=3;lumen.enabled=false;
    }
    public void Point(int i,Vector3 p)
    {
        lumen.SetPosition(i,p);
        if(i!=8)return;
        var up=lumen.GetPosition(i-1)-p;
        if(up.sqrMagnitude<.000001f)return;
        clamp.SetPositionAndRotation(p,Quaternion.FromToRotation(Vector3.up,up.normalized));
        float open=started<0?0:Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-started)*2));
        roller.SetPositionAndRotation(p+clamp.up*Mathf.Lerp(-.012f,.012f,open)-clamp.forward*.006f,
            clamp.rotation*Quaternion.Euler(0,0,90));
    }
    public void Run(){started=Time.time;lumen.enabled=true;}
    public void Animate()
    {
        if(started<0||Remaining<=0)return;
        float elapsed=Time.time-started;
        if(elapsed>=nextLevel){
            nextLevel=elapsed+.25f;
            Remaining=Mathf.Max(0,1-elapsed/180f);
            Level(Remaining);
            if(Remaining<=0){drip.gameObject.SetActive(false);lumen.enabled=false;return;}
        }
        float t=Mathf.Repeat(elapsed,.67f)/.67f;
        float size=.0058f*Mathf.SmoothStep(.22f,1,Mathf.Min(1,t/.61f));
        float fall=Mathf.Clamp01((t-.61f)/.24f);
        drip.localPosition=Vector3.up*(.022f-size*.6f-.033f*fall*fall);
        drip.localScale=t<.85f?new Vector3(size,size*(1.14f+.38f*Mathf.Sin(fall*Mathf.PI)),size):Vector3.zero;
        float impact=Mathf.Clamp01((t-.85f)/.15f);
        ripple.localScale=new Vector3(.016f,.001f+.003f*Mathf.Sin(impact*Mathf.PI),.016f);
        // A continuous column advances from the chamber to the moving catheter.
        if(elapsed<2.1f){
            float f=Mathf.Clamp01(elapsed/2);
            front.MoveKey(2,new Keyframe(.002f+f*.996f,0));
            front.MoveKey(1,new Keyframe(.001f+f*.996f,1));
            lumen.widthCurve=front;
        }else if(!filled){lumen.widthCurve=AnimationCurve.Constant(0,1,1);filled=true;}
    }
    bool filled;
    readonly AnimationCurve front=new AnimationCurve(new Keyframe(0,1),new Keyframe(.001f,1),new Keyframe(.002f,0));
    void OnDestroy(){
        Destroy(reservoir);Destroy(glass);Destroy(water);Destroy(highlight);Destroy(tube);
    }
}
