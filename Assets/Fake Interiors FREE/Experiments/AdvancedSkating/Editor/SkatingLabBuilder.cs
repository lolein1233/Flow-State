using System;
using System.IO;
using System.Linq;
using FlowState.BodyFlow;
using Flowstate.Skating;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Flowstate.Skating.Editor
{
    public static class SkatingLabBuilder
    {
        public const string Folder = "Assets/Experiments/AdvancedSkating";
        public const string ScenePath = Folder + "/SkatingLab.unity";
        const string PlayerSource = "Assets/02_Escenas/Gameplay.unity";
        static Material concrete, metal, accent, ramp;

        [MenuItem("Flow State/Experiments/Create Skating Lab")]
        public static string Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play Mode before creating the lab.");
            if (File.Exists(ScenePath)) return ScenePath;
            Scene previous = SceneManager.GetActiveScene();
            Scene source = SceneManager.GetSceneByPath(PlayerSource);
            bool closeSource = !source.isLoaded;
            if (closeSource) source = EditorSceneManager.OpenScene(PlayerSource, OpenSceneMode.Additive);
            Scene lab = default;
            try
            {
                FPSController authored = source.GetRootGameObjects()
                    .SelectMany(o => o.GetComponentsInChildren<FPSController>(true)).FirstOrDefault();
                if (!authored) throw new InvalidOperationException("The source scene has no authored player.");
                lab = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(lab);

                concrete = MakeMaterial("Concrete", new Color(0.29f, 0.33f, 0.40f));
                metal = MakeMaterial("Rails", new Color(0.16f, 0.60f, 0.64f));
                accent = MakeMaterial("Course marking", new Color(0.96f, 0.56f, 0.13f));
                ramp = MakeMaterial("Platforms", new Color(0.39f, 0.44f, 0.53f));
                SkateProfile profile = AssetDatabase.LoadAssetAtPath<SkateProfile>(Folder + "/Board Profile.asset");
                if (!profile)
                {
                    profile = ScriptableObject.CreateInstance<SkateProfile>();
                    profile.useBoardTuning = true;
                    AssetDatabase.CreateAsset(profile, Folder + "/Board Profile.asset");
                }

                Transform court = new GameObject("Skating Lab").transform;
                Box(court, "Losa de pruebas", new Vector3(0f, -0.5f, 26f), new Vector3(86f, 1f, 76f), concrete);
                Box(court, "Fondo", new Vector3(0f, 2f, 64f), new Vector3(86f, 4f, 0.6f), ramp);

                Transform[] stations =
                {
                    Station(court, "1 · Aceleración y frenado", -34f, 0f),
                    Station(court, "2 · Slalom y curvas", -23f, 0f),
                    Station(court, "3 · Pendientes y terreno irregular", -10f, 0f),
                    Station(court, "4 · Salto y raíles", 3f, 0f),
                    Station(court, "5 · Wall ride", 18f, 0f),
                    Station(court, "6 · Parkour", 31f, 0f)
                };
                for (int i = 0; i < stations.Length; i++)
                {
                    float x = stations[i].position.x;
                    Box(court, "Inicio de calle", new Vector3(x, 0.015f, 2.4f), new Vector3(5f, 0.03f, 0.32f), accent, false);
                    TrackLine(court, x - 3.6f, 3.8f, 46f);
                    TrackLine(court, x + 3.6f, 3.8f, 46f);
                }
                for (int i = 1; i <= 8; i++)
                {
                    float z = 2.4f + i * 5f;
                    Box(court, "Marca de 5 unidades", new Vector3(-34f, 0.012f, z), new Vector3(5f, 0.025f, 0.09f), metal, false);
                    if (i < 7)
                        Box(court, "Pilar de slalom", new Vector3(-23f + (i % 2 == 0 ? 1.35f : -1.35f), 0.7f, 4f + i * 4.5f),
                            new Vector3(0.45f, 1.4f, 0.45f), accent);
                }

                for (int i = 0; i < 12; i++)
                {
                    float t = i * Mathf.PI / 11f;
                    Vector3 wide = new Vector3(-23f + 5f * Mathf.Cos(t), 0.012f, 43f + 5f * Mathf.Sin(t));
                    Vector3 tight = new Vector3(-23f + 2.55f * Mathf.Cos(t), 0.016f, 43f + 2.55f * Mathf.Sin(t));
                    Box(court, "Curva amplia", wide, new Vector3(0.28f, 0.025f, 0.28f), metal, false);
                    Box(court, "Curva cerrada", tight, new Vector3(0.22f, 0.03f, 0.22f), accent, false);
                }

                Incline(court, "Subida de 16 grados", -10f, 9f, 9f, 0f, 2.58f);
                Box(court, "Meseta", new Vector3(-10f, 1.29f, 20f), new Vector3(6f, 2.58f, 4f), ramp);
                Incline(court, "Bajada de 19 grados", -10f, 22f, 7.6f, 2.58f, 0f);
                for (int i = 0; i < 7; i++)
                    Box(court, "Irregularidad", new Vector3(-10f + ((i % 3) - 1) * 1.15f, 0.07f, 33f + i * 1.3f),
                        new Vector3(5.8f, 0.14f + i % 3 * 0.07f, 0.75f), ramp).AddComponent<SkateSurface>();

                Box(court, "Plataforma de salto", new Vector3(3f, 0.22f, 7.4f), new Vector3(5.5f, 0.44f, 5f), ramp);
                Incline(court, "Acceso plataforma", 3f, 2.9f, 2f, 0f, 0.44f);
                var straight = MakeRail(court, "Raíl recto", new Vector3(3f, 0.84f, 10f), new Vector3(3f, 0.84f, 21f));
                var curved = MakeRail(court, "Raíl curvo conectado",
                    new Vector3(3f, 0.84f, 21f), new Vector3(3f, 0.9f, 23f),
                    new Vector3(3.5f, 1.1f, 25f), new Vector3(4.5f, 1.32f, 27f),
                    new Vector3(5.8f, 1.32f, 28.5f), new Vector3(6.3f, 1.17f, 30f));
                straight.Connect(false, curved, true);
                MakeRail(court, "Raíl separado", new Vector3(7.4f, 0.78f, 33f), new Vector3(7.4f, 0.66f, 45f));

                GameObject wall = Box(court, "Pared de wall ride", new Vector3(18.95f, 2.05f, 16f),
                    new Vector3(0.32f, 4.1f, 22f), ramp);
                wall.AddComponent<SkateWallSurface>();
                Box(court, "Límite visual de pared", new Vector3(18.77f, 1.55f, 16f), new Vector3(0.035f, 0.075f, 22f), accent, false);
                MakeRail(court, "Raíl de salida de pared", new Vector3(16.4f, 0.66f, 25.6f), new Vector3(16.4f, 0.48f, 37f));
                Box(court, "Obstáculo tras la pared", new Vector3(17.7f, 0.45f, 39f), new Vector3(2.5f, 0.9f, 1.2f), concrete);

                int parkourLayer = LayerMask.NameToLayer("Parkour");
                for (int i = 0; i < 4; i++)
                {
                    float height = 0.55f + 0.52f * i;
                    var block = Box(court, "Obstáculo parkour " + (i + 1), new Vector3(31f, height * 0.5f, 7f + 7f * i),
                        new Vector3(4.8f, height, 1f + i * 0.35f), ramp);
                    if (parkourLayer >= 0) block.layer = parkourLayer;
                }

                var sun = new GameObject("Luz del laboratorio").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.35f;
                sun.color = new Color(1f, 0.93f, 0.82f);
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                RenderSettings.ambientLight = new Color(0.29f, 0.34f, 0.43f);
                var copy = CopyPlayer(authored, lab, stations[0], profile);
                var router = court.gameObject.AddComponent<SkateLabStations>();
                router.player = copy;
                router.stations = stations;
                AssignMotionProfiles(router, profile);
                if (!EditorSceneManager.SaveScene(lab, ScenePath))
                    throw new IOException("Could not save the skating lab.");
                AssetDatabase.SaveAssetIfDirty(profile);
                return ScenePath;
            }
            finally
            {
                if (previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (lab.isLoaded) EditorSceneManager.CloseScene(lab, true);
                if (closeSource && source.isLoaded) EditorSceneManager.CloseScene(source, true);
            }
        }

        [MenuItem("Flow State/Experiments/Install Skating Lab Motion Profiles")]
        public static void InstallMotionProfiles()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (Application.isPlaying || !scene.isLoaded || scene.isDirty)
                throw new InvalidOperationException("Open the saved SkatingLab scene in Edit Mode first.");
            var router = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SkateLabStations>(true)).Single();
            var original = AssetDatabase.LoadAssetAtPath<SkateProfile>(Folder + "/Board Profile.asset");
            if (!original) throw new InvalidOperationException("Board Profile.asset is missing.");
            Undo.RecordObject(router, "Install skating motion profiles");
            AssignMotionProfiles(router, original);
            EditorSceneManager.SaveScene(scene);
        }

        static void AssignMotionProfiles(SkateLabStations router, SkateProfile original)
        {
            SkateProfile[] profiles = {
                original,
                MakeReferenceProfile(original, "Bomb Rush Profile", BoardBehaviour.BombRush),
                MakeReferenceProfile(original, "Shopify Profile", BoardBehaviour.Shopify),
                AssetDatabase.LoadAssetAtPath<SkateProfile>(Folder + "/Reference Profile.asset")
            };
            using var serialized = new SerializedObject(router);
            var list = serialized.FindProperty("motionProfiles");
            var available = profiles.Where(profile => profile).ToArray();
            list.arraySize = available.Length;
            for (int i = 0; i < available.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = available[i];
            serialized.ApplyModifiedProperties();
        }

        static SkateProfile MakeReferenceProfile(SkateProfile original, string assetName, BoardBehaviour behaviour)
        {
            string path = $"{Folder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<SkateProfile>(path);
            if (existing) return existing;
            var profile = Object.Instantiate(original);
            profile.name = assetName;
            profile.boardBehaviour = behaviour;
            if (behaviour == BoardBehaviour.Shopify)
                profile.boardTuning.gravity = 9.81f * 1.4f * (11f / 7f);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        static FPSController CopyPlayer(FPSController source, Scene lab, Transform spawn, SkateProfile profile)
        {
            GameObject player = Object.Instantiate(source.gameObject);
            player.name = "MAIKOL";
            SceneManager.MoveGameObjectToScene(player, lab);
            foreach (var script in player.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
            {
                if (script == null || script is FPSController || script is BodyFlowController) continue;
                string name = script.GetType().Name;
                if (name == "UniversalAdditionalCameraData" || name == "PlayerComicBorder") continue;
                Object.DestroyImmediate(script);
            }
            foreach (var canvas in player.GetComponentsInChildren<Canvas>(true))
                if (canvas) Object.DestroyImmediate(canvas.gameObject);

            var fallback = player.transform.Find("MAIKOL_Static_Backup");
            if (fallback) fallback.gameObject.SetActive(false);
            var oldCollider = player.GetComponent<CapsuleCollider>();
            if (oldCollider) oldCollider.enabled = false;
            var mesh = player.GetComponent<MeshRenderer>();
            if (mesh) mesh.enabled = false;

            var fps = player.GetComponent<FPSController>();
            var controller = player.GetComponent<CharacterController>();
            player.transform.rotation = spawn.rotation;
            float bottom = controller.height * 0.5f * Mathf.Abs(player.transform.lossyScale.y) -
                player.transform.TransformVector(controller.center).y;
            player.transform.position = spawn.position + Vector3.up * (bottom + 0.05f);
            fps.cameraOverride = player.GetComponentInChildren<Camera>(true);
            fps.cameraHolder = fps.cameraOverride.transform;
            fps.animator = player.GetComponentInChildren<Animator>(true);
            fps.visualRoot = fps.animator.transform;
            fps.graffitiRaycast = null;
            fps.graffitiCursorCanvas = null;
            fps.startInGraffitiMode = false;

            var physics = player.AddComponent<SkateLocomotion>();
            physics.Configure(profile);
            var presentation = player.AddComponent<SkatePresentation>();
            presentation.Configure(fps.animator);
            var view = new SerializedObject(presentation);
            view.FindProperty("carryAndThrowDeck").boolValue = true;
            Transform spray = fps.cameraOverride.transform.Find("Spray Test update (1)");
            view.FindProperty("mountedHiddenProp").objectReferenceValue = spray ? spray.gameObject : null;
            if (spray) spray.gameObject.SetActive(false);
            view.FindProperty("grindShader").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/04_Materiales e Imagenes/GraffitiCartoonAerosol.shader");
            view.ApplyModifiedPropertiesWithoutUndo();
            player.AddComponent<SkateDiagnostics>();
            var setup = new SerializedObject(fps);
            setup.FindProperty("advancedSkating").objectReferenceValue = physics;
            setup.FindProperty("skatePresentation").objectReferenceValue = presentation;
            setup.ApplyModifiedPropertiesWithoutUndo();
            return fps;
        }

        static Material MakeMaterial(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
            material.SetFloat("_Smoothness", 0.23f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Transform Station(Transform parent, string name, float x, float z)
        {
            var point = new GameObject(name);
            point.transform.SetParent(parent);
            point.transform.position = new Vector3(x, 0.01f, z);
            return point.transform;
        }

        static void TrackLine(Transform parent, float x, float start, float length) =>
            Box(parent, "Línea de calle", new Vector3(x, 0.012f, start + length * 0.5f),
                new Vector3(0.09f, 0.025f, length), metal, false);

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.SetPositionAndRotation(position, Quaternion.identity);
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }

        static void Incline(Transform parent, string name, float x, float z, float run, float from, float to)
        {
            Vector3 start = new Vector3(x, from, z), end = new Vector3(x, to, z + run);
            Vector3 direction = end - start;
            Quaternion rotation = Quaternion.LookRotation(direction);
            var box = Box(parent, name, (start + end) * 0.5f - rotation * Vector3.up * 0.13f,
                new Vector3(6f, 0.26f, direction.magnitude), ramp);
            box.transform.rotation = rotation;
        }

        static SkateRail MakeRail(Transform parent, string name, params Vector3[] points)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var rail = root.AddComponent<SkateRail>();
            rail.SetPath(points);
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 delta = points[i] - points[i - 1];
                var piece = Box(root.transform, "Perfil de metal", (points[i] + points[i - 1]) * 0.5f - Vector3.up * 0.06f,
                    new Vector3(0.16f, 0.13f, delta.magnitude), metal, false);
                piece.transform.rotation = Quaternion.LookRotation(delta);
            }
            for (int i = 0; i < points.Length; i++)
                Box(root.transform, "Apoyo visual", points[i] * 0.5f + new Vector3(points[i].x, 0f, points[i].z) * 0.5f,
                    new Vector3(0.13f, points[i].y, 0.13f), metal, false);
            return rail;
        }
    }
}
