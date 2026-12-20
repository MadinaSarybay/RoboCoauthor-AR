using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARSubsystems;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RobotCoauthor.EditorTools
{
    /// <summary>
    /// Печатный маркер для размещения листа: библиотека картинок ARCore + ARTrackedImageManager на XR Origin.
    /// Меню: Robot Coauthor → 6. Настроить маркер. «1. Собрать сцену» тоже вызывает это автоматически.
    /// </summary>
    public static class MarkerSetup
    {
        const string LibPath = "Assets/RobotCoauthor/Generated/RC_MarkerLibrary.asset";
        const float MarkerMeters = 0.10f; // печатать ровно 100 мм

        [MenuItem("Robot Coauthor/6. Настроить маркер")]
        public static void SetupInOpenScene()
        {
            var origin = Object.FindAnyObjectByType<XROrigin>();
            if (origin == null) { EditorUtility.DisplayDialog("Маркер", "В открытой сцене нет XR Origin. Сначала «1. Собрать сцену».", "OK"); return; }
            if (AddToOrigin(origin.gameObject))
            {
                EditorSceneManager.MarkSceneDirty(origin.gameObject.scene);
                EditorSceneManager.SaveScene(origin.gameObject.scene);
                Debug.Log("Маркер настроен: ARTrackedImageManager + " + LibPath);
            }
        }

        public static bool AddToOrigin(GameObject originGO)
        {
            var lib = EnsureLibrary();
            if (lib == null) return false;
            var m = originGO.GetComponent<ARTrackedImageManager>();
            if (m == null) m = originGO.AddComponent<ARTrackedImageManager>();
            m.referenceLibrary = lib;
            m.requestedMaxNumberOfMovingImages = 1;
            EditorUtility.SetDirty(m);
            return true;
        }

        public static XRReferenceImageLibrary EnsureLibrary()
        {
            var guids = AssetDatabase.FindAssets("RC_Marker t:Texture2D");
            if (guids.Length == 0) { Debug.LogError("Не найдена картинка RC_Marker.png (папка RobotCoauthor/Marker)."); return null; }
            var texPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(LibPath);
            if (lib == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/RobotCoauthor")) AssetDatabase.CreateFolder("Assets", "RobotCoauthor");
                if (!AssetDatabase.IsValidFolder("Assets/RobotCoauthor/Generated")) AssetDatabase.CreateFolder("Assets/RobotCoauthor", "Generated");
                lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
                AssetDatabase.CreateAsset(lib, LibPath);
            }
            if (lib.count == 0) lib.Add();
            lib.SetTexture(0, tex, false);
            lib.SetName(0, RobotCoauthor.SheetPlacer.MarkerName);
            lib.SetSpecifySize(0, true);
            lib.SetSize(0, new Vector2(MarkerMeters, MarkerMeters));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }
    }
}
