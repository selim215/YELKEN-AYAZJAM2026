using System.IO;
using KulVeKum.Core;
using KulVeKum.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KulVeKum.EditorTools
{
    /// <summary>
    /// Menü: Kül ve Kum > Platformer Test Sahnesini Kur.
    /// SampleScene'i (kamera + Global Light 2D) kopyalayıp üzerine oyuncu, zemin, duvarlar ve platformlar kurar.
    /// Tekrar çalıştırılırsa sahneyi baştan oluşturur.
    /// </summary>
    public static class PlatformerSceneBuilder
    {
        private const string SourceScene = "Assets/Scenes/SampleScene.unity";
        private const string ScenePath = "Assets/_Project/Scenes/PlatformerTest.unity";
        private const string SpritePath = "Assets/_Project/Art/WhiteSquare.png";
        private const string MaterialPath = "Assets/_Project/Materials/PlayerNoFriction.physicsMaterial2D";

        [MenuItem("Kül ve Kum/Platformer Test Sahnesini Kur")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolder("Assets/_Project/Scenes");
            EnsureFolder("Assets/_Project/Art");
            EnsureFolder("Assets/_Project/Materials");

            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFrictionMaterial();

            // Kamera ve 2D ışık hazır olsun diye SampleScene'den kopyala (SampleScene'e dokunulmaz).
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath))
            {
                Debug.LogError("Sahne kopyalanamadı: " + SourceScene);
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // --- Seviye ---
            // Bölüm A (x -14..12): hareket/zıplama. Bölüm B (x 14..24): köşe düzeltmesi testi.
            // Bölüm C (x 26..46): kukla arenası (kılıç / kombo / platformda vuruş testi).
            var level = new GameObject("Seviye").transform;
            Color groundColor = new Color(0.35f, 0.3f, 0.26f);
            Color platformColor = new Color(0.5f, 0.42f, 0.32f);

            MakeBlock(level, "Zemin", new Vector2(16f, -6f), new Vector2(62f, 2f), square, groundColor);
            MakeBlock(level, "Sol Duvar", new Vector2(-14.5f, 1f), new Vector2(1f, 18f), square, groundColor);
            MakeBlock(level, "Sağ Duvar", new Vector2(46.5f, 1f), new Vector2(1f, 18f), square, groundColor);

            MakeBlock(level, "Platform 1", new Vector2(-6f, -3f), new Vector2(4f, 0.5f), square, platformColor);
            MakeBlock(level, "Platform 2", new Vector2(0f, -0.75f), new Vector2(4f, 0.5f), square, platformColor);
            MakeBlock(level, "Platform 3", new Vector2(6f, 1.5f), new Vector2(4f, 0.5f), square, platformColor);
            MakeBlock(level, "Basamak", new Vector2(10f, -4f), new Vector2(2f, 2f), square, groundColor);

            // Kenarının hemen altından zıplayınca kafa köşeye takılır → köşe düzeltmesi yana kaydırır.
            MakeBlock(level, "Köşe Testi", new Vector2(18f, -1.6f), new Vector2(3f, 0.5f), square, platformColor);

            MakeBlock(level, "Arena Platform 1", new Vector2(30f, -2.5f), new Vector2(4f, 0.5f), square, platformColor);
            MakeBlock(level, "Arena Platform 2", new Vector2(38f, -1f), new Vector2(4f, 0.5f), square, platformColor);

            // --- Oyuncu: kök = fizik, çocuk "Görsel" = sprite (esnetme fiziği bozmasın) ---
            var player = new GameObject("Oyuncu");
            player.transform.position = new Vector3(-9f, -4f, 0f);

            var visual = new GameObject("Görsel");
            visual.transform.SetParent(player.transform, false);
            visual.transform.localScale = new Vector3(0.8f, 1.4f, 1f);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = new Color(0.9f, 0.75f, 0.35f);
            sr.sortingOrder = 10;

            var rb = player.AddComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sharedMaterial = noFriction; // duvara sürtünüp havada asılı kalmasın

            var capsule = player.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.8f, 1.4f);

            // Kılıç izi: vuruş anında açılan yarı saydam kutu (vuruş alanını gösterir).
            var slash = new GameObject("Kılıç İzi");
            slash.transform.SetParent(player.transform, false);
            var slashSr = slash.AddComponent<SpriteRenderer>();
            slashSr.sprite = square;
            slashSr.color = new Color(1f, 1f, 0.9f, 0.55f);
            slashSr.sortingOrder = 12;
            slash.SetActive(false);

            var controller = player.AddComponent<PlayerController2D>();
            var health = player.AddComponent<PlayerHealth>();
            var attack = player.AddComponent<PlayerAttack>();
            var attackSo = new SerializedObject(attack);
            attackSo.FindProperty("slashVisual").objectReferenceValue = slash.transform;
            attackSo.ApplyModifiedPropertiesWithoutUndo();

            var feel = player.AddComponent<PlayerFeel>();
            var feelSo = new SerializedObject(feel);
            feelSo.FindProperty("controller").objectReferenceValue = controller;
            feelSo.FindProperty("health").objectReferenceValue = health;
            feelSo.FindProperty("attack").objectReferenceValue = attack;
            feelSo.FindProperty("visual").objectReferenceValue = visual.transform;
            feelSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
            feelSo.FindProperty("dustSprite").objectReferenceValue = square;
            feelSo.ApplyModifiedPropertiesWithoutUndo();

            // --- Kamera ---
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 6f;
                cam.transform.position = new Vector3(-9f, -3f, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.12f, 0.16f);
                var follow = cam.gameObject.AddComponent<CameraFollow2D>();
                var followSo = new SerializedObject(follow);
                followSo.FindProperty("target").objectReferenceValue = player.transform;
                followSo.FindProperty("targetBody").objectReferenceValue = rb;
                followSo.FindProperty("boundsMin").vector2Value = new Vector2(-15f, -7f);
                followSo.FindProperty("boundsMax").vector2Value = new Vector2(47f, 10f);
                followSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // --- Kuklalar (vurma testi; ölünce 2 sn sonra yeniden doğar) ---
            MakeDummy("Kukla 1", new Vector2(-2f, -4.25f), square);
            MakeDummy("Kukla 2", new Vector2(3.5f, -4.25f), square);
            MakeDummy("Kukla Havada", new Vector2(23f, -3.3f), square); // pogo testi: üstüne zıpla, S + saldırı
            MakeDummy("Kukla Arena 1", new Vector2(34f, -4.25f), square);
            MakeDummy("Kukla Arena 2", new Vector2(38f, 0f), square); // Arena Platform 2'nin üstünde
            MakeDummy("Kukla Arena 3", new Vector2(42f, -4.25f), square);

            Selection.activeGameObject = player;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Platformer test sahnesi kuruldu: " + ScenePath);
        }

        private static void MakeDummy(string name, Vector2 pos, Sprite sprite)
        {
            var d = new GameObject(name);
            d.transform.position = pos;
            d.transform.localScale = new Vector3(0.9f, 1.5f, 1f);
            var sr = d.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.75f, 0.6f, 0.45f);
            sr.sortingOrder = 5;
            var col = d.AddComponent<BoxCollider2D>();
            col.isTrigger = true; // oyuncuyu engellemesin, sadece vurulsun
            var h = d.AddComponent<Health>();
            var so = new SerializedObject(h);
            so.FindProperty("maxHealth").floatValue = 6f;
            so.FindProperty("respawnDelay").floatValue = 2f;
            so.FindProperty("punchTarget").objectReferenceValue = d.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeBlock(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sprite, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            go.AddComponent<BoxCollider2D>();
        }

        private static Sprite GetOrCreateSquareSprite()
        {
            if (!File.Exists(SpritePath))
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SpritePath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, 4f))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 4f; // 4x4 piksel = 1x1 birim
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        private static PhysicsMaterial2D GetOrCreateNoFrictionMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(MaterialPath);
            if (mat != null)
                return mat;

            mat = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(mat, MaterialPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
