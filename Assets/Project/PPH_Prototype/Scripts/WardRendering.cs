using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-500)]
public sealed class WardRendering : MonoBehaviour
{
    public Camera view;
    public Light key,fill,windowFill;
    public bool use4x=true;
    public bool desktopQuality=true;
    public UniversalRenderPipelineAsset pcProfile;
    public Shader scattering;
    [Range(0,.15f)] public float daylight=.062f;
    [Range(-.4f,.4f)] public float exposure=.12f;
    RenderPipelineAsset original;
    UniversalRenderPipelineAsset copy;
    UniversalAdditionalCameraData data;
    bool post,aa,hdr,depth,initialized;
    float k,f;
    LightShadows shadows;
    Color keyColor,fillColor;
    Volume volume;
    VolumeProfile profile;
    Material beams;
    GameObject region;
    void OnEnable(){
        if(!view)return;
        var active=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if(!active)return;
        bool pc=desktopQuality&&pcProfile&&(Application.isEditor||Application.platform==RuntimePlatform.WindowsPlayer||Application.platform==RuntimePlatform.OSXPlayer||Application.platform==RuntimePlatform.LinuxPlayer);
        original=QualitySettings.renderPipeline;
        aa=view.allowMSAA;hdr=view.allowHDR;
        data=view.GetUniversalAdditionalCameraData();post=data.renderPostProcessing;depth=data.requiresDepthTexture;
        if(pc||use4x){
            copy=Instantiate(pc?pcProfile:active);copy.name="PPH scene quality";
            copy.msaaSampleCount=use4x?4:1;QualitySettings.renderPipeline=copy;
            view.allowMSAA=use4x;
        }
        data.renderPostProcessing=true;
        var go=new GameObject("Ward color correction");go.transform.SetParent(transform,false);
        volume=go.AddComponent<Volume>();volume.isGlobal=true;volume.priority=-10;
        profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;
        var grade=profile.Add<ColorAdjustments>();
        grade.postExposure.Override(exposure);grade.contrast.Override(pc?8:4);grade.saturation.Override(pc?1:-4);
        if(key){k=key.intensity;keyColor=key.color;shadows=key.shadows;key.intensity=k*(pc?1.19f:1.09f);}
        if(fill){f=fill.intensity;fillColor=fill.color;fill.intensity=f*(pc?.88f:.9f);}
        initialized=true;
        if(!pc)return;
        if(windowFill)windowFill.enabled=true;
        view.allowHDR=true;data.requiresDepthTexture=true;
        if(key){key.shadows=LightShadows.Soft;key.color=keyColor*new Color(1,.976f,.932f);}
        if(fill)fill.color=fillColor*new Color(.91f,.958f,1);
        var tone=profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.Neutral);
        var bloom=profile.Add<Bloom>();bloom.threshold.Override(1.12f);bloom.intensity.Override(.16f);
        bloom.scatter.Override(.54f);bloom.highQualityFiltering.Override(true);
        var white=profile.Add<WhiteBalance>();white.temperature.Override(3);white.tint.Override(2);
        var vignette=profile.Add<Vignette>();vignette.intensity.Override(.075f);vignette.smoothness.Override(.43f);
        var ranges=profile.Add<ShadowsMidtonesHighlights>();
        ranges.shadows.Override(new Vector4(.955f,.98f,1,0));
        ranges.highlights.Override(new Vector4(1,.988f,.955f,0));
        if(scattering&&scattering.isSupported&&daylight>0){
            region=GameObject.CreatePrimitive(PrimitiveType.Cube);
            region.name="Window daylight";region.GetComponent<Collider>().enabled=false;
            region.transform.SetParent(transform,true);region.transform.position=new Vector3(2.94f,1.58f,.175f);
            region.transform.localScale=new Vector3(5.08f,3.04f,6.55f);
            var r=region.GetComponent<Renderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            beams=new Material(scattering);r.sharedMaterial=beams;beams.SetFloat("_Density",daylight);
        }
    }
    void OnDisable(){
        if(!initialized)return;
        initialized=false;
        if(windowFill)windowFill.enabled=false;
        if(copy&&QualitySettings.renderPipeline==copy)QualitySettings.renderPipeline=original;
        if(copy)Destroy(copy);
        if(data){data.renderPostProcessing=post;data.requiresDepthTexture=depth;}
        if(view){view.allowMSAA=aa;view.allowHDR=hdr;}
        if(region)Destroy(region);if(beams)Destroy(beams);
        if(volume)Destroy(volume.gameObject);
        if(profile){foreach(var component in profile.components)Destroy(component);Destroy(profile);}
        if(key){key.intensity=k;key.shadows=shadows;key.color=keyColor;}
        if(fill){fill.intensity=f;fill.color=fillColor;}
    }
}