using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CyberDuel.Editor
{
    public static partial class CyberDuelSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/DuelArena.unity";
        private const string MaterialFolder = "Assets/CyberDuel/Materials";
        private static Material metal, armor, ivory, glass, cyan, coral, ice, brass;

        [MenuItem("Cyber Duel/Generar DuelArena")]
        private static void BuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/CyberDuel", "Materials");
            metal = Surface("Grafito", new Color32(41, 53, 71, 255));
            armor = Surface("Armadura", new Color32(63, 73, 90, 255));
            ivory = Surface("Ceramica", new Color32(220, 232, 238, 255));
            glass = Surface("Visor", new Color32(15, 25, 42, 255));
            cyan = Surface("Cian", DuelController.Blue, 2f);
            coral = Surface("Coral", DuelController.Red, 2f);
            ice = Surface("Hielo", new Color32(165, 200, 213, 255), 0.7f);
            brass = Surface("Ambar", new Color32(245, 176, 90, 255), 1f);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.35f, 0.44f);
            Transform arena = Group("Arena · Distrito Cero");
            BuildDistrict(arena);
            BuildStation(arena, -1);
            BuildStation(arena, 1);
            Transform reactor = BuildReactor(arena);
            BuildLightingAndCamera();
            BuildHud(reactor);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unity no pudo guardar " + ScenePath);
            var scenes = EditorBuildSettings.scenes;
            if (!scenes.Any(item => item.path == ScenePath))
                EditorBuildSettings.scenes = scenes.Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Cyber Duel · escena guardada en " + ScenePath);
        }

        private static Material Surface(string name, Color color, float emission = 0f)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", emission > 0 ? 0.5f : 0.38f);
            material.SetFloat("_Metallic", emission > 0 ? 0.15f : 0.32f);
            if (emission > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Transform Group(string name, Transform parent = null)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Transform Shape(Transform parent, string name, PrimitiveType type, Vector3 at, Vector3 size, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = at;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj.transform;
        }

        private static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
            => Shape(parent, name, PrimitiveType.Cube, at, size, mat);

        private static void BuildDistrict(Transform root)
        {
            Box(root, "Suelo", new Vector3(0, -0.52f, 1), new Vector3(32, 0.8f, 26), metal);
            for (int side = -1; side <= 1; side += 2)
            {
                Material signal = side < 0 ? cyan : coral;
                for (int lane = 0; lane < 3; lane++)
                {
                    float x = side * (1.2f + lane * 2.7f);
                    Box(root, "Carril", new Vector3(x, -0.1f, 0), new Vector3(0.045f, 0.04f, 16), signal);
                }
                for (int i = 0; i < 8; i++)
                {
                    float x = side * (0.85f + i * 2.4f);
                    float height = 4 + (i * 7 + (side + 1) * 2) % 9;
                    float depth = 10 + i % 3 * 2;
                    var tower = Group("Torre " + (i + 1), root);
                    tower.localPosition = new Vector3(x, 0, depth);
                    Box(tower, "Fachada", Vector3.up * height / 2, new Vector3(1.9f, height, 2), armor);
                    Box(tower, "Coronación", Vector3.up * (height + 0.15f), new Vector3(1.4f, 0.3f, 1.7f), metal);
                    for (int floor = 1; floor < height; floor++)
                    {
                        if ((floor + i) % 4 == 0) continue;
                        Box(tower, "Ventanas", new Vector3(0.16f * side, floor, -1.01f),
                            new Vector3(floor % 2 == 0 ? 0.6f : 1.2f, 0.085f, 0.04f), floor % 3 == 0 ? ice : signal);
                    }
                }
                var arch = Group("Pórtico", root);
                arch.localPosition = new Vector3(side * 6.9f, 0, 3);
                Box(arch, "Pilar", Vector3.up * 2.9f, new Vector3(0.6f, 5.8f, 1), metal);
                Box(arch, "Banda", new Vector3(-side * 0.15f, 2.9f, -0.51f), new Vector3(0.1f, 5.8f, 0.06f), signal);
                Box(arch, "Dintel", new Vector3(-side * 1.45f, 5.8f, 0), new Vector3(3.5f, 0.4f, 1), armor);
                Box(arch, "Luz cenital", new Vector3(-side * 1.45f, 5.76f, -0.51f), new Vector3(3.2f, 0.065f, 0.04f), signal);
            }
        }

        private static void BuildStation(Transform root, int side)
        {
            bool white = side < 0;
            Material signal = white ? cyan : coral;
            Material coat = white ? ivory : armor;
            var station = Group(white ? "Estación azul" : "Estación roja", root);
            station.localPosition = new Vector3(side * 4.25f, 0, 0);
            Shape(station, "Base", PrimitiveType.Cylinder, Vector3.zero, new Vector3(4.1f, 0.2f, 3.6f), metal);
            Shape(station, "Anillo", PrimitiveType.Cylinder, Vector3.up * 0.20f, new Vector3(3.9f, 0.04f, 3.4f), signal);
            Shape(station, "Tarima", PrimitiveType.Cylinder, Vector3.up * 0.3f, new Vector3(3.83f, 0.08f, 3.33f), armor);
            var avatar = Group(white ? "White Hat" : "Black Hat", station);
            avatar.localPosition = Vector3.up * 0.38f;
            avatar.localRotation = Quaternion.Euler(0, side * 14f, 0);
            for (int limb = -1; limb <= 1; limb += 2)
            {
                float x = limb * 0.29f;
                Box(avatar, "Bota", new Vector3(x, 0.18f, -0.12f), new Vector3(0.49f, 0.36f, 0.77f), glass);
                Box(avatar, "Pierna", new Vector3(x, 0.71f, 0), new Vector3(0.44f, 0.88f, 0.49f), metal);
                Box(avatar, "Rodillera", new Vector3(x, 0.63f, -0.24f), new Vector3(0.34f, 0.28f, 0.13f), coat);
                Box(avatar, "Hombrera", new Vector3(limb * 0.65f, 2.06f, 0), new Vector3(0.5f, 0.45f, 0.62f), coat);
                var arm = Box(avatar, "Manga", new Vector3(limb * 0.76f, 1.78f, -0.08f), new Vector3(0.35f, 0.59f, 0.45f), coat);
                arm.localRotation = Quaternion.Euler(-15, 0, limb * 9);
                Box(avatar, "Guante", new Vector3(limb * 0.78f, 1.57f, -0.38f), new Vector3(0.32f, 0.28f, 0.58f), glass);
            }
            Box(avatar, "Chaqueta", new Vector3(0, 1.69f, 0), new Vector3(1.12f, 1.19f, 0.65f), coat);
            Box(avatar, "Cuello", new Vector3(0, 2.29f, 0), new Vector3(0.66f, 0.27f, 0.58f), metal);
            Box(avatar, "Solapa", new Vector3(-0.12f, 1.78f, -0.34f), new Vector3(0.095f, 0.85f, 0.05f), signal);
            Box(avatar, "Insignia", new Vector3(0.28f, 1.98f, -0.35f), new Vector3(0.23f, 0.09f, 0.06f), signal);
            Shape(avatar, "Casco", PrimitiveType.Sphere, new Vector3(0, 2.70f, 0), new Vector3(0.87f, 0.93f, 0.85f), coat);
            Box(avatar, "Visor", new Vector3(0, 2.71f, -0.36f), new Vector3(0.77f, 0.28f, 0.2f), glass);
            Box(avatar, "Óptica", new Vector3(0, 2.72f, -0.47f), new Vector3(0.65f, 0.065f, 0.035f), signal);
            Shape(avatar, "Ala del sombrero", PrimitiveType.Cylinder, new Vector3(0, 3.07f, 0), new Vector3(1.24f, 0.055f, 1.08f), white ? ivory : glass);
            Shape(avatar, "Copa", PrimitiveType.Cylinder, new Vector3(0, 3.24f, 0), new Vector3(0.83f, 0.18f, 0.78f), white ? ivory : glass);
            Shape(avatar, "Cinta", PrimitiveType.Cylinder, new Vector3(0, 3.14f, 0), new Vector3(0.85f, 0.035f, 0.8f), signal);
            var terminal = Group("Terminal", station);
            terminal.localPosition = new Vector3(-side * 1.05f, 0.38f, -0.85f);
            Box(terminal, "Soporte", Vector3.up * 0.55f, new Vector3(0.17f, 1.1f, 0.38f), metal);
            var screen = Box(terminal, "Panel", new Vector3(0, 1.2f, 0), new Vector3(1.05f, 0.64f, 0.16f), glass);
            screen.localRotation = Quaternion.Euler(-15, side * 16, 0);
            for (int row = 0; row < 3; row++)
                Box(screen, "Línea", new Vector3(-0.07f, 0.24f - row * 0.20f, -0.52f), new Vector3(0.65f - row * 0.13f, 0.05f, 0.08f), signal);
        }

        private static Transform BuildReactor(Transform root)
        {
            var baseNode = Group("Núcleo de arbitraje", root);
            baseNode.localPosition = new Vector3(0, 0, 1.2f);
            Shape(baseNode, "Plinto", PrimitiveType.Cylinder, Vector3.up * 0.45f, new Vector3(2.5f, 0.5f, 2.5f), metal);
            Shape(baseNode, "Emisor", PrimitiveType.Cylinder, Vector3.up, new Vector3(1.95f, 0.06f, 1.95f), brass);
            var rotor = Group("Rotor", baseNode);
            rotor.localPosition = Vector3.up * 2.55f;
            var frame = Group("Marco orbital", rotor);
            frame.localRotation = Quaternion.Euler(0, 0, 45);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(frame, "Riel", new Vector3(side * 0.78f, 0, 0), new Vector3(0.09f, 1.65f, 0.12f), brass);
                Box(frame, "Travesaño", new Vector3(0, side * 0.78f, 0), new Vector3(1.65f, 0.09f, 0.12f), brass);
            }
            var crystal = Box(rotor, "Cristal", Vector3.zero, Vector3.one * 0.7f, ice);
            crystal.localRotation = Quaternion.Euler(32, 45, 24);
            return rotor;
        }

        private static void BuildLightingAndCamera()
        {
            var rig = Group("Iluminación");
            var key = Group("Luz principal", rig).gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(0.84f, 0.91f, 1);
            key.intensity = 1.5f;
            key.transform.rotation = Quaternion.Euler(37, -28, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                var light = Group(side < 0 ? "Luz azul" : "Luz roja", rig).gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = side < 0 ? new Color(0.12f, 0.57f, 1) : new Color(1, 0.11f, 0.17f);
                light.intensity = 24f;
                light.range = 10;
                light.transform.position = new Vector3(side * 4.9f, 3.7f, -2);
            }
            var camera = Group("Cámara de competición").gameObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 4.15f, -14.7f);
            camera.transform.LookAt(new Vector3(0, 2.1f, 0));
            camera.fieldOfView = 38;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(10, 16, 32, 255);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            camera.gameObject.AddComponent<AudioListener>();
        }
    }
}
