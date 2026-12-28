using System.IO;
using UnityEngine;
using System.Collections.Generic;

internal sealed class JailGiftModel : MonoBehaviour
{
    struct Section { public int group; public Mesh mesh; public Material material; }
    static Section[] sections;
    static Material waveMaterial;
    static readonly Vector3[] pivots={Vector3.zero,new(1.12f,0,1.265f),new(0,2.73f,0),new(-.68f,2.73f,.15f)};
    static readonly Vector3 axis=new Vector3(-.3f,.4f,.85f).normalized;
    readonly Transform[] groups=new Transform[4];
    readonly LineRenderer[] waves=new LineRenderer[3];
    Transform original;
    Quaternion closed;
    Light beacon;
    readonly List<Renderer> lenses=new();
    MaterialPropertyBlock glow;
    bool released;

    void Awake()
    {
        glow = new MaterialPropertyBlock();
    }

    static void Load(string path){
        using var r=new BinaryReader(File.OpenRead(path));
        var loaded=new Section[r.ReadInt32()];
        for(int s=0;s<loaded.Length;s++){
            int group=r.ReadInt32();bool emissive=r.ReadInt32()!=0;
            var color=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).gamma;
            var mat=new Material(RecoveryArt.ToonSurfaceShader);
            mat.color=color;mat.SetFloat("_Smoothness",.53f);
            if(emissive){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color);}
            int count=r.ReadInt32();var vertices=new Vector3[count];var normals=new Vector3[count];var indices=new int[count];
            for(int i=0;i<count;i++){
                vertices[i]=new Vector3(-r.ReadSingle(),r.ReadSingle(),r.ReadSingle())-pivots[group];
                normals[i]=new Vector3(-r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                indices[i]=i;
            }
            var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,vertices=vertices,normals=normals,triangles=indices};
            loaded[s]=new Section{group=group,mesh=mesh,material=mat};
        }
        sections=loaded;
    }
    internal static JailGiftModel Create(Transform parent,Transform hinge){
        var path=Path.Combine(RecoveryArt.PayloadPath,"LicensedCage/gift-cage.mesh");
        if(!File.Exists(path)||!hinge)return null;
        if(sections==null)Load(path);
        var root=new GameObject("Jail Gift Cage");root.transform.SetParent(parent,false);
        var model=root.AddComponent<JailGiftModel>();model.original=hinge;model.closed=hinge.localRotation;
        string[] names={"Frame","Gate","Beacon","Horn"};
        for(int i=0;i<4;i++){
            var group=new GameObject(names[i]).transform;group.SetParent(root.transform,false);
            group.localPosition=pivots[i];model.groups[i]=group;
        }
        foreach(var s in sections){
            var part=new GameObject(names[s.group]+" enamel");part.transform.SetParent(model.groups[s.group],false);
            part.AddComponent<MeshFilter>().sharedMesh=s.mesh;var renderer=part.AddComponent<MeshRenderer>();renderer.sharedMaterial=s.material;
            if(s.material.IsKeywordEnabled("_EMISSION"))model.lenses.Add(renderer);
        }
        model.beacon=new GameObject("Rotating beacon light").AddComponent<Light>();
        model.beacon.transform.SetParent(model.groups[2],false);
        model.beacon.transform.localPosition=new Vector3(0,.16f,.31f);
        model.beacon.type=LightType.Spot;model.beacon.spotAngle=80;model.beacon.range=5;model.beacon.color=new Color(1,.08f,.018f);
        if(!waveMaterial){waveMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));waveMaterial.color=new Color(1,.79f,.25f);}
        for(int i=0;i<3;i++){
            var line=new GameObject("Sound wave").AddComponent<LineRenderer>();line.transform.SetParent(model.groups[3],false);
            line.useWorldSpace=false;line.loop=true;line.positionCount=40;line.sharedMaterial=waveMaterial;
            line.transform.localRotation=Quaternion.LookRotation(axis);
            for(int j=0;j<40;j++){float a=j*Mathf.PI/20;line.SetPosition(j,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0));}
            line.enabled=false;model.waves[i]=line;
        }
        return model;
    }
    internal void Playback(float seconds,float duration,bool playing){
        float strength=.18f+.48f*Mathf.Clamp01(seconds/Mathf.Max(1,duration))+.19f*Mathf.Pow(.5f+.5f*Mathf.Sin(seconds*13),2);
        groups[3].localScale=Vector3.one*(playing?1+strength:1);
        for(int i=0;i<waves.Length;i++){
            var w=waves[i];w.enabled=playing;if(!playing)continue;
            float phase=Mathf.Repeat(seconds*1.55f+i/3f,1);
            w.transform.localPosition=axis*(.38f+phase*.92f);
            w.transform.localScale=Vector3.one*(.19f+phase*.32f);
            w.widthMultiplier=.006f+.033f*(1-phase);
        }
    }
    internal void Release(){released=true;Playback(0,1,false);}
    void LateUpdate(){
        float t=Time.time;groups[2].localRotation=Quaternion.Euler(0,t*250,0);
        float flash=Mathf.Pow(.5f+.5f*Mathf.Cos(t*9),3);
        beacon.intensity=.5f+7*flash;
        glow.SetColor("_EmissionColor",new Color(1,.055f,.011f)*(.25f+3*flash));
        foreach(var r in lenses)r.SetPropertyBlock(glow);
        if(released)groups[1].localRotation=Quaternion.RotateTowards(groups[1].localRotation,Quaternion.Euler(0,103,0),Time.deltaTime*220);
        else if(RecoveryLicensedCage.Remaining>0)groups[1].localRotation=Quaternion.identity;
        else if(original)groups[1].localRotation=Quaternion.Inverse(closed)*original.localRotation;
    }
}
