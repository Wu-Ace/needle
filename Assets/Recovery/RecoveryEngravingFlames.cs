using NeedleInAHaystack.Gameplay;
using UnityEngine;

internal sealed class RecoveryEngravingFlames : MonoBehaviour
{
    ParticleSystem particles;
    Material flameMaterial;
    ParticleSystem smoke;
    Mesh flameMesh;

    public void Initialize(bool roundedFireballs = false)
    {
        var shader = Shader.Find("Sprites/Default");
        flameMaterial = new Material(shader) { color = Color.white };
        flameMesh = BuildFlameMesh();
        particles = CreateParticles("Faceted flames", roundedFireballs ? RecoveryGiftSpawnSmoke.GetPuffMesh() : flameMesh, flameMaterial);
        if (roundedFireballs)
        {
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var main = particles.main;
            main.maxParticles = 16;
        }
        var heat = new Gradient();
        heat.SetKeys(new[] {
            new GradientColorKey(new Color(1f, .91f, .045f), 0f),
            new GradientColorKey(new Color(1f, .53f, .035f), .42f),
            new GradientColorKey(new Color(.94f, .15f, .025f), .8f),
            new GradientColorKey(new Color(.48f, .045f, .018f), 1f)
        }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .85f), new GradientAlphaKey(0f, 1f) });
        var color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = heat;
        var spin = particles.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = new ParticleSystem.MinMaxCurve(-3f, 3f);
        spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
        spin.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        smoke = CreateParticles("Faceted smoke", RecoveryGiftSpawnSmoke.GetPuffMesh(), RecoveryGiftSpawnSmoke.GetPuffMaterial());
    }

    ParticleSystem CreateParticles(string label, Mesh mesh, Material material)
    {
        var root = new GameObject(label);
        root.transform.SetParent(transform, false);
        var system = root.AddComponent<ParticleSystem>();
        system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.startSpeed = 0;
        main.startSize3D = true;
        main.maxParticles = 288;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
            new Keyframe(0, .65f), new Keyframe(.24f, 1), new Keyframe(.68f, .8f), new Keyframe(1, 0)));
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        system.Play();
        return system;
    }

    public void EmitHarvest(Vector3 origin, Vector3 velocity, Vector3 size, float lifetime)
    {
        particles.Emit(new ParticleSystem.EmitParams {
            position = origin, velocity = velocity, startSize3D = size,
            startLifetime = lifetime, startColor = Color.white,
            rotation3D = new Vector3(0, Random.Range(-45f, 45f), Random.Range(-18f, 18f))
        }, 1);
    }

    ParticleSystem debris;
    public void EmitDebris(Vector3 origin)
    {
        if (!debris) debris = CreateParticles("Sparks embers and ash", flameMesh, flameMaterial);
        int kind = Random.Range(0,3);
        Vector3 size = kind == 0 ? new Vector3(.05f,.24f,.05f) :
            kind == 1 ? Vector3.one*.12f : new Vector3(.17f,.04f,.12f);
        Color tint = kind == 0 ? new Color(1,.88f,.34f) :
            kind == 1 ? new Color(1,.29f,.04f) : new Color(.34f,.31f,.28f);
        var wind = Random.insideUnitSphere * (kind == 0 ? 3f : 1.3f);
        debris.Emit(new ParticleSystem.EmitParams {
            position=origin+Vector3.up*.35f, velocity=wind+Vector3.up*(kind==0?4f:1.6f)+Vector3.right*.65f,
            startSize3D=size, startColor=tint, startLifetime=Random.Range(.65f,1.6f),
            angularVelocity3D=Random.insideUnitSphere*150f
        },1);
    }

    internal static Mesh BuildFlameMesh()
    {
        var mesh = new Mesh { name = "Engraving fire cube" };
        mesh.vertices = new[] {
            new Vector3(-.5f,-.5f,-.5f), new Vector3(.5f,-.5f,-.5f),
            new Vector3(.5f,.5f,-.5f), new Vector3(-.5f,.5f,-.5f),
            new Vector3(-.5f,-.5f,.5f), new Vector3(.5f,-.5f,.5f),
            new Vector3(.5f,.5f,.5f), new Vector3(-.5f,.5f,.5f)
        };
        mesh.triangles = new[] {
            0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,4,7, 0,7,3,
            1,2,6, 1,6,5, 0,1,5, 0,5,4, 3,7,6, 3,6,2
        };
        mesh.uv = new Vector2[8];

        return mesh;
    }

    public void EmitAt(RecoveryEngravingMark mark, HayHeightfield heap, int edge, int first, int end)
    {
        if (heap == null) return;
        int min = Mathf.Max(first, edge - 5);
        int max = Mathf.Min(end - 1, edge + 3);
        int tongues = 0;
        for (int i = 0; i < 12; i++)
        {
            int x = Random.Range(min, max + 1);
            int y = Random.Range(0, mark.Mask.height);
            if (mark.Mask.GetPixel(x, y).r <= .4f) continue;
            if (!mark.SurfacePoint(heap, (x + .5f) / mark.Mask.width, (y + .5f) / mark.Mask.height, out var hit)) continue;
            if (tongues == 0)
                mark.FlamePoint = mark.FlamePoint == Vector3.zero ? hit : Vector3.Lerp(mark.FlamePoint, hit, .24f);
            if (tongues < 9 && particles.particleCount < 100)
            {
                tongues++;
                float scale = Random.Range(.29f, .8f);
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = hit + mark.Front * .56f + Vector3.up * .3f,
                    velocity = Vector3.up * Random.Range(2.7f, 4.5f) + mark.Right * Random.Range(-1.25f, 1.25f),
                    startLifetime = Random.Range(.4f, .65f),
                    startSize3D = new Vector3(.45f,1.1f,.44f) * scale,
                    rotation3D = new Vector3(Random.Range(0f, 90f), Random.Range(0f, 90f), Random.Range(0f, 90f))
                }, 1);
            }
            if (i % 3 == 0)
                smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = hit + mark.Front * .45f + Vector3.up * .7f,
                    velocity = Vector3.up * Random.Range(1.5f, 2.4f) + mark.Right * .5f,
                    startLifetime = Random.Range(.65f, 1.05f),
                    startSize = Random.Range(.22f, .46f),
                    rotation = Random.Range(0f, 360f)
                }, 1);
        }
    }

    Mesh tongue;
    Transform[] roots;
    Vector2[] strokeUV;
    RecoveryEngravingMark strokeMark;
    HayHeightfield strokeHeap;
    float burnUntil;
    public void LightStrokes(RecoveryEngravingMark mark, HayHeightfield heap) {
        if (heap == null) return;
        burnUntil = mark.RevealUntil + .35f;
        tongue = new Mesh {name="Two-tone flame tongue"};
        tongue.vertices = new[]{new Vector3(-.32f,0,0),new Vector3(.3f,0,0),new Vector3(.22f,.48f,0),
            new Vector3(-.07f,1,0),new Vector3(-.18f,.45f,0),new Vector3(0,.06f,0),new Vector3(.05f,.5f,0)};
        Color red=new Color(1,.17f,.015f),orange=new Color(1,.48f,.025f),gold=new Color(1,.92f,.35f);
        tongue.colors=new[]{red,red,orange,orange,orange,gold,gold};
        tongue.triangles=new[]{0,1,5,1,2,5,2,6,5,2,3,6,3,4,6,4,5,6,4,0,5};
        tongue.RecalculateBounds();
        roots=new Transform[20];
        strokeUV=new Vector2[roots.Length];strokeMark=mark;strokeHeap=heap;
        for(int n=0;n<roots.Length;n++) {
            for(int attempt=0;attempt<120;attempt++) {
                float x=(n+Random.Range(.1f,.9f))/roots.Length, y=Random.Range(.04f,.97f);
                if(mark.Mask.GetPixelBilinear(x,y).r<.5f || mark.Mask.GetPixelBilinear(x,y+.045f).r>.5f)continue;
                if (!mark.SurfacePoint(heap,x,y,out var hit)) continue;
                strokeUV[n]=new Vector2(x,y);
                var go=new GameObject("Burning stroke edge",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(transform,false);
                go.transform.SetPositionAndRotation(hit+mark.Front*.48f,Quaternion.LookRotation(mark.Front));
                go.GetComponent<MeshFilter>().sharedMesh=tongue;
                go.GetComponent<MeshRenderer>().sharedMaterial=flameMaterial;
                roots[n]=go.transform;
                break;
            }
        }
    }
    void LateUpdate() {
        if(roots==null)return;
        float t=Time.time;
        float fade=Mathf.Clamp01((burnUntil-t)/.35f);
        for(int i=0;i<roots.Length;i++) if(roots[i]) {
            bool onHay=strokeMark.SurfacePoint(strokeHeap,strokeUV[i].x,strokeUV[i].y,out var hit);
            roots[i].gameObject.SetActive(onHay);
            if(!onHay)continue;
            roots[i].position=hit+strokeMark.Front*.48f;
            float phase=t*10f+i*2.4f;
            roots[i].localScale=new Vector3(.82f+.13f*Mathf.Sin(phase),.94f+.29f*Mathf.Sin(phase*1.37f),1)*fade;
            roots[i].localRotation=Quaternion.LookRotation(transform.InverseTransformDirection(roots[i].forward),Vector3.up)*Quaternion.AngleAxis(10f*Mathf.Sin(phase),Vector3.forward);
        }
        if(fade<=0)roots=null;
    }
    void OnDestroy()
    {
        if (tongue) Destroy(tongue);
        if (flameMaterial) Destroy(flameMaterial);
        if (flameMesh) Destroy(flameMesh);
    }
}





