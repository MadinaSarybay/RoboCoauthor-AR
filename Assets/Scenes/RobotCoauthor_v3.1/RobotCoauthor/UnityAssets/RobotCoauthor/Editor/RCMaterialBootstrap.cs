using UnityEditor;
using UnityEngine;

namespace RobotCoauthor.EditorTools
{
    /// <summary>После компиляции создаёт Assets/RobotCoauthor/Resources/RC_Lit.mat (URP/Lit), чтобы шейдер попал в сборку.</summary>
    [InitializeOnLoad]
    static class RCMaterialBootstrap
    {
        const string Folder = "Assets/RobotCoauthor/Resources";
        const string PathMat = Folder + "/RC_Lit.mat";

        static RCMaterialBootstrap() { EditorApplication.delayCall += Ensure; }

        [MenuItem("Robot Coauthor/5. Создать материал RC_Lit")]
        static void Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(PathMat) != null) return;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) { Debug.LogWarning("RC_Lit: не найден шейдер URP/Lit"); return; }
            if (!AssetDatabase.IsValidFolder("Assets/RobotCoauthor")) AssetDatabase.CreateFolder("Assets", "RobotCoauthor");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/RobotCoauthor", "Resources");
            var m = new Material(sh) { name = "RC_Lit" };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(m, PathMat);
            AssetDatabase.SaveAssets();
            Debug.Log("RC_Lit создан: " + PathMat);
        }
    }
}
