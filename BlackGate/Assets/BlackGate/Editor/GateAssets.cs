using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlackGate.EditorTools
{
    /// <summary>Import rules for Assets/BlackGate/Art.</summary>
    public sealed class GateImport : AssetPostprocessor
    {
        const string Art = "Assets/BlackGate/Art/";

        static bool IsNormal(string file)
        {
            return file.EndsWith("_normal") || file.EndsWith("_nor") || file.Contains("_nor_gl");
        }

        static bool IsMask(string file)
        {
            return file.EndsWith("_rough") || file.EndsWith("_arm") || file.Contains("_arm_") || file.Contains("_rough_");
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art)) return;
            // These authored imports include linear XY normals, occlusion and roughness
            // packed in RGBA. Keep their per-map colour space and alpha import settings.
            if (assetPath.StartsWith(Art + "CourtStone/", StringComparison.Ordinal)) return;
            var t = (TextureImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool character = assetPath.Contains("/Characters/");
            bool ui = assetPath.Contains("/UI/");
            t.textureType = IsNormal(file) ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = !IsNormal(file) && !IsMask(file);
            t.mipmapEnabled = !ui;
            t.anisoLevel = 8;
            t.wrapMode = ui ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.maxTextureSize = character ? 4096 : 2048;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.alphaSource = file.EndsWith("_base") || ui || file.Contains("_diff") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            var android = t.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = character ? 2048 : 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            t.SetPlatformTextureSettings(android);
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art)) return;
            var m = (ModelImporter)assetImporter;
            m.bakeAxisConversion = true;
            m.importAnimation = false;
            m.importBlendShapes = Path.GetFileName(assetPath).StartsWith("Interviewer", StringComparison.Ordinal);
            // Small lip and brow movements must retain the scan's surface normals.
            // Recalculating normals per shape inverts them on the scan's folded skin and UV seams.
            if (m.importBlendShapes) m.importBlendShapeNormals = ModelImporterNormals.None;
            m.importCameras = false;
            m.importLights = false;
            // Generic keeps the skin and its bones (None imports a rigid mesh); nothing is animated by clips
            m.animationType = assetPath.Contains("/Characters/") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            m.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            m.optimizeGameObjects = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = false;
            m.weldVertices = true;
            m.maxBonesPerVertex = 4;
        }
    }

    /// <summary>Turns the converted sources into materials and the two catalogs the scenes reference.</summary>
    public static class GateAssets
    {
        public const string Root = "Assets/BlackGate/";
        const string Art = Root + "Art/";
        const string Mats = Art + "Materials/";
        public const string PcCatalog = Root + "Art/CatalogPC.asset";
        public const string QuestCatalog = Root + "Art/CatalogQuest.asset";
        public const string PostProfile = Root + "Art/GatePost.asset";

        static Shader surface;

        static Texture2D Tex(string path)
        {
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Mat(string name, Action<Material> setup)
        {
            string path = Mats + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(surface) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = surface;
            m.shaderKeywords = new string[0];
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Maps(Material m, Texture2D baseMap, Texture2D normal, Texture2D mask, float ao)
        {
            m.SetTexture("_BaseMap", baseMap);
            if (normal) { m.SetTexture("_NormalMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (mask) { m.SetTexture("_MaskMap", mask); m.EnableKeyword("_MASKMAP"); m.SetFloat("_AOStrength", ao); m.SetFloat("_Metallic", 1); }
        }

        static Material SurfaceMaterial(string name, float metresPerTile, Action<Material> tune = null)
        {
            string p = Art + "Surfaces/" + name;
            return Mat("surface_" + name, m =>
            {
                Maps(m, Tex(p + "_diff.jpg"), Tex(p + "_nor.jpg"), Tex(p + "_arm.jpg"), 1);
                m.EnableKeyword("_WORLD_UV");
                m.SetFloat("_Tiling", metresPerTile);
                m.SetFloat("_GateClip", 0);
                tune?.Invoke(m);
            });
        }

        [MenuItem("Black Gate/Rebuild assets")]
        public static void Rebuild()
        {
            AssetDatabase.Refresh();
            surface = Shader.Find("BlackGate/Surface");
            if (!surface) throw new Exception("BlackGate/Surface shader failed to compile");
            Directory.CreateDirectory(Mats);
            var shared = new List<GateCatalog.Entry>();
            void Add(List<GateCatalog.Entry> list, string key, UnityEngine.Object asset)
            {
                if (!asset) throw new Exception("Missing asset for " + key);
                list.Add(new GateCatalog.Entry { key = key, asset = asset });
            }

            // ---- architecture, mapped in metres
            var grime = new Color(0.30f, 0.26f, 0.20f);
            Add(shared, "mat/plaster", SurfaceMaterial("damaged_plaster", 2.6f, m => { m.SetFloat("_Grime", 0.75f); m.SetColor("_GrimeColor", grime); m.SetColor("_BaseColor", new Color(0.78f, 0.76f, 0.72f)); }));
            Add(shared, "mat/concrete", SurfaceMaterial("dirty_concrete", 2.4f, m => { m.SetFloat("_Grime", 0.6f); m.SetColor("_GrimeColor", grime); m.SetColor("_BaseColor", new Color(0.7f, 0.7f, 0.7f)); }));
            Add(shared, "mat/concrete_wall", SurfaceMaterial("concrete_wall_008", 2.8f, m => { m.SetFloat("_Grime", 0.7f); m.SetColor("_GrimeColor", grime); m.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.62f)); }));
            Add(shared, "mat/floor_concrete", SurfaceMaterial("concrete_floor_damaged_01", 2.6f, m => { m.SetFloat("_Wet", 1); m.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f)); }));
            Add(shared, "mat/tiles_wall", SurfaceMaterial("long_white_tiles", 1.5f, m => { m.SetFloat("_Grime", 1f); m.SetColor("_GrimeColor", new Color(0.36f, 0.31f, 0.2f)); m.SetColor("_BaseColor", new Color(0.72f, 0.75f, 0.72f)); }));
            Add(shared, "mat/tiles_floor", SurfaceMaterial("worn_tile_floor", 2.2f, m => { m.SetFloat("_Wet", 0.8f); }));
            Add(shared, "mat/mossy", SurfaceMaterial("worn_mossy_plasterwall", 2.8f, m => { m.SetFloat("_Grime", 0.5f); m.SetColor("_GrimeColor", new Color(0.2f, 0.24f, 0.17f)); m.SetColor("_BaseColor", new Color(0.66f, 0.68f, 0.64f)); }));
            Add(shared, "mat/metal_plate", SurfaceMaterial("metal_plate_02", 1.6f, m => { m.SetFloat("_Wet", 0.55f); }));
            Add(shared, "mat/rust_paint", SurfaceMaterial("rusty_painted_metal", 1.8f));
            Add(shared, "mat/rust", SurfaceMaterial("rusty_metal_04", 1.4f));
            Add(shared, "mat/rock", SurfaceMaterial("rock_boulder_dry", 1.1f, m => m.SetColor("_BaseColor", new Color(0.6f, 0.6f, 0.58f))));
            Add(shared, "mat/black", Mat("flat_black", m => { m.SetColor("_BaseColor", new Color(0.012f, 0.012f, 0.014f)); m.SetFloat("_Smoothness", 0.35f); }));
            Add(shared, "mat/bezel", Mat("flat_bezel", m => { m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.022f)); m.SetFloat("_Smoothness", 0.55f); }));
            Add(shared, "mat/lamp_warm", Mat("emissive_warm", m => { m.SetColor("_BaseColor", Color.black); m.SetColor("_EmissionColor", new Color(9f, 6.4f, 3.6f)); }));
            Add(shared, "mat/lamp_cold", Mat("emissive_cold", m => { m.SetColor("_BaseColor", Color.black); m.SetColor("_EmissionColor", new Color(4.2f, 5.6f, 5.4f)); }));
            Add(shared, "mat/lamp_red", Mat("emissive_red", m => { m.SetColor("_BaseColor", Color.black); m.SetColor("_EmissionColor", new Color(7f, 0.35f, 0.2f)); }));
            Add(shared, "mat/glyph", Mat("emissive_glyph", m => { m.SetColor("_BaseColor", Color.black); m.SetColor("_EmissionColor", new Color(2.0f, 1.15f, 0.4f)); m.SetFloat("_GateClip", 1); }));

            // ---- scanned props
            foreach (string dir in Directory.GetDirectories(Art + "Props"))
            {
                string prop = Path.GetFileName(dir);
                var manifest = JObject.Parse(File.ReadAllText(dir + "/" + prop + ".json"));
                foreach (var pair in (JObject)manifest["materials"])
                {
                    var maps = (JObject)pair.Value;
                    string folder = Art + "Props/" + prop + "/";
                    string blend = (string)maps["blend"];
                    var mat = Mat("prop_" + pair.Key, m =>
                    {
                        Maps(m, Tex(folder + (string)maps["base"]), Tex(folder + (string)maps["normal"]), Tex(folder + (string)maps["rough"]), 1);
                        var emission = Tex(folder + (string)maps["emission"]);
                        if (emission) { m.SetTexture("_EmissionMap", emission); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
                        if (blend == "BLEND" || pair.Key.Contains("glass")) { m.SetColor("_BaseColor", new Color(0.05f, 0.055f, 0.06f)); m.DisableKeyword("_MASKMAP"); m.SetFloat("_Smoothness", 0.92f); m.SetFloat("_Metallic", 0); }
                        m.SetFloat("_Cull", (float)CullMode.Off);
                        m.SetFloat("_GateClip", 0);
                    });
                    Add(shared, "propmat/" + pair.Key, mat);
                }
                Add(shared, "prop/" + prop, AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Props/" + prop + "/" + prop + ".fbx"));
            }

            // ---- the three subjects
            var rock = Tex(Art + "Surfaces/rock_boulder_dry_diff.jpg");
            Material Subject(string name, Action<Material> tune)
            {
                string c = Art + "Characters/" + name;
                return Mat("subject_" + name, m =>
                {
                    Maps(m, Tex(c + "_base.png"), Tex(c + "_normal.png"), Tex(c + "_rough.png"), 0);
                    m.SetFloat("_GateClip", 1);
                    m.SetFloat("_Cull", (float)CullMode.Off);
                    tune(m);
                });
            }
            Add(shared, "submat/Watcher", Subject("TripoCivilian", m => { m.SetFloat("_Metallic", 1); m.SetFloat("_RoughnessScale", 1); }));
            Add(shared, "submat/WatcherHead", Subject("InterviewerFace", m => { m.EnableKeyword("_SKIN"); m.SetFloat("_Cull", (float)CullMode.Back); m.SetColor("_BaseColor", new Color(0.83f, 0.76f, 0.71f)); m.SetFloat("_Pallor", 0.04f); m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 1.04f); m.SetFloat("_NormalScale", 0.72f); }));
            Add(shared, "submat/WatcherEyes", Subject("InterviewerEyes", m => { m.SetFloat("_Cull", (float)CullMode.Back); m.SetColor("_BaseColor", new Color(0.89f, 0.86f, 0.84f)); m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", 0.81f); }));
            Add(shared, "submat/Imitator", Subject("Imitator", m => { m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.9f); m.SetColor("_BaseColor", new Color(0.7f, 0.68f, 0.64f)); }));
            Add(shared, "submat/Unlit", Subject("Unlit", m => { m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.4f); m.SetFloat("_NormalScale", 1.35f); m.SetColor("_BaseColor", new Color(0.44f, 0.3f, 0.28f)); }));
            Add(shared, "mat/mark_paint", Mat("flat_mark_paint", m => { m.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.52f)); m.SetFloat("_Smoothness", 0.2f); }));
            Add(shared, "mat/iron", Mat("flat_iron", m => { m.SetColor("_BaseColor", new Color(0.085f, 0.08f, 0.075f)); m.SetFloat("_Smoothness", 0.5f); m.SetFloat("_Metallic", 0.85f); m.SetFloat("_GateClip", 1); }));
            Add(shared, "submat/Crawler", Subject("Crawler", m => { m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.62f); m.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.52f)); m.SetFloat("_NormalScale", 1.25f); }));
            Add(shared, "submat/Gargoyle", Subject("Gargoyle", m =>
            {
                m.EnableKeyword("_STONE"); m.SetFloat("_Stone", 1); m.SetTexture("_DetailMap", rock); m.SetFloat("_DetailTiling", 0.55f);
                m.SetColor("_StoneTint", new Color(0.5f, 0.52f, 0.5f)); m.SetFloat("_NormalScale", 1.2f); m.SetFloat("_Cull", (float)CullMode.Back);
            }));

            var pc = new List<GateCatalog.Entry>(shared);
            var quest = new List<GateCatalog.Entry>(shared);
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "CourtStone" }))
            {
                var map = Tex(AssetDatabase.GUIDToAssetPath(guid));
                Add(pc, "court/" + map.name, map);
            }
            foreach (string name in new[] { "Watcher", "Crawler", "Gargoyle", "Imitator", "Unlit" })
            {
                string file = name == "Watcher" ? "InterviewerTripo" : name;
                Add(pc, "subject/" + name, AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/" + file + ".fbx"));
                Add(quest, "subject/" + name, AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Characters/" + file + "_mobile.fbx"));
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { Root + "Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                Add(pc, "shader/" + shader.name, shader);
                Add(quest, "shader/" + shader.name, shader);
            }
            foreach (string guid in AssetDatabase.FindAssets("", new[] { Root + "Art/UI" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path)) continue;
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset) Add(pc, "ui/" + Path.GetFileName(path), asset);
            }
            Add(pc, "post", BuildPostProfile());
            WriteCatalog(PcCatalog, pc);
            WriteCatalog(QuestCatalog, quest);
            AssetDatabase.SaveAssets();
            Debug.Log("BLACK GATE assets rebuilt: " + pc.Count + " PC entries, " + quest.Count + " Quest entries");
        }

        static void WriteCatalog(string path, List<GateCatalog.Entry> entries)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GateCatalog>(path);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<GateCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }
            catalog.entries = entries;
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>The grade every PC frame goes through. An asset, so the player build keeps the post variants.</summary>
        static VolumeProfile BuildPostProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfile);
            if (profile) AssetDatabase.DeleteAsset(PostProfile);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProfile);
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var tone = Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(); bloom.threshold.Override(0.95f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.72f); bloom.highQualityFiltering.Override(true);
            var vignette = Add<Vignette>(); vignette.intensity.Override(0.27f); vignette.smoothness.Override(0.45f); vignette.color.Override(new Color(0.01f, 0.012f, 0.016f));
            var grain = Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Medium3); grain.intensity.Override(0.42f); grain.response.Override(0.72f);
            var chroma = Add<ChromaticAberration>(); chroma.intensity.Override(0.05f);
            var adjust = Add<ColorAdjustments>(); adjust.postExposure.Override(0.5f); adjust.contrast.Override(14f); adjust.saturation.Override(-22f); adjust.colorFilter.Override(new Color(0.94f, 1f, 0.98f));
            var balance = Add<WhiteBalance>(); balance.temperature.Override(-9f); balance.tint.Override(6f);
            var smh = Add<ShadowsMidtonesHighlights>(); smh.shadows.Override(new Vector4(0.92f, 1.0f, 1.06f, -0.02f)); smh.highlights.Override(new Vector4(1.05f, 1.0f, 0.93f, 0f));
            var lens = Add<LensDistortion>(); lens.intensity.Override(0f); lens.scale.Override(1f);
            var blur = Add<MotionBlur>(); blur.intensity.Override(0.25f); blur.quality.Override(MotionBlurQuality.Medium);
            var dof = Add<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Off);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>URP quality the look depends on: HDR, soft local shadows, full-resolution SSAO.</summary>
        public static void ConfigurePipeline()
        {
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var so = new SerializedObject(pc);
            void Set(string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; else Debug.LogWarning("URP asset has no " + name); }
            void SetF(string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; else Debug.LogWarning("URP asset has no " + name); }
            void SetB(string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; else Debug.LogWarning("URP asset has no " + name); }
            SetB("m_SupportsHDR", true);
            SetB("m_RequireDepthTexture", true);
            SetB("m_RequireOpaqueTexture", true);
            Set("m_OpaqueDownsampling", 0);
            Set("m_MSAA", 1);
            Set("m_AdditionalLightsRenderingMode", 1);
            Set("m_AdditionalLightsPerObjectLimit", 8);
            SetB("m_AdditionalLightShadowsSupported", true);
            Set("m_AdditionalLightsShadowmapResolution", 4096);
            Set("m_AdditionalLightsShadowResolutionTierLow", 1024);
            Set("m_AdditionalLightsShadowResolutionTierMedium", 2048);
            Set("m_AdditionalLightsShadowResolutionTierHigh", 4096);
            Set("m_MainLightShadowmapResolution", 4096);
            SetF("m_ShadowDistance", 24f);
            Set("m_ShadowCascadeCount", 2);
            SetB("m_SoftShadowsSupported", true);
            Set("m_SoftShadowQuality", 3);
            SetB("m_SupportsLightCookies", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pc);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var fso = new SerializedObject(feature);
                var settings = fso.FindProperty("m_Settings");
                void F(string n, float v) { var p = settings.FindPropertyRelative(n); if (p != null) { if (p.propertyType == SerializedPropertyType.Float) p.floatValue = v; else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v > 0.5f; else p.intValue = (int)v; } else Debug.LogWarning("SSAO has no " + n); }
                F("Intensity", 2.4f); F("Radius", 0.42f); F("DirectLightingStrength", 0.55f); F("Downsample", 0); F("AfterOpaque", 0); F("Falloff", 60f);
                fso.ApplyModifiedPropertiesWithoutUndo();
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
        }
    }
}
