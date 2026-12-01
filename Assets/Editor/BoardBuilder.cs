using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Plink.Editor
{
    public sealed class BoardBuilder : EditorWindow
    {
        private const string ScenePath = "Assets/Scenes/Plink.unity";
        private const string AssetsPath = "Assets/Art/";
        private const string PrefabPath = "Assets/Prefabs/";
        private const float Spacing = 1.08f;
        private int rows = 8;

        [MenuItem("Plink/Build board")]
        public static void Open() => GetWindow<BoardBuilder>("Plink Board");

        public static void CreateDefault() => Build(8);

        private void OnGUI()
        {
            rows = EditorGUILayout.IntSlider("Rows", rows, 4, 10);
            EditorGUILayout.HelpBox("Rebuilds Assets/Scenes/Plink.unity. Save a copy before rebuilding a custom layout.",
                MessageType.Info);
            if (GUILayout.Button("Build scene") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Build(rows);
        }

        private static void Build(int rowCount)
        {
            Directory.CreateDirectory(AssetsPath);
            Directory.CreateDirectory(PrefabPath);
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var board = new GameObject("Plink board").AddComponent<PlinkBoard>();
            Transform obstacles = Child(board.transform, "Obstacles", Vector3.zero);
            Transform pockets = Child(board.transform, "Pockets", new Vector3(0, -3.34f, 0));
            Transform launch = Child(board.transform, "Launch line", new Vector3(0, 4.0f, 0));

            Sprite disk = CreateDisk("Disk", false);
            Sprite pegSprite = CreateDisk("Peg", true);
            Sprite square = CreateSquare();
            AudioClip hit = CreateTone("Peg hit", 810f, 0.07f);
            AudioClip land = CreateTone("Pocket chime", 510f, 0.22f);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetsPath + "Effects.mat");
            if (material == null)
            {
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, AssetsPath + "Effects.mat");
            }
            material.mainTexture = disk.texture;
            EditorUtility.SetDirty(material);

            PhysicsMaterial2D bounce = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(AssetsPath + "Bounce.physicsMaterial2D");
            if (bounce == null)
            {
                bounce = new PhysicsMaterial2D("Bounce") { bounciness = 0.43f, friction = 0.02f };
                AssetDatabase.CreateAsset(bounce, AssetsPath + "Bounce.physicsMaterial2D");
            }

            GameObject peg = new("Peg");
            CircleCollider2D pegCollider = peg.AddComponent<CircleCollider2D>();
            pegCollider.radius = 0.108f;
            pegCollider.sharedMaterial = bounce;
            GameObject marker = new("Face");
            marker.transform.SetParent(peg.transform, false);
            marker.transform.localScale = Vector3.one * 0.26f;
            SpriteRenderer pegFace = marker.AddComponent<SpriteRenderer>();
            pegFace.sprite = pegSprite;
            pegFace.sortingOrder = 2;
            GameObject pegPrefab = SavePrefab(peg, "Peg");

            GameObject ball = new("Ball");
            ball.layer = 8;
            Rigidbody2D body = ball.AddComponent<Rigidbody2D>();
            body.gravityScale = 1f;
            body.linearDamping = 0.95f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            var circle = ball.AddComponent<CircleCollider2D>();
            circle.radius = 0.142f;
            circle.sharedMaterial = bounce;
            circle.excludeLayers = 1 << 8;
            Transform ballVisual = Child(ball.transform, "Face", Vector3.zero);
            ballVisual.localScale = Vector3.one * 0.284f;
            SpriteRenderer ballFace = ballVisual.gameObject.AddComponent<SpriteRenderer>();
            ballFace.sprite = disk;
            ballFace.sortingOrder = 5;
            var trail = ball.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.18f;
            trail.startWidth = 0.19f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.02f;
            trail.sortingOrder = 4;
            ball.AddComponent<BallFeedback>();
            var ballPrefab = SavePrefab(ball, "Ball").GetComponent<Rigidbody2D>();

            GameObject pocket = new("Cell");
            GameObject pocketVisual = Shape("Cell base", pocket.transform, Vector3.down * 0.44f,
                new Vector2(Spacing - 0.035f, 0.88f), square, new Color(0.085f, 0.15f, 0.19f));
            pocketVisual.GetComponent<SpriteRenderer>().sortingOrder = 1;
            GameObject pocketPrefab = SavePrefab(pocket, "Cell");

            ParticleSystem spark = CreateEffect("Peg spark", material, new Color(0.43f, 0.83f, 0.82f), 6, 0.19f);
            ParticleSystem burst = CreateEffect("Cell burst", material, new Color(1f, 0.76f, 0.35f), 14, 0.32f);

            for (int row = 0; row < rowCount; row++)
            {
                int pins = row + 1;
                float y = Mathf.Lerp(3.33f, -2.54f, (float)row / (rowCount - 1));
                for (int index = 0; index < pins; index++)
                {
                    float x = (index - (pins - 1) * 0.5f) * Spacing;
                    Place(pegPrefab, obstacles, $"Peg {row + 1:00}-{index + 1:00}", new Vector3(x, y, 0));
                }
            }

            int cells = rowCount + 1;
            float halfWidth = cells * Spacing * 0.5f;
            for (int index = 0; index < cells; index++)
            {
                float x = (index - (cells - 1) * 0.5f) * Spacing;
                Place(pocketPrefab, pockets, $"Cell {index + 1:00}", Vector3.right * x);
            }

            AddRail(obstacles, square, bounce, -halfWidth, "Left rail");
            AddRail(obstacles, square, bounce, halfWidth, "Right rail");
            Transform decoration = Child(board.transform, "Guide lines", Vector3.zero);
            Shape("Landing guide", decoration, new Vector3(0, -3.34f, 0), new Vector2(halfWidth * 2, 0.025f),
                square, new Color(0.22f, 0.32f, 0.37f));
            for (int row = 0; row < rowCount; row++)
            {
                float y = Mathf.Lerp(3.33f, -2.54f, (float)row / (rowCount - 1));
                Shape($"Row tick L {row}", decoration, new Vector3(-halfWidth - 0.25f, y, 0),
                    new Vector2(0.14f, 0.019f), square, new Color(0.23f, 0.34f, 0.38f));
                Shape($"Row tick R {row}", decoration, new Vector3(halfWidth + 0.25f, y, 0),
                    new Vector2(0.14f, 0.019f), square, new Color(0.23f, 0.34f, 0.38f));
            }

            board.Configure(obstacles, pockets, launch);
            Camera backdrop = new GameObject("Backdrop camera").AddComponent<Camera>();
            backdrop.clearFlags = CameraClearFlags.SolidColor;
            backdrop.backgroundColor = new Color(0.035f, 0.065f, 0.09f);
            backdrop.cullingMask = 0;
            backdrop.depth = -2;

            Camera camera = new GameObject("Board camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.8f;
            camera.transform.position = new Vector3(0, 0.12f, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.099f, 0.129f);
            camera.gameObject.AddComponent<AudioListener>();

            var game = new GameObject("Game").AddComponent<PlinkGame>();
            AudioSource audio = game.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            game.Configure(board, ballPrefab, audio, hit, land, spark, burst);
            game.gameObject.AddComponent<PlinkHud>().Configure(game, camera);

            PlayerSettings.productName = "Plink";
            PlayerSettings.defaultScreenWidth = 1140;
            PlayerSettings.defaultScreenHeight = 740;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.colorSpace = ColorSpace.Gamma;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static void Place(GameObject prefab, Transform parent, string name, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = position;
        }

        private static GameObject SavePrefab(GameObject instance, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath + name + ".prefab");
            DestroyImmediate(instance);
            return prefab;
        }

        private static void AddRail(Transform parent, Sprite square, PhysicsMaterial2D material, float x, string name)
        {
            GameObject rail = Shape(name, parent, new Vector3(x + Mathf.Sign(x) * 0.04f, 0.37f, 0),
                new Vector2(0.08f, 8.20f), square, new Color(0.18f, 0.30f, 0.34f));
            var collider = rail.AddComponent<BoxCollider2D>();
            collider.size = Vector2.one;
            collider.sharedMaterial = material;
        }

        private static GameObject Shape(string name, Transform parent, Vector3 pos, Vector2 size, Sprite sprite, Color color)
        {
            Transform child = Child(parent, name, pos);
            child.localScale = new Vector3(size.x, size.y, 1);
            var renderer = child.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            return child.gameObject;
        }

        private static ParticleSystem CreateEffect(string name, Material material, Color color, short count, float life)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            var main = system.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.9f);
            main.startColor = color;
            main.gravityModifier = 0.3f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = system.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;
            var render = system.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial = material;
            render.sortingOrder = 6;
            return SavePrefab(system.gameObject, name).GetComponent<ParticleSystem>();
        }

        private static Sprite CreateSquare()
        {
            var texture = new Texture2D(8, 8);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    texture.SetPixel(x, y, Color.white);
            return SaveSprite(texture, "Square");
        }

        private static Sprite CreateDisk(string name, bool peg)
        {
            const int size = 64;
            var texture = new Texture2D(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new((x + 0.5f) / 32f - 1, (y + 0.5f) / 32f - 1);
                    float radius = p.magnitude;
                    float highlight = Mathf.Clamp01(1f - Vector2.Distance(p, new Vector2(-0.29f, 0.34f)));
                    Color color = peg
                        ? Color.Lerp(new Color(0.34f, 0.51f, 0.56f), new Color(0.80f, 0.91f, 0.92f), highlight)
                        : Color.Lerp(new Color(0.65f, 0.72f, 0.76f), Color.white, Mathf.Clamp01(0.35f + highlight));
                    color.a = Mathf.Clamp01((0.98f - radius) * 35f);
                    texture.SetPixel(x, y, color);
                }
            }

            return SaveSprite(texture, name);
        }

        private static Sprite SaveSprite(Texture2D texture, string name)
        {
            string path = AssetsPath + name + ".png";
            int size = texture.width;
            File.WriteAllBytes(path, texture.EncodeToPNG());
            DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static AudioClip CreateTone(string name, float pitch, float duration)
        {
            string path = AssetsPath + name + ".wav";
            const int rate = 22050;
            int samples = Mathf.RoundToInt(duration * rate);
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + samples * 2);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(samples * 2);
                for (int index = 0; index < samples; index++)
                {
                    float t = (float)index / rate;
                    float gain = Mathf.Min(t / 0.003f, 1) * Mathf.Exp(-6f * t / duration);
                    float tone = Mathf.Sin(2 * Mathf.PI * pitch * t) +
                        0.25f * Mathf.Sin(2 * Mathf.PI * pitch * 1.49f * t);
                    writer.Write((short)(tone * gain * 14500));
                }
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
