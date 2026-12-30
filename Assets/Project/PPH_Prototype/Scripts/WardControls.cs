using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

static class WardControls
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register(){
        SceneManager.sceneLoaded-=Configure;
        SceneManager.sceneLoaded+=Configure;
    }
    public static void EnsureBindings(){
        Configure(SceneManager.GetActiveScene(),LoadSceneMode.Single);
    }
    static void Configure(Scene scene,LoadSceneMode mode){
        if(scene.name!="PPH_Task05_Prototype" && scene.name!="ExperimentSetup")return;
        foreach(var manager in Object.FindObjectsByType<InputActionManager>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        foreach(var asset in manager.actionAssets){
            if(!asset)continue;
            foreach(string hand in new[]{"Left","Right"}){
                // XRI re-enables teleport actions alongside turning in Start.
                // Empty binding paths keep them inert across controller reactivation.
                var locomotion=asset.FindActionMap("XRI "+hand+" Locomotion");
                locomotion?.FindAction("Teleport Mode")?.ApplyBindingOverride(string.Empty);
                locomotion?.FindAction("Teleport Mode Cancel")?.ApplyBindingOverride(string.Empty);
                var map=asset.FindActionMap("XRI "+hand+" Interaction");
                if(map==null)continue;
                string path="<XRController>{"+hand+"Hand}/";
                Bind(map,"Select",path+"{TriggerButton}");
                Bind(map,"UI Press",path+"{GripButton}");
                Bind(map,"Select Value",path+"trigger");
                Bind(map,"UI Press Value",path+"grip");
            }
        }
    }
    static void Bind(InputActionMap map,string name,string path){
        var action=map.FindAction(name);
        if(action==null)return;
        foreach(var b in action.bindings)if(b.path==path)return;
        bool enabled=action.enabled;
        if(enabled)action.Disable();
        try{action.AddBinding(path);}
        finally{if(enabled)action.Enable();}
    }
}