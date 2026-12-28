using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

// Both legs share a continuous wall and a single distance along the route.
internal sealed class RecoverySlingBore {
    readonly GameObject face; readonly GameObject shell;readonly Mesh mesh;readonly Material material;
    Texture2D roofMask;
    byte[] roofPixels;
    void UpdateRoofMask(HayHeightfield field){
        if(!roofMask || roofMask.width!=field.Width){
            if(roofMask)Object.Destroy(roofMask);
            roofMask=new Texture2D(field.Width,field.Width,TextureFormat.R8,false,true){
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            roofPixels=new byte[field.CellCount];
        }
        field.CopySuspendedRoof(roofPixels);
        roofMask.LoadRawTextureData(roofPixels);
        roofMask.Apply(false,false);
        Shader.SetGlobalTexture("_SlingRoofMask",roofMask);
    }
    Vector3 origin,axis,outgoing;float bend;float width;internal float Length{get;private set;}
    public RecoverySlingBore(Transform root){shell=new GameObject("Temporary hay roof");shell.transform.SetParent(root);mesh=new Mesh();shell.AddComponent<MeshFilter>().sharedMesh=mesh;material=new Material(Resources.Load<Shader>("SlingBoreWall"));shell.AddComponent<MeshRenderer>().sharedMaterial=material;face=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.Destroy(face.GetComponent<Collider>());face.transform.SetParent(root);face.GetComponent<MeshRenderer>().sharedMaterial=material;face.transform.localScale=new Vector3(5.8f,5.8f,1.8f);face.SetActive(false);}
    public void FollowCollapse(float travel){Shader.SetGlobalFloat("_SlingBoreCollapse",travel-7f);}
    public void Start(Vector3 p,Vector3 d,float reach,HaystackDirector farm,float turn,Vector3 next){
        bend=turn;outgoing=next;
        Shader.SetGlobalVector("_SlingTurn",new Vector4(next.x,next.y,next.z,turn));
        Vector3 Center(float t)=>p+d*Mathf.Min(t,turn)+next*Mathf.Max(0,t-turn);
        var rotate=Quaternion.FromToRotation(d,next);
        var bisector=(d+next).normalized;
        Shader.SetGlobalFloat("_SlingRoofFall",0);FollowCollapse(0);origin=p;axis=d;width=2.55f;Length=0;int rings=Mathf.Clamp(Mathf.CeilToInt(reach/.46f),16,320),sides=40;
        var verts=new Vector3[(rings+1)*(sides+1)];var uv=new Vector2[verts.Length];var cover=new Vector2[verts.Length];var tris=new int[rings*sides*6];
        var right=Vector3.Cross(Vector3.up,d).normalized;var up=Vector3.Cross(d,right);
        for(int i=0;i<=rings;i++)for(int j=0;j<=sides;j++){
            int k=i*(sides+1)+j;float t=2*Mathf.PI*j/sides,x=reach*i/rings;
            var radial=(width+.045f*Mathf.Sin(t*5+x*1.3f)+.028f*Mathf.Sin(t*9-x*2.1f))*(Mathf.Cos(t)*right+Mathf.Sin(t)*up);
            // Join both tube sections on the same bisecting plane.
            bool after=x>turn;
            var dir=after?next:d;
            if(after)radial=rotate*radial;
            float blend=Mathf.Clamp01(1-Mathf.Abs(x-turn)/5f);
            var v=Center(x)+radial-dir*(blend*Vector3.Dot(radial,bisector)/Mathf.Max(.35f,Vector3.Dot(dir,bisector)));
            float groundY=TerrainSandService.TryGetTerrainHeight(v,out var terrain)?terrain:farm.DomeCenterWorld.y;verts[k]=v;uv[k]=new Vector2(x,t*width);
            cover[k]=new Vector2(farm.ClearingSurface(v)-v.y+.035f,v.y-groundY);
            if(i<rings&&j<sides){int n=(i*sides+j)*6,b=k+sides+1;tris[n]=k;tris[n+1]=b;tris[n+2]=k+1;tris[n+3]=k+1;tris[n+4]=b;tris[n+5]=b+1;}
        }
        // Individual crossed stems break up the silhouette and fall in staggered groups.
        var random=new System.Random(541);
        float Rand()=>(float)random.NextDouble();
        int first=verts.Length,baseIndices=tris.Length;
        int stems=rings*sides*7;
        System.Array.Resize(ref verts,first+stems*4);
        System.Array.Resize(ref uv,verts.Length);
        System.Array.Resize(ref cover,verts.Length);
        System.Array.Resize(ref tris,baseIndices+stems*6);
        var shade=new Color[verts.Length];
        for(int i=0;i<first;i++)shade[i]=new Color(.32f,0,0,1);
        for(int i=0;i<stems;i++){
            int cell=i/7,k=cell+cell/sides;
            float u=Rand(),v=Rand();
            var anchor=Vector3.Lerp(Vector3.Lerp(verts[k],verts[k+1],u),Vector3.Lerp(verts[k+sides+1],verts[k+sides+2],u),v);
            float x=Mathf.Lerp(uv[k].x,uv[k+sides+1].x,v);var forward=x>turn?next:d;
            var inward=(Center(x)-anchor).normalized;
            var tangent=Vector3.Cross(inward,forward).normalized;
            float angle=Rand()*6.283185f;
            var along=forward*Mathf.Cos(angle)+tangent*Mathf.Sin(angle);
            // Keep the root embedded and let intact straw tips overlap the cut.
            var across=Vector3.Cross(inward,along)*(.009f+.009f*Rand());
            int n=first+i*4;
            var root=anchor-inward*.018f;
            var tip=anchor+along*(.17f+.17f*Rand())+inward*(.065f+.12f*Rand());
            verts[n]=root-across;verts[n+1]=root+across;
            verts[n+2]=tip+across;verts[n+3]=tip-across;
            var depth=Vector2.Lerp(Vector2.Lerp(cover[k],cover[k+1],u),
                Vector2.Lerp(cover[k+sides+1],cover[k+sides+2],u),v);
            float tone=Rand(),stagger=Rand();
            for(int j=0;j<4;j++){
                uv[n+j]=new Vector2(x,0);
                cover[n+j]=depth;
                shade[n+j]=new Color(tone,stagger,1,1);
            }
            int index=baseIndices+i*6;
            tris[index]=n;tris[index+1]=n+1;tris[index+2]=n+2;
            tris[index+3]=n;tris[index+4]=n+2;tris[index+5]=n+3;
        }
        mesh.Clear();
        mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices=verts;mesh.uv=uv;mesh.uv2=cover;mesh.colors=shade;mesh.triangles=tris;mesh.RecalculateBounds();shell.transform.position=Vector3.zero;Set(0);
    }
    public void Advance(Vector3 p,HaystackDirector farm){
        var corner=origin+axis*bend;
        float distance=Length>=bend-.001f?bend+Vector3.Dot(p-corner,outgoing):Vector3.Dot(p-origin,axis);
        Length=Mathf.Max(Length,distance);
        var forward=Length>=bend-.001f?outgoing:axis;
        // Clip the advancing face per pixel, even when only its lower edge touches hay.
        face.transform.position=p+forward*2.55f;
        face.transform.rotation=Quaternion.LookRotation(forward);
        material.SetFloat("_FaceGround",TerrainSandService.TryGetTerrainHeight(face.transform.position,out var ground)?ground:farm.DomeCenterWorld.y);
        face.SetActive(Mathf.Abs(Length-bend)>3);
        UpdateRoofMask(farm.SlingField);
        Set(width-.13f);
    }
    public void Close(float t){face.SetActive(false);if(t>.96f){Length=0;Set(0);}else Shader.SetGlobalFloat("_SlingRoofFall",t);}
    void Set(float r){shell.SetActive(r>0);Shader.SetGlobalVector("_SlingBoreA",new Vector4(origin.x,origin.y,origin.z,r));Shader.SetGlobalVector("_SlingBoreD",new Vector4(axis.x,axis.y,axis.z,Length));}
    public void Dispose(){Length=0;Set(0);if(roofMask)Object.Destroy(roofMask);Object.Destroy(mesh);Object.Destroy(material);}
}
