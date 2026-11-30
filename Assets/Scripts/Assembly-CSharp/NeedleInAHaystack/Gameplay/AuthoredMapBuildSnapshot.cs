using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AuthoredMapBuildSnapshot
	{
		[Serializable]
		private sealed class Snapshot
		{
			public string scene;

			public List<Sign> signs = new List<Sign>();

			public List<Ground> terrains = new List<Ground>();
		}

		[Serializable]
		private sealed class Sign
		{
			public string path;

			public Vector3 position;

			public Vector3 scale;

			public Quaternion rotation;
		}

		[Serializable]
		private sealed class Ground
		{
			public string path;

			public Vector3 position;

			public Vector3 size;

			public int heightResolution;

			public int alphaResolution;

			public int alphaLayers;

			public int trees;

			public string heightHash;

			public string alphaHash;
		}

		internal const string ReportArgument = "-needleAuthoredMapReport";

		internal static void Write(Scene scene, string destination)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				throw new InvalidOperationException("Map scene is not loaded.");
			}
			Snapshot snapshot = new Snapshot
			{
				scene = scene.path
			};
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				Transform[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform in componentsInChildren)
				{
					if (transform.name.IndexOf("sign", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						snapshot.signs.Add(new Sign
						{
							path = HierarchyPath(transform),
							position = transform.position,
							rotation = transform.rotation,
							scale = transform.lossyScale
						});
					}
					if (transform.TryGetComponent<Terrain>(out var component) && !(component.terrainData == null))
					{
						TerrainData terrainData = component.terrainData;
						snapshot.terrains.Add(new Ground
						{
							path = HierarchyPath(transform),
							position = transform.position,
							size = terrainData.size,
							heightResolution = terrainData.heightmapResolution,
							alphaResolution = terrainData.alphamapResolution,
							alphaLayers = terrainData.alphamapLayers,
							trees = terrainData.treeInstanceCount,
							heightHash = Hash(terrainData.GetHeights(0, 0, terrainData.heightmapResolution, terrainData.heightmapResolution)),
							alphaHash = Hash(terrainData.GetAlphamaps(0, 0, terrainData.alphamapWidth, terrainData.alphamapHeight))
						});
					}
				}
			}
			snapshot.signs.Sort((Sign a, Sign b) => string.CompareOrdinal(a.path, b.path));
			snapshot.terrains.Sort((Ground a, Ground b) => string.CompareOrdinal(a.path, b.path));
			File.WriteAllText(destination, JsonUtility.ToJson(snapshot, prettyPrint: true));
		}

		private static string HierarchyPath(Transform transform)
		{
			string text = transform.name;
			while (transform.parent != null)
			{
				transform = transform.parent;
				text = transform.name + "/" + text;
			}
			return text;
		}

		private static string Hash(Array values)
		{
			byte[] array = new byte[Buffer.ByteLength(values)];
			Buffer.BlockCopy(values, 0, array, 0, array.Length);
			using SHA256 sHA = SHA256.Create();
			return BitConverter.ToString(sHA.ComputeHash(array)).Replace("-", string.Empty);
		}

		internal static bool WriteWhenRequested(Scene scene)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length - 1; i++)
			{
				if (string.Equals(commandLineArgs[i], "-needleAuthoredMapReport", StringComparison.OrdinalIgnoreCase))
				{
					try
					{
						Write(scene, commandLineArgs[i + 1]);
						return true;
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
						return false;
					}
				}
			}
			return true;
		}
	}
}
