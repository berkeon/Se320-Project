using System;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// One-time setup tool (editor only, never part of a build).
// Builds the scenes, prefabs, materials and the BuildSpot layer for the current state of the game,
// so the project opens ready to play. It runs by itself the first time the project is opened
// (when Assets/Scenes/Game.unity does not exist yet) and can be run again from the menu:
// SE320 > Rebuild Scenes and Prefabs.
// After the first build everything is normal Unity assets, and this file can be deleted.
[InitializeOnLoad]
public static partial class SceneBuilder
{
    const string ScenesFolder = "Assets/Scenes";
    const string PrefabsFolder = "Assets/Prefabs";
    const string MaterialsFolder = "Assets/Materials";
    const string MenuScenePath = ScenesFolder + "/MainMenu.unity";
    const string GameScenePath = ScenesFolder + "/Game.unity";
    const string Game2ScenePath = ScenesFolder + "/Game2.unity";
    const string ClickSoundPath = "Assets/Audio/click.wav";
    const string KenneyFolder = "Assets/Models/Kenney";
    const string HitSoundPath = "Assets/Audio/hit.wav";
    const string HeavyHitSoundPath = "Assets/Audio/heavy_hit.wav";
    const string PlaceSoundPath = "Assets/Audio/place.wav";
    const string HeavyPlaceSoundPath = "Assets/Audio/heavy_place.wav";
    const string SlowPlaceSoundPath = "Assets/Audio/slow_place.wav";
    const string AreaPlaceSoundPath = "Assets/Audio/area_place.wav";
    const string BuildSpotLayerName = "BuildSpot";
    const int UILayer = 5;

    // A map = the path (waypoints in order, the base sits right after the last one) and the build spots.
    // All build spots are at least 2.5 units away from the path.
    class MapLayout
    {
        public string scenePath;
        public Vector3[] path;
        public Vector2[] spots;
    }

    static readonly MapLayout Map1 = new MapLayout
    {
        scenePath = GameScenePath,
        path = new[]
        {
            new Vector3(-15f, 0f, 6f),
            new Vector3(-8f, 0f, 6f),
            new Vector3(-8f, 0f, -5f),
            new Vector3(0f, 0f, -5f),
            new Vector3(0f, 0f, 5f),
            new Vector3(8f, 0f, 5f),
            new Vector3(8f, 0f, -5f),
            new Vector3(13f, 0f, -5f),
        },
        spots = new[]
        {
            new Vector2(-12f, 9f),
            new Vector2(-11f, 3f),
            new Vector2(-11f, -2f),
            new Vector2(-4f, 1f),
            new Vector2(-4f, -8.5f),
            new Vector2(4f, 0f),
            new Vector2(4f, 8f),
            new Vector2(11f, 1f),
            new Vector2(11f, -8.5f),
        },
    };

    // Map 2: a longer road with four vertical lanes, so enemies spend more time in range but there are more turns.
    static readonly MapLayout Map2 = new MapLayout
    {
        scenePath = Game2ScenePath,
        path = new[]
        {
            new Vector3(-15f, 0f, -8f),
            new Vector3(-10f, 0f, -8f),
            new Vector3(-10f, 0f, 7f),
            new Vector3(-3f, 0f, 7f),
            new Vector3(-3f, 0f, -6f),
            new Vector3(4f, 0f, -6f),
            new Vector3(4f, 0f, 7f),
            new Vector3(10f, 0f, 7f),
            new Vector3(10f, 0f, -4f),
            new Vector3(13f, 0f, -4f),
        },
        spots = new[]
        {
            new Vector2(-13f, 2f),
            new Vector2(-13f, 8.5f),
            new Vector2(-6.5f, 3.5f),
            new Vector2(-6.5f, -2.5f),
            new Vector2(-6.5f, -8.5f),
            new Vector2(0.5f, -2.5f),
            new Vector2(0.5f, 3f),
            new Vector2(0.5f, 8.5f),
            new Vector2(7f, 2f),
            new Vector2(7f, -3f),
            new Vector2(13f, 1f),
        },
    };

    // The map that is being built right now. The helpers below (decorations, path distance) read these.
    static Vector3[] PathPoints;
    static Vector2[] BuildSpotPositions;
    static Vector2 BasePosition2D;

    const float PathHeight = 0.05f;
    const float PathWidth = 2f;

    class Palette
    {
        // hull and structure materials
        public Material hull, hullDark, hullLight, black, rock, station, crystal, barBack, barFill;
        // neon accents (emissive)
        public Material neonCyan, neonBlue, neonPurple, neonOrange, neonRed, neonYellow, neonGreen, neonMagenta;
        // environment
        public Material ground, arena, path, pathEdge, padDark, padRing, spawn, coreGlow, rim;
        // particles and glow sprites (additive)
        public Material glowSoft, glowRing, glowSpark, glowFlare, glowMuzzle, glowStar, glowSwirl, glowBeam, trailAdd, smoke;
        public Material explosion, rangeRing;
    }

    class Prefabs
    {
        public Enemy basicEnemy, fastEnemy, tankEnemy, bossEnemy, armoredEnemy, splitterEnemy, minionEnemy;
        public Tower basicTower, heavyTower, slowTower, areaTower;
        public GameObject deathEffect;
        public FloatingText rewardText;
        public Sprite basicIcon, heavyIcon, slowIcon, areaIcon;
    }

    static double tmpWaitDeadline;

    // ------------------------------------------------------------------ entry points

    static SceneBuilder()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += AutoBuildOnFirstOpen;
    }

    static void AutoBuildOnFirstOpen()
    {
        if (File.Exists(GameScenePath)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoBuildOnFirstOpen;
            return;
        }

        Debug.Log("[SE320] First time opening the project: building the scenes and prefabs.");
        Build();
    }

    // Greyed out in play mode: scenes can't be saved or replaced while the game is running.
    [MenuItem("SE320/Rebuild Scenes and Prefabs", true)]
    static bool CanRebuild()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem("SE320/Rebuild Scenes and Prefabs")]
    static void RebuildFromMenu()
    {
        if (File.Exists(GameScenePath) && !EditorUtility.DisplayDialog(
                "Rebuild scenes and prefabs?",
                "This overwrites Scenes/MainMenu, Scenes/Game, Scenes/Game2 and the prefabs and materials made by this tool. " +
                "Any changes made to them in the editor will be lost.",
                "Rebuild", "Cancel"))
            return;

        Build();
    }

    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // TextMeshPro needs its essential resources (default font, settings) inside the project first.
        if (!TextMeshProReady())
        {
            ImportTextMeshProEssentials();
            return;
        }

        try
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            int buildSpotLayer = EnsureLayer(BuildSpotLayerName);

            PrepareAssets();
            Palette palette = CreateMaterials();

            // Prefabs are put together in an empty scene and then saved as assets.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Prefabs prefabs = CreatePrefabs(palette);

            BuildMenuScene(palette);
            BuildGameScene(palette, prefabs, buildSpotLayer, Map1);
            BuildGameScene(palette, prefabs, buildSpotLayer, Map2);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
                new EditorBuildSettingsScene(Game2ScenePath, true),
            };

            PlayerSettings.productName = "Last Line";

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MenuScenePath);

            Debug.Log("[SE320] Done. The MainMenu scene is open, press Play to start.");
            EditorUtility.DisplayDialog("Last Line",
                "Scenes, prefabs and materials are ready.\n\nThe MainMenu scene is open. Press Play, then Start.",
                "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[SE320] Building the project failed: " + e);
        }
    }

    // ------------------------------------------------------------------ TextMeshPro essentials

    static bool TextMeshProReady()
    {
        return Resources.Load<TMP_Settings>("TMP Settings") != null;
    }

    static void ImportTextMeshProEssentials()
    {
        Debug.Log("[SE320] Importing TextMesh Pro Essential Resources first...");

        if (!StartTmpImport())
        {
            Debug.LogError("[SE320] Could not import TextMesh Pro Essential Resources automatically. " +
                           "Use Window > TextMeshPro > Import TMP Essential Resources, then run " +
                           "SE320 > Rebuild Scenes and Prefabs.");
            return;
        }

        tmpWaitDeadline = EditorApplication.timeSinceStartup + 120.0;
        EditorApplication.update -= WaitForTextMeshPro;
        EditorApplication.update += WaitForTextMeshPro;
    }

    static bool StartTmpImport()
    {
        // 1) TMP's own importer (same thing the "Import TMP Essentials" button does).
        try
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type importer = assembly.GetType("TMPro.TMP_PackageResourceImporter", false);
                if (importer == null) continue;

                MethodInfo method = importer.GetMethod("ImportResources",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (method != null && method.GetParameters().Length == 3)
                {
                    method.Invoke(null, new object[] { true, false, false });
                    return true;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SE320] TMP importer call failed, trying the package file directly. " + e.Message);
        }

        // 2) Import the .unitypackage that ships inside the package.
        string[] packages = { "com.unity.ugui", "com.unity.textmeshpro" };
        foreach (string package in packages)
        {
            string file = Path.Combine(Path.GetFullPath("Packages/" + package),
                "Package Resources", "TMP Essential Resources.unitypackage");
            if (File.Exists(file))
            {
                AssetDatabase.ImportPackage(file, false);
                return true;
            }
        }
        return false;
    }

    static void WaitForTextMeshPro()
    {
        if (TextMeshProReady())
        {
            EditorApplication.update -= WaitForTextMeshPro;
            EditorApplication.delayCall += Build;
            return;
        }

        if (EditorApplication.timeSinceStartup > tmpWaitDeadline)
        {
            EditorApplication.update -= WaitForTextMeshPro;
            Debug.LogError("[SE320] TextMesh Pro Essential Resources did not finish importing. " +
                           "Use Window > TextMeshPro > Import TMP Essential Resources, then run " +
                           "SE320 > Rebuild Scenes and Prefabs.");
        }
    }

    // ------------------------------------------------------------------ project setup

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static int EnsureLayer(string layerName)
    {
        int existing = LayerMask.NameToLayer(layerName);
        if (existing != -1) return existing;

        SerializedObject tagManager =
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        for (int i = 8; i < layers.arraySize; i++) // 0-7 are Unity's built-in layers
        {
            SerializedProperty layer = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layer.stringValue))
            {
                layer.stringValue = layerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
        }
        throw new Exception("No free layer slot for '" + layerName + "'.");
    }

    // ------------------------------------------------------------------ imported assets (Kenney CC0 packs, see the License files)

    const string SciFiFolder = "Assets/Models/SciFi";
    const string StationFolder = "Assets/Models/SciFiStation";
    const string ParticleFolder = "Assets/Textures/Particles";
    const string UiSpriteFolder = "Assets/UI/Sprites";
    const string UiFontPath = "Assets/UI/Fonts/Kenney Future.ttf";
    const string UiFontAssetPath = "Assets/UI/Fonts/KenneyFuture SDF.asset";
    const string IconFolder = "Assets/UI/Icons";
    const string GroundShaderPath = "Assets/Shaders/SciFiGround.shader";
    const string PathShaderPath = "Assets/Shaders/SciFiPathFlow.shader";

    static TMP_FontAsset uiFont;
    static Sprite panelSprite, buttonSprite, barSprite, barBackSprite, circleSprite;

    // The colours of the whole game. Every screen uses these, so everything looks like one design.
    static readonly Color Cyan = new Color(0.25f, 0.90f, 1.00f);
    static readonly Color Blue = new Color(0.25f, 0.55f, 1.00f);
    static readonly Color Purple = new Color(0.70f, 0.38f, 1.00f);
    static readonly Color Orange = new Color(1.00f, 0.58f, 0.18f);
    static readonly Color Red = new Color(1.00f, 0.25f, 0.28f);
    static readonly Color Gold = new Color(1.00f, 0.84f, 0.30f);
    static readonly Color Green = new Color(0.35f, 1.00f, 0.60f);
    static readonly Color PanelFill = new Color(0.03f, 0.06f, 0.12f, 0.80f);
    static readonly Color PanelBorder = new Color(0.20f, 0.75f, 1.00f, 0.85f);

    static void PrepareAssets()
    {
        EnsureFolder(IconFolder);

        SetSpriteImport("panel_glass", 18);
        SetSpriteImport("button_rectangle", 18);
        SetSpriteImport("bar_round_large", 10);
        SetSpriteImport("bar_shadow_round_large", 10);
        SetSpriteImport("bar_square_large", 6);
        AssetDatabase.Refresh();

        panelSprite = LoadSprite("panel_glass");
        buttonSprite = LoadSprite("button_rectangle");
        barSprite = WhiteSprite();
        barBackSprite = barSprite;
        circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        uiFont = CreateUiFont();
        if (panelSprite == null) Debug.LogWarning("[SE320] UI sprites not found in " + UiSpriteFolder + ", the UI will be plain.");
    }

    // A plain white square, so bars can be coloured exactly (the Kenney bar sprites are blue).
    static Sprite WhiteSprite()
    {
        string path = UiSpriteFolder + "/white.png";
        if (!File.Exists(path))
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(UiSpriteFolder + "/" + name + ".png");
    }

    static void SetSpriteImport(string name, int border)
    {
        string path = UiSpriteFolder + "/" + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        Vector4 wanted = new Vector4(border, border, border, border);
        if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == wanted) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = wanted;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    // The Kenney Future font (CC0) as a TextMeshPro font asset. Made once, then reused.
    static TMP_FontAsset CreateUiFont()
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontAssetPath);
        if (existing != null) return existing;

        Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
        if (font == null)
        {
            Debug.LogWarning("[SE320] Font not found: " + UiFontPath + ", using the TextMeshPro default font.");
            return null;
        }

        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
            1024, 1024, AtlasPopulationMode.Dynamic, true);
        asset.name = "KenneyFuture SDF";
        AssetDatabase.CreateAsset(asset, UiFontAssetPath);
        if (asset.material != null)
        {
            asset.material.name = "KenneyFuture SDF Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
        }
        if (asset.atlasTextures != null)
        {
            int index = 0;
            foreach (Texture2D atlas in asset.atlasTextures)
            {
                atlas.name = "KenneyFuture SDF Atlas " + (index++);
                AssetDatabase.AddObjectToAsset(atlas, asset);
            }
        }

        // The letters we use are added now, so the first frame does not have to build them.
        asset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 $+-:/%.,!?()[]<>|#x*=_'\"&");
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    // ------------------------------------------------------------------ materials

    static Palette CreateMaterials()
    {
        Material lit = DefaultLitMaterial();
        Palette p = new Palette();

        // Hull metals: dark, a bit shiny.
        p.hull = Std("SF_Hull", new Color(0.20f, 0.24f, 0.32f), 0.6f, 0.6f);
        p.hullDark = Std("SF_HullDark", new Color(0.09f, 0.11f, 0.16f), 0.6f, 0.55f);
        p.hullLight = Std("SF_HullLight", new Color(0.36f, 0.42f, 0.52f), 0.6f, 0.6f);
        p.black = Std("SF_Black", new Color(0.03f, 0.035f, 0.05f), 0.3f, 0.35f);
        p.rock = Std("SF_Rock", new Color(0.13f, 0.12f, 0.17f), 0f, 0.15f);
        p.crystal = Std("SF_Crystal", new Color(0.25f, 0.15f, 0.45f), 0.2f, 0.9f, new Color(0.55f, 0.25f, 1f), 1.6f);

        // Neon accents: dark base plus a strong glow, so they stand out in the dark scene.
        p.neonCyan = Neon("SF_NeonCyan", Cyan);
        p.neonBlue = Neon("SF_NeonBlue", Blue);
        p.neonPurple = Neon("SF_NeonPurple", Purple);
        p.neonOrange = Neon("SF_NeonOrange", Orange);
        p.neonRed = Neon("SF_NeonRed", Red);
        p.neonYellow = Neon("SF_NeonYellow", new Color(1f, 0.9f, 0.2f));
        p.neonGreen = Neon("SF_NeonGreen", Green);
        p.neonMagenta = Neon("SF_NeonMagenta", new Color(1f, 0.25f, 0.85f));
        p.coreGlow = Std("SF_CoreGlow", new Color(0.1f, 0.3f, 0.6f), 0f, 0.8f, new Color(0.3f, 0.7f, 1f), 3f);

        // Kenney Space Station Kit: one colour palette texture for all its models.
        Texture2D stationTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(StationFolder + "/Textures/variation-a.png");
        p.station = Std("SF_Station", new Color(0.62f, 0.64f, 0.78f), 0.3f, 0.35f);
        if (stationTexture != null)
        {
            if (p.station.HasProperty("_MainTex")) p.station.SetTexture("_MainTex", stationTexture);
            EditorUtility.SetDirty(p.station);
        }

        // Environment: shader materials made from code (no textures).
        p.ground = ShaderMaterial("SF_Ground", GroundShaderPath, lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.075f));
            m.SetColor("_LineColor", new Color(0.12f, 0.35f, 0.65f));
            m.SetFloat("_GridSize", 3f);
            m.SetFloat("_LineGlow", 0.8f);
        });
        p.arena = ShaderMaterial("SF_Arena", GroundShaderPath, lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.075f, 0.095f, 0.145f));
            m.SetColor("_LineColor", new Color(0.15f, 0.75f, 1f));
            m.SetFloat("_GridSize", 2f);
            m.SetFloat("_LineGlow", 0.75f);
        });
        p.path = ShaderMaterial("SF_Path", PathShaderPath, lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.06f, 0.07f, 0.10f));
            m.SetColor("_FlowColor", new Color(0.55f, 0.28f, 1f));
        });
        p.pathEdge = Std("SF_PathEdge", new Color(0.1f, 0.05f, 0.2f), 0f, 0.5f, new Color(0.6f, 0.3f, 1f), 1.6f);
        p.padDark = Std("SF_PadDark", new Color(0.12f, 0.15f, 0.22f), 0.6f, 0.65f);
        p.padRing = Neon("SF_PadRing", Cyan);
        p.spawn = Neon("SF_Spawn", Red);
        p.rim = Std("SF_Rim", new Color(0.05f, 0.1f, 0.2f), 0f, 0.5f, new Color(0.1f, 0.6f, 1f), 1.4f);

        // Additive particle and glow materials: black = transparent, bright = glowing.
        p.glowSoft = ParticleMaterial("FX_GlowSoft", "circle_05", true);
        p.glowRing = ParticleMaterial("FX_GlowRing", "circle_02", true);
        p.glowSpark = ParticleMaterial("FX_Spark", "circle_05", true);
        p.glowFlare = ParticleMaterial("FX_Flare", "flare_01", true);
        p.glowMuzzle = ParticleMaterial("FX_Muzzle", "muzzle_01", true);
        p.glowStar = ParticleMaterial("FX_Star", "star_04", true);
        p.glowSwirl = ParticleMaterial("FX_Swirl", "twirl_02", true);
        p.glowBeam = ParticleMaterial("FX_Beam", "light_01", true);
        p.smoke = ParticleMaterial("FX_Smoke", "smoke_04", false);
        p.trailAdd = ParticleMaterial("FX_Trail", null, true);

        // UI-like unlit materials for the world health bars and the explosion sphere.
        Shader spriteShader = Shader.Find("Sprites/Default");
        p.barBack = SaveMaterial(new Material(spriteShader != null ? spriteShader : lit.shader) { name = "SF_BarBack", color = new Color(0.02f, 0.03f, 0.06f, 0.85f) });
        p.barFill = SaveMaterial(new Material(spriteShader != null ? spriteShader : lit.shader) { name = "SF_BarFill", color = new Color(0.2f, 1f, 0.55f, 1f) });

        // See-through orange for the area explosion (Sprites/Default is unlit and supports alpha).
        Material explosion = new Material(spriteShader != null ? spriteShader : lit.shader) { name = "Explosion" };
        explosion.color = new Color(1f, 0.55f, 0.15f, 0.35f);
        p.explosion = SaveMaterial(explosion);

        // Range circle of the selected tower (unlit, so it looks the same everywhere).
        Material ring = new Material(spriteShader != null ? spriteShader : lit.shader) { name = "RangeRing" };
        ring.color = new Color(0.35f, 0.95f, 1f, 0.95f);
        p.rangeRing = SaveMaterial(ring);
        return p;
    }

    // Standard shader material with optional glow (emission).
    static Material Std(string name, Color color, float metallic, float smoothness, Color? emission = null, float emissionIntensity = 1f)
    {
        Material m = Colored(DefaultLitMaterial(), name, color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission.Value * emissionIntensity);
        }
        return SaveMaterial(m);
    }

    // Dark metal with a strong coloured glow.
    static Material Neon(string name, Color color)
    {
        return Std(name, color * 0.25f, 0f, 0.6f, color, 1.35f);
    }

    static Material ShaderMaterial(string name, string shaderPath, Material fallback, Action<Material> configure)
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        if (shader == null)
        {
            Debug.LogWarning("[SE320] Shader not found: " + shaderPath + ", using the default material.");
            return SaveMaterial(Colored(fallback, name, new Color(0.08f, 0.1f, 0.15f)));
        }
        Material m = new Material(shader) { name = name };
        configure(m);
        return SaveMaterial(m);
    }

    // Additive (glowing) or alpha blended material for a Kenney particle texture. texture == null: plain white.
    static Material ParticleMaterial(string name, string texture, bool additive)
    {
        Shader shader = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material m = new Material(shader) { name = name };
        if (texture != null)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ParticleFolder + "/" + texture + ".png");
            if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        }
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        return SaveMaterial(m);
    }

    // The same glow texture in one fixed colour, for glow sprites that stay in the scene (lamp halos, projectile glow).
    static Material GlowMaterial(string name, string texture, Color color, float intensity = 1f)
    {
        Material m = ParticleMaterial(name, texture, true);
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(color.r, color.g, color.b, 1f) * (0.5f * intensity));
        EditorUtility.SetDirty(m);
        return m;
    }

    // The material a Kenney model part gets, chosen by the name of its material in the model file.
    // "metalRed" is the orange stripe of the models. In our game it becomes the accent colour of that object.
    static Func<string, Material> ThemeMap(Palette p, Material accent)
    {
        Material soft = SoftAccent(accent);
        return name =>
        {
            if (name.StartsWith("metalRed")) return soft;
            if (name.StartsWith("metalDark")) return p.hullDark;
            if (name.StartsWith("metal")) return p.hull;
            if (name.StartsWith("dark")) return p.black;
            if (name.StartsWith("crystal")) return p.crystal;
            if (name.StartsWith("rock")) return p.rock;
            if (name.StartsWith("_defaultMat")) return p.hull;
            return p.hull;
        };
    }

    // Big painted parts of a model should glow a little, not like a lamp: the same colour with a weak glow,
    // so the shape of the model is still visible.
    static Material SoftAccent(Material neon)
    {
        Color glow = neon.HasProperty("_EmissionColor") ? neon.GetColor("_EmissionColor") : Color.white;
        Color baseColor = neon.HasProperty("_Color") ? neon.GetColor("_Color") : Color.gray;
        return Std(neon.name + "_Soft", Color.Lerp(baseColor * 2.2f, Color.gray * 0.4f, 0.25f), 0.35f, 0.55f, glow, 0.32f);
    }

    // ------------------------------------------------------------------ model helpers

    // Bounds of all meshes in the world, worked out from the mesh data and the current transforms
    // (Renderer.bounds can be out of date right after a scale change in the editor).
    static Bounds CombinedBounds(GameObject go)
    {
        bool first = true;
        Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
        foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Bounds local = filter.sharedMesh.bounds;
            Matrix4x4 matrix = filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 world = matrix.MultiplyPoint3x4(corner);
                if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                else bounds.Encapsulate(world);
            }
        }
        return bounds;
    }

    enum Fit { Height, Footprint, Largest }

    // Puts a Kenney model under "parent", scaled so that one of its sizes is "size" units, with its
    // bottom on y = 0 of the holder and centred. mapper decides the material of each part (see ThemeMap).
    // Returns the holder (or null when the model file is missing).
    static GameObject AddModelFit(string path, Transform parent, Vector3 localPosition, float size, Fit fit, float yaw,
        Func<string, Material> mapper, string holderName = null, bool centerY = false)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning("[SE320] Model not found: " + path);
            return null;
        }

        GameObject holder = new GameObject(holderName ?? ("Model_" + Path.GetFileNameWithoutExtension(path)));
        GameObject model = Object.Instantiate(asset);
        model.name = "Mesh";
        model.transform.SetParent(holder.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        if (mapper != null)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                    shared[i] = mapper(shared[i] != null ? shared[i].name : "");
                r.sharedMaterials = shared;
            }
        }

        Bounds b = CombinedBounds(holder);
        float extent = fit == Fit.Height ? b.size.y : fit == Fit.Footprint ? Mathf.Max(b.size.x, b.size.z) : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float scale = extent > 0.0001f ? size / extent : 1f;
        float baseScale = model.transform.localScale.x;
        model.transform.localScale = Vector3.one * (baseScale * scale);

        // centre it on the holder (a few passes, the first one does nearly all of the work)
        for (int pass = 0; pass < 3; pass++)
        {
            b = CombinedBounds(holder);
            Vector3 shift = new Vector3(-b.center.x, centerY ? -b.center.y : -b.min.y, -b.center.z);
            model.transform.position += shift;
        }
        b = CombinedBounds(holder);
        Debug.Log("[SE320] fit " + Path.GetFileNameWithoutExtension(path) + " size " + b.size.ToString("0.00"));
        if (Mathf.Abs(b.center.x) > 0.05f || Mathf.Abs(b.center.z) > 0.05f)
            Debug.LogWarning("[SE320] model not centred: " + path + " " + b);

        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPosition;
        return holder;
    }

    static void RemoveColliders(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    // ------------------------------------------------------------------ particle effects made from code

    class Fx
    {
        public float duration = 0.6f;
        public float lifetime = 0.5f;
        public float speedMin = 2f, speedMax = 4f;
        public float sizeMin = 0.1f, sizeMax = 0.25f;
        public float gravity = 0f;
        public float radius = 0.1f;
        public float coneAngle = 25f;
        public float sizeStart = 1f, sizeEnd = 0f;          // size over lifetime: multiplier at the start and at the end
        public int count = 12;
        public Color startColor = Color.white;
        public Color endColor = new Color(1f, 1f, 1f, 0f);
        public bool loop;
        public bool flat;                                   // lies on the ground (rings)
        public bool stretched;                              // long streaks that follow the speed (sparks)
        public bool randomRotation = true;
        public ParticleSystemShapeType shape = ParticleSystemShapeType.Sphere;
        public bool playOnAwake = true;
        public float rate;                                  // particles per second, for loops
        public Vector3 boxSize = Vector3.one;
    }

    static ParticleSystem MakeFx(string name, Transform parent, Vector3 localPosition, Material material, Fx f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = f.duration;
        main.loop = f.loop;
        main.playOnAwake = f.playOnAwake;
        main.startLifetime = new ParticleSystem.MinMaxCurve(f.lifetime * 0.7f, f.lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(f.speedMin, f.speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(f.sizeMin, f.sizeMax);
        main.startColor = f.startColor;
        main.gravityModifier = f.gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        if (f.randomRotation && !f.flat) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        if (f.loop)
        {
            emission.rateOverTime = f.rate;
        }
        else
        {
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)f.count) });
        }

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = f.speedMax > 0f || f.shape == ParticleSystemShapeType.Box;
        shape.shapeType = f.shape;
        shape.radius = f.radius;
        shape.angle = f.coneAngle;
        if (f.shape == ParticleSystemShapeType.Box) shape.scale = f.boxSize;

        ParticleSystem.ColorOverLifetimeModule colorModule = ps.colorOverLifetime;
        colorModule.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(f.endColor.r, f.endColor.g, f.endColor.b), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(f.endColor.a, 1f) });
        colorModule.color = gradient;

        ParticleSystem.SizeOverLifetimeModule sizeModule = ps.sizeOverLifetime;
        sizeModule.enabled = true;
        sizeModule.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, f.sizeStart, 1f, f.sizeEnd));

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (f.stretched)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.5f;
            renderer.velocityScale = 0.08f;
        }
        else if (f.flat)
        {
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }
        else
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }
        return ps;
    }

    static GameObject AddAutoDestroy(GameObject go, float seconds)
    {
        AutoDestroy auto = go.AddComponent<AutoDestroy>();
        SetFloat(auto, "lifetime", seconds);
        return go;
    }

    // A glowing sprite that always faces the camera (halo of a lamp, glow of a crystal).
    static GameObject MakeGlowSprite(string name, Transform parent, Vector3 localPosition, float size, Material glowMaterial, bool billboard = true)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPosition;
        quad.transform.localScale = Vector3.one * size;
        MeshRenderer r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = glowMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (billboard) quad.AddComponent<Billboard>();
        return quad;
    }

    static Light AddPointLight(string name, Transform parent, Vector3 localPosition, Color color, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        return light;
    }

    // ------------------------------------------------------------------ prefabs

    // The way the Kenney models face (their "front") and how big they are. If a model looks the wrong way
    // or too big in the game, change the number here and run SE320 > Rebuild Scenes and Prefabs.
    const float ShipYaw = 0f;
    const float TowerYaw = 0f;

    class TowerLook
    {
        public string model;
        public float height;
        public float yaw;
        public Material accent;
        public Color accentColor;
        public Vector3 firePoint;
        public float baseSize = 1.35f;
        public bool orb;          // glowing sphere on top (slow tower)
    }

    static Prefabs CreatePrefabs(Palette p)
    {
        GameObject deathEffect = SavePrefab(MakeDeathEffect(p));
        GameObject impactBasic = SavePrefab(MakeImpact("Impact_Basic", p, Cyan, 0.6f));
        GameObject impactHeavy = SavePrefab(MakeImpact("Impact_Heavy", p, Orange, 1.2f));
        GameObject impactSlow = SavePrefab(MakeImpact("Impact_Slow", p, Blue, 0.9f));
        GameObject areaBlast = SavePrefab(MakeAreaBlast(p));
        FloatingText rewardText = SavePrefab(MakeRewardText()).GetComponent<FloatingText>();

        Projectile basicShot = SavePrefab(MakeProjectile<Projectile>("BasicProjectile", 0.22f, 18f, p.neonCyan, Cyan, p,
            HitSoundPath, 0.15f, impactBasic)).GetComponent<Projectile>();
        Projectile heavyShot = SavePrefab(MakeProjectile<Projectile>("HeavyProjectile", 0.42f, 12f, p.neonOrange, Orange, p,
            HeavyHitSoundPath, 0.12f, impactHeavy)).GetComponent<Projectile>();
        Projectile slowShot = SavePrefab(MakeProjectile<Projectile>("SlowProjectile", 0.28f, 16f, p.neonBlue, Blue, p,
            HitSoundPath, 0.12f, impactSlow)).GetComponent<Projectile>();

        ExplosionEffect explosion = SavePrefab(MakeExplosion(p.explosion)).GetComponent<ExplosionEffect>();
        GameObject areaShotObject = MakeProjectile<AreaProjectile>("AreaProjectile", 0.5f, 10f, p.neonRed, Orange, p,
            HeavyHitSoundPath, 0.2f, areaBlast);
        AreaProjectile areaShotComponent = areaShotObject.GetComponent<AreaProjectile>();
        SetFloat(areaShotComponent, "radius", 2f);
        SetRef(areaShotComponent, "explosionEffect", explosion);
        Projectile areaShot = SavePrefab(areaShotObject).GetComponent<Projectile>();

        Prefabs prefabs = new Prefabs();
        // The minion has to exist before the splitter, because the splitter prefab points to it.
        prefabs.minionEnemy = SavePrefab(MakeEnemy<MinionEnemy>("MinionEnemy", p, "craft_speederB", 0.85f, p.neonGreen, Green,
            3.2f, 3, 4, 1, 0.5f, 0.7f)).GetComponent<Enemy>();
        GameObject splitterObject = MakeEnemy<SplitterEnemy>("SplitterEnemy", p, "craft_speederC", 1.5f, p.neonMagenta,
            new Color(1f, 0.25f, 0.85f), 2f, 10, 12, 1, 0.9f, 1f);
        SetRef(splitterObject.GetComponent<SplitterEnemy>(), "minionPrefab", prefabs.minionEnemy);
        prefabs.splitterEnemy = SavePrefab(splitterObject).GetComponent<Enemy>();
        GameObject armoredObject = MakeEnemy<ArmoredEnemy>("ArmoredEnemy", p, "craft_speederD", 1.6f, p.neonBlue, Blue,
            2f, 12, 15, 1, 1.0f, 1.1f);
        SetFloat(armoredObject.GetComponent<ArmoredEnemy>(), "slowResistance", 0.5f);
        SetInt(armoredObject.GetComponent<ArmoredEnemy>(), "armor", 1);
        prefabs.armoredEnemy = SavePrefab(armoredObject).GetComponent<Enemy>();

        prefabs.basicEnemy = SavePrefab(MakeEnemy<BasicEnemy>("BasicEnemy", p, "craft_speederA", 1.35f, p.neonRed, Red,
            2.5f, 6, 10, 1, 0.8f, 1f)).GetComponent<Enemy>();
        prefabs.fastEnemy = SavePrefab(MakeEnemy<FastEnemy>("FastEnemy", p, "craft_racer", 1.15f, p.neonYellow,
            new Color(1f, 0.9f, 0.2f), 4.5f, 3, 8, 1, 0.6f, 0.9f)).GetComponent<Enemy>();
        prefabs.tankEnemy = SavePrefab(MakeEnemy<TankEnemy>("TankEnemy", p, "craft_cargoB", 2.1f, p.neonPurple, Purple,
            1.4f, 20, 25, 1, 1.2f, 1.3f)).GetComponent<Enemy>();
        prefabs.bossEnemy = SavePrefab(MakeEnemy<BossEnemy>("BossEnemy", p, "craft_miner", 3.4f, p.neonRed, Red,
            1.1f, 120, 100, 5, 1.8f, 2.4f)).GetComponent<Enemy>();

        prefabs.basicTower = SavePrefab(MakeTower<BasicTower>("BasicTower", p,
            new TowerLook { model = "turret_single", height = 1.3f, yaw = TowerYaw, accent = p.neonCyan, accentColor = Cyan, firePoint = new Vector3(0f, 0.75f, 0.75f) },
            basicShot, 50, 5f, 2f, 1, PlaceSoundPath, 0.3f)).GetComponent<Tower>();
        prefabs.heavyTower = SavePrefab(MakeTower<HeavyTower>("HeavyTower", p,
            new TowerLook { model = "turret_double", height = 1.6f, yaw = TowerYaw, accent = p.neonOrange, accentColor = Orange, firePoint = new Vector3(0f, 0.95f, 0.95f), baseSize = 1.5f },
            heavyShot, 120, 6f, 0.5f, 5, HeavyPlaceSoundPath, 0.4f)).GetComponent<Tower>();

        // Each new tower has its own place sound: a bright "ting" for slow, a punchy hit for area.
        GameObject slowTower = MakeTower<SlowTower>("SlowTower", p,
            new TowerLook { model = "satelliteDish_large", height = 1.7f, yaw = TowerYaw, accent = p.neonBlue, accentColor = Blue, firePoint = new Vector3(0f, 1.3f, 0.5f), orb = true },
            slowShot, 80, 4.5f, 1f, 1, SlowPlaceSoundPath, 0.3f);
        SetFloat(slowTower.GetComponent<SlowTower>(), "slowMultiplier", 0.5f);
        SetFloat(slowTower.GetComponent<SlowTower>(), "slowDuration", 2f);
        prefabs.slowTower = SavePrefab(slowTower).GetComponent<Tower>();
        prefabs.areaTower = SavePrefab(MakeTower<AreaTower>("AreaTower", p,
            new TowerLook { model = "rocket_baseA", height = 1.9f, yaw = TowerYaw, accent = p.neonRed, accentColor = Orange, firePoint = new Vector3(0f, 1.8f, 0.1f), baseSize = 1.5f },
            areaShot, 150, 7f, 0.4f, 3, AreaPlaceSoundPath, 0.45f)).GetComponent<Tower>();

        // The icons of the tower cards are pictures of the real tower models.
        CreateTowerIcons(prefabs);

        prefabs.deathEffect = deathEffect;
        prefabs.rewardText = rewardText;
        return prefabs;
    }

    static GameObject MakeExplosion(Material material)
    {
        GameObject root = new GameObject("AreaExplosion");
        GameObject shape = Primitive(PrimitiveType.Sphere, "Shape", root.transform, Vector3.zero, Vector3.one, material, false);
        shape.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ExplosionEffect effect = root.AddComponent<ExplosionEffect>();
        SetFloat(effect, "duration", 0.4f);
        return root;
    }

    static Prefabs ReloadPrefabs()
    {
        return new Prefabs
        {
            basicEnemy = LoadPrefab<Enemy>("BasicEnemy"),
            fastEnemy = LoadPrefab<Enemy>("FastEnemy"),
            tankEnemy = LoadPrefab<Enemy>("TankEnemy"),
            bossEnemy = LoadPrefab<Enemy>("BossEnemy"),
            armoredEnemy = LoadPrefab<Enemy>("ArmoredEnemy"),
            splitterEnemy = LoadPrefab<Enemy>("SplitterEnemy"),
            minionEnemy = LoadPrefab<Enemy>("MinionEnemy"),
            basicTower = LoadPrefab<Tower>("BasicTower"),
            heavyTower = LoadPrefab<Tower>("HeavyTower"),
            slowTower = LoadPrefab<Tower>("SlowTower"),
            areaTower = LoadPrefab<Tower>("AreaTower"),
            deathEffect = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/DeathEffect.prefab"),
            rewardText = LoadPrefab<FloatingText>("FloatingReward"),
            basicIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Tower_Basic.png"),
            heavyIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Tower_Heavy.png"),
            slowIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Tower_Slow.png"),
            areaIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/Tower_Area.png"),
        };
    }

    static T LoadPrefab<T>(string name) where T : Component
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + name + ".prefab");
        T component = asset != null ? asset.GetComponent<T>() : null;
        if (component == null)
            throw new Exception("Prefab '" + name + "' (" + typeof(T).Name + ") was not found in " + PrefabsFolder);
        return component;
    }

    static GameObject SavePrefab(GameObject sceneObject)
    {
        string path = PrefabsFolder + "/" + sceneObject.name + ".prefab";
        GameObject asset = PrefabUtility.SaveAsPrefabAsset(sceneObject, path);
        Object.DestroyImmediate(sceneObject);
        return asset;
    }

    // ---- projectiles and impact effects

    static GameObject MakeProjectile<T>(string name, float size, float speed, Material coreMaterial, Color glow, Palette p,
        string hitSoundPath, float hitVolume, GameObject impact) where T : Projectile
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.localScale = Vector3.one * size;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = coreMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.GetComponent<SphereCollider>().isTrigger = true;

        Rigidbody body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        // soft halo around the energy ball (the parent is scaled by "size", so this is size x 4.5 in the world)
        MakeGlowSprite("Glow", go.transform, Vector3.zero, 4.5f, GlowMaterial("FX_Proj_" + name, "circle_05", glow, 1.3f));

        TrailRenderer trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = p.trailAdd;
        trail.time = 0.22f;
        trail.startWidth = size * 1.1f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.05f;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(glow, Color.white, 0.4f), 0f), new GradientColorKey(glow, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        T projectile = go.AddComponent<T>();
        SetFloat(projectile, "speed", speed);
        SetRef(projectile, "hitSound", AssetDatabase.LoadAssetAtPath<AudioClip>(hitSoundPath));
        SetFloat(projectile, "hitVolume", hitVolume);
        SetRef(projectile, "impactEffect", impact);
        return go;
    }

    // Short burst of sparks and a flash where a shot lands.
    static GameObject MakeImpact(string name, Palette p, Color color, float strength)
    {
        GameObject root = new GameObject(name);
        MakeFx("Sparks", root.transform, Vector3.zero, p.glowSpark, new Fx
        {
            duration = 0.3f, lifetime = 0.35f, speedMin = 2f, speedMax = 5f * strength + 1f, sizeMin = 0.05f, sizeMax = 0.1f,
            count = Mathf.RoundToInt(8 + 6 * strength), startColor = Color.Lerp(color, Color.white, 0.5f), endColor = new Color(color.r, color.g, color.b, 0f),
            stretched = true, gravity = 0.6f, radius = 0.05f,
        });
        MakeFx("Flash", root.transform, Vector3.zero, p.glowStar, new Fx
        {
            duration = 0.2f, lifetime = 0.18f, speedMin = 0f, speedMax = 0f, sizeMin = 0.7f * strength, sizeMax = 0.9f * strength, count = 1,
            startColor = Color.Lerp(color, Color.white, 0.35f), sizeStart = 1f, sizeEnd = 0.3f,
        });
        return AddAutoDestroy(root, 1f);
    }

    // The explosion of the area tower: shock ring on the ground, sparks and a flash.
    static GameObject MakeAreaBlast(Palette p)
    {
        GameObject root = new GameObject("AreaBlast");
        MakeFx("Ring", root.transform, new Vector3(0f, 0.15f, 0f), p.glowRing, new Fx
        {
            duration = 0.5f, lifetime = 0.42f, speedMin = 0f, speedMax = 0f, sizeMin = 4.2f, sizeMax = 4.2f, count = 1, flat = true,
            startColor = new Color(1f, 0.6f, 0.2f), sizeStart = 0.15f, sizeEnd = 1f,
        });
        MakeFx("Sparks", root.transform, Vector3.zero, p.glowSpark, new Fx
        {
            duration = 0.4f, lifetime = 0.5f, speedMin = 3f, speedMax = 8f, sizeMin = 0.07f, sizeMax = 0.14f, count = 26,
            startColor = new Color(1f, 0.85f, 0.45f), endColor = new Color(1f, 0.3f, 0.1f, 0f), stretched = true, gravity = 1f, radius = 0.2f,
        });
        MakeFx("Flash", root.transform, new Vector3(0f, 0.4f, 0f), p.glowFlare, new Fx
        {
            duration = 0.3f, lifetime = 0.25f, speedMin = 0f, speedMax = 0f, sizeMin = 3.2f, sizeMax = 3.6f, count = 1,
            startColor = new Color(1f, 0.8f, 0.5f), sizeStart = 1f, sizeEnd = 0.4f,
        });
        return AddAutoDestroy(root, 1.2f);
    }

    // Small energy explosion when an enemy is destroyed: flash, sparks, a ring and glowing bits that float up.
    static GameObject MakeDeathEffect(Palette p)
    {
        GameObject root = new GameObject("DeathEffect");
        MakeFx("Flash", root.transform, Vector3.zero, p.glowFlare, new Fx
        {
            duration = 0.3f, lifetime = 0.28f, speedMin = 0f, speedMax = 0f, sizeMin = 2.2f, sizeMax = 2.6f, count = 1,
            startColor = new Color(0.8f, 0.95f, 1f), sizeStart = 1f, sizeEnd = 0.3f,
        });
        MakeFx("Sparks", root.transform, Vector3.zero, p.glowSpark, new Fx
        {
            duration = 0.4f, lifetime = 0.7f, speedMin = 3f, speedMax = 7f, sizeMin = 0.06f, sizeMax = 0.13f, count = 22,
            startColor = new Color(1f, 0.9f, 0.55f), endColor = new Color(1f, 0.35f, 0.15f, 0f), stretched = true, gravity = 0.8f, radius = 0.2f,
        });
        MakeFx("Ring", root.transform, new Vector3(0f, -0.35f, 0f), p.glowRing, new Fx
        {
            duration = 0.5f, lifetime = 0.45f, speedMin = 0f, speedMax = 0f, sizeMin = 3f, sizeMax = 3f, count = 1, flat = true,
            startColor = new Color(0.4f, 0.9f, 1f), sizeStart = 0.2f, sizeEnd = 1f,
        });
        MakeFx("Motes", root.transform, Vector3.zero, p.glowSoft, new Fx
        {
            duration = 0.5f, lifetime = 1.1f, speedMin = 0.4f, speedMax = 1.6f, sizeMin = 0.12f, sizeMax = 0.28f, count = 14,
            startColor = new Color(0.4f, 0.85f, 1f), endColor = new Color(0.6f, 0.3f, 1f, 0f), gravity = -0.35f, radius = 0.35f,
        });
        return AddAutoDestroy(root, 1.6f);
    }

    // Floating "+$10" text in the world (TextMeshPro 3D).
    static GameObject MakeRewardText()
    {
        GameObject go = new GameObject("FloatingReward");
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.font = uiFont != null ? uiFont : TMP_Settings.defaultFontAsset;
        text.fontSize = 6f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = Gold;
        text.text = "+$10";
        text.rectTransform.sizeDelta = new Vector2(8f, 2f);
        FloatingText floating = go.AddComponent<FloatingText>();
        SetRef(floating, "label", text);
        return go;
    }

    // ---- enemies

    static GameObject MakeEnemy<T>(string name, Palette p, string model, float shipSize, Material accent, Color accentColor,
        float speed, int health, int reward, int baseDamage, float colliderSize, float barWidth) where T : Enemy
    {
        GameObject root = new GameObject(name);

        Rigidbody body = root.AddComponent<Rigidbody>(); // needed so tower range triggers notice the enemy
        body.isKinematic = true;
        body.useGravity = false;

        // The collider the towers and projectiles hit: an invisible cube (no renderer).
        GameObject hitBox = Primitive(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, colliderSize / 2f + 0.1f, 0f),
            Vector3.one * colliderSize, p.black, true);
        Object.DestroyImmediate(hitBox.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(hitBox.GetComponent<MeshFilter>());

        float hover = 0.45f + shipSize * 0.1f;
        GameObject ship = AddModelFit(SciFiFolder + "/" + model + ".fbx", root.transform, new Vector3(0f, hover, 0f), shipSize,
            Fit.Footprint, ShipYaw, ThemeMap(p, accent), "Ship");
        if (ship != null)
        {
            RemoveColliders(ship);
            ship.AddComponent<Bobbing>();
            MakeGlowSprite("EngineGlow", ship.transform, new Vector3(0f, shipSize * 0.22f, -shipSize * 0.5f), shipSize * 1.1f,
                GlowMaterial("FX_Engine_" + name, "circle_05", accentColor, 1.4f));
        }

        // energy trail behind the ship
        GameObject trailObject = new GameObject("Trail");
        trailObject.transform.SetParent(root.transform, false);
        trailObject.transform.localPosition = new Vector3(0f, hover + shipSize * 0.2f, -shipSize * 0.5f);
        TrailRenderer trail = trailObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = p.trailAdd;
        trail.time = 0.45f;
        trail.startWidth = shipSize * 0.3f;
        trail.endWidth = 0f;
        trail.minVertexDistance = 0.1f;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(accentColor, 0f), new GradientColorKey(accentColor * 0.6f, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = gradient;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // health bar (only visible after the enemy took damage)
        GameObject barObject = new GameObject("HealthBar");
        barObject.transform.SetParent(root.transform, false);
        GameObject barRoot = new GameObject("Bar");
        barRoot.transform.SetParent(barObject.transform, false);
        float barHeight = 0.15f;
        GameObject back = MakeQuad("Back", barRoot.transform, p.barBack, new Vector3(barWidth + 0.08f, barHeight + 0.08f, 1f));
        GameObject fill = MakeQuad("Fill", barRoot.transform, p.barFill, new Vector3(barWidth, barHeight, 1f));
        fill.transform.localPosition = new Vector3(0f, 0f, -0.001f);
        EnemyHealthBar bar = barObject.AddComponent<EnemyHealthBar>();
        SetRef(bar, "root", barRoot.transform);
        SetRef(bar, "fill", fill.transform);
        SetRef(bar, "fillRenderer", fill.GetComponent<Renderer>());
        SetFloat(bar, "width", barWidth);
        SetFloat(bar, "height", barHeight);
        SetFloat(bar, "heightAboveEnemy", hover + shipSize * 0.75f + 0.5f);

        T enemy = root.AddComponent<T>();
        SetFloat(enemy, "speed", speed);
        SetInt(enemy, "maxHealth", health);
        SetInt(enemy, "reward", reward);
        SetInt(enemy, "baseDamage", baseDamage);
        return root;
    }

    static GameObject MakeQuad(string name, Transform parent, Material material, Vector3 scale)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(parent, false);
        quad.transform.localScale = scale;
        MeshRenderer r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return quad;
    }

    // ---- towers

    // Tower = base + rotating head (with the weapon model on it). The root has the range trigger.
    static GameObject MakeTower<T>(string name, Palette p, TowerLook look, Projectile shot, int cost, float range,
        float fireRate, int damage, string placeSoundPath, float placeVolume) where T : Tower
    {
        GameObject root = new GameObject(name);
        SphereCollider rangeTrigger = root.AddComponent<SphereCollider>();
        rangeTrigger.isTrigger = true;
        rangeTrigger.radius = range;

        // everything that can be animated (grow when built) lives under "Visual", the range stays untouched
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        GameObject baseDisc = Primitive(PrimitiveType.Cylinder, "Base", visual.transform, new Vector3(0f, 0.09f, 0f),
            new Vector3(look.baseSize, 0.09f, look.baseSize), p.hullDark, false);
        GameObject baseRing = Primitive(PrimitiveType.Cylinder, "BaseRing", visual.transform, new Vector3(0f, 0.05f, 0f),
            new Vector3(look.baseSize + 0.14f, 0.03f, look.baseSize + 0.14f), look.accent, false);

        // Higher levels get more glowing pylons and a spinning energy ring (TowerEffects switches them on).
        // The glow tips are single-material renderers, so the effect script can make them brighter per level.
        System.Collections.Generic.List<Object> glowParts = new System.Collections.Generic.List<Object>();
        glowParts.Add(baseRing.GetComponent<Renderer>());

        GameObject level2 = new GameObject("Level2");
        level2.transform.SetParent(visual.transform, false);
        GameObject level3 = new GameObject("Level3");
        level3.transform.SetParent(visual.transform, false);
        float pylonRadius = look.baseSize * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
            Transform parentLevel = i < 2 ? level2.transform : level3.transform;
            float height = i < 2 ? 0.55f : 0.8f;
            Vector3 pos = new Vector3(Mathf.Cos(angle) * pylonRadius, 0.18f, Mathf.Sin(angle) * pylonRadius);
            Primitive(PrimitiveType.Cube, "Pylon" + i, parentLevel, pos + Vector3.up * (height / 2f), new Vector3(0.1f, height, 0.1f), p.hull, false);
            GameObject tip = Primitive(PrimitiveType.Sphere, "PylonTip" + i, parentLevel, pos + Vector3.up * height, Vector3.one * 0.17f, look.accent, false);
            MakeGlowSprite("Glow", tip.transform, Vector3.zero, 5f, GlowMaterial("FX_Tip_" + name, "circle_05", look.accentColor, 1f));
            glowParts.Add(tip.GetComponent<Renderer>());
        }
        GameObject haloRing = AddModelFit(SciFiFolder + "/pipe_ring.fbx", level3.transform, new Vector3(0f, 0.4f, 0f), look.baseSize * 1.05f,
            Fit.Largest, 0f, ThemeMap(p, look.accent), "EnergyRing", true);
        if (haloRing != null)
        {
            RemoveColliders(haloRing);
            Spin ringSpin = haloRing.AddComponent<Spin>();
            SetProperty(ringSpin, "degreesPerSecond", prop => prop.vector3Value = new Vector3(0f, 70f, 0f));
        }

        GameObject head = new GameObject("Head");
        head.transform.SetParent(visual.transform, false);
        head.transform.localPosition = new Vector3(0f, 0.18f, 0f);

        GameObject weapon = AddModelFit(SciFiFolder + "/" + look.model + ".fbx", head.transform, Vector3.zero, look.height,
            Fit.Height, look.yaw, ThemeMap(p, look.accent), "Weapon");
        if (weapon != null) RemoveColliders(weapon);

        if (look.orb)
        {
            // energy orb in front of the dish
            GameObject orb = Primitive(PrimitiveType.Sphere, "Orb", head.transform, look.firePoint + new Vector3(0f, 0f, -0.05f),
                Vector3.one * 0.3f, look.accent, false);
            MakeGlowSprite("OrbGlow", orb.transform, Vector3.zero, 4f, GlowMaterial("FX_Orb_" + name, "circle_05", look.accentColor, 1.2f));
            orb.AddComponent<Pulse>();
        }

        GameObject firePoint = new GameObject("FirePoint");
        firePoint.transform.SetParent(head.transform, false);
        firePoint.transform.localPosition = look.firePoint;

        // muzzle flash (on the barrel), place and upgrade bursts (on the ground)
        ParticleSystem flash = MakeFx("MuzzleFlash", firePoint.transform, Vector3.zero, p.glowMuzzle, new Fx
        {
            duration = 0.2f, lifetime = 0.14f, speedMin = 0f, speedMax = 0f, sizeMin = 0.9f, sizeMax = 1.2f, count = 1,
            startColor = Color.Lerp(look.accentColor, Color.white, 0.45f), sizeStart = 1f, sizeEnd = 0.4f, playOnAwake = false,
        });
        MakeFx("MuzzleSparks", firePoint.transform, Vector3.zero, p.glowSpark, new Fx
        {
            duration = 0.2f, lifetime = 0.25f, speedMin = 3f, speedMax = 6f, sizeMin = 0.04f, sizeMax = 0.07f, count = 4,
            startColor = Color.Lerp(look.accentColor, Color.white, 0.5f), endColor = new Color(look.accentColor.r, look.accentColor.g, look.accentColor.b, 0f),
            stretched = true, shape = ParticleSystemShapeType.Cone, coneAngle = 14f, radius = 0.03f, playOnAwake = false,
        });
        // the sparks go along the barrel (+Z of the fire point), the cone shape does that by itself

        ParticleSystem placeBurst = MakeFx("PlaceBurst", visual.transform, new Vector3(0f, 0.1f, 0f), p.glowRing, new Fx
        {
            duration = 0.6f, lifetime = 0.5f, speedMin = 0f, speedMax = 0f, sizeMin = 3.4f, sizeMax = 3.4f, count = 1, flat = true,
            startColor = look.accentColor, sizeStart = 0.2f, sizeEnd = 1f, playOnAwake = false,
        });
        ParticleSystem upgradeBurst = MakeFx("UpgradeBurst", visual.transform, new Vector3(0f, 0.15f, 0f), p.glowRing, new Fx
        {
            duration = 0.8f, lifetime = 0.7f, speedMin = 0f, speedMax = 0f, sizeMin = 4.6f, sizeMax = 4.6f, count = 1, flat = true,
            startColor = Gold, sizeStart = 0.2f, sizeEnd = 1f, playOnAwake = false,
        });
        ParticleSystem upgradeMotes = MakeFx("UpgradeMotes", upgradeBurst.transform, Vector3.zero, p.glowSoft, new Fx
        {
            duration = 0.8f, lifetime = 0.9f, speedMin = 1f, speedMax = 2.6f, sizeMin = 0.12f, sizeMax = 0.24f, count = 26,
            startColor = Gold, endColor = new Color(1f, 0.5f, 0.2f, 0f), gravity = -0.3f, shape = ParticleSystemShapeType.Cone,
            coneAngle = 28f, radius = 0.7f, playOnAwake = false,
        });
        upgradeMotes.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        TowerEffects effects = root.AddComponent<TowerEffects>();
        SetRef(effects, "visualRoot", visual.transform);
        SetRef(effects, "head", head.transform);
        SetRef(effects, "muzzleFlash", flash);
        SetRef(effects, "placeBurst", placeBurst);
        SetRef(effects, "upgradeBurst", upgradeBurst);
        // Only parts with a single material here: the glow boost is set per renderer.
        SetRefs(effects, "glowRenderers", glowParts.ToArray());
        SetRefs(effects, "levelParts", new Object[] { level2, level3 });

        T tower = root.AddComponent<T>();
        SetInt(tower, "cost", cost);
        SetFloat(tower, "range", range);
        SetFloat(tower, "fireRate", fireRate);
        SetInt(tower, "damage", damage);
        SetRef(tower, "head", head.transform);
        SetRef(tower, "firePoint", firePoint.transform);
        SetRef(tower, "projectilePrefab", shot);
        SetRef(tower, "placeSound", AssetDatabase.LoadAssetAtPath<AudioClip>(placeSoundPath));
        SetFloat(tower, "placeVolume", placeVolume);
        return root;
    }

    // ---- tower icons: a picture of each tower prefab, saved as a PNG sprite for the cards

    static void CreateTowerIcons(Prefabs prefabs)
    {
        RenderIcon(prefabs.basicTower.gameObject, IconFolder + "/Tower_Basic.png");
        RenderIcon(prefabs.heavyTower.gameObject, IconFolder + "/Tower_Heavy.png");
        RenderIcon(prefabs.slowTower.gameObject, IconFolder + "/Tower_Slow.png");
        RenderIcon(prefabs.areaTower.gameObject, IconFolder + "/Tower_Area.png");
    }

    static void RenderIcon(GameObject prefab, string assetPath)
    {
        const int size = 256;
        Vector3 origin = new Vector3(3000f, 0f, 3000f);
        GameObject instance = Object.Instantiate(prefab, origin, Quaternion.identity);
        foreach (string levelName in new[] { "Level2", "Level3" })
        {
            Transform part = instance.transform.Find("Visual/" + levelName);
            if (part != null) part.gameObject.SetActive(false);
        }
        Bounds bounds = CombinedBounds(instance);

        GameObject lightObject = new GameObject("IconLight");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.color = new Color(0.9f, 0.95f, 1f);
        lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        GameObject camObject = new GameObject("IconCamera");
        Camera cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.orthographic = true;
        Vector3 direction = new Vector3(0.55f, 0.55f, -1f).normalized;
        cam.transform.position = bounds.center + direction * 20f;
        cam.transform.LookAt(bounds.center);
        cam.orthographicSize = Mathf.Max(bounds.extents.y * 1.15f, bounds.extents.x * 1.1f, 0.6f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 60f;

        RenderTexture rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;

        File.WriteAllBytes(assetPath, tex.EncodeToPNG());

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(lightObject);
        Object.DestroyImmediate(instance);

        AssetDatabase.ImportAsset(assetPath);
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }

    // ------------------------------------------------------------------ scene look: light, fog, sky

    static Material SkyMaterial()
    {
        Shader shader = Shader.Find("Skybox/Procedural");
        if (shader == null) return null;
        Material m = new Material(shader) { name = "SF_Sky" };
        if (m.HasProperty("_SkyTint")) m.SetColor("_SkyTint", new Color(0.25f, 0.35f, 0.7f));
        if (m.HasProperty("_GroundColor")) m.SetColor("_GroundColor", new Color(0.08f, 0.09f, 0.16f));
        if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", 0.8f);
        if (m.HasProperty("_SunSize")) m.SetFloat("_SunSize", 0f);
        if (m.HasProperty("_AtmosphereThickness")) m.SetFloat("_AtmosphereThickness", 0.9f);
        return SaveMaterial(m);
    }

    // Dark blue sci-fi night: low ambient, light fog, one cool main light and weaker coloured fill lights.
    static void SetupAtmosphere(Scene scene, Camera cam, Transform lightParent)
    {
        Color fog = new Color(0.035f, 0.05f, 0.10f);
        RenderSettings.skybox = SkyMaterial();       // only used for reflections on the metal, the camera shows a flat colour
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.17f, 0.21f, 0.34f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fog;
        RenderSettings.fogDensity = 0.011f;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = fog;

        Light sun = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Light l in root.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional) sun = l;
        if (sun == null)
        {
            GameObject sunObject = new GameObject("Directional Light");
            sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        sun.name = "Main Light";
        sun.color = new Color(0.72f, 0.82f, 1f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        sun.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

        GameObject fill = new GameObject("Fill Light");
        fill.transform.SetParent(lightParent, false);
        fill.transform.rotation = Quaternion.Euler(30f, 150f, 0f);
        Light fillLight = fill.AddComponent<Light>();
        fillLight.type = LightType.Directional;
        fillLight.color = new Color(0.55f, 0.3f, 0.9f);
        fillLight.intensity = 0.35f;
        fillLight.shadows = LightShadows.None;

        // coloured accents spread over the arena (a few real point lights, the rest is glow sprites)
        AddPointLight("Light Cyan", lightParent, new Vector3(-8f, 4f, 2f), Cyan, 14f, 1.3f);
        AddPointLight("Light Purple", lightParent, new Vector3(8f, 4f, -1f), Purple, 14f, 1.2f);
        AddPointLight("Light Orange", lightParent, new Vector3(0f, 3f, -11f), Orange, 10f, 0.9f);
    }

    // ------------------------------------------------------------------ arena: ground, path, pads, decorations

    static float DistanceToPath(Vector2 point)
    {
        float best = float.MaxValue;
        for (int i = 1; i < PathPoints.Length; i++)
        {
            Vector2 a = new Vector2(PathPoints[i - 1].x, PathPoints[i - 1].z);
            Vector2 b = new Vector2(PathPoints[i].x, PathPoints[i].z);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(point, a + ab * t));
        }
        return best;
    }

    static float DistanceToSpots(Vector2 point)
    {
        float best = float.MaxValue;
        foreach (Vector2 s in BuildSpotPositions) best = Mathf.Min(best, Vector2.Distance(point, s));
        return best;
    }

    static void SetLayout(MapLayout layout)
    {
        PathPoints = layout.path;
        BuildSpotPositions = layout.spots;
        Vector3 lastLeg = (PathPoints[PathPoints.Length - 1] - PathPoints[PathPoints.Length - 2]).normalized;
        BasePosition = PathPoints[PathPoints.Length - 1] + lastLeg * 1.5f;   // right after the last waypoint
        BasePosition2D = new Vector2(BasePosition.x, BasePosition.z);
    }

    static Vector3 BasePosition;

    // Ground, arena platform, glowing rim, the path and all decoration. Only visuals, no gameplay.
    static Transform BuildArenaVisuals(Palette p, MapLayout layout)
    {
        GameObject map = new GameObject("Map");

        Primitive(PrimitiveType.Plane, "Ground", map.transform, new Vector3(0f, -0.7f, 0f), new Vector3(12f, 1f, 12f), p.ground, false);
        Primitive(PrimitiveType.Cube, "Arena", map.transform, new Vector3(0f, -0.2f, 0f), new Vector3(34f, 0.4f, 24f), p.arena, false);

        // glowing edge of the platform
        Primitive(PrimitiveType.Cube, "RimBack", map.transform, new Vector3(0f, 0.01f, 11.9f), new Vector3(34f, 0.06f, 0.2f), p.rim, false);
        Primitive(PrimitiveType.Cube, "RimFront", map.transform, new Vector3(0f, 0.01f, -11.9f), new Vector3(34f, 0.06f, 0.2f), p.rim, false);
        Primitive(PrimitiveType.Cube, "RimLeft", map.transform, new Vector3(-16.9f, 0.01f, 0f), new Vector3(0.2f, 0.06f, 24f), p.rim, false);
        Primitive(PrimitiveType.Cube, "RimRight", map.transform, new Vector3(16.9f, 0.01f, 0f), new Vector3(0.2f, 0.06f, 24f), p.rim, false);

        // The path: a wider glowing slab below and a dark energy-flow slab on top of it. The enemies still
        // follow the waypoints, this is only what you see.
        GameObject tiles = new GameObject("PathTiles");
        tiles.transform.SetParent(map.transform, false);
        for (int i = 1; i < PathPoints.Length; i++)
        {
            Vector3 a = PathPoints[i - 1];
            Vector3 b = PathPoints[i];
            Vector3 center = (a + b) / 2f;
            Primitive(PrimitiveType.Cube, "PathEdge " + i, tiles.transform, center + Vector3.down * 0.03f,
                new Vector3(Mathf.Abs(b.x - a.x) + PathWidth + 0.45f, 0.1f, Mathf.Abs(b.z - a.z) + PathWidth + 0.45f), p.pathEdge, false);
            Primitive(PrimitiveType.Cube, "PathTile " + i, tiles.transform, center,
                new Vector3(Mathf.Abs(b.x - a.x) + PathWidth, 0.1f, Mathf.Abs(b.z - a.z) + PathWidth), p.path, false);
        }

        AddDecorations(map.transform, p);
        AddMotes(map.transform, p);
        return map.transform;
    }

    static GameObject Deco(Transform parent, string folder, string file, float x, float z, float size, float yaw,
        Palette p, Fit fit = Fit.Largest, Material accent = null, bool station = false)
    {
        Func<string, Material> mapper = station ? (Func<string, Material>)(n => p.station) : ThemeMap(p, accent != null ? accent : p.neonCyan);
        GameObject go = AddModelFit(folder + "/" + file + ".fbx", parent, new Vector3(x, 0f, z), size, fit, yaw, mapper, file);
        if (go != null) RemoveColliders(go);
        return go;
    }

    static void AddDecorations(Transform map, Palette p)
    {
        GameObject root = new GameObject("Decorations");
        root.transform.SetParent(map, false);
        Transform t = root.transform;

        // ---- big structures around the arena (the back and the sides are what the camera sees)
        Deco(t, SciFiFolder, "hangar_largeA", -11f, 16.5f, 8f, 180f, p, Fit.Footprint, p.neonBlue);
        Deco(t, SciFiFolder, "hangar_smallA", 1f, 17.5f, 6f, 180f, p, Fit.Footprint, p.neonCyan);
        Deco(t, SciFiFolder, "hangar_roundA", 12f, 16.5f, 6.5f, 180f, p, Fit.Footprint, p.neonPurple);
        Deco(t, SciFiFolder, "machine_generatorLarge", -20.5f, 8f, 3.4f, 90f, p, Fit.Footprint, p.neonOrange);
        Deco(t, SciFiFolder, "satelliteDish_detailed", -21f, 1f, 4f, 90f, p, Fit.Largest, p.neonCyan);
        Deco(t, SciFiFolder, "machine_wireless", -20.5f, -6f, 3f, 90f, p, Fit.Footprint, p.neonBlue);
        Deco(t, SciFiFolder, "rocket_baseA", 24f, 6f, 5f, 0f, p, Fit.Height, p.neonOrange);
        Deco(t, SciFiFolder, "machine_generatorLarge", 20.5f, -3f, 3.4f, -90f, p, Fit.Footprint, p.neonPurple);
        Deco(t, SciFiFolder, "satelliteDish_large", 21f, 12f, 4f, -90f, p, Fit.Largest, p.neonCyan);
        Deco(t, SciFiFolder, "hangar_smallA", 22f, -9.5f, 5f, -90f, p, Fit.Footprint, p.neonBlue);
        Deco(t, SciFiFolder, "hangar_smallA", -22f, -12f, 5f, 90f, p, Fit.Footprint, p.neonPurple);

        // crystals and rocks, with a soft glow
        MakeCrystalCluster(t, p, new Vector3(-19f, 0f, -9.5f), 3.2f, 20f);
        MakeCrystalCluster(t, p, new Vector3(19f, 0f, 9.5f), 3.6f, 140f);
        MakeCrystalCluster(t, p, new Vector3(-6f, 0f, 14.5f), 2.4f, 70f);
        Deco(t, SciFiFolder, "rock_largeA", 24f, 0f, 4f, 30f, p);
        Deco(t, SciFiFolder, "rock_largeB", -25f, 12f, 4.5f, 200f, p);
        Deco(t, SciFiFolder, "rock_largeA", 26f, 14f, 5f, 110f, p);
        Deco(t, SciFiFolder, "rock_largeB", -26f, -3f, 4.5f, 300f, p);
        Deco(t, SciFiFolder, "rocks_smallA", 18f, -14f, 2.4f, 10f, p);
        Deco(t, SciFiFolder, "rocks_smallB", -14f, -15f, 2.4f, 80f, p);
        Deco(t, SciFiFolder, "rock_largeA", 3f, -17f, 4f, 150f, p);

        // antennas with a blinking beacon on top
        MakeAntenna(t, p, new Vector3(-17.8f, 0f, 11f), 6.5f);
        MakeAntenna(t, p, new Vector3(17.8f, 0f, 11f), 7.5f);
        MakeAntenna(t, p, new Vector3(0f, 0f, 12.8f), 8f);

        // ---- smaller props on the platform itself (only where they do not touch the path or the build spots)
        string[] smallModels = { "rock_crystals", "rocks_smallA", "rocks_smallB", "barrels", "machine_barrel", "machine_wireless" };
        System.Random random = new System.Random(320);
        int placed = 0;
        for (int attempt = 0; attempt < 400 && placed < 22; attempt++)
        {
            float x = (float)(random.NextDouble() * 31f - 15.5f);
            float z = (float)(random.NextDouble() * 21f - 10.5f);
            Vector2 point = new Vector2(x, z);
            if (DistanceToPath(point) < 2.7f) continue;
            if (DistanceToSpots(point) < 2.5f) continue;
            if (Vector2.Distance(point, BasePosition2D) < 4f) continue;
            if (Vector2.Distance(point, new Vector2(PathPoints[0].x, PathPoints[0].z)) < 4f) continue;

            string model = smallModels[random.Next(smallModels.Length)];
            float yaw = (float)(random.NextDouble() * 360f);
            float size = model == "barrels" ? 1.0f : model == "machine_barrel" ? 1.2f : model == "machine_wireless" ? 1.3f : 0.9f;
            Material accent = placed % 3 == 0 ? p.neonOrange : placed % 3 == 1 ? p.neonCyan : p.neonPurple;
            if (Deco(t, SciFiFolder, model, x, z, size, yaw, p, Fit.Largest, accent) == null) break;
            placed++;
        }

        // ---- lamp posts along the road
        int lamps = 0;
        for (int i = 1; i < PathPoints.Length; i++)
        {
            Vector3 a = PathPoints[i - 1];
            Vector3 b = PathPoints[i];
            Vector3 dir = (b - a).normalized;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            for (int k = 1; k <= 2; k++)
            {
                Vector3 pos = Vector3.Lerp(a, b, k / 3f) + side * ((lamps % 2 == 0 ? 1f : -1f) * 1.5f);
                Vector2 point = new Vector2(pos.x, pos.z);
                if (DistanceToPath(point) < 1.35f || DistanceToSpots(point) < 1.9f) { lamps++; continue; }
                if (Mathf.Abs(pos.x) > 16f || Mathf.Abs(pos.z) > 11.2f) { lamps++; continue; }
                MakeLamp(t, p, pos, lamps % 2 == 0 ? Cyan : Purple, lamps % 2 == 0 ? p.neonCyan : p.neonPurple);
                lamps++;
            }
        }
    }

    static void MakeCrystalCluster(Transform parent, Palette p, Vector3 position, float size, float yaw)
    {
        GameObject cluster = new GameObject("Crystals");
        cluster.transform.SetParent(parent, false);
        cluster.transform.localPosition = position;
        GameObject big = Deco(cluster.transform, SciFiFolder, "rock_crystalsLargeA", 0f, 0f, size, yaw, p);
        Deco(cluster.transform, SciFiFolder, "rock_crystals", size * 0.55f, size * 0.25f, size * 0.55f, yaw + 40f, p);
        Deco(cluster.transform, SciFiFolder, "rock_crystalsLargeB", -size * 0.5f, -size * 0.2f, size * 0.7f, yaw + 100f, p);
        MakeGlowSprite("Glow", cluster.transform, new Vector3(0f, size * 0.45f, 0f), size * 2.4f,
            GlowMaterial("FX_CrystalGlow", "circle_05", new Color(0.65f, 0.35f, 1f), 0.7f));
        AddPointLight("CrystalLight", cluster.transform, new Vector3(0f, size * 0.6f, 0f), new Color(0.65f, 0.35f, 1f), size * 3.5f, 0.8f);
        if (big == null) Debug.LogWarning("[SE320] Crystal models missing.");
    }

    static void MakeAntenna(Transform parent, Palette p, Vector3 position, float height)
    {
        GameObject antenna = Deco(parent, SciFiFolder, "chimney_detailed", position.x, position.z, height, 0f, p, Fit.Height, p.neonCyan);
        if (antenna == null) return;
        GameObject beacon = MakeGlowSprite("Beacon", antenna.transform, new Vector3(0f, height + 0.15f, 0f), 1.6f,
            GlowMaterial("FX_Beacon", "circle_05", Red, 1.3f));
        Pulse pulse = beacon.AddComponent<Pulse>();
        SetFloat(pulse, "speed", 1.6f);
        SetFloat(pulse, "scaleAmount", 0.35f);
        Primitive(PrimitiveType.Sphere, "BeaconCore", antenna.transform, new Vector3(0f, height + 0.15f, 0f), Vector3.one * 0.22f, p.neonRed, false);
    }

    static void MakeLamp(Transform parent, Palette p, Vector3 position, Color glow, Material neon)
    {
        GameObject lamp = new GameObject("Lamp");
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = position;
        Primitive(PrimitiveType.Cylinder, "Pole", lamp.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 0.5f, 0.09f), p.hullDark, false);
        Primitive(PrimitiveType.Sphere, "Lamp", lamp.transform, new Vector3(0f, 1.08f, 0f), Vector3.one * 0.22f, neon, false);
        MakeGlowSprite("Halo", lamp.transform, new Vector3(0f, 1.08f, 0f), 1.5f, GlowMaterial("FX_Lamp_" + ColorName(glow), "circle_05", glow, 0.9f));
    }

    static string ColorName(Color c)
    {
        return c == Cyan ? "Cyan" : c == Purple ? "Purple" : "Other";
    }

    // slow floating energy dust over the arena
    static void AddMotes(Transform parent, Palette p)
    {
        ParticleSystem motes = MakeFx("Motes", parent, new Vector3(0f, 0.2f, 0f), p.glowSoft, new Fx
        {
            duration = 5f, loop = true, rate = 6f, lifetime = 9f, speedMin = 0.15f, speedMax = 0.45f, sizeMin = 0.08f, sizeMax = 0.2f,
            startColor = new Color(0.45f, 0.85f, 1f, 0.75f), endColor = new Color(0.7f, 0.4f, 1f, 0f),
            shape = ParticleSystemShapeType.Box, boxSize = new Vector3(40f, 28f, 5f), sizeStart = 0.6f, sizeEnd = 1f,
        });
        motes.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem.MainModule main = motes.main;
        main.prewarm = true;
        main.maxParticles = 120;
    }

    // Spawn gate at the start of the path.
    static void AddSpawnGate(Transform parent, Palette p)
    {
        Vector3 start = PathPoints[0];
        Vector3 direction = (PathPoints[1] - PathPoints[0]).normalized;
        GameObject gate = new GameObject("SpawnGate");
        gate.transform.SetParent(parent, false);
        gate.transform.position = start - direction * 1.6f;
        gate.transform.rotation = Quaternion.LookRotation(direction);

        GameObject model = AddModelFit(SciFiFolder + "/gate_complex.fbx", gate.transform, Vector3.zero, 5.2f, Fit.Largest, 0f,
            ThemeMap(p, p.neonRed), "Gate");
        if (model != null) RemoveColliders(model);
        AddPointLight("SpawnLight", gate.transform, new Vector3(0f, 2.5f, 1.5f), Red, 9f, 1.6f);
        MakeGlowSprite("SpawnGlow", gate.transform, new Vector3(0f, 1.2f, 1.2f), 4.5f, GlowMaterial("FX_SpawnGlow", "circle_05", Red, 1.1f));
    }

    // The player's base: a glowing reactor on a platform with two spinning rings. Returns the object.
    static GameObject MakeReactor(Transform parent, Palette p, string name)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = BasePosition;

        Primitive(PrimitiveType.Cylinder, "Platform", root.transform, new Vector3(0f, 0.14f, 0f), new Vector3(3.3f, 0.14f, 3.3f), p.hullDark, false);
        Primitive(PrimitiveType.Cylinder, "PlatformRing", root.transform, new Vector3(0f, 0.1f, 0f), new Vector3(3.55f, 0.1f, 3.55f), p.neonBlue, false);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f * Mathf.Deg2Rad;
            Primitive(PrimitiveType.Cube, "Pylon" + i, root.transform, new Vector3(Mathf.Cos(angle) * 1.35f, 0.7f, Mathf.Sin(angle) * 1.35f),
                new Vector3(0.14f, 1.1f, 0.14f), p.hull, false);
            Primitive(PrimitiveType.Sphere, "PylonTip" + i, root.transform, new Vector3(Mathf.Cos(angle) * 1.35f, 1.3f, Mathf.Sin(angle) * 1.35f),
                Vector3.one * 0.2f, p.neonCyan, false);
        }

        GameObject core = Primitive(PrimitiveType.Sphere, "Core", root.transform, new Vector3(0f, 1.5f, 0f), Vector3.one * 1.05f, p.coreGlow, false);
        MakeGlowSprite("CoreGlow", root.transform, new Vector3(0f, 1.5f, 0f), 4.8f, GlowMaterial("FX_CoreGlow", "circle_05", Blue, 1.4f));
        Light coreLight = AddPointLight("CoreLight", root.transform, new Vector3(0f, 1.6f, 0f), new Color(0.35f, 0.7f, 1f), 12f, 1.8f);
        Pulse pulse = core.AddComponent<Pulse>();
        SetRef(pulse, "pulsingLight", coreLight);
        SetFloat(pulse, "speed", 2.2f);

        for (int i = 0; i < 2; i++)
        {
            GameObject ring = AddModelFit(SciFiFolder + "/pipe_ring.fbx", root.transform, new Vector3(0f, 1.5f, 0f), 2.3f, Fit.Largest, 0f,
                ThemeMap(p, p.neonCyan), "Ring" + i, true);
            if (ring == null) continue;
            RemoveColliders(ring);
            ring.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : 65f, 0f, i == 0 ? 0f : 25f);
            Spin spin = ring.AddComponent<Spin>();
            SetProperty(spin, "degreesPerSecond", prop => prop.vector3Value = new Vector3(0f, i == 0 ? 55f : -80f, 0f));
        }
        return root;
    }

    // One build spot. In the game it has the click collider and the BuildSpot script, in the menu only the look.
    static GameObject MakePad(Transform parent, Palette p, Vector2 xz, int index, int layer, bool interactive)
    {
        GameObject root = new GameObject("BuildSpot " + index);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(xz.x, 0.1f, xz.y);

        if (interactive)
        {
            root.layer = layer;
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(1.8f, 0.2f, 1.8f);
            root.AddComponent<BuildSpot>();
        }

        Primitive(PrimitiveType.Cylinder, "PadRing", root.transform, new Vector3(0f, -0.03f, 0f), new Vector3(1.85f, 0.06f, 1.85f), p.padRing, false);
        Primitive(PrimitiveType.Cylinder, "Pad", root.transform, new Vector3(0f, 0f, 0f), new Vector3(1.65f, 0.09f, 1.65f), p.padDark, false);
        for (int i = 0; i < 4; i++)
        {
            float sx = (i % 2 == 0 ? 1f : -1f) * 0.85f;
            float sz = (i < 2 ? 1f : -1f) * 0.85f;
            Primitive(PrimitiveType.Cube, "Corner" + i, root.transform, new Vector3(sx, 0.0f, sz), new Vector3(0.14f, 0.2f, 0.14f), p.padRing, false);
        }
        GameObject halo = MakeGlowSprite("Halo", root.transform, new Vector3(0f, -0.06f, 0f), 3.4f,
            GlowMaterial("FX_PadGlow", "circle_05", Cyan, 0.55f), false);
        halo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return root;
    }

    // ------------------------------------------------------------------ main menu scene

    static void BuildMenuScene(Palette p)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Prefabs prefabs = ReloadPrefabs();   // the objects from CreatePrefabs are gone after NewScene, see BuildGameScene
        SetLayout(Map1);

        Camera cam = MainCamera(scene);
        cam.transform.position = new Vector3(-9f, 11f, -25f);
        cam.transform.LookAt(new Vector3(-9f, 0.5f, -1f));
        cam.fieldOfView = 50f;
        MenuCameraOrbit orbit = cam.gameObject.AddComponent<MenuCameraOrbit>();
        SetProperty(orbit, "lookTarget", prop => prop.vector3Value = new Vector3(-9f, 0.5f, -1f));

        GameObject lights = new GameObject("Lights");
        SetupAtmosphere(scene, cam, lights.transform);

        Transform map = BuildArenaVisuals(p, Map1);
        AddSpawnGate(map, p);
        MakeReactor(map, p, "Reactor");

        // build spots, a few with towers on them (the towers are plain copies: no scripts, they only look good)
        Tower[] showTowers = { prefabs.heavyTower, prefabs.basicTower, prefabs.areaTower, prefabs.slowTower, prefabs.basicTower, prefabs.heavyTower };
        int[] showSpots = { 1, 3, 5, 7, 4, 8 };
        GameObject pads = new GameObject("BuildSpots");
        pads.transform.SetParent(map, false);
        for (int i = 0; i < Map1.spots.Length; i++) MakePad(pads.transform, p, Map1.spots[i], i + 1, 0, false);
        for (int i = 0; i < showSpots.Length; i++)
        {
            Vector2 xz = Map1.spots[showSpots[i]];
            GameObject copy = Object.Instantiate(showTowers[i].gameObject, new Vector3(xz.x, 0.2f, xz.y), Quaternion.Euler(0f, 150f + i * 35f, 0f));
            copy.name = "ShowTower " + i;
            copy.transform.SetParent(map, true);
            Object.DestroyImmediate(copy.GetComponent<Tower>());
            Object.DestroyImmediate(copy.GetComponent<TowerEffects>());
            Object.DestroyImmediate(copy.GetComponent<SphereCollider>());
        }

        // patrol ships circling above the base
        GameObject patrol = new GameObject("PatrolShips");
        patrol.transform.SetParent(map, false);
        patrol.transform.position = new Vector3(0f, 6.5f, 0f);
        Spin patrolSpin = patrol.AddComponent<Spin>();
        SetProperty(patrolSpin, "degreesPerSecond", prop => prop.vector3Value = new Vector3(0f, 9f, 0f));
        string[] ships = { "craft_speederA", "craft_racer", "craft_speederD" };
        for (int i = 0; i < ships.Length; i++)
        {
            float angle = i * 120f * Mathf.Deg2Rad;
            GameObject ship = AddModelFit(SciFiFolder + "/" + ships[i] + ".fbx", patrol.transform,
                new Vector3(Mathf.Cos(angle) * 16f, i * 0.8f, Mathf.Sin(angle) * 11f), 1.5f, Fit.Footprint, 90f - i * 120f,
                ThemeMap(p, p.neonCyan), ships[i]);
            if (ship == null) continue;
            RemoveColliders(ship);
            ship.AddComponent<Bobbing>();
        }

        // ---- UI
        Canvas canvas = CreateCanvas();
        CreateEventSystem();
        Vector2 left = new Vector2(0f, 0.5f);
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Vector2 colPos = new Vector2(80f, 0f);
        Vector2 colSize = new Vector2(780f, 900f);

        // main panel
        RectTransform mainRect = CreatePanel(canvas.transform, "MainPanel", left, left, colPos, colSize, true);
        UIFade mainFade = AddFade(mainRect.gameObject, true);
        TextMeshProUGUI title = CreateText(mainRect, "Title", "LAST LINE", 112, middle, middle, new Vector2(0f, 260f), new Vector2(720f, 150f), TextAlignmentOptions.Center);
        title.color = new Color(0.8f, 0.97f, 1f);
        title.enableAutoSizing = true; title.fontSizeMin = 40; title.fontSizeMax = 112;
        title.fontMaterial.EnableKeyword("UNDERLAY_ON");
        title.gameObject.AddComponent<Pulse>();
        SetProperty(title.gameObject.GetComponent<Pulse>(), "scaleAmount", prop => prop.floatValue = 0.025f);
        TextMeshProUGUI subtitle = CreateText(mainRect, "Subtitle", "SCI-FI TOWER DEFENSE", 34, middle, middle, new Vector2(0f, 165f), new Vector2(700f, 50f), TextAlignmentOptions.Center);
        subtitle.color = Cyan;
        CreateDivider(mainRect, new Vector2(0f, 120f), 560f);
        Button play = CreateButton(mainRect, "PlayButton", "PLAY", middle, new Vector2(0f, 20f), new Vector2(520f, 96), 42);
        Button settings = CreateButton(mainRect, "SettingsButton", "SETTINGS", middle, new Vector2(0f, -100f), new Vector2(520f, 96), 42);
        Button quit = CreateButton(mainRect, "QuitButton", "QUIT", middle, new Vector2(0f, -220f), new Vector2(520f, 96), 42);
        TextMeshProUGUI credit = CreateText(mainRect, "Credit", "SE 320  -  Berke, Murat, Cavit, Sevval", 24, middle, middle, new Vector2(0f, -370f), new Vector2(720f, 40f), TextAlignmentOptions.Center);
        credit.color = new Color(0.55f, 0.7f, 0.85f);

        // map selection
        RectTransform mapRect = CreatePanel(canvas.transform, "MapPanel", left, left, colPos, colSize, true);
        UIFade mapFade = AddFade(mapRect.gameObject, false);
        CreateText(mapRect, "Title", "SELECT MAP", 76, middle, middle, new Vector2(0f, 260f), new Vector2(720f, 110f), TextAlignmentOptions.Center).color = new Color(0.8f, 0.97f, 1f);
        CreateDivider(mapRect, new Vector2(0f, 190f), 560f);
        Button map1 = CreateButton(mapRect, "Map1Button", "MAP 1", middle, new Vector2(0f, 80f), new Vector2(520f, 96), 42);
        CreateText(mapRect, "Map1Info", "Classic route", 26, middle, middle, new Vector2(0f, 10f), new Vector2(520f, 36f), TextAlignmentOptions.Center).color = new Color(0.55f, 0.7f, 0.85f);
        Button map2 = CreateButton(mapRect, "Map2Button", "MAP 2", middle, new Vector2(0f, -70f), new Vector2(520f, 96), 42);
        CreateText(mapRect, "Map2Info", "Long road, more turns", 26, middle, middle, new Vector2(0f, -140f), new Vector2(520f, 36f), TextAlignmentOptions.Center).color = new Color(0.55f, 0.7f, 0.85f);
        Button mapBack = CreateButton(mapRect, "BackButton", "BACK", middle, new Vector2(0f, -280f), new Vector2(520f, 80), 36);

        // settings
        RectTransform settingsRect = CreatePanel(canvas.transform, "SettingsPanel", left, left, colPos, colSize, true);
        UIFade settingsFade = AddFade(settingsRect.gameObject, false);
        CreateText(settingsRect, "Title", "SETTINGS", 76, middle, middle, new Vector2(0f, 260f), new Vector2(720f, 110f), TextAlignmentOptions.Center).color = new Color(0.8f, 0.97f, 1f);
        CreateDivider(settingsRect, new Vector2(0f, 190f), 560f);
        CreateText(settingsRect, "VolumeLabel", "VOLUME", 34, middle, middle, new Vector2(-150f, 100f), new Vector2(300f, 50f), TextAlignmentOptions.Left).color = Cyan;
        TextMeshProUGUI volumeValue = CreateText(settingsRect, "VolumeValue", "100%", 34, middle, middle, new Vector2(150f, 100f), new Vector2(200f, 50f), TextAlignmentOptions.Right);
        Slider volumeSlider = CreateSlider(settingsRect, "VolumeSlider", new Vector2(0f, 30f), new Vector2(520f, 40f));
        Button muteButton = CreateButton(settingsRect, "MuteButton", "SOUND: ON", middle, new Vector2(0f, -90f), new Vector2(520f, 90), 36);
        Button settingsBack = CreateButton(settingsRect, "BackButton", "BACK", middle, new Vector2(0f, -280f), new Vector2(520f, 80), 36);
        SettingsPanel settingsLogic = settingsRect.gameObject.AddComponent<SettingsPanel>();
        SetRef(settingsLogic, "volumeSlider", volumeSlider);
        SetRef(settingsLogic, "volumeValueText", volumeValue);
        SetRef(settingsLogic, "muteButton", muteButton);

        // black cover that fades away when the menu opens
        RectTransform coverRect = CreateRect("ScreenFade", canvas.transform, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(coverRect);
        Image cover = coverRect.gameObject.AddComponent<Image>();
        cover.color = Color.black;
        cover.raycastTarget = false;
        CanvasGroup coverGroup = coverRect.gameObject.AddComponent<CanvasGroup>();
        coverGroup.alpha = 1f;
        coverGroup.blocksRaycasts = false;

        GameObject menuObject = new GameObject("MainMenu");
        AudioSource click = menuObject.AddComponent<AudioSource>();
        click.playOnAwake = false;
        click.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSoundPath);

        MainMenu menu = menuObject.AddComponent<MainMenu>();
        SetRef(menu, "mainPanel", mainFade);
        SetRef(menu, "playButton", play);
        SetRef(menu, "settingsButton", settings);
        SetRef(menu, "quitButton", quit);
        SetRef(menu, "mapPanel", mapFade);
        SetRef(menu, "map1Button", map1);
        SetRef(menu, "map2Button", map2);
        SetRef(menu, "mapBackButton", mapBack);
        SetRef(menu, "settingsPanel", settingsFade);
        SetRef(menu, "settingsBackButton", settingsBack);
        SetRef(menu, "clickSound", click);
        SetRef(menu, "screenFade", coverGroup);

        mapRect.gameObject.SetActive(false);
        settingsRect.gameObject.SetActive(false);

        EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    // ------------------------------------------------------------------ game scene

    static void BuildGameScene(Palette p, Prefabs prefabs, int buildSpotLayer, MapLayout layout)
    {
        SetLayout(layout);
        Vector3 basePosition = BasePosition;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Creating a new scene can unload the prefab objects that CreatePrefabs returned, and references
        // to them then end up empty in the Game scene (WaveManager and TowerPanel got "None" and threw
        // NullReferenceException on Play). Loading the prefabs from their asset files again, after the
        // new scene exists, gives references that stay valid.
        prefabs = ReloadPrefabs();

        Camera cam = MainCamera(scene);
        cam.transform.position = new Vector3(0f, 24f, -18f);
        cam.transform.LookAt(new Vector3(0f, 0f, -1.5f));
        cam.fieldOfView = 50f;

        GameObject lights = new GameObject("Lights");
        SetupAtmosphere(scene, cam, lights.transform);

        // Ground, path and decoration (only visuals, the enemies follow the waypoints).
        Transform map = BuildArenaVisuals(p, layout);
        AddSpawnGate(map, p);

        // Waypoints: empty objects, children of the path, in walking order.
        GameObject pathObject = new GameObject("EnemyPath");
        EnemyPath enemyPath = pathObject.AddComponent<EnemyPath>();
        for (int i = 0; i < PathPoints.Length; i++)
        {
            GameObject waypoint = new GameObject("Waypoint " + i);
            waypoint.transform.SetParent(pathObject.transform, false);
            waypoint.transform.position = PathPoints[i] + Vector3.up * PathHeight;
        }

        // Spawner at the start of the path.
        GameObject spawner = new GameObject("Spawner");
        spawner.transform.position = PathPoints[0] + Vector3.up * PathHeight;
        spawner.transform.rotation = Quaternion.LookRotation(PathPoints[1] - PathPoints[0]);
        Primitive(PrimitiveType.Cube, "SpawnMarker", spawner.transform, new Vector3(0f, -0.01f, 0f),
            new Vector3(2.2f, 0.03f, 2.2f), p.spawn, false);

        WaveManager waves = spawner.AddComponent<WaveManager>();
        SetRef(waves, "path", enemyPath);
        SetRefs(waves, "enemyTypes", new Object[]
        {
            prefabs.basicEnemy, prefabs.fastEnemy, prefabs.tankEnemy, prefabs.armoredEnemy, prefabs.splitterEnemy
        });
        SetRef(waves, "bossEnemy", prefabs.bossEnemy);

        // The player's base at the end of the path.
        GameObject baseObject = MakeReactor(map, p, "PlayerBase");
        PlayerBase playerBase = baseObject.AddComponent<PlayerBase>();

        // Build spots, on their own layer so the click raycast only hits them.
        GameObject spots = new GameObject("BuildSpots");
        for (int i = 0; i < BuildSpotPositions.Length; i++)
            MakePad(spots.transform, p, BuildSpotPositions[i], i + 1, buildSpotLayer, true);

        // Money, tower building, death effects.
        GameObject systems = new GameObject("GameSystems");
        MoneyManager money = systems.AddComponent<MoneyManager>();
        TowerBuilder builder = systems.AddComponent<TowerBuilder>();
        SetRef(builder, "cam", cam);
        SetInt(builder, "buildSpotLayer", 1 << buildSpotLayer);
        SetRef(builder, "money", money);

        DeathEffects deathEffects = systems.AddComponent<DeathEffects>();
        SetRef(deathEffects, "deathEffect", prefabs.deathEffect);
        SetRef(deathEffects, "rewardText", prefabs.rewardText);
        SetRef(deathEffects, "deathSound", AssetDatabase.LoadAssetAtPath<AudioClip>(HeavyHitSoundPath));

        // The circle that shows the range of the selected tower.
        GameObject ringObject = new GameObject("RangeRing");
        LineRenderer ringLine = ringObject.AddComponent<LineRenderer>();
        ringLine.sharedMaterial = p.rangeRing;
        RangeRing rangeRing = ringObject.AddComponent<RangeRing>();
        SetRef(builder, "rangeRing", rangeRing);
        SetRef(builder, "upgradeSound", AssetDatabase.LoadAssetAtPath<AudioClip>(SlowPlaceSoundPath));
        SetRef(builder, "sellSound", AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSoundPath));

        BuildGameUI(p, prefabs, builder, money, waves, playerBase);

        EditorSceneManager.SaveScene(scene, layout.scenePath);
    }

    static void BuildGameUI(Palette p, Prefabs prefabs, TowerBuilder builder, MoneyManager money, WaveManager waves, PlayerBase playerBase)
    {
        Canvas canvas = CreateCanvas();
        CreateEventSystem();
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Vector2 topLeft = new Vector2(0f, 1f);
        Vector2 topRight = new Vector2(1f, 1f);
        Vector2 topCenter = new Vector2(0.5f, 1f);
        Vector2 bottom = new Vector2(0.5f, 0f);
        Vector2 bottomRight = new Vector2(1f, 0f);

        // red flash over the whole screen when the base is hit (first, so it is behind everything)
        RectTransform flashRect = CreateRect("DamageFlash", canvas.transform, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(flashRect);
        Image flash = flashRect.gameObject.AddComponent<Image>();
        flash.color = new Color(1f, 0.1f, 0.1f, 0f);
        flash.raycastTarget = false;

        // ---- HUD, top left: base health, money, wave
        RectTransform hudRect = CreateRect("HUD", canvas.transform, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(hudRect);
        RectTransform status = CreatePanel(hudRect, "StatusPanel", topLeft, topLeft, new Vector2(20f, -20f), new Vector2(400f, 204f), false);

        CreateBadge(status, "HealthBadge", "+", Red, topLeft, new Vector2(44f, -42f), 50f);
        TextMeshProUGUI healthText = CreateText(status, "BaseHealthText", "20", 46, topLeft, new Vector2(0f, 0.5f), new Vector2(88f, -42f), new Vector2(290f, 54f), TextAlignmentOptions.Left);
        CreateBadge(status, "MoneyBadge", "$", Gold, topLeft, new Vector2(44f, -102f), 50f);
        TextMeshProUGUI moneyText = CreateText(status, "MoneyText", "$150", 46, topLeft, new Vector2(0f, 0.5f), new Vector2(88f, -102f), new Vector2(290f, 54f), TextAlignmentOptions.Left);
        moneyText.color = Gold;
        CreateBadge(status, "WaveBadge", "W", Cyan, topLeft, new Vector2(44f, -162f), 50f);
        TextMeshProUGUI waveText = CreateText(status, "WaveText", "GET READY", 38, topLeft, new Vector2(0f, 0.5f), new Vector2(88f, -162f), new Vector2(210f, 54f), TextAlignmentOptions.Left);
        waveText.enableAutoSizing = true; waveText.fontSizeMin = 22; waveText.fontSizeMax = 38;

        // boss indicator: a red tag on the right of the wave row, pulsing on boss waves
        TextMeshProUGUI bossBadge = CreateText(status, "BossBadge", "BOSS", 30, topLeft, new Vector2(0.5f, 0.5f), new Vector2(350f, -162f), new Vector2(100f, 44f), TextAlignmentOptions.Center);
        bossBadge.color = Red;
        bossBadge.fontStyle = FontStyles.Bold;

        HUD hud = hudRect.gameObject.AddComponent<HUD>();
        SetRef(hud, "playerBase", playerBase);
        SetRef(hud, "money", money);
        SetRef(hud, "waves", waves);
        SetRef(hud, "healthText", healthText);
        SetRef(hud, "moneyText", moneyText);
        SetRef(hud, "waveText", waveText);
        SetRef(hud, "bossBadge", bossBadge);
        SetRef(hud, "damageFlash", flash);
        UIPunch healthPunch = healthText.gameObject.AddComponent<UIPunch>();
        UIPunch moneyPunch = moneyText.gameObject.AddComponent<UIPunch>();
        SetRef(hud, "healthPunch", healthPunch);
        SetRef(hud, "moneyPunch", moneyPunch);

        // ---- controls, top right: pause, speed, sound, menu
        RectTransform controlsRect = CreatePanel(canvas.transform, "GameControls", topRight, topRight, new Vector2(-20f, -20f), new Vector2(270f, 336f), true);
        Button pauseButton = CreateButton(controlsRect, "PauseButton", "PAUSE", topCenter, new Vector2(0f, -22f), new Vector2(230f, 64f), 30, true);
        Button speedButton = CreateButton(controlsRect, "SpeedButton", "SPEED: NORMAL", topCenter, new Vector2(0f, -98f), new Vector2(230f, 64f), 30, true);
        Button soundButton = CreateButton(controlsRect, "SoundButton", "SOUND: ON", topCenter, new Vector2(0f, -174f), new Vector2(230f, 64f), 30, true);
        Button menuButton = CreateButton(controlsRect, "MenuButton", "MENU", topCenter, new Vector2(0f, -250f), new Vector2(230f, 64f), 30, true);
        GameControls controls = controlsRect.gameObject.AddComponent<GameControls>();
        SetRef(controls, "playerBase", playerBase);
        SetRef(controls, "pauseButton", pauseButton);
        SetRef(controls, "speedButton", speedButton);
        SetRef(controls, "soundButton", soundButton);
        SetRef(controls, "menuButton", menuButton);

        // ---- boss health bar, top center
        RectTransform bossRoot = CreateRect("BossHealthBar", canvas.transform, topCenter, topCenter, new Vector2(0f, -20f), new Vector2(780f, 110f));
        CanvasGroup bossGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
        bossGroup.interactable = false;
        bossGroup.blocksRaycasts = false;
        RectTransform shake = CreateRect("Shake", bossRoot, middle, middle, Vector2.zero, new Vector2(780f, 110f));
        CreatePanelVisual(shake, new Color(0.10f, 0.02f, 0.04f, 0.85f), new Color(1f, 0.25f, 0.3f, 0.95f));
        TextMeshProUGUI bossName = CreateText(shake, "BossName", "THE OVERLORD", 32, topCenter, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(740f, 42f), TextAlignmentOptions.Center);
        bossName.color = new Color(1f, 0.55f, 0.5f);
        RectTransform barBack = CreateRect("BarBack", shake, bottom, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(720f, 34f));
        Image barBackImage = barBack.gameObject.AddComponent<Image>();
        barBackImage.sprite = barSprite;
        barBackImage.color = new Color(0.03f, 0.03f, 0.05f, 0.95f);
        barBackImage.raycastTarget = false;
        Image lagFill = CreateFilledBar(barBack, "LagFill", new Color(1f, 0.75f, 0.45f));
        Image bossFill = CreateFilledBar(barBack, "Fill", new Color(1f, 0.25f, 0.3f));
        TextMeshProUGUI bossHealthText = CreateText(barBack, "BossHealthText", "120 / 120", 24, middle, middle, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        Stretch(bossHealthText.rectTransform);
        BossHealthBar bossBar = bossRoot.gameObject.AddComponent<BossHealthBar>();
        SetRef(bossBar, "group", bossGroup);
        SetRef(bossBar, "shakeRoot", shake);
        SetRef(bossBar, "fill", bossFill);
        SetRef(bossBar, "lagFill", lagFill);
        SetRef(bossBar, "nameText", bossName);
        SetRef(bossBar, "healthText", bossHealthText);

        // ---- wave announcement in the middle
        RectTransform announceRect = CreateRect("WaveAnnouncer", canvas.transform, middle, middle, new Vector2(0f, 190f), new Vector2(1400f, 260f));
        CanvasGroup announceGroup = announceRect.gameObject.AddComponent<CanvasGroup>();
        announceGroup.interactable = false;
        announceGroup.blocksRaycasts = false;
        TextMeshProUGUI announceTitle = CreateText(announceRect, "Title", "WAVE 1", 120, middle, middle, new Vector2(0f, 30f), new Vector2(1400f, 150f), TextAlignmentOptions.Center);
        TextMeshProUGUI announceSub = CreateText(announceRect, "Subtitle", "", 44, middle, middle, new Vector2(0f, -70f), new Vector2(1400f, 60f), TextAlignmentOptions.Center);
        WaveAnnouncer announcer = announceRect.gameObject.AddComponent<WaveAnnouncer>();
        SetRef(announcer, "waves", waves);
        SetRef(announcer, "group", announceGroup);
        SetRef(announcer, "titleText", announceTitle);
        SetRef(announcer, "subtitleText", announceSub);
        SetRef(announcer, "announceSound", AssetDatabase.LoadAssetAtPath<AudioClip>(SlowPlaceSoundPath));
        SetRef(announcer, "bossSound", AssetDatabase.LoadAssetAtPath<AudioClip>(AreaPlaceSoundPath));

        // ---- tower cards, bottom center
        RectTransform panelRect = CreateRect("TowerPanel", canvas.transform, bottom, bottom, new Vector2(0f, 18f), new Vector2(1400f, 150f));
        string[] names = { "Basic Tower", "Heavy Tower", "Slow Tower", "Area Tower" };
        Tower[] towers = { prefabs.basicTower, prefabs.heavyTower, prefabs.slowTower, prefabs.areaTower };
        Sprite[] icons = { prefabs.basicIcon, prefabs.heavyIcon, prefabs.slowIcon, prefabs.areaIcon };
        Color[] colors = { Cyan, Orange, Blue, Red };

        TowerPanel towerPanel = panelRect.gameObject.AddComponent<TowerPanel>();
        SetRef(towerPanel, "builder", builder);
        SetRef(towerPanel, "money", money);
        SerializedObject panelSettings = new SerializedObject(towerPanel);
        SerializedProperty options = panelSettings.FindProperty("options");
        options.arraySize = 4;
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * 350f;
            RectTransform card = CreateRect(names[i].Replace(" ", "") + "Button", panelRect, middle, middle, new Vector2(x, 0f), new Vector2(330f, 150f));
            Image cardImage = card.gameObject.AddComponent<Image>();
            cardImage.sprite = panelSprite;
            cardImage.type = Image.Type.Sliced;
            cardImage.pixelsPerUnitMultiplier = 2.2f;
            cardImage.color = new Color(0.10f, 0.16f, 0.26f, 0.95f);
            Button button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = cardImage;
            ColorBlock block = button.colors;
            block.normalColor = Color.white;
            block.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            block.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            block.selectedColor = Color.white;
            block.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f);
            button.colors = block;
            card.gameObject.AddComponent<UIButtonFx>();

            RectTransform frameRect = CreateRect("Frame", card, middle, middle, Vector2.zero, Vector2.zero);
            Stretch(frameRect);
            Image frame = frameRect.gameObject.AddComponent<Image>();
            frame.sprite = panelSprite;
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            frame.pixelsPerUnitMultiplier = 2.2f;
            frame.color = new Color(0.25f, 0.5f, 0.75f, 0.6f);
            frame.raycastTarget = false;

            // accent stripe on the left in the colour of the tower
            RectTransform stripe = CreateRect("Stripe", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(5f, 100f));
            Image stripeImage = stripe.gameObject.AddComponent<Image>();
            stripeImage.color = colors[i];
            stripeImage.raycastTarget = false;

            RectTransform iconRect = CreateRect("Icon", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(112f, 112f));
            Image iconImage = iconRect.gameObject.AddComponent<Image>();
            iconImage.sprite = icons[i];
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.enabled = icons[i] != null;

            TextMeshProUGUI nameText = CreateText(card, "Name", names[i].ToUpper(), 24, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -30f), new Vector2(180f, 40f), TextAlignmentOptions.Right);
            nameText.enableAutoSizing = true; nameText.fontSizeMin = 14; nameText.fontSizeMax = 24;
            nameText.color = colors[i] == Blue ? new Color(0.6f, 0.8f, 1f) : Color.Lerp(colors[i], Color.white, 0.45f);
            TextMeshProUGUI costText = CreateText(card, "Cost", "$" + towers[i].Cost, 46, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 30f), new Vector2(190f, 60f), TextAlignmentOptions.Right);
            costText.color = Gold;

            FillTowerOption(options.GetArrayElementAtIndex(i), names[i], towers[i], button, nameText, costText, frame);
        }
        panelSettings.ApplyModifiedPropertiesWithoutUndo();

        // ---- info panel of the selected tower: bottom right, above the cards
        RectTransform infoRoot = CreateRect("TowerInfoPanel", canvas.transform, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(infoRoot);
        RectTransform infoBox = CreatePanel(infoRoot, "Box", bottomRight, bottomRight, new Vector2(-20f, 185f), new Vector2(540f, 340f), true);
        TextMeshProUGUI infoTitle = CreateText(infoBox, "Title", "TOWER", 32, topCenter, topCenter, new Vector2(0f, -18f), new Vector2(500f, 50f), TextAlignmentOptions.Center);
        infoTitle.enableAutoSizing = true; infoTitle.fontSizeMin = 18; infoTitle.fontSizeMax = 32;
        infoTitle.color = new Color(0.8f, 0.97f, 1f);
        CreateDivider(infoBox, new Vector2(0f, -76f), 480f, topCenter);
        TextMeshProUGUI infoStats = CreateText(infoBox, "Stats", "", 28, topCenter, topCenter, new Vector2(0f, -90f), new Vector2(480f, 120f), TextAlignmentOptions.Left);
        infoStats.lineSpacing = 18f;
        Button upgradeButton = CreateButton(infoBox, "UpgradeButton", "UPGRADE", bottom, new Vector2(-125f, 52f), new Vector2(240f, 76f), 26, true);
        Button sellButton = CreateButton(infoBox, "SellButton", "SELL", bottom, new Vector2(135f, 52f), new Vector2(220f, 76f), 26, true);
        TowerInfoPanel infoPanel = infoRoot.gameObject.AddComponent<TowerInfoPanel>();
        SetRef(infoPanel, "builder", builder);
        SetRef(infoPanel, "money", money);
        SetRef(infoPanel, "panel", infoBox.gameObject);
        SetRef(infoPanel, "titleText", infoTitle);
        SetRef(infoPanel, "statsText", infoStats);
        SetRef(infoPanel, "upgradeButton", upgradeButton);
        SetRef(infoPanel, "sellButton", sellButton);

        // ---- game over
        RectTransform gameOverRect = CreateRect("GameOverScreen", canvas.transform, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(gameOverRect);
        RectTransform gameOverPanel = CreateRect("Panel", gameOverRect, middle, middle, Vector2.zero, Vector2.zero);
        Stretch(gameOverPanel);
        Image dim = gameOverPanel.gameObject.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.02f, 0.05f, 0.82f);
        gameOverPanel.gameObject.AddComponent<CanvasGroup>();
        UIFade gameOverFade = gameOverPanel.gameObject.AddComponent<UIFade>();
        RectTransform gameOverBox = CreatePanel(gameOverPanel, "Box", middle, middle, Vector2.zero, new Vector2(820f, 560f), true);
        TextMeshProUGUI gameOverText = CreateText(gameOverBox, "GameOverText", "GAME OVER", 100, middle, middle, new Vector2(0f, 150f), new Vector2(760f, 140f), TextAlignmentOptions.Center);
        gameOverText.color = Red;
        gameOverText.enableAutoSizing = true; gameOverText.fontSizeMin = 40; gameOverText.fontSizeMax = 100;
        TextMeshProUGUI gameOverSub = CreateText(gameOverBox, "Sub", "THE BASE HAS FALLEN", 32, middle, middle, new Vector2(0f, 60f), new Vector2(760f, 50f), TextAlignmentOptions.Center);
        gameOverSub.color = new Color(0.65f, 0.78f, 0.9f);
        Button restart = CreateButton(gameOverBox, "RestartButton", "RESTART", middle, new Vector2(0f, -50f), new Vector2(460f, 90f), 38);
        Button gameOverMenu = CreateButton(gameOverBox, "MenuButton", "MAIN MENU", middle, new Vector2(0f, -160f), new Vector2(460f, 90f), 38);

        GameOverScreen gameOver = gameOverRect.gameObject.AddComponent<GameOverScreen>();
        SetRef(gameOver, "playerBase", playerBase);
        SetRef(gameOver, "panel", gameOverPanel.gameObject);
        SetRef(gameOver, "restartButton", restart);
        SetRef(gameOver, "menuButton", gameOverMenu);
        SetRef(gameOver, "fade", gameOverFade);
        gameOverPanel.gameObject.SetActive(false);
    }

    static void FillTowerOption(SerializedProperty option, string displayName, Tower prefab, Button button,
        TMP_Text nameText, TMP_Text costText, Image frame)
    {
        option.FindPropertyRelative("displayName").stringValue = displayName;
        option.FindPropertyRelative("towerPrefab").objectReferenceValue = prefab;
        option.FindPropertyRelative("button").objectReferenceValue = button;
        option.FindPropertyRelative("nameText").objectReferenceValue = nameText;
        option.FindPropertyRelative("costText").objectReferenceValue = costText;
        option.FindPropertyRelative("frame").objectReferenceValue = frame;
    }

    // ------------------------------------------------------------------ scene helpers

    static Camera MainCamera(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Camera found = root.GetComponentInChildren<Camera>(true);
            if (found != null) return found;
        }

        GameObject go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        go.AddComponent<AudioListener>();
        return go.AddComponent<Camera>();
    }

    // The material Unity puts on a new cube. Copying it means the colours work with the
    // built-in render pipeline and with URP.
    static Material DefaultLitMaterial()
    {
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Material material = temp.GetComponent<MeshRenderer>().sharedMaterial;
        Object.DestroyImmediate(temp);
        return material;
    }

    static Material Colored(Material template, string name, Color color)
    {
        Material material = new Material(template) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        return material;
    }

    static Material SaveMaterial(Material material)
    {
        string path = MaterialsFolder + "/" + material.name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(material, existing);
            return existing;
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
        Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!keepCollider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // ------------------------------------------------------------------ UI helpers

    static Canvas CreateCanvas()
    {
        GameObject go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        go.layer = UILayer;

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Scale With Screen Size keeps the layout the same at different resolutions.
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    static void CreateEventSystem()
    {
        GameObject go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_LEGACY_INPUT_MANAGER
        go.AddComponent<StandaloneInputModule>();
#else
        Type inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (inputSystemModule != null)
            go.AddComponent(inputSystemModule);
        else
            go.AddComponent<StandaloneInputModule>();
#endif
    }

    static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 pivot,
        Vector2 anchoredPosition, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = UILayer;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        return rect;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize, Vector2 anchor,
        Vector2 pivot, Vector2 anchoredPosition, Vector2 size, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent, anchor, pivot, anchoredPosition, size);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = uiFont != null ? uiFont : TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = alignment;
        label.color = Color.white;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        return label;
    }

    // Fill (dark glass) and border (neon outline) of a panel.
    static void CreatePanelVisual(RectTransform rect, Color fill, Color border)
    {
        Image back = rect.gameObject.GetComponent<Image>();
        if (back == null) back = rect.gameObject.AddComponent<Image>();
        back.sprite = panelSprite;
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 2.2f;
        back.color = fill;
        back.raycastTarget = false;

        RectTransform borderRect = CreateRect("Border", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(borderRect);
        Image line = borderRect.gameObject.AddComponent<Image>();
        line.sprite = panelSprite;
        line.type = Image.Type.Sliced;
        line.fillCenter = false;
        line.pixelsPerUnitMultiplier = 2.2f;
        line.color = border;
        line.raycastTarget = false;
    }

    // blocksClicks: true for panels that hold buttons or must stop clicks from reaching the map behind.
    static RectTransform CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition,
        Vector2 size, bool blocksClicks)
    {
        RectTransform rect = CreateRect(name, parent, anchor, pivot, anchoredPosition, size);
        CreatePanelVisual(rect, PanelFill, PanelBorder);
        rect.GetComponent<Image>().raycastTarget = blocksClicks;
        return rect;
    }

    static UIFade AddFade(GameObject go, bool visibleAtStart)
    {
        go.AddComponent<CanvasGroup>();
        UIFade fade = go.AddComponent<UIFade>();
        SetProperty(fade, "startVisible", prop => prop.boolValue = visibleAtStart);
        return fade;
    }

    static void CreateDivider(Transform parent, Vector2 position, float width, Vector2? anchor = null)
    {
        Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
        RectTransform line = CreateRect("Divider", parent, a, new Vector2(0.5f, 0.5f), position, new Vector2(width, 3f));
        Image image = line.gameObject.AddComponent<Image>();
        image.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.75f);
        image.raycastTarget = false;
    }

    static Image CreateFilledBar(Transform parent, string name, Color color)
    {
        RectTransform rect = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(rect);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = barSprite;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = 0;
        image.fillAmount = 1f;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // Round badge with a letter or symbol (health, money, wave).
    static void CreateBadge(Transform parent, string name, string glyph, Color color, Vector2 anchor, Vector2 position, float size)
    {
        RectTransform rect = CreateRect(name, parent, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = circleSprite;
        image.color = new Color(color.r * 0.22f, color.g * 0.22f, color.b * 0.22f, 1f);
        image.raycastTarget = false;
        RectTransform ring = CreateRect("Ring", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(ring);
        Image ringImage = ring.gameObject.AddComponent<Image>();
        ringImage.sprite = circleSprite;
        ringImage.color = new Color(color.r, color.g, color.b, 0.35f);
        ringImage.raycastTarget = false;
        TextMeshProUGUI label = CreateText(rect, "Glyph", glyph, size * 0.55f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        label.color = color;
        label.fontStyle = FontStyles.Bold;
    }

    static Button CreateButton(Transform parent, string name, string text, Vector2 anchor,
        Vector2 anchoredPosition, Vector2 size, float fontSize = 36f, bool smallFont = false)
    {
        RectTransform rect = CreateRect(name, parent, anchor, new Vector2(0.5f, 0.5f), anchoredPosition, size);

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = buttonSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2f;
        image.color = new Color(0.10f, 0.20f, 0.36f, 1f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.highlightedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
        colors.pressedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
        colors.selectedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.8f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        rect.gameObject.AddComponent<UIButtonFx>();

        RectTransform border = CreateRect("Border", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(border);
        Image line = border.gameObject.AddComponent<Image>();
        line.sprite = buttonSprite;
        line.type = Image.Type.Sliced;
        line.fillCenter = false;
        line.pixelsPerUnitMultiplier = 2f;
        line.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f);
        line.raycastTarget = false;

        TextMeshProUGUI label = CreateText(rect, "Label", text, fontSize, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(10f, 4f);
        label.rectTransform.offsetMax = new Vector2(-10f, -4f);
        label.enableAutoSizing = true;
        label.fontSizeMax = fontSize;
        label.fontSizeMin = Mathf.Max(14f, fontSize * 0.5f);
        label.color = new Color(0.88f, 0.97f, 1f);
        return button;
    }

    static Slider CreateSlider(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform root = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

        RectTransform back = CreateRect("Background", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        back.anchorMin = new Vector2(0f, 0.25f);
        back.anchorMax = new Vector2(1f, 0.75f);
        back.offsetMin = Vector2.zero; back.offsetMax = Vector2.zero;
        Image backImage = back.gameObject.AddComponent<Image>();
        backImage.sprite = buttonSprite;
        backImage.type = Image.Type.Sliced;
        backImage.color = new Color(0.04f, 0.07f, 0.14f, 1f);

        RectTransform fillArea = CreateRect("Fill Area", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fillArea.anchorMin = new Vector2(0f, 0.25f);
        fillArea.anchorMax = new Vector2(1f, 0.75f);
        fillArea.offsetMin = new Vector2(6f, 0f); fillArea.offsetMax = new Vector2(-26f, 0f);
        RectTransform fill = CreateRect("Fill", fillArea, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.anchorMin = new Vector2(0f, 0f); fill.anchorMax = new Vector2(0f, 1f);
        fill.sizeDelta = new Vector2(10f, 0f);
        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = Cyan;

        RectTransform handleArea = CreateRect("Handle Slide Area", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(10f, 0f); handleArea.offsetMax = new Vector2(-10f, 0f);
        RectTransform handle = CreateRect("Handle", handleArea, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 0f));
        handle.anchorMin = new Vector2(0f, 0f); handle.anchorMax = new Vector2(0f, 1f);
        handle.sizeDelta = new Vector2(30f, 0f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.sprite = circleSprite;
        handleImage.color = new Color(0.85f, 0.97f, 1f);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        return slider;
    }

    // ------------------------------------------------------------------ serialized field helpers
    // The scripts keep their fields private with [SerializeField], so they are set the same way
    // the Inspector does it.

    static void SetProperty(Object target, string field, Action<SerializedProperty> assign)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            throw new Exception("Field '" + field + "' not found on " + target.GetType().Name);
        assign(property);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Object target, string field, float value)
    {
        SetProperty(target, field, p => p.floatValue = value);
    }

    static void SetInt(Object target, string field, int value)
    {
        SetProperty(target, field, p => p.intValue = value);
    }

    static void SetRef(Object target, string field, Object value)
    {
        SetProperty(target, field, p => p.objectReferenceValue = value);
    }

    static void SetRefs(Object target, string field, Object[] values)
    {
        SetProperty(target, field, p =>
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        });
    }
}
