using UnityEngine;
[ExecuteAlways] public sealed class RecoveryTankAppearance : MonoBehaviour {
    Transform driver;
    Material paint;
    readonly System.Collections.Generic.List<Renderer> hidden=new System.Collections.Generic.List<Renderer>();
    public void Conceal(Transform occupant){
        driver=occupant;
        foreach(var r in occupant.GetComponentsInChildren<Renderer>(true))
            if(!r.forceRenderingOff){hidden.Add(r);r.forceRenderingOff=true;}
    }
    void OnDestroy(){foreach(var r in hidden)if(r)r.forceRenderingOff=false;if(paint){if(Application.isPlaying)Destroy(paint);else DestroyImmediate(paint);}}
public void Apply(Transform model,Transform turret,Transform gun,Texture2D fallback=null){
        var parts=model.GetComponentsInChildren<Transform>();
        var front=System.Array.Find(parts,t=>t.name=="Wheel_W1L");
        var rear=System.Array.Find(parts,t=>t.name=="Wheel_W7L");
        var other=System.Array.Find(parts,t=>t.name=="Wheel_W1R");
        if(front && rear && other){
            var forward=(front.position-rear.position).normalized;
            if(Vector3.Dot(forward,gun.position-turret.position)<0)forward=-forward;
            var up=Vector3.Cross(forward,front.position-other.position).normalized;
            if(Vector3.Dot(up,turret.position-front.position)<0)up=-up;
            model.rotation=transform.rotation*Quaternion.Inverse(Quaternion.LookRotation(forward,up))*model.rotation;
        }        var palette=Resources.Load<Texture2D>("DriveTank/Textures/T_Chunky_Palette_BaseColor");
        if(!palette)palette=fallback;
        var shader=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?Shader.Find("Universal Render Pipeline/Lit"):Shader.Find("Standard");
        if(!shader)shader=Shader.Find("Unlit/Texture");
        if(shader && palette){
            paint=new Material(shader);paint.mainTexture=palette;
            if(paint.HasProperty("_BaseMap"))paint.SetTexture("_BaseMap",palette);
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>()){
                var slots=r.sharedMaterials;for(int i=0;i<slots.Length;i++)slots[i]=paint;r.sharedMaterials=slots;
            }
        }
}
void LateUpdate(){foreach(var r in hidden)if(r)r.forceRenderingOff=true;}
}

