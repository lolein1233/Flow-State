using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FlowState.Menu.Editor
{
    public static class MainMenuBackdropInstaller
    {
        const string ScenePath = "Assets/02_Escenas/MainMenu_FlowState.unity";
        const string RootName = "FLOW STATE · Living Graffiti Menu";
        const string StageName = "Living mural stage · mask + holo";
        const string LegacyStageName = "Living mural stage · Maikol + mask + holo";
        const string TextureRoot = "Assets/09_MainMenu/Textures/Backdrop";
        const string LogoRoot = "Assets/09_MainMenu/Textures/Logo";
        const string MaterialRoot = "Assets/09_MainMenu/Materials";
        const string MeshRoot = "Assets/09_MainMenu/Meshes";

        // Where the approved composition puts each canvas, in screen fractions from the bottom-left corner.
        static readonly Rect LogoCanvas = Rect.MinMaxRect(-0.0116f, 0.3476f, 0.8218f, 1.0884f);

        [MenuItem("FLOW STATE/Main Menu/Install Holographic Mask Backdrop")]
        public static void Install()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode before installing the menu backdrop.");

            for (int index = 0; index < SceneManager.sceneCount; index++)
                if (SceneManager.GetSceneAt(index).isDirty)
                    throw new InvalidOperationException("Save the currently open scene before installing the menu backdrop.");

            ImportBackdropTextures();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            InstallIntoOpenScene(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("FLOW STATE holographic mask backdrop installed. Spray, can motion and menu input were preserved.");
        }

        public static void InstallIntoOpenScene(Scene scene)
        {
            if (!scene.IsValid() || scene.path != ScenePath)
                throw new InvalidOperationException("The FLOW STATE main-menu scene must be open.");

            GameObject root = scene.GetRootGameObjects().FirstOrDefault(candidate => candidate.name == RootName);
            if (!root)
                throw new InvalidOperationException("Main-menu root was not found in " + ScenePath);

            MainMenuController menu = root.GetComponent<MainMenuController>();
            FlowStateMenuCameraController cameraController = root.GetComponentInChildren<FlowStateMenuCameraController>(true);
            if (!menu || !menu.painter || !menu.painter.wall || !menu.motion || !cameraController)
                throw new InvalidOperationException("The existing menu systems are incomplete; the backdrop was not installed.");

            RemoveGeneratedStage(root.transform, StageName);
            RemoveGeneratedStage(root.transform, LegacyStageName);

            ConfigureWallMaterial(menu.painter.wall.sharedMaterial);
            ConfigureMenuTypography(root);
            ConfigureCamera(cameraController.menuCamera);
            ConfigureOptionPaint(menu.options);

            GameObject stage = new GameObject(StageName);
            SceneManager.MoveGameObjectToScene(stage, scene);
            stage.transform.SetParent(root.transform, false);

            MenuBackdropMotion motion = stage.AddComponent<MenuBackdropMotion>();
            motion.wall = menu.painter.wall;
            motion.painter = menu.painter;
            motion.canMotion = menu.motion;
            menu.motion.cameraController = cameraController;
            motion.cameraController = cameraController;
            motion.accessibility = menu.cameraFeedback;
            motion.wallMotion = 0.82f;
            motion.hologramIntensity = 0.88f;
            motion.foilStrength = 0.74f;
            motion.foilDarkness = 0.28f;

            menu.painter.wall.GetComponent<MeshFilter>().sharedMesh = OverscanWallMesh();
            Renderer[] logo = BuildLogo(stage.transform, cameraController.menuCamera);
            motion.artwork = logo;
            MenuLogoMotion logoMotion = stage.AddComponent<MenuLogoMotion>();
            logoMotion.menu = menu;
            logoMotion.accessibility = menu.cameraFeedback;
            logoMotion.layers = logo;
            ArrangeForeground(root, menu);

            Selection.activeGameObject = stage;
            EditorUtility.SetDirty(root);
            EditorUtility.SetDirty(menu.painter.wall.sharedMaterial);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void ImportBackdropTextures()
        {
            // Mirrored edges keep the plates continuous when the camera drifts past the canvas.
            ImportTexture(TextureRoot + "/Backdrop_Mask.png", TextureWrapMode.Mirror, colour: true);
            ImportTexture(TextureRoot + "/Backdrop_Glitch.png", TextureWrapMode.Mirror, colour: false);
            ImportTexture(TextureRoot + "/Backdrop_Paint.png", TextureWrapMode.Mirror, colour: false);
            ImportTexture(LogoRoot + "/Logo_Arrow.png", TextureWrapMode.Clamp, colour: true);
            ImportTexture(LogoRoot + "/Logo_Liquid.png", TextureWrapMode.Clamp, colour: true);
            ImportTexture(LogoRoot + "/Logo_Masks.png", TextureWrapMode.Clamp, colour: false);
            ImportTexture(LogoRoot + "/Logo_Shadow.png", TextureWrapMode.Clamp, colour: false);
            ImportTexture(LogoRoot + "/Logo_LiquidMap.png", TextureWrapMode.Clamp, colour: false, precise: true);
            ImportTexture(LogoRoot + "/Logo_StampMap.png", TextureWrapMode.Clamp, colour: false, precise: true);
        }

        static void ImportTexture(string path, TextureWrapMode wrap, bool colour, bool precise = false)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
                throw new InvalidOperationException("Missing backdrop texture: " + path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = colour;
            importer.sRGBTexture = colour;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.ToNearest; // Unity skips block compression on NPOT + mips.
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (precise)
            {
                // Stroke times need 16 bits: 8 would step the paint front every 16 ms.
                TextureImporterPlatformSettings standalone = importer.GetPlatformTextureSettings("Standalone");
                standalone.overridden = true;
                standalone.maxTextureSize = 1024;
                standalone.format = TextureImporterFormat.RGBA64;
                importer.SetPlatformTextureSettings(standalone);
            }
            importer.SaveAndReimport();
        }

        static Renderer[] BuildLogo(Transform stage, Camera camera)
        {
            Transform logo = new GameObject("FLOW STATE · living graffiti logo").transform;
            logo.SetParent(stage, false);
            Mesh grid = LogoGridMesh();
            Texture2D masks = Required<Texture2D>(LogoRoot + "/Logo_Masks.png");
            Texture2D liquidMap = Required<Texture2D>(LogoRoot + "/Logo_LiquidMap.png");
            Texture2D stampMap = Required<Texture2D>(LogoRoot + "/Logo_StampMap.png");
            Texture2D shadow = Required<Texture2D>(LogoRoot + "/Logo_Shadow.png");
            Texture2D arrow = Required<Texture2D>(LogoRoot + "/Logo_Arrow.png");
            Texture2D liquid = Required<Texture2D>(LogoRoot + "/Logo_Liquid.png");

            // Back to front; the order matches _Layer in MenuLogo.shader.
            string[] names = { "Shadow", "Arrow", "Liquid", "Letters", "ArrowOver", "LiquidOver", "Star" };
            Texture2D[] art = { null, arrow, liquid, null, arrow, liquid, null };
            Renderer[] layers = new Renderer[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                // Below 2900 so the exit dimmer still covers the logo.
                Material material = LayerMaterial("Logo_" + names[index], "FLOWSTATE/Menu/Living Logo", 2801 + index);
                material.SetFloat("_Layer", index);
                material.SetTexture("_MainTex", art[index]);
                material.SetTexture("_Masks", masks);
                material.SetTexture("_LiquidMap", liquidMap);
                material.SetTexture("_StampMap", stampMap);
                material.SetTexture("_ShadowTex", shadow);
                material.SetVector("_HeroPosition", camera.transform.position);
                layers[index] = Layer("Logo · " + names[index], logo, camera, LogoCanvas, 1.5f, grid, material);
            }
            return layers;
        }

        static Renderer Layer(string name, Transform parent, Camera camera, Rect canvas, float z, Mesh mesh, Material material)
        {
            GameObject layer = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            layer.transform.SetParent(parent, false);
            float height = 2f * (z - camera.transform.position.z) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float width = height * 16f / 9f;
            layer.transform.position = new Vector3((canvas.center.x - 0.5f) * width, (canvas.center.y - 0.5f) * height, z);
            layer.transform.localScale = new Vector3(canvas.width * width, canvas.height * height, 1f);
            layer.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = layer.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Material LayerMaterial(string name, string shaderName, int queue)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            Material defaults = new Material(Shader.Find(shaderName));
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
                AssetDatabase.CreateAsset(material = new Material(defaults), path);
            material.shader = defaults.shader;
            material.CopyPropertiesFromMaterial(defaults);
            UnityEngine.Object.DestroyImmediate(defaults);
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Same 0-1 paint area as the built-in quad plus a 20% border, so wide screens and mouse travel never reveal its edge.
        static Mesh OverscanWallMesh() => GridMesh("MenuWall_Overscan", 1, 1, 0.7f);

        static Mesh LogoGridMesh() => GridMesh("MenuLogo_Grid", 160, 80, 0.5f);

        static Mesh GridMesh(string name, int columns, int rows, float halfSize)
        {
            string path = MeshRoot + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh)
                return mesh;
            Vector3[] vertices = new Vector3[(columns + 1) * (rows + 1)];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[columns * rows * 6];
            for (int y = 0, vertex = 0, triangle = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++, vertex++)
                {
                    Vector2 point = (new Vector2(x / (float)columns, y / (float)rows) - Vector2.one * 0.5f) * (halfSize * 2f);
                    vertices[vertex] = point;
                    uvs[vertex] = point + Vector2.one * 0.5f;
                    if (x == columns || y == rows)
                        continue;
                    foreach (int corner in new[] { 0, columns + 1, 1, 1, columns + 1, columns + 2 })
                        triangles[triangle++] = vertex + corner;
                }
            mesh = new Mesh { name = name, vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (!AssetDatabase.IsValidFolder(MeshRoot))
                AssetDatabase.CreateFolder("Assets/09_MainMenu", "Meshes");
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // The can stands in front of the mask, right of the option words and below the logo.
        static void ArrangeForeground(GameObject root, MainMenuController menu)
        {
            menu.motion.can.localPosition = new Vector3(3.17f, -4.72f, -1f);
            menu.motion.can.localScale = Vector3.one * 1.08f;
            // Words now share a smaller band: older marks fade faster so the current one stays readable.
            menu.painter.historyRetention = 0.88f;
            Transform preview = root.transform.Find("Editor preview · replaced by actual spray in Play");
            if (preview)
                preview.localPosition = new Vector3(-3.4f, -2.2f, 1.5f);
            Material dimmer = menu.exitBackdrop.GetComponent<Renderer>().sharedMaterial;
            dimmer.SetColor("_Color", new Color(0f, 0f, 0f, 0.82f));
            EditorUtility.SetDirty(dimmer);
        }

        static void ConfigureWallMaterial(Material wall)
        {
            if (!wall || wall.shader.name != "FLOWSTATE/Menu/Living Wall")
                throw new InvalidOperationException("The menu wall is not using the expected Living Wall shader.");
            wall.SetTexture("_BackdropMask", Required<Texture2D>(TextureRoot + "/Backdrop_Mask.png"));
            wall.SetTexture("_BackdropGlitch", Required<Texture2D>(TextureRoot + "/Backdrop_Glitch.png"));
            wall.SetTexture("_BackdropPaint", Required<Texture2D>(TextureRoot + "/Backdrop_Paint.png"));
            wall.SetColor("_BaseColor", new Color(0.035f, 0.038f, 0.045f, 1f));
            wall.SetColor("_BackdropAccent", new Color(1f, 0.015f, 0.31f, 1f));
            wall.SetFloat("_BackdropMotion", 0.82f);
            wall.SetFloat("_BackdropHoloIntensity", 0.88f);
            wall.SetFloat("_BackdropFoilStrength", 0.74f);
            wall.SetFloat("_BackdropFoilDarkness", 0.28f);
        }

        static void ConfigureMenuTypography(GameObject root)
        {
            Color paper = new Color(0.9f, 0.91f, 0.94f, 1f);
            foreach (string name in new[] { "Print edition", "Wall caption", "Input legend", "Last mark confirmation" })
            {
                TextMeshPro text = root.GetComponentsInChildren<TextMeshPro>(true).FirstOrDefault(candidate => candidate.name == name);
                if (text)
                    text.color = paper;
            }

            TextMeshPro preview = root.GetComponentsInChildren<TextMeshPro>(true).FirstOrDefault(candidate => candidate.name == "Editor preview · replaced by actual spray in Play");
            if (preview)
                preview.color = new Color(1f, 0.08f, 0.36f, 1f);

            Transform oldLogo = root.transform.Find("YakuzaStudio · official FLOWSTATE print");
            if (oldLogo)
                oldLogo.gameObject.SetActive(false);
        }

        static void ConfigureCamera(Camera camera)
        {
            if (!camera)
                return;
            camera.backgroundColor = new Color(0.012f, 0.014f, 0.019f, 1f);
        }

        static void ConfigureOptionPaint(MenuOptionData[] options)
        {
            // Dark ink over the painter's light primer: readable on the light plates.
            foreach (MenuOptionData option in options)
                if (option)
                {
                    option.paintColor = new Color(0.08f, 0.07f, 0.09f, 1f);
                    EditorUtility.SetDirty(option);
                }
        }

        static void RemoveGeneratedStage(Transform root, string stageName)
        {
            Transform stage = root.Find(stageName);
            if (stage)
                UnityEngine.Object.DestroyImmediate(stage.gameObject);
        }

        static T Required<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset)
                throw new InvalidOperationException("Missing required menu asset: " + path);
            return asset;
        }
    }
}
