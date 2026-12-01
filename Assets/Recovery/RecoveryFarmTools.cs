using System;
using System.Collections.Generic;
using UnityEngine;
using NeedleInAHaystack.Gameplay;

internal static class RecoveryFarmTools
{
    static readonly Dictionary<string, Material> Materials=new Dictionary<string,Material>();
    static readonly Dictionary<Mesh,Mesh> PaperMeshes=new Dictionary<Mesh,Mesh>();
    const string Sage="709582", Wood="B48452", Steel="819491", Coal="394841", Ochre="D0A04B", Brick="B45F43", Linen="DEC89B";
    static Material Finish(string hex)
    {
        if(Materials.TryGetValue(hex,out var material)&&material)return material;
        var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        material=new Material(shader){name="Farm finish "+hex,hideFlags=HideFlags.DontSave};
        ColorUtility.TryParseHtmlString("#"+hex,out var color);material.color=color;
        if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);
        if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.13f);
        return Materials[hex]=material;
    }
    internal static void Apply(Transform root,HayTool tool)
    {
        if(!root||tool==HayTool.Vacuum)return;
        if(tool==HayTool.BaleLauncher || tool==HayTool.GravityHarvester){
            var model=new GameObject("Workshop model").transform;
            model.SetParent(root,false);
            HaystackDirector.BuildHarvestModel(model,tool==HayTool.BaleLauncher);
            model.localScale=Vector3.one*2.4f;
            return;
        }
        if(tool==HayTool.Bucket || tool==HayTool.Shovel || tool==HayTool.Blower || tool==HayTool.Laser) {
            BuildWorkshopModel(root,tool);
            return;
        }
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)){
            var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
            string name=(r.name+" "+filter.sharedMesh.name).ToLowerInvariant();
            if(r.GetComponent<TMPro.TMP_Text>()||name.Contains("vfx")||name.Contains("hay load")||name.Contains("cargo"))continue;
            string tone;
            switch(tool){
            case HayTool.Wheelbarrow:
                switch(r.name){case "Object_2":case "Object_3":tone=Wood;break;case "Object_6":tone=Sage;break;case "Object_7":tone=Ochre;break;case "Object_9":tone=Coal;break;case "Object_8":tone=Ochre;break;case "Object_4":case "Object_5":case "Object_10":tone=Steel;break;default:continue;}break;
            case HayTool.Dynamite:
                if(!name.Contains("dynamite"))continue;
                if(filter.sharedMesh.isReadable && !filter.sharedMesh.name.StartsWith("Farm paper")){
                    if(!PaperMeshes.TryGetValue(filter.sharedMesh,out var paper))PaperMeshes[filter.sharedMesh]=paper=PaperBands(filter.sharedMesh);
                    filter.sharedMesh=paper;
                }
                if(filter.sharedMesh.subMeshCount==3){r.sharedMaterials=new[]{Finish(Brick),Finish(Linen),Finish(Coal)};continue;}
                tone=Brick;break;
            case HayTool.Bomb:tone=r.name=="Object_3"?Linen:Coal;break;
            case HayTool.Bucket:if(!name.Contains("bucket")&&!name.Contains("bucket pivot"))continue;tone=Sage;break;
            case HayTool.Shovel:case HayTool.Pitchfork:
                tone=name.Contains("handle")?Wood:name.Contains("grip")?Ochre:name.Contains("outline")?Coal:Steel;break;
            case HayTool.Magnet:tone=name.Contains("white")||name.Contains(".001")?Steel:Brick;break;
            case HayTool.MetalDetector:
                string mat=r.sharedMaterial?r.sharedMaterial.name.ToLowerInvariant():"";
                if(mat.StartsWith("farm finish "))continue;
                tone=mat.Contains("accent")||mat.Contains("mustard")?Ochre:mat.Contains("steel")?Steel:mat.Contains("charcoal")?Coal:Sage;break;
            default:continue;
            }
            var materials=r.sharedMaterials;for(int i=0;i<materials.Length;i++)materials[i]=Finish(tone);r.sharedMaterials=materials;
        }
    }
    static Mesh shovelBlade;
    static void AddShovelBlade(Transform model)
    {
        if (!shovelBlade) {
            // Cross-sections run from the rounded cutting edge to the socket.
            float[] widths = { .024f,.13f,.205f,.218f,.208f,.155f };
            float[] heights = { 0,.035f,.10f,.20f,.30f,.36f };
            float[] depths = { .009f,.035f,.083f,.113f,.121f,.095f };
            const int cols=9;
            int face=cols*widths.Length;
            var vertices=new List<Vector3>();
            var panels=new[]{new List<int>(),new List<int>(),new List<int>()};
            for(int side=0;side<2;side++)
            for(int row=0;row<widths.Length;row++)
            for(int col=0;col<cols;col++) {
                float u=2f*col/(cols-1)-1;
                vertices.Add(new Vector3(u*widths[row],heights[row],
                    -.043f + depths[row]*u*u-side*.012f));
            }
            void Quad(int material,int a,int b,int c,int d) =>
                panels[material].AddRange(new[]{a,b,c,a,c,d});
            for(int row=0;row<widths.Length-1;row++)
            for(int col=0;col<cols-1;col++) {
                int a=row*cols+col,b=a+1,c=b+cols,d=a+cols;
                Quad(row==0 || col==0 || col==cols-2 ? 2 : col==3 || col==4 ? 0 : 1,a,b,c,d);
                Quad(1,face+d,face+c,face+b,face+a);
                if(col==0) Quad(2,a,d,face+d,face+a);
                if(col==cols-2) Quad(2,c,b,face+b,face+c);
                if(row==0) Quad(2,b,a,face+a,face+b);
                if(row==widths.Length-2) Quad(2,d,c,face+c,face+d);
            }
            shovelBlade=new Mesh{name="Hollow pressed steel spade",subMeshCount=3};
            shovelBlade.SetVertices(vertices);
            for(int i=0;i<panels.Length;i++) shovelBlade.SetTriangles(panels[i],i);
            shovelBlade.RecalculateNormals();shovelBlade.RecalculateBounds();
        }
        var blade=new GameObject("Dished spade");
        blade.transform.SetParent(model,false);
        blade.AddComponent<MeshFilter>().sharedMesh=shovelBlade;
        blade.AddComponent<MeshRenderer>().sharedMaterials=new[]{Finish("526F67"),Finish(Sage),Finish("A7C4B7")};
    }
    // Revolved cross sections share a twelve-sided enamel and brass construction.
    static void BuildWorkshopModel(Transform root,HayTool tool)
    {
        if(root.Find("Workshop model")) return;
        var bounds=new Bounds(); bool first=true;
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
            if(r.GetComponent<TMPro.TMP_Text>() || r.name.IndexOf("vfx",StringComparison.OrdinalIgnoreCase)>=0)continue;
            var b=r.localBounds;
            for(int corner=0;corner<8;corner++) {
                var point=new Vector3((corner&1)==0?b.min.x:b.max.x,(corner&2)==0?b.min.y:b.max.y,(corner&4)==0?b.min.z:b.max.z);
                point=root.InverseTransformPoint(r.transform.TransformPoint(point));
                if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
            }
            r.enabled=false;
        }
        var model=new GameObject("Workshop model").transform;
        model.SetParent(root,false);
        void Part(string name,string color,Vector3 origin,Vector3 axis,float flatten,params Vector2[] rings) {
            var vertices=new List<Vector3>(); var faces=new List<int>(); const int n=16;
            for(int j=0;j<rings.Length;j++) for(int k=0;k<n;k++) {
                float angle=2*Mathf.PI*k/n;
                vertices.Add(new Vector3(Mathf.Cos(angle)*rings[j].y*flatten,rings[j].x,Mathf.Sin(angle)*rings[j].y));
                if(j==0)continue;
                int a=(j-1)*n+k,b=(j-1)*n+(k+1)%n;
                faces.AddRange(new[]{a,a+n,b,b,a+n,b+n});
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var part=new GameObject(name);part.transform.SetParent(model,false);part.transform.localPosition=origin;
            part.transform.localRotation=Quaternion.FromToRotation(Vector3.up,axis.normalized);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=Finish(color);
        }
        Vector2 R(float height,float radius)=>new Vector2(height,radius);
        void Rod(string name,string color,Vector3 a,Vector3 b,float radius) =>
            Part(name,color,a,b-a,1,R(0,0),R(0,radius),R((b-a).magnitude,radius),R((b-a).magnitude,0));
        var up=Vector3.up;var zero=Vector3.zero;
        if(tool==HayTool.Bucket) {
            Part("Rolled enamel pail",Sage,zero,up,1,R(0,0),R(0,.29f),R(.57f,.38f),R(.58f,.35f),R(.04f,.26f),R(.04f,0));
            Part("Brass lip",Ochre,zero,up,1,R(.54f,.375f),R(.57f,.39f),R(.59f,.375f),R(.58f,.35f));
            Vector3 last=Vector3.right*.36f+up*.52f;
            for(int k=1;k<=10;k++){float a=Mathf.PI*k/10;var p=new Vector3(.36f*Mathf.Cos(a),.52f+.36f*Mathf.Sin(a),0);Rod("Bail",k>=4&&k<=7?Wood:Steel,last,p,.023f);last=p;}
        } else if(tool==HayTool.Shovel) {
            AddShovelBlade(model);
            Rod("Ash shaft",Wood,up*.30f,up*1.16f,.033f);Rod("Ferrule",Ochre,up*.30f,up*.43f,.046f);
            Rod("Grip",Coal,new Vector3(-.14f,1.16f,0),new Vector3(.14f,1.16f,0),.039f);
        } else {
            bool laser=tool==HayTool.Laser;var forward=Vector3.forward;
            Part("Enamel housing",Sage,zero,forward,laser?.84f:1.1f,R(-.28f,0),R(-.25f,.14f),R(-.16f,laser?.16f:.24f),R(.12f,laser?.16f:.24f),R(.2f,.13f));
            Rod("Wrapped grip",Wood,new Vector3(0,-.32f,-.10f),new Vector3(0,0,-.06f),.065f);
            if(laser) Part("Lens housing",Sage,zero,forward,1,R(.16f,.14f),R(.22f,.14f),R(.545f,.103f),R(.565f,.09f),R(.565f,0));
            else Part("Outlet",Coal,zero,forward,1,R(.16f,.14f),R(.30f,.14f),R(.68f,.105f),R(.69f,.065f),R(.62f,0));
            for(int k=0;k<(laser?4:2);k++){float z=.22f+k*.105f;Rod("Brass collar",Ochre,forward*z,forward*(z+.027f),.145f-.012f*k);}
            if(laser)Rod("Lens","62DDE1",forward*.565f,forward*.575f,.067f);
            else for(int k=-2;k<=2;k++)Rod("Intake grille",Coal,new Vector3(k*.052f,-.11f,-.259f),new Vector3(k*.052f,.11f,-.259f),.011f);
        }
        var combined=new Bounds();first=true;
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>()){
            var b=r.localBounds; for(int k=0;k<8;k++){var p=model.InverseTransformPoint(r.transform.TransformPoint(new Vector3((k&1)==0?b.min.x:b.max.x,(k&2)==0?b.min.y:b.max.y,(k&4)==0?b.min.z:b.max.z)));if(first){combined=new Bounds(p,Vector3.zero);first=false;}else combined.Encapsulate(p);}
        }
        float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
        float factor=size>.001f?size/Mathf.Max(combined.size.x,combined.size.y,combined.size.z):1f;
        model.localScale=Vector3.one*factor;model.localPosition=bounds.center-combined.center*factor;
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>())r.gameObject.layer=root.gameObject.layer;
    }
    static ParticleSystem chaff;
    static RecoveryEngravingFlames laserFlames;
    internal static void Impact(Vector3 point,Vector3 direction,HayTool tool,int pieces)
    {
        if(!chaff){
            var obj=new GameObject("Workshop harvest flecks");chaff=obj.AddComponent<ParticleSystem>();chaff.Stop();
            var main=chaff.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=240;main.gravityModifier=.75f;
            var emission=chaff.emission;emission.enabled=false;
            var renderer=obj.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=2;renderer.velocityScale=.035f;
            var shader=Shader.Find("Sprites/Default");if(shader)renderer.sharedMaterial=new Material(shader);
        }
        chaff.transform.position=point;
        if(tool==HayTool.Laser && pieces>0){
            if(!laserFlames){
                laserFlames=new GameObject("Laser hay fire").AddComponent<RecoveryEngravingFlames>();
                laserFlames.Initialize();
            }
            Vector3 surface=point-direction*.35f;
            for(int i=0;i<9;i++){
                Vector3 spread=UnityEngine.Random.insideUnitSphere*.48f;
                Vector3 size=new Vector3(.40f,1.15f,.40f)*UnityEngine.Random.Range(.7f,1.3f);
                laserFlames.EmitHarvest(surface+spread+Vector3.up*.3f,Vector3.up*2f+spread,size,.62f);
            }
        }
        int amount = tool switch { HayTool.Bucket => 14, HayTool.Shovel => 22, HayTool.Blower => 32, HayTool.Laser => 40, _ => 6 };
        for(int i=0;i<amount;i++){
            var drift=UnityEngine.Random.insideUnitSphere;
            bool beam=tool==HayTool.Laser;
            var particle=new ParticleSystem.EmitParams{position=point+drift*.09f,velocity=direction*(tool==HayTool.Blower?7f:beam?4.5f:tool==HayTool.Bucket?-1.9f:1f)+Vector3.up*(tool==HayTool.Shovel?4.1f:1.4f)+drift*(beam?.45f:1.5f),startLifetime=beam?.21f:.36f,startSize=beam?.048f:tool==HayTool.Shovel?.085f:.043f,startColor=beam?new Color32(255,121,28,255):new Color32(246,196,88,255)};
            if(tool==HayTool.Blower){
                particle.position=point+Vector3.up*.24f+drift*.3f;
                particle.velocity=direction*UnityEngine.Random.Range(8f,14f)+Vector3.up*UnityEngine.Random.Range(3f,6f)+drift*2.5f;
                particle.startSize=UnityEngine.Random.Range(.07f,.14f);
                particle.startLifetime=.68f;
            }
            HayVisualBudget.Emit(chaff, particle, 1, true);
        }
    }
    // Clip the visible paper wrap at its two bands so even long side faces have crisp edges.
    static List<Vector3> Clip(List<Vector3> polygon,float z,bool above){
        var output=new List<Vector3>();
        for(int i=0;i<polygon.Count;i++){
            var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
            bool ina=above?a.z>=z:a.z<=z, inb=above?b.z>=z:b.z<=z;
            if(ina)output.Add(a);
            if(ina!=inb)output.Add(Vector3.LerpUnclamped(a,b,(z-a.z)/(b.z-a.z)));
        }
        return output;
    }
    static Mesh PaperBands(Mesh source){
        var positions=new List<Vector3>();var groups=new[]{new List<int>(),new List<int>(),new List<int>()};
        var xyz=source.vertices;var triangles=source.triangles;var bounds=source.bounds;
        float[] limits={-.01f,.19f,.26f,.52f,.59f,.72f,1.01f};int[] colors={0,1,0,1,0,2};
        for(int i=0;i<triangles.Length;i+=3){
            var face=new List<Vector3>{xyz[triangles[i]],xyz[triangles[i+1]],xyz[triangles[i+2]]};
            for(int band=0;band<colors.Length;band++){
                var poly=Clip(Clip(face,bounds.min.z+limits[band]*bounds.size.z,true),bounds.min.z+limits[band+1]*bounds.size.z,false);
                if(poly.Count<3)continue;int first=positions.Count;positions.AddRange(poly);
                for(int j=1;j<poly.Count-1;j++)groups[colors[band]].AddRange(new[]{first,first+j,first+j+1});
            }
        }
        var mesh=new Mesh{name="Farm paper dynamite",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,subMeshCount=3};
        mesh.SetVertices(positions);for(int i=0;i<3;i++)mesh.SetTriangles(groups[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
}
