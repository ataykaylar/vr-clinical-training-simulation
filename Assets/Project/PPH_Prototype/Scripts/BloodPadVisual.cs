using System.Collections;
using UnityEngine;

public class BloodPadVisual : MonoBehaviour
{
    [SerializeField] private Renderer padRenderer;
    [SerializeField] private Material cleanMaterial;
    [SerializeField] private Material severeBloodMaterial;
    [SerializeField] private GameObject assessmentCanvas;
    [SerializeField] private float fillDuration = 5f;

    [SerializeField] private TaskMetricTracker metricTracker;

    private Material runtimeMaterial;
    private Coroutine fillCoroutine;
    public bool Filled {get; private set;}


    

    private void Awake()
    {
        if (assessmentCanvas != null)
            assessmentCanvas.SetActive(false);

        if (padRenderer == null)
            padRenderer = GetComponent<Renderer>();

        if (padRenderer == null ||
            cleanMaterial == null ||
            severeBloodMaterial == null)
        {
            Debug.LogError("BloodPadVisual references are missing.", this);
            enabled = false;
            return;
        }

        runtimeMaterial = new Material(cleanMaterial);
        padRenderer.sharedMaterial = runtimeMaterial;
        BuildCloth();
        
    }
    [ContextMenu("Test Open Assessment")]
    public void OpenAssessment()
    {
        if (!ScenarioStartController.IsScenarioRunning)
            return;

        if (metricTracker == null ||
            assessmentCanvas == null ||
            metricTracker.IsCompleted)
            return;

        if (!metricTracker.IsStarted)
            metricTracker.BeginTask();

        metricTracker.RegisterFirstAction();

        assessmentCanvas.SetActive(true);
    }

    public void StartBleeding()
    {
        if (fillCoroutine == null)
            fillCoroutine = StartCoroutine(FillPad());
    }

    Mesh cloth;
    Texture2D fabric;
    const int W=192,H=240;
    Color32[] dry,wet,pixels;
    float[] arrival;
    int frame=-1;

    // A padded double-sided grid with a pinched hem. Keep the XR box collider intact.
    void BuildCloth()
    {
        var filter=padRenderer.GetComponent<MeshFilter>();
        if(!filter) return;
        const int nx=40,nz=50,stride=nx+1,side=stride*(nz+1);
        var points=new Vector3[2*side];
        var uv=new Vector2[2*side];
        var tris=new int[12*nx*nz];
        int k=0;
        for(int z=0;z<=nz;z++)
        for(int x=0;x<=nx;x++)
        {
            float u=(float)x/nx,v=(float)z/nz;
            float a=u*2-1,b=v*2-1;
            float edge=1-Mathf.Max(Mathf.Abs(a),Mathf.Abs(b));
            float seam=Mathf.SmoothStep(0,1,Mathf.Clamp01(edge*7));
            float wave=.055f*Mathf.Sin(14*a+3*b)*Mathf.Cos(9*b)+.03f*Mathf.Sin(23*b+5*a);
            float h=.34f*seam+.11f*Mathf.Sin(Mathf.Min(edge*32,Mathf.PI));
            float px=.5f*a*(1-.095f*Mathf.Pow(Mathf.Abs(b),12f)-.045f*Mathf.Cos(4*b)+.009f*Mathf.Sin(17*b));
            float pz=.5f*b*(1-.065f*Mathf.Pow(Mathf.Abs(a),12f)+.009f*Mathf.Cos(12*a+b));
            int i=z*stride+x;
            points[i]=new Vector3(px,.11f+wave+h,pz);
            points[i+side]=new Vector3(px,.11f+wave-h,pz);
            uv[i]=uv[i+side]=new Vector2(u,v);
            if(x==nx||z==nz) continue;
            tris[k++]=i;tris[k++]=i+stride;tris[k++]=i+1;
            tris[k++]=i+1;tris[k++]=i+stride;tris[k++]=i+stride+1;
            i+=side;
            tris[k++]=i;tris[k++]=i+1;tris[k++]=i+stride;
            tris[k++]=i+1;tris[k++]=i+stride+1;tris[k++]=i+stride;
        }
        cloth=new Mesh{name="Absorbent pad"};
        cloth.vertices=points; cloth.uv=uv; cloth.triangles=tris;
        cloth.RecalculateNormals(); cloth.RecalculateTangents();
        filter.sharedMesh=cloth;
        fabric=new Texture2D(W,H,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};
        dry=new Color32[W*H]; wet=new Color32[W*H]; pixels=new Color32[W*H]; arrival=new float[W*H];
        Color blood=severeBloodMaterial.color;
        for(int i=0;i<W*H;i++)
        {
            int x=i%W,y=i/W;
            float u=(x+.5f)/W,v=(y+.5f)/H;
            float edge=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
            float noise=Mathf.PerlinNoise(11*u,13*v)-.5f;
            float fiber=Mathf.PerlinNoise(x*.41f,y*.37f)-.5f;
            float weave=.023f*Mathf.Cos(x*2.1f)*Mathf.Cos(y*2.1f)+fiber*.12f;
            float seam=Mathf.Abs(edge-.042f)<.006f?.14f:0;
            float light=.95f+weave+noise*.05f-seam;
            dry[i]=new Color(light,light*.985f,light*.965f,1);
            float dist=new Vector2((u-.48f)*1.16f,v-.56f).magnitude;
            arrival[i]=Mathf.Max(.01f,dist*1.32f+noise*.19f+fiber*.065f);
            Color shade=Color.Lerp(blood*.69f,new Color(.69f,.11f,.13f),Mathf.Clamp01(dist*1.45f+noise*.36f));
            shade*=1+weave-seam;
            shade.a=1; wet[i]=shade;
        }
        runtimeMaterial.color=Color.white;
        runtimeMaterial.mainTexture=fabric;
        runtimeMaterial.SetFloat("_Smoothness",.12f);
        Paint(0);
    }

    void Paint(float t)
    {
        if(!fabric){runtimeMaterial.color=Color.Lerp(cleanMaterial.color,severeBloodMaterial.color,t);return;}
        for(int i=0;i<pixels.Length;i++)
        {
            float mix=Mathf.Clamp01((t*1.08f-arrival[i])*9);
            pixels[i]=Color32.Lerp(dry[i],wet[i],mix*mix*(3-2*mix));
            if(extra>0)
            {
                var dark=Color.Lerp(wet[i],new Color(.34f,.012f,.027f,1),.48f);
                pixels[i]=Color32.Lerp(pixels[i],dark,extra*Mathf.Clamp01((1.19f-arrival[i])*6));
            }
        }
        fabric.SetPixels32(pixels);
        fabric.Apply(true,false);
    }

    private IEnumerator FillPad()
    {
        float elapsed=0;
        frame=-1;
        while(elapsed<fillDuration)
        {
            elapsed+=Time.deltaTime;
            int next=Mathf.FloorToInt(elapsed*20);
            if(next!=frame){Paint(Mathf.Clamp01(elapsed/fillDuration));frame=next;}
            yield return null;
        }
        Paint(1);
        Filled=true;
        fillCoroutine=null;
    }

    float extra;
    Coroutine spread;
    public void IncreaseBleeding()
    {
        if(!runtimeMaterial || !isActiveAndEnabled || spread!=null || extra>=1)return;
        spread=StartCoroutine(SpreadBlood());
    }
    IEnumerator SpreadBlood()
    {
        for(int i=1;i<=24;i++){
            yield return new WaitForSeconds(.1f);
            extra=Mathf.SmoothStep(0,1,i/24f);
            Paint(1+extra*.15f);
        }
        spread=null;
    }

    void OnDestroy()
    {
        if(fabric) Destroy(fabric);
        if(cloth) Destroy(cloth);
        if(runtimeMaterial) Destroy(runtimeMaterial);
    }

    public void ResetPad()
    {
        if(spread!=null)StopCoroutine(spread);
        spread=null;extra=0;
        Filled=false;
        if (fillCoroutine != null)
        {
            StopCoroutine(fillCoroutine);
            fillCoroutine = null;
        }

        if (runtimeMaterial != null)
            Paint(0);
    }

    [ContextMenu("Test Start Bleeding")]
    private void TestStartBleeding()
    {
        StartBleeding();
    }
}