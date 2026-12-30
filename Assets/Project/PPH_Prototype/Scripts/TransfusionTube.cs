using UnityEngine;

// Both meshes follow the same arc-length parameterized path in world space.
public class TransfusionTube : MonoBehaviour
{
    const int N=40,S=12;
    readonly Vector3[] points=new Vector3[N],vertices=new Vector3[N*S+2];
    readonly float[] lengths=new float[N];
    Mesh shell,column;
    Material glass;
    MeshRenderer fluid;
    public float fraction;
    Mesh Build(string label,Material material,out MeshRenderer r){
        var go=new GameObject(label);go.transform.SetParent(transform,false);
        r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var mesh=new Mesh{name=label};mesh.MarkDynamic();mesh.vertices=vertices;
        var tris=new System.Collections.Generic.List<int>();
        for(int j=0;j<S;j++){
            int next=(j+1)%S;
            for(int i=0;i<N-1;i++){
                int a=i*S+j,b=i*S+next;
                tris.AddRange(new[]{a,b,a+S,b,b+S,a+S});
            }
            int last=(N-1)*S;
            tris.AddRange(new[]{N*S,next,j,N*S+1,last+j,last+next});
        }
        mesh.triangles=tris.ToArray();go.AddComponent<MeshFilter>().sharedMesh=mesh;
        return mesh;
    }
    public void Init(Material clear,Material blood){
        glass=new Material(clear);glass.color=new Color(.78f,.93f,1,.18f);
        glass.SetFloat("_Smoothness",.86f);
        shell=Build("Transparent sleeve",glass,out _);
        column=Build("Blood column",blood,out fluid);fluid.enabled=false;
    }
    public void UpdateTube(LineRenderer source){
        source.GetPositions(points);
        for(int i=1;i<N;i++)lengths[i]=lengths[i-1]+Vector3.Distance(points[i],points[i-1]);
        if(lengths[N-1]<.001f)return;
        Shape(shell,.005f,1);
        fluid.enabled=fraction>.0001f;
        if(fluid.enabled)Shape(column,.00332f,fraction);
    }
    void Shape(Mesh mesh,float radius,float progress){
        int k=1;
        Vector3 axis=Vector3.right;
        for(int i=0;i<N;i++){
            float d=lengths[N-1]*progress*i/(N-1);
            while(k<N-1&&lengths[k]<d)k++;
            float t=Mathf.InverseLerp(lengths[k-1],lengths[k],d);
            Vector3 p=Vector3.Lerp(points[k-1],points[k],t);
            Vector3 tangent=Vector3.Lerp(points[k]-points[Mathf.Max(0,k-2)],points[Mathf.Min(N-1,k+1)]-points[k-1],t).normalized;
            axis=Vector3.ProjectOnPlane(axis,tangent).normalized;
            Vector3 cross=Vector3.Cross(tangent,axis);
            for(int j=0;j<S;j++){
                float angle=j*(Mathf.PI*2/S);
                vertices[i*S+j]=transform.InverseTransformPoint(p+radius*(axis*Mathf.Cos(angle)+cross*Mathf.Sin(angle)));
            }
            if(i==0||i==N-1)vertices[N*S+(i==0?0:1)]=transform.InverseTransformPoint(p);
        }
        mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
    }
    void OnDestroy(){Destroy(shell);Destroy(column);Destroy(glass);}
}