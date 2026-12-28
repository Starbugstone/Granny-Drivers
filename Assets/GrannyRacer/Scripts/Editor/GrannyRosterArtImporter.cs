using System;
using System.Collections.Generic;
using System.IO;
using GrannyRacer.Racing;
using UnityEditor;
using UnityEngine;

namespace GrannyRacer.Editor
{
    public static class GrannyRosterArtImporter
    {
        private const string Root = "Assets/GrannyRacer/Art/Characters/Roster";
        [MenuItem("Granny Racer/Roster/Import Reviewed Roster Models")]
        public static void ImportReviewed()
        {
            var roster = GrannyRosterInstaller.CreateRoster();
            Import(roster, 1, "Mabel", "Granny_Mabel.fbx", "GrannyMabel_Palette.png", "MAT_GrannyMabel_Palette");
            Import(roster, 2, "Dot", "CHR_Dot_Quickstep.fbx", "Dot_Palette.png", "MAT_Dot_Palette");
            Import(roster, 3, "Pearl", "Granny_Pearl.fbx", "GrannyPearl_Palette.png", "MAT_GrannyPearl_Palette");
            Portrait(roster, 0, "Agnes", "Docs/Art/Previews/Granny_v3/12_full_character.png", 7);
            Portrait(roster, 1, "Mabel", "Docs/Art/Previews/Roster/Mabel.png", 12);
            Portrait(roster, 2, "Dot", "Docs/Art/Previews/Roster/Dot.png", 23);
            Portrait(roster, 3, "Pearl", "Docs/Art/Previews/Roster/Pearl.png", 31);
            AssetDatabase.SaveAssets();
            Audit();
        }

        private static void Portrait(GrannyRoster roster, int index, string name, string source, int number)
        {
            var folder = Root + "/Portraits"; Directory.CreateDirectory(folder);
            var path = folder + "/" + name + ".png"; File.Copy(source, path, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            importer.mipmapEnabled = false; importer.maxTextureSize = 512; importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            roster[index].SetPortrait(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            roster[index].SetRaceNumber(number); EditorUtility.SetDirty(roster[index]);
        }

        private static void Import(GrannyRoster roster, int index, string folder, string modelName,
            string textureName, string sourceMaterial)
        {
            var staging = "Blender/Exports/Roster/" + folder;
            var destination = Root + "/" + folder;
            if (!File.Exists(staging + "/" + modelName)) throw new FileNotFoundException("Reviewed roster export missing: " + staging);
            Directory.CreateDirectory(destination);
            File.Copy(staging + "/" + textureName, destination + "/" + textureName, true);
            File.Copy(staging + "/" + modelName, destination + "/" + modelName, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var texturePath = destination + "/" + textureName;
            var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            textureImporter.sRGBTexture = true; textureImporter.mipmapEnabled = false;
            textureImporter.filterMode = FilterMode.Point; textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.maxTextureSize = 1024; textureImporter.SaveAndReimport();
            var materialPath = destination + "/" + sourceMaterial + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", .24f);
            EditorUtility.SetDirty(material);
            var modelPath = destination + "/" + modelName;
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            importer.globalScale = 1; importer.useFileUnits = true; importer.bakeAxisConversion = false;
            importer.importCameras = false; importer.importLights = false; importer.addCollider = false;
            importer.isReadable = false; importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import; importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.importBlendShapes = true; importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
            importer.skinWeights = ModelImporterSkinWeights.Standard; importer.optimizeGameObjects = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; importer.motionNodeName = "Root";
            importer.importAnimation = false; importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceMaterial), material);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MAT_POC_Palette"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/GrannyRacer/Art/Materials/MAT_POC_Palette.mat"));
            importer.SaveAndReimport();
            roster[index].SetModel(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            EditorUtility.SetDirty(roster[index]);
        }

        public static void Audit()
        {
            var roster = AssetDatabase.LoadAssetAtPath<GrannyRoster>(GrannyRosterInstaller.RosterPath);
            var report = new List<string>();
            for (var i = 0; i < roster.Count; i++)
            {
                var model = roster[i].Model;
                if (model == null) throw new InvalidDataException("Missing roster model " + roster[i].DisplayName);
                var triangles = 0;
                foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = renderer.sharedMesh;
                    var count = 0; for (var sub = 0; sub < mesh.subMeshCount; sub++) count += (int)mesh.GetIndexCount(sub) / 3;
                    triangles += count;
                    if (renderer.bones.Length != 43) throw new InvalidDataException("Roster rig must retain all 43 bones: " + renderer.name);
                    if (renderer.name == "CHR_Granny_Face" && mesh.blendShapeCount != 10)
                        throw new InvalidDataException("Missing facial blendshapes: " + model.name);
                    report.Add($"{roster[i].CharacterId} {renderer.name}: triangles={count}, bones={renderer.bones.Length}, blendshapes={mesh.blendShapeCount}, materials={renderer.sharedMaterials.Length}, bounds={mesh.bounds.size}");
                }
                report.Add($"{roster[i].CharacterId} total imported triangles={triangles}; model={AssetDatabase.GetAssetPath(model)}");
            }
            Directory.CreateDirectory("Docs/Art");
            File.WriteAllLines("Docs/Art/ROSTER_UNITY_IMPORT.txt", report);
            Debug.Log("[GrannyRacer] Roster import audited. " + string.Join("\n", report));
        }
    }
}
