using UnityEngine;
using NeedleInAHaystack.Gameplay;

// Water and bank share DuckLake's footprint, including gameplay contact checks.
public sealed class RecoveryPond : MonoBehaviour
{
 Material water,bank; Mesh surface,shore;
 public static void Refresh(){foreach(var lake in Object.FindObjectsByType<DuckLake>(FindObjectsSortMode.None))if(!lake.GetComponent<RecoveryPond>())lake.gameObject.AddComponent<RecoveryPond>();}
 void Start()
 {
  var lake=GetComponent<DuckLake>();
  foreach(var r in GetComponentsInChildren<MeshRenderer>()){
   string n=r.name.ToLowerInvariant();
   if(n.Contains("water")||n.Contains("shore")||n.Contains("bank"))r.enabled=false;
  }
  var shader=Shader.Find("Universal Render Pipeline/Lit");
  if(!shader){Debug.LogError("[RecoveryPond] Lit shader unavailable");return;}
  water=new Material(shader);water.name="Independent jade pond";water.color=new Color(.075f,.29f,.27f);water.SetFloat("_Smoothness",.72f);
  bank=new Material(shader);bank.name="Independent clay bank";bank.color=new Color(.39f,.33f,.21f);bank.SetFloat("_Smoothness",.05f);
  surface=Build(lake.Radii,0,1,.012f);shore=Build(lake.Radii,1,1.13f,.006f);
  Add("Replacement pond surface",surface,water);Add("Replacement clay shoreline",shore,bank);
  Debug.Log("[RecoveryPond] Generated jade surface and scalloped clay shoreline");
 }
 Mesh Build(Vector2 radii,float inner,float outer,float y){
  const int count=128;var v=new Vector3[count*2];var colors=new Color[v.Length];var tri=new int[count*6];
  for(int i=0;i<count;i++){
   float a=i*Mathf.PI*2/count;float r=DuckLake.ShoreRadius(a);
   for(int j=0;j<2;j++){float f=j==0?inner:outer;v[i*2+j]=new Vector3(Mathf.Cos(a)*r*radii.x*f,y,Mathf.Sin(a)*r*radii.y*f);colors[i*2+j]=Color.white;}
   int k=i*6,n=((i+1)%count)*2;tri[k]=i*2;tri[k+1]=n+1;tri[k+2]=i*2+1;tri[k+3]=i*2;tri[k+4]=n;tri[k+5]=n+1;
  }var m=new Mesh{name="Independent pond geometry"};m.vertices=v;m.triangles=tri;m.colors=colors;m.RecalculateNormals();m.RecalculateBounds();return m;
 }
 void Add(string label,Mesh mesh,Material mat){var go=new GameObject(label);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;}
 void OnDestroy(){if(water)Destroy(water);if(bank)Destroy(bank);if(surface)Destroy(surface);if(shore)Destroy(shore);}
}
