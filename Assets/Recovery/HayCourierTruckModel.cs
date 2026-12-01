using System;
using System.IO;
using System.Text;
using UnityEngine;

internal sealed class HayCourierTruckModel
{
    private const int FrameCount = 112;
    private const string FileName = "hay-courier-truck.bytes";
    private static Node[] cachedNodes;
    private static bool attemptedLoad;
    private readonly Transform[] instances;
    private readonly Node[] nodes;

    private struct LocalPose
    {
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal Vector3 Scale;

        internal static LocalPose Read(BinaryReader reader) => new LocalPose
        {
            Position = ReadVector(reader),
            Rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
            Scale = ReadVector(reader)
        };

        internal void Apply(Transform node)
        {
            node.SetLocalPositionAndRotation(Position, Rotation);
            node.localScale = Scale;
        }
    }

    private sealed class Node
    {
        internal string Name;
        internal int Parent;
        internal bool Bale, Wheel;
        internal LocalPose Rest;
        internal LocalPose[] Frames;
        internal Mesh Mesh;
        internal Material[] Materials;
    }

    internal static HayCourierTruckModel TryCreate(Transform root)
    {
        if (!attemptedLoad)
        {
            attemptedLoad = true;
            try { cachedNodes = ReadModel(); }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException)
            {
                Debug.LogWarning("[HayCourier] Using the backup truck mesh: " + ex.Message);
            }
        }
        return cachedNodes == null ? null : new HayCourierTruckModel(root, cachedNodes);
    }

    private HayCourierTruckModel(Transform root, Node[] model)
    {
        nodes = model;
        instances = new Transform[model.Length];
        for (int i = 0; i < model.Length; i++)
        {
            var description = model[i];
            var instance = new GameObject(description.Name);
            instances[i] = instance.transform;
            instance.transform.SetParent(description.Parent < 0 ? root : instances[description.Parent], false);
            description.Rest.Apply(instance.transform);
            if (description.Mesh)
            {
                instance.AddComponent<MeshFilter>().sharedMesh = description.Mesh;
                instance.AddComponent<MeshRenderer>().sharedMaterials = description.Materials;
            }
        }
    }

    internal void Animate(float frame, float wheelDegrees, bool showBales)
    {
        frame = Mathf.Clamp(frame, 0, FrameCount - 1);
        int first = Mathf.FloorToInt(frame);
        int second = Mathf.Min(first + 1, FrameCount - 1);
        float blend = frame - first;
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            var instance = instances[i];
            if (node.Bale && instance.gameObject.activeSelf != showBales)
                instance.gameObject.SetActive(showBales);
            if (node.Wheel)
                instance.localRotation = node.Rest.Rotation * Quaternion.AngleAxis(wheelDegrees, Vector3.right);
            if (node.Frames == null) continue;
            LocalPose a = node.Frames[first];
            LocalPose b = node.Frames[second];
            instance.SetLocalPositionAndRotation(Vector3.Lerp(a.Position, b.Position, blend), Quaternion.Slerp(a.Rotation, b.Rotation, blend));
            instance.localScale = Vector3.Lerp(a.Scale, b.Scale, blend);
        }
    }

    private static Node[] ReadModel()
    {
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath, FileName)));
        if (reader.ReadUInt32() != 0x31544348) throw new InvalidDataException("Invalid truck model header");
        int count = ReadBounded(reader, 1, 100);
        if (reader.ReadInt32() != FrameCount) throw new InvalidDataException("Invalid truck animation length");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidDataException("Truck surface shader unavailable");
        var model = new Node[count];
        for (int i = 0; i < count; i++)
        {
            var node = model[i] = new Node();
            int length = reader.ReadUInt16();
            node.Name = Encoding.UTF8.GetString(reader.ReadBytes(length));
            node.Parent = ReadBounded(reader, -1, i - 1);
            byte flags = reader.ReadByte();
            node.Frames = (flags & 1) == 0 ? null : new LocalPose[FrameCount];
            node.Bale = (flags & 2) != 0;
            node.Wheel = (flags & 4) != 0;
            node.Rest = LocalPose.Read(reader);
            int subMeshes = ReadBounded(reader, 0, 32);
            if (subMeshes == 0) continue;
            int vertices = ReadBounded(reader, 1, 60000);
            var positions = new Vector3[vertices];
            var normals = new Vector3[vertices];
            for (int v = 0; v < vertices; v++)
            {
                positions[v] = ReadVector(reader);
                normals[v] = ReadVector(reader);
            }
            var mesh = node.Mesh = new Mesh { name = node.Name, vertices = positions, normals = normals, subMeshCount = subMeshes };
            node.Materials = new Material[subMeshes];
            for (int sub = 0; sub < subMeshes; sub++)
            {
                var material = node.Materials[sub] = new Material(shader);
                material.SetColor("_BaseColor", new Color(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                material.SetFloat("_Smoothness", 1f - reader.ReadSingle());
                material.SetFloat("_Metallic", reader.ReadSingle());
                var indices = new int[ReadBounded(reader, 0, 180000)];
                for (int n = 0; n < indices.Length; n++) indices[n] = ReadBounded(reader, 0, vertices - 1);
                mesh.SetTriangles(indices, sub, false);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
        }
        for (int frame = 0; frame < FrameCount; frame++)
            foreach (var node in model)
                if (node.Frames != null) node.Frames[frame] = LocalPose.Read(reader);
        return model;
    }

    private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static int ReadBounded(BinaryReader reader, int min, int max)
    {
        int value = reader.ReadInt32();
        if (value < min || value > max) throw new InvalidDataException("Truck model data out of range");
        return value;
    }
}
