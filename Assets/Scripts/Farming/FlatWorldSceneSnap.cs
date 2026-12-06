using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmASU.Farming
{
    /// <summary>
    /// After the valley terrain was flattened to Y=0, older scene objects still stored the old hill height.
    /// Snaps those roots onto the terrain once the scene loads. Cameras, lights, and UI are left alone.
    /// </summary>
    public static class FlatWorldSceneSnap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void SnapFloatingRoots()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == null || ShouldSkip(go)) continue;

                Vector3 p = go.transform.position;
                Vector3 ground = SoilPlotPlacer.SampleGroundHeight(p);
                if (p.y - ground.y <= 0.6f) continue;

                go.transform.position = new Vector3(p.x, ground.y, p.z);
            }
        }

        private static bool ShouldSkip(GameObject go)
        {
            string n = go.name;
            if (n.Contains("Camera") || n.Contains("Light") || n.Contains("Canvas") ||
                n.Contains("Volume") || n.Contains("EventSystem") || n.Contains("UI") ||
                n.StartsWith("Cinemachine") || n.StartsWith("Terrain"))
            {
                return true;
            }

            return go.CompareTag("Player");
        }
    }
}
