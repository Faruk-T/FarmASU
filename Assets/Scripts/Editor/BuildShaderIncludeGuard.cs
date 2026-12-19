using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Editor
{
    /// <summary>
    /// Guarantees all runtime Shader.Find(...) shaders (OrganicSoilBlend, URP Lit/Particles/Unlit,
    /// LockedLandBoundary, DynamicSkyClouds) stay in GraphicsSettings -> Always Included Shaders
    /// so standalone builds never strip them or render magenta materials.
    /// Also provides a safe read-only unused-asset audit report menu.
    /// </summary>
    public sealed class BuildShaderIncludeGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        private static readonly string[] RequiredShaderNames =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Unlit",
            "FarmASU/OrganicSoilBlend",
            "FarmASU/LockedLandBoundary",
            "FarmASU/URP/DynamicSkyClouds"
        };

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureRequiredShadersIncluded(logSummary: true);
        }

        [MenuItem("Valley of Legacy/Build/Verify Build Shaders (Fix Pink & Soil)")]
        public static void VerifyBuildShadersMenu()
        {
            int added = EnsureRequiredShadersIncluded(logSummary: true);
            EditorUtility.DisplayDialog(
                "Build Shader Kontrolü",
                added > 0
                    ? $"{added} adet runtime shader GraphicsSettings -> Always Included Shaders listesine eklendi."
                    : "Tüm gerekli runtime shader'lar zaten Always Included Shaders listesinde.",
                "Tamam");
        }

        public static int EnsureRequiredShadersIncluded(bool logSummary)
        {
            GraphicsSettings graphicsSettings = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettings == null) return 0;

            SerializedObject so = new SerializedObject(graphicsSettings);
            SerializedProperty alwaysIncluded = so.FindProperty("m_AlwaysIncludedShaders");
            if (alwaysIncluded == null || !alwaysIncluded.isArray) return 0;

            HashSet<Shader> existing = new HashSet<Shader>();
            for (int i = 0; i < alwaysIncluded.arraySize; i++)
            {
                Shader s = alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null) existing.Add(s);
            }

            int addedCount = 0;
            for (int i = 0; i < RequiredShaderNames.Length; i++)
            {
                Shader shader = Shader.Find(RequiredShaderNames[i]);
                if (shader == null)
                {
                    Debug.LogWarning($"[BuildShaderIncludeGuard] Required shader not found: {RequiredShaderNames[i]}");
                    continue;
                }

                if (existing.Contains(shader)) continue;

                int idx = alwaysIncluded.arraySize;
                alwaysIncluded.InsertArrayElementAtIndex(idx);
                alwaysIncluded.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                existing.Add(shader);
                addedCount++;
            }

            if (addedCount > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }

            if (logSummary)
            {
                Debug.Log($"[BuildShaderIncludeGuard] Checked {RequiredShaderNames.Length} required shaders; added {addedCount}.");
            }

            return addedCount;
        }

        [MenuItem("Valley of Legacy/Build/Report Unused Project Assets")]
        public static void ReportUnusedProjectAssets()
        {
            List<string> roots = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene != null && scene.enabled && !string.IsNullOrEmpty(scene.path))
                {
                    roots.Add(scene.path);
                }
            }

            // Everything inside any Resources folder is always included in builds by Unity
            string[] allPaths = AssetDatabase.GetAllAssetPaths();
            for (int i = 0; i < allPaths.Length; i++)
            {
                string p = allPaths[i];
                if (p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                    p.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    !AssetDatabase.IsValidFolder(p))
                {
                    roots.Add(p);
                }
            }

            HashSet<string> used = new HashSet<string>(
                AssetDatabase.GetDependencies(roots.ToArray(), recursive: true),
                StringComparer.OrdinalIgnoreCase);

            Dictionary<string, long> unusedBytesByTopFolder = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> unusedCountByTopFolder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            long totalUnusedBytes = 0;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

            for (int i = 0; i < allPaths.Length; i++)
            {
                string p = allPaths[i];
                if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (AssetDatabase.IsValidFolder(p)) continue;
                if (p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (used.Contains(p)) continue;

                string absPath = Path.Combine(projectRoot, p);
                if (!File.Exists(absPath)) continue;

                long len = new FileInfo(absPath).Length;
                totalUnusedBytes += len;

                string[] parts = p.Split('/');
                string topFolder = parts.Length >= 2 ? parts[1] : "(root)";
                if (!unusedBytesByTopFolder.ContainsKey(topFolder))
                {
                    unusedBytesByTopFolder[topFolder] = 0;
                    unusedCountByTopFolder[topFolder] = 0;
                }
                unusedBytesByTopFolder[topFolder] += len;
                unusedCountByTopFolder[topFolder] += 1;
            }

            var ordered = unusedBytesByTopFolder
                .OrderByDescending(kv => kv.Value)
                .Take(20)
                .ToList();

            string summary = $"=== Unused Asset Audit (Not referenced by Build Scenes or Resources) ===\n" +
                             $"Total potentially unused disk size: {totalUnusedBytes / (1024f * 1024f):F2} MB\n" +
                             $"Note: Unity already excludes unused non-Resources assets from builds automatically.\n" +
                             $"Top folders with unreferenced assets:\n";

            foreach (var kv in ordered)
            {
                summary += $"  - Assets/{kv.Key}: {kv.Value / (1024f * 1024f):F2} MB ({unusedCountByTopFolder[kv.Key]} files)\n";
            }

            Debug.Log(summary);
            EditorUtility.DisplayDialog(
                "Kullanılmayan Asset Raporu",
                $"Toplam referanssız disk boyutu: {totalUnusedBytes / (1024f * 1024f):F1} MB\nDetaylı klasör dökümü Unity Console penceresine yazdırıldı.",
                "Tamam");
        }
    }
}
