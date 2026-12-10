using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>把角色材质重新贴回模型的所有渲染器（换实例后材质会丢）。</summary>
[InitializeOnLoad]
public static class ApplyMat
{
    const string Flag = @"D:\Blender\mat.flag";
    const string LogPath = @"D:\Blender\mat.log";
    const string MatPath = "Assets/Models/Character/Materials/CharacterMat.mat";

    static ApplyMat()
    {
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== mat " + System.DateTime.Now.ToString("HH:mm:ss") + " ===");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        sb.AppendLine("material=" + (mat != null));
        if (mat == null) { File.AppendAllText(LogPath, sb.ToString()); return; }

        var player = GameObject.Find("Cube");
        var model = player != null ? player.transform.Find("CharacterModel") : null;
        sb.AppendLine("model=" + (model != null));
        if (model != null)
        {
            int n = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length == 0 ? 1 : r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                n++;
            }
            sb.AppendLine("renderers=" + n);
        }
        EditorUtility.SetDirty(model != null ? model.gameObject : null);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        sb.AppendLine("saved");
        File.AppendAllText(LogPath, sb.ToString());
    }
}
