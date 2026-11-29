using System;
using System.IO;
using System.Linq;
using NeedleInAHaystack;
using UnityEngine;

public static class GrabbyStreamerSkin
{
    public static int BodyPriority(Mesh mesh) => mesh.name == "Original replacement streamer Grabby Mole" ? int.MaxValue : mesh.vertexCount;
    static readonly HumanBodyBones[] Roles = {
        HumanBodyBones.Spine, HumanBodyBones.Head, HumanBodyBones.Head,
        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand,
        HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand,
        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Hips
    };
    public static bool Replace(SkinnedMeshRenderer target)
    {
        return NativeMolePlayer.Install(target,target.GetComponentInParent<PhysicsPlayerController>());
    }
    public static bool Bind(SkinnedMeshRenderer target, PhysicsPlayerController player, int variant)
    {
        if (!player || !target.sharedMesh) return false;
        var animator = Array.Find(player.GetComponentsInChildren<Animator>(true), a => a.isHuman);
        if (!animator) return false;
        var bones = target.bones;
        var bind = target.sharedMesh.bindposes;
        int Index(HumanBodyBones role) {
            var bone = animator.GetBoneTransform(role);
            return Array.FindIndex(bones,b => bone && b && (b==bone || b.name==bone.name));
        }
        var indices = Roles.Select(Index).ToArray();
        if(indices[10]<0) indices[10]=indices[0];
        if(indices.Any(i=>i<0 || i>=bind.Length)) return false;
        Vector3 Point(HumanBodyBones role) => bind[Index(role)].inverse.MultiplyPoint3x4(Vector3.zero);
        var hips = Point(HumanBodyBones.Hips);
        var up = (Point(HumanBodyBones.Head)-hips).normalized;
        var right = Vector3.ProjectOnPlane(Point(HumanBodyBones.RightHand)-Point(HumanBodyBones.LeftHand),up).normalized;
        var front = Vector3.Cross(right,up);
        var face = Array.FindIndex(bones,b=>b && b.name=="headfront");
        if(face>=0 && face<bind.Length && Vector3.Dot(front,bind[face].inverse.MultiplyPoint3x4(Vector3.zero)-Point(HumanBodyBones.Head))<0) front=-front;
        var foot = (Point(HumanBodyBones.LeftFoot)+Point(HumanBodyBones.RightFoot))*.5f;
        var origin = hips + up*Vector3.Dot(foot-hips,up);
        var factor = Vector3.Dot(Point(HumanBodyBones.Head)-origin,up)/.66f;
        using(var reader=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"streamer-mole.mesh")))) {
            if(reader.ReadInt32()!=1) throw new InvalidDataException("Mole mesh version");
            int count=reader.ReadInt32(), parts=reader.ReadInt32();
            var vertices=new Vector3[count];var weights=new BoneWeight[count];
            var leftCurl = new Vector3[count];
            var rightCurl = new Vector3[count];
            for(int i=0;i<count;i++){
                float x=reader.ReadSingle(),y=reader.ReadSingle(),z=reader.ReadSingle();
                vertices[i]=origin+factor*(right*x+up*y+front*z);
                int primary = reader.ReadInt32();
                float influence = reader.ReadSingle();
                weights[i]=new BoneWeight{
                    boneIndex0=indices[primary],weight0=influence,
                    boneIndex1=indices[reader.ReadInt32()],weight1=reader.ReadSingle(),
                    boneIndex2=indices[reader.ReadInt32()],weight2=reader.ReadSingle(),
                    boneIndex3=indices[reader.ReadInt32()],weight3=reader.ReadSingle()};
                if (primary == 4 || primary == 6)
                {
                    float tip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.09f, .23f, z));
                    Vector3 curl = (-up * .071f - front * .042f) * (tip * influence * factor);
                    if (primary == 4) leftCurl[i] = curl;
                    else rightCurl[i] = curl;
                }
            }
            var mesh=new Mesh{name="Original replacement streamer Grabby Mole"};
            mesh.vertices=vertices;mesh.boneWeights=weights;mesh.bindposes=bind;mesh.subMeshCount=parts;
            var mats=new Material[parts];var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            bool reverse=Vector3.Dot(Vector3.Cross(right,up),front)>0;
            for(int i=0;i<parts;i++){
                var color=new Color(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()).gamma;
                mats[i]=new Material(shader){color=color};
                mats[i].SetFloat("_Smoothness",.15f);
                var tri=new int[reader.ReadInt32()];
                for(int j=0;j<tri.Length;j+=3){tri[j]=reader.ReadInt32();tri[j+(reverse?2:1)]=reader.ReadInt32();tri[j+(reverse?1:2)]=reader.ReadInt32();}
                mesh.SetTriangles(tri,i);
            }
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            mesh.AddBlendShapeFrame("Left hay rake", 100f, leftCurl, null, null);
            mesh.AddBlendShapeFrame("Right hay rake", 100f, rightCurl, null, null);
            var crown=new Vector3[count];
            var headOrigin=Point(HumanBodyBones.Head);
            for(int i=0;i<count;i++){
                var w=weights[i];int head=indices[1];
                float weight=(w.boneIndex0==head?w.weight0:0)+(w.boneIndex1==head?w.weight1:0)+(w.boneIndex2==head?w.weight2:0)+(w.boneIndex3==head?w.weight3:0);
                // Collapse head geometry at the neck for the pop, independent of physics bones.
                crown[i]=(vertices[i]-headOrigin)*Mathf.Clamp01(weight*2f);
            }
            mesh.AddBlendShapeFrame("Gift head volume",100,crown,null,null);
            for(int i=0;i<count;i++)crown[i]*=-1f;
            mesh.AddBlendShapeFrame("Gift head retract",100,crown,null,null);
            for(int i=0;i<count;i++){
                var outward=-crown[i];float along=Vector3.Dot(outward,up);
                crown[i]=.36f*(outward-up*along)-up*along*.64f;
            }
            mesh.AddBlendShapeFrame("Gift head squash",100,crown,null,null);
            target.sharedMesh=mesh;target.sharedMaterials=mats;target.localBounds=new Bounds(mesh.bounds.center,Vector3.one*5);
            Debug.Log("[GrabbyStreamer] "+target.name+" variant="+variant+" vertices="+count);
            return true;
        }
    }
}

