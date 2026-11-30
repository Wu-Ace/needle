using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Only supplier-authored geometry: Quaternius, Kenney and Innerscene, CC0.
public static class RecoveryGiftSupplierModels
{
    [Serializable] sealed class Model {public Part[] parts;}
    [Serializable] sealed class Part {public string name,texture;public Vector3[] vertices;public Vector2[] uv;public int[] triangles;public Color color;}
    public static bool Load(string key,Transform parent,List<Material> materials, int pigVariant = -1)
    {
        string folder=Path.Combine(RecoveryArt.PayloadPath,"GiftSuppliers");
        string path=Path.Combine(folder,key+".json");
        if (key == "PigParade" && pigVariant >= 0)
        {
            string concept = Path.Combine(folder, "PigParadeConcept" + (pigVariant + 1) + ".json");
            if (File.Exists(concept)) path = concept;
        }
        if(!File.Exists(path)){Debug.LogError("Missing supplier gift model: "+path);return false;}
        var data=JsonUtility.FromJson<Model>(File.ReadAllText(path));
        // Supplier pig snout and tractor front wheels face -Z; actor paths advance +Z.
        var modelRoot=new GameObject("Supplier model").transform;modelRoot.SetParent(parent,false);
        if(key=="PigParade"||key=="HayRover")modelRoot.localRotation=Quaternion.Euler(0,180,0);
        foreach(var part in data.parts)
        {
            var go=new GameObject(part.name);go.transform.SetParent(modelRoot,false);
            var mesh=new Mesh {name=key+" / "+part.name,indexFormat=IndexFormat.UInt32};
            mesh.vertices=part.vertices;
            if(key=="HayRover" && part.name=="body")
            {
                var chassis=new List<int>();
                for(int i=0;i<part.triangles.Length;i+=3)
                {
                    int a=part.triangles[i], b=part.triangles[i+1], c=part.triangles[i+2];
                    if(Mathf.Max(part.vertices[a].y,part.vertices[b].y,part.vertices[c].y)>1.06f &&
                       (part.vertices[a].z+part.vertices[b].z+part.vertices[c].z)/3f>-.28f) continue;
                    chassis.Add(a);chassis.Add(b);chassis.Add(c);
                }
                mesh.triangles=chassis.ToArray();
            }
            else mesh.triangles=part.triangles;mesh.uv=part.uv;mesh.RecalculateNormals();mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            bool pinkBody=key=="HayRover" && part.name=="body";
            var mat=new Material(shader);
            part.color=pinkBody?new Color(1f,.32f,.63f):RecoveryWinterPalette.Saturate(part.color,1.35f);
            mat.color=part.color;
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",part.color);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.1f);
            if(!pinkBody && !string.IsNullOrEmpty(part.texture))
            {
                var tex=new Texture2D(2,2);tex.LoadImage(File.ReadAllBytes(Path.Combine(folder,part.texture)));
                mat.mainTexture=tex;if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
                go.AddComponent<RecoveryGiftSupplierMesh>().texture=tex;
            }
            var cleanup=go.GetComponent<RecoveryGiftSupplierMesh>()??go.AddComponent<RecoveryGiftSupplierMesh>();cleanup.mesh=mesh;
            materials.Add(mat);go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        Debug.Log("[GiftSupplier] Loaded "+key+" parts="+data.parts.Length);return true;
    }
}
public sealed class RecoveryGiftSupplierMesh:MonoBehaviour
{
    public Mesh mesh;public Texture2D texture;
    void OnDestroy(){if(mesh)Destroy(mesh);if(texture)Destroy(texture);}
}

