using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class TankVisualCheck {
 public static void Run(){
 EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
 var holder=new GameObject("Tank");
 var model=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("DriveTank/Models/armor_tank_mbt/armor_tank_mbt_lod1"),holder.transform);
 var script=holder.AddComponent<RecoveryTankAppearance>();
 var flags=BindingFlags.Instance|BindingFlags.NonPublic;
 
 var nodes=model.GetComponentsInChildren<Transform>();
 var gun=nodes.First(t=>t.name=="Gun");var turret=nodes.First(t=>t.name=="Turret");
 script.Apply(model.transform,turret,gun);var meshes=model.GetComponentsInChildren<MeshRenderer>();
 var direction=Vector3.ProjectOnPlane(gun.position-turret.position,Vector3.up).normalized;
 var barrel=Vector3.ProjectOnPlane(gun.GetComponentInChildren<MeshRenderer>().bounds.center-gun.position,Vector3.up).normalized;
 var driver=GameObject.CreatePrimitive(PrimitiveType.Capsule);driver.transform.position=Vector3.up;
 script.Conceal(driver.transform);
 var palette=Resources.Load<Texture2D>("DriveTank/Textures/T_Chunky_Palette_BaseColor");
 int painted=meshes.Count(r=>r.sharedMaterials.All(m=>m && m.mainTexture==palette));
 Directory.CreateDirectory("Logs/Tank399");
 var info=$"Meshes {meshes.Length}, textured {painted}, forward dot {direction.z}, barrel dot {barrel.z}, occupant hidden {driver.GetComponent<Renderer>().forceRenderingOff}";
 File.WriteAllText("Logs/Tank399/visual.txt",info);
 if(turret.position.y<=nodes.First(t=>t.name=="Wheel_W1L").position.y||!palette||painted!=meshes.Length||barrel.z<.98||direction.z<.98||!driver.GetComponent<Renderer>().forceRenderingOff)throw new Exception(info);
 var cam=new GameObject("camera").AddComponent<Camera>();cam.transform.position=new Vector3(9,6,10);cam.transform.LookAt(new Vector3(0,1,0));cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.gray;var light=new GameObject("sun").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(42,-34,0);RenderSettings.ambientLight=Color.gray;
 var rt=new RenderTexture(720,480,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;var tex=new Texture2D(720,480);tex.ReadPixels(new Rect(0,0,720,480),0,0);tex.Apply();File.WriteAllBytes("Logs/Tank399/visual.png",tex.EncodeToPNG());
 UnityEngine.Object.DestroyImmediate(script);if(driver.GetComponent<Renderer>().forceRenderingOff)throw new Exception("driver restoration failed");
 File.AppendAllText("Logs/Tank399/visual.txt","; occupant restored");
 }
}


