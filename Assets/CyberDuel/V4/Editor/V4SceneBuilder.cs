using System;
using System.Linq;
using CyberDuel.V4;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.Editor
{
    public static class V4SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/ProtocoloCero.unity";
        const string PanelPath = "Assets/CyberDuel/V4/Resources/StationPanel.asset";

        [MenuItem("Cyber Duel/Generar experiencia V4")]
        static void GenerateFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        [MenuItem("Cyber Duel/Compilar desarrollo para Windows")]
        public static void BuildDevelopment()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, "Builds/Development/CyberDuel.exe",
                BuildTarget.StandaloneWindows64, BuildOptions.Development);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Compilación de desarrollo: {report.summary.result}");
        }

        public static void Build()
        {
            V4ArtImport.Build();
            var media = Resources.Load<MediaCatalog>("V4Media");
            if (!media) throw new InvalidOperationException("Falta el catálogo de recursos de V4");
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (!panel)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.referenceResolution = new Vector2Int(1920,1080);
            panel.match = .5f;
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("CyberTheme");
            if (!panel.themeStyleSheet) throw new InvalidOperationException("No se importó el tema del panel");
            EditorUtility.SetDirty(panel);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera = new GameObject("Pantalla de estación",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            camera.tag="MainCamera";camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.04f,.06f);camera.cullingMask=0;
            var obj=new GameObject("Protocolo Cero",typeof(UIDocument)); obj.GetComponent<UIDocument>().panelSettings=panel;
            var shell=obj.AddComponent<StationShell>();
            shell.menuArt=media.Get("Menu_Background").texture;
            shell.aegisStation=media.Get("WhiteHat_Workstation").texture;
            shell.ghostStation=media.Get("BlackHat_Workstation").texture;
            shell.aegisWallpaper=media.Get("Aegis_Wallpaper").texture;
            shell.ghostWallpaper=media.Get("Ghost_Wallpaper").texture;
            shell.aegisEmblem=media.Get("Faction_Emblems_AEGIS").texture;
            shell.ghostEmblem=media.Get("Faction_Emblems_GHOST").texture;
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Error al guardar "+ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("V4 guardada como escena inicial: "+ScenePath);
        }
    }
}
