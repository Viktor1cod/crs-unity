using System;
using System.IO;
using CRS.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CRS.Editor
{
    public static class GrizzlyImport
    {
        [Serializable] private class Data { public Part[] parts; public float wheelRadius; }
        [Serializable] private class Part { public string name; public float[] pivot, positions, normals, uv; public int[] triangles; }
        public static void Build()
        {
            Import("Grizzly", "Builds/GrizzlyUnity/grizzly");
        }
        public static void BuildVolgar()
        {
            Import("Seven", "Builds/VolgarUnity/Seven");
            Import("Taiga", "Builds/VolgarUnity/Taiga");
        }
        private static void Import(string name, string source)
        {
            string dir = "Assets/Resources/World/" + name;
            Directory.CreateDirectory(dir);
            File.Copy(source + "-albedo.png", dir + "/Albedo.png", true);
            AssetDatabase.Refresh();
            var importer = (TextureImporter)AssetImporter.GetAtPath(dir + "/Albedo.png");
            importer.maxTextureSize = 2048; importer.mipmapEnabled = true; importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Albedo.png"));
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Albedo.png");
            material.SetFloat("_Smoothness", .16f); material.SetFloat("_Metallic", 0);
            var savedMaterial = AssetDatabase.LoadAssetAtPath<Material>(dir + "/Paint.mat");
            if (savedMaterial == null) AssetDatabase.CreateAsset(material, dir + "/Paint.mat");
            else { EditorUtility.CopySerialized(material, savedMaterial); UnityEngine.Object.DestroyImmediate(material); material = savedMaterial; EditorUtility.SetDirty(material); }
            var root = new GameObject(name);
            var motion = root.AddComponent<VehicleMotion>();
            motion.Steering = new Transform[2]; motion.Wheels = new Transform[4];
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(source + "-mesh.json"));
            motion.WheelRadius = data.wheelRadius > 0 ? data.wheelRadius : .325f;
            int wheel = 0;
            foreach (var p in data.parts)
            {
                var mesh = new Mesh { name = p.name, indexFormat = IndexFormat.UInt32 };
                var vertices = new Vector3[p.positions.Length / 3]; var normals = new Vector3[vertices.Length]; var uv = new Vector2[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] = new Vector3(p.positions[i*3], p.positions[i*3+1], p.positions[i*3+2]);
                    normals[i] = new Vector3(p.normals[i*3], p.normals[i*3+1], p.normals[i*3+2]);
                    uv[i] = new Vector2(p.uv[i*2], p.uv[i*2+1]);
                }
                mesh.vertices = vertices; mesh.normals = normals; mesh.uv = uv; mesh.triangles = p.triangles; mesh.RecalculateBounds(); mesh.RecalculateTangents(); mesh.Optimize();
                string meshPath = dir + "/" + p.name + ".asset";
                var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (savedMesh == null) AssetDatabase.CreateAsset(mesh, meshPath);
                else { EditorUtility.CopySerialized(mesh, savedMesh); UnityEngine.Object.DestroyImmediate(mesh); mesh = savedMesh; EditorUtility.SetDirty(mesh); }
                var pivot = new GameObject(p.name + "Pivot").transform; pivot.SetParent(root.transform, false);
                var visual = new GameObject(p.name); visual.transform.SetParent(pivot, false);
                if (p.name == "Body") { motion.Body = pivot; visual.transform.localPosition = new Vector3(0, -.625f, 0); }
                else
                {
                    pivot.localPosition = new Vector3(p.pivot[0], p.pivot[1] - .625f, p.pivot[2]);
                    motion.Wheels[wheel] = visual.transform;
                    if (wheel < 2) motion.Steering[wheel] = pivot;
                    wheel++;
                }
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                visual.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            PrefabUtility.SaveAsPrefabAsset(root, dir + "/" + name + ".prefab");
            UnityEngine.Object.DestroyImmediate(root); AssetDatabase.SaveAssets();
            Debug.Log(name + " IMPORT OK: body + four wheels, shared baked atlas.");
        }
    }
}
