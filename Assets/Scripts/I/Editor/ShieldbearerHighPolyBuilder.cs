using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HUMAN.EditorTools
{
    public static class ShieldbearerHighPolyBuilder
    {
        private const string ModelDir = "Assets/Models/Shieldbearer";
        private const string TexDir = "Assets/Textures/Shieldbearer";
        private const string MatDir = "Assets/Materials/Shieldbearer";
        private const string PrefabPath = "Assets/Prefabs/InProgressEnemies/ShieldbearerPrefab.prefab";

        [MenuItem("HUMAN/Rebuild High-Poly Shieldbearer")]
        public static string RebuildAll()
        {
            Directory.CreateDirectory(ModelDir);
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);

            GeneratePbrTextures();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ConfigureNormalMapImports();

            Material steelMat, bronzeMat, underframeMat, energyMat;
            CreateMaterials(out steelMat, out bronzeMat, out underframeMat, out energyMat);

            var meshes = GenerateAllMeshes();
            AssetDatabase.SaveAssets();

            int totalTris = 0;
            int totalVerts = 0;
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null) return "ERR_NO_PREFAB";

            try
            {
                var oldVis = root.transform.Find("Visuals");
                if (oldVis != null) Object.DestroyImmediate(oldVis.gameObject);

                var visuals = new GameObject("Visuals");
                visuals.transform.SetParent(root.transform, false);

                var flashList = new List<Renderer>();

                GameObject AddMesh(string name, Transform parent, Mesh mesh, Material mat, Vector3 lp, Vector3 lr, Vector3 ls, bool flash)
                {
                    var g = new GameObject(name);
                    g.transform.SetParent(parent, false);
                    g.transform.localPosition = lp;
                    g.transform.localRotation = Quaternion.Euler(lr);
                    g.transform.localScale = ls;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = g.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    if (flash) flashList.Add(mr);
                    totalTris += mesh.triangles.Length / 3;
                    totalVerts += mesh.vertexCount;
                    return g;
                }

                var torso = new GameObject("TorsoGroup").transform;
                torso.SetParent(visuals.transform, false);
                AddMesh("CuirassChest", torso, meshes["Cuirass"], steelMat, new Vector3(0f, 1.32f, 0.02f), Vector3.zero, Vector3.one, true);
                AddMesh("ChestLowerBronze", torso, meshes["ChestDivider"], bronzeMat, new Vector3(0f, 1.04f, 0.03f), Vector3.zero, Vector3.one, true);
                AddMesh("AbdomenSeg1", torso, meshes["AbdomenSeg"], underframeMat, new Vector3(0f, 0.94f, 0.00f), Vector3.zero, new Vector3(1.02f, 1f, 1.00f), true);
                AddMesh("AbdomenSeg2", torso, meshes["AbdomenSeg"], underframeMat, new Vector3(0f, 0.85f, 0.00f), Vector3.zero, new Vector3(0.96f, 0.95f, 0.96f), true);
                AddMesh("TacticalBelt", torso, meshes["TacticalBelt"], bronzeMat, new Vector3(0f, 0.76f, 0.00f), Vector3.zero, Vector3.one, true);
                AddMesh("PelvisArmor", torso, meshes["Pelvis"], steelMat, new Vector3(0f, 0.64f, 0.00f), Vector3.zero, Vector3.one, true);
                AddMesh("GorgetCollar", torso, meshes["Gorget"], bronzeMat, new Vector3(0f, 1.59f, 0.02f), new Vector3(6f, 0f, 0f), Vector3.one, true);
                AddMesh("NeckUnderframe", torso, meshes["Neck"], underframeMat, new Vector3(0f, 1.66f, 0.02f), Vector3.zero, Vector3.one, true);
                AddMesh("BackWeakpointVent", torso, meshes["BackVent"], energyMat, new Vector3(0f, 1.28f, -0.29f), Vector3.zero, Vector3.one, false);

                for (int side = -1; side <= 1; side += 2)
                {
                    AddMesh(side < 0 ? "BackExhaust_L" : "BackExhaust_R", torso, meshes["BackExhaust"], underframeMat,
                        new Vector3(side * 0.24f, 1.62f, -0.24f), new Vector3(-20f, 0f, side * -22f), Vector3.one, true);
                }

                var helm = new GameObject("HelmGroup").transform;
                helm.SetParent(visuals.transform, false);
                helm.localPosition = new Vector3(0f, 1.79f, 0.04f);
                AddMesh("HelmDome", helm, meshes["HelmDome"], steelMat, Vector3.zero, Vector3.zero, Vector3.one, true);
                AddMesh("HelmCrest", helm, meshes["HelmCrest"], bronzeMat, Vector3.zero, Vector3.zero, Vector3.one, true);
                AddMesh("HelmFaceplate", helm, meshes["Faceplate"], bronzeMat, new Vector3(0f, -0.105f, 0.005f), Vector3.zero, new Vector3(0.75f, 0.72f, 0.90f), true);
                AddMesh("HelmVisorRecessed", helm, meshes["VisorSlit"], energyMat, new Vector3(0f, 0.005f, 0.005f), Vector3.zero, Vector3.one, false);

                for (int side = -1; side <= 1; side += 2)
                {
                    var arm = new GameObject(side < 0 ? "Arm_L" : "Arm_R").transform;
                    arm.SetParent(visuals.transform, false);
                    arm.localPosition = new Vector3(side * 0.50f, 1.48f, 0.00f);

                    Vector3 flip = new Vector3(side, 1f, 1f);
                    AddMesh("PauldronShell", arm, meshes["PauldronShell"], steelMat, Vector3.zero, Vector3.zero, flip, true);
                    AddMesh("PauldronBronzeTrim", arm, meshes["PauldronTrim"], bronzeMat, Vector3.zero, Vector3.zero, flip, true);
                    AddMesh("UpperArm", arm, meshes["UpperArm"], steelMat, new Vector3(side * 0.12f, -0.24f, 0f), new Vector3(0f, 0f, side * 6f), Vector3.one, true);
                    AddMesh("ElbowJoint", arm, meshes["ElbowJoint"], underframeMat, new Vector3(side * 0.15f, -0.43f, 0.02f), Vector3.zero, Vector3.one, true);

                    if (side > 0)
                    {
                        AddMesh("GauntletR", arm, meshes["Gauntlet"], steelMat, new Vector3(0.18f, -0.62f, 0.09f), new Vector3(-16f, 0f, 0f), Vector3.one, true);
                        AddMesh("WristCuffR", arm, meshes["WristCuff"], bronzeMat, new Vector3(0.18f, -0.75f, 0.13f), new Vector3(-16f, 0f, 0f), Vector3.one, true);
                        AddMesh("HeavyFistR", arm, meshes["HeavyFist"], underframeMat, new Vector3(0.18f, -0.87f, 0.17f), new Vector3(-12f, 0f, 0f), Vector3.one, true);
                    }
                    else
                    {
                        AddMesh("GauntletL", arm, meshes["Gauntlet"], steelMat, new Vector3(-0.10f, -0.54f, 0.24f), new Vector3(54f, 0f, 0f), Vector3.one, true);
                        AddMesh("WristCuffL", arm, meshes["WristCuff"], bronzeMat, new Vector3(-0.08f, -0.58f, 0.37f), new Vector3(54f, 0f, 0f), Vector3.one, true);
                    }
                }

                Transform legLTf = null, legRTf = null;
                for (int side = -1; side <= 1; side += 2)
                {
                    var leg = new GameObject(side < 0 ? "LegL" : "LegR").transform;
                    leg.SetParent(visuals.transform, false);
                    leg.localPosition = new Vector3(side * 0.24f, 0.68f, 0.00f);
                    if (side < 0) legLTf = leg; else legRTf = leg;

                    Vector3 flip = new Vector3(side, 1f, 1f);
                    AddMesh("ThighArmor", leg, meshes["Thigh"], steelMat, new Vector3(0f, -0.14f, 0f), Vector3.zero, flip, true);
                    AddMesh("ThighBronzeTrim", leg, meshes["ThighTrim"], bronzeMat, new Vector3(side * 0.13f, -0.14f, 0f), Vector3.zero, Vector3.one, true);
                    AddMesh("KneeJoint", leg, meshes["KneeJoint"], underframeMat, new Vector3(0f, -0.30f, 0f), Vector3.zero, Vector3.one, true);
                    AddMesh("KneeGuardBronze", leg, meshes["KneeGuard"], bronzeMat, new Vector3(0f, -0.30f, 0.14f), new Vector3(10f, 0f, 0f), Vector3.one, true);
                    AddMesh("GreaveArmor", leg, meshes["Greave"], steelMat, new Vector3(0f, -0.49f, 0f), Vector3.zero, Vector3.one, true);
                    AddMesh("AnkleCuffBronze", leg, meshes["AnkleCuff"], bronzeMat, new Vector3(0f, -0.60f, 0.02f), Vector3.zero, Vector3.one, true);
                    AddMesh("CombatBoot", leg, meshes["CombatBoot"], steelMat, new Vector3(0f, -0.68f, 0.07f), Vector3.zero, Vector3.one, true);
                    AddMesh("BootBronzeTrim", leg, meshes["BootTrim"], bronzeMat, new Vector3(0f, -0.68f, 0.07f), Vector3.zero, Vector3.one, true);
                }

                var shieldRoot = new GameObject("ShieldRoot").transform;
                shieldRoot.SetParent(visuals.transform, false);
                shieldRoot.localPosition = new Vector3(-0.10f, 0.96f, 0.56f);
                shieldRoot.localRotation = Quaternion.Euler(-4f, 0f, 0f);

                AddMesh("BulwarkPlate", shieldRoot, meshes["ShieldPlate"], steelMat, Vector3.zero, Vector3.zero, Vector3.one, true);
                AddMesh("ShieldBronzeFrame", shieldRoot, meshes["ShieldFrame"], bronzeMat, new Vector3(0f, 0f, 0.01f), Vector3.zero, Vector3.one, true);
                AddMesh("ShieldXChannels", shieldRoot, meshes["ShieldXChannels"], bronzeMat, new Vector3(0f, 0f, 0.055f), Vector3.zero, Vector3.one, true);
                AddMesh("ShieldEnergySlits", shieldRoot, meshes["ShieldSlits"], energyMat, new Vector3(0f, 0f, 0.068f), Vector3.zero, Vector3.one, false);
                AddMesh("ShieldCoreHousing", shieldRoot, meshes["ShieldCoreHousing"], bronzeMat, new Vector3(0f, 0f, 0.065f), Vector3.zero, Vector3.one, true);
                var coreGo = AddMesh("KineticChargeBar", shieldRoot, meshes["ShieldCoreOrb"], energyMat, new Vector3(0f, 0f, 0.115f), Vector3.zero, Vector3.one, false);
                var kinBarMr = coreGo.GetComponent<MeshRenderer>();

                var lightGo = new GameObject("ShieldLight");
                lightGo.transform.SetParent(shieldRoot, false);
                lightGo.transform.localPosition = new Vector3(0f, 0f, 0.30f);
                var sLight = lightGo.AddComponent<Light>();
                sLight.type = LightType.Point;
                sLight.color = new Color(1.0f, 0.68f, 0.26f, 1f);
                sLight.range = 1.65f;
                sLight.intensity = 0.85f;
                sLight.shadows = LightShadows.None;

                var rig = root.GetComponent<HUMAN.Enemies.Common.EnemyProceduralRig>();
                if (rig != null)
                {
                    var rigSo = new SerializedObject(rig);
                    rigSo.FindProperty("visualRoot").objectReferenceValue = visuals.transform;
                    rigSo.FindProperty("legLeft").objectReferenceValue = legLTf;
                    rigSo.FindProperty("legRight").objectReferenceValue = legRTf;
                    var fp = rigSo.FindProperty("flashRenderers");
                    fp.arraySize = flashList.Count;
                    for (int i = 0; i < flashList.Count; i++) fp.GetArrayElementAtIndex(i).objectReferenceValue = flashList[i];
                    rigSo.ApplyModifiedPropertiesWithoutUndo();
                }

                var brain = root.GetComponent<HUMAN.Enemies.Shieldbearer.ShieldbearerBrain>();
                if (brain != null)
                {
                    var brainSo = new SerializedObject(brain);
                    brainSo.FindProperty("shieldTransform").objectReferenceValue = shieldRoot;
                    brainSo.FindProperty("kineticBarRenderer").objectReferenceValue = kinBarMr;
                    brainSo.FindProperty("shieldLight").objectReferenceValue = sLight;
                    brainSo.FindProperty("proceduralRig").objectReferenceValue = rig;
                    brainSo.ApplyModifiedPropertiesWithoutUndo();
                }

                var rends = visuals.GetComponentsInChildren<MeshRenderer>(true);
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return "HIGHPOLY_OK | Meshes=" + meshes.Count + " | Rends=" + rends.Length + " | Tris=" + totalTris + " | Verts=" + totalVerts + " | MinY=" + b.min.y.ToString("F3") + " | MaxY=" + b.max.y.ToString("F3");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void GeneratePbrTextures()
        {
            int s = 1024;

            var steelBase = new Color[s * s];
            var steelHeight = new float[s * s];
            var steelMet = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float n1 = Mathf.PerlinNoise(u * 10f + 1.3f, v * 10f + 2.7f);
                    float n2 = Mathf.PerlinNoise(u * 32f + 5.1f, v * 32f + 4.3f);
                    float n3 = Mathf.PerlinNoise(u * 96f + 8.9f, v * 96f + 1.1f);
                    float fbm = n1 * 0.50f + n2 * 0.35f + n3 * 0.15f;

                    Color c = Color.Lerp(new Color(0.31f, 0.34f, 0.37f, 1f), new Color(0.41f, 0.44f, 0.48f, 1f), fbm);
                    float hVal = 0.5f + (fbm - 0.5f) * 0.08f;
                    float smooth = Mathf.Lerp(0.35f, 0.46f, n2);

                    float gx = (u * 4f) % 1f;
                    float gy = (v * 4f) % 1f;
                    if (gx < 0.008f || gy < 0.008f)
                    {
                        c = Color.Lerp(c, new Color(0.16f, 0.18f, 0.20f, 1f), 0.70f);
                        hVal -= 0.30f;
                        smooth *= 0.6f;
                    }
                    else if (gx < 0.016f || gy < 0.016f)
                    {
                        c = Color.Lerp(c, new Color(0.56f, 0.60f, 0.63f, 1f), 0.35f);
                        hVal += 0.08f;
                    }

                    float rx = Mathf.Abs(gx - 0.055f);
                    float ry = Mathf.Abs(gy - 0.055f);
                    float rd = rx * rx + ry * ry;
                    if (rd < 0.00022f)
                    {
                        hVal += 0.25f * (1f - rd / 0.00022f);
                        c = Color.Lerp(c, new Color(0.48f, 0.51f, 0.55f, 1f), 0.35f);
                    }

                    float rustN = Mathf.PerlinNoise(u * 8f + 12.4f, v * 8f + 3.9f) * Mathf.PerlinNoise(u * 22f + 2.1f, v * 22f + 9.5f);
                    float rustM = Mathf.Clamp01((rustN - 0.38f) * 3.5f);
                    if (rustM > 0.01f)
                    {
                        c = Color.Lerp(c, new Color(0.46f, 0.30f, 0.19f, 1f), rustM * 0.45f);
                        smooth = Mathf.Lerp(smooth, 0.20f, rustM * 0.6f);
                    }

                    float scratch = Mathf.PerlinNoise(u * 120f + 3.4f, v * 28f + 6.1f);
                    if (scratch > 0.87f)
                    {
                        c = Color.Lerp(c, new Color(0.62f, 0.66f, 0.70f, 1f), 0.38f);
                        hVal -= 0.08f;
                        smooth = Mathf.Min(0.58f, smooth + 0.12f);
                    }

                    int idx = y * s + x;
                    steelBase[idx] = c;
                    steelHeight[idx] = Mathf.Clamp01(hVal);
                    steelMet[idx] = new Color(0.78f, 0.78f, 0.78f, smooth);
                }
            }
            SaveTex(TexDir + "/ShieldbearerSteel_Base.png", s, s, steelBase);
            SaveTex(TexDir + "/ShieldbearerSteel_MetGloss.png", s, s, steelMet);
            SaveTex(TexDir + "/ShieldbearerSteel_Normal.png", s, s, HeightToNormal(steelHeight, s, s, 2.2f));

            var bronzeBase = new Color[s * s];
            var bronzeHeight = new float[s * s];
            var bronzeMet = new Color[s * s];

            for (int y = 0; y < s; y++)
            {
                float v = y / (float)s;
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    float n1 = Mathf.PerlinNoise(u * 11f + 4.2f, v * 11f + 6.8f);
                    float n2 = Mathf.PerlinNoise(u * 36f + 1.9f, v * 36f + 8.4f);
                    float micro = Mathf.PerlinNoise(u * 110f + 7.1f, v * 110f + 2.3f);
                    float fbm = n1 * 0.48f + n2 * 0.34f + micro * 0.18f;

                    Color warmMid = new Color(0.64f, 0.47f, 0.31f, 1f);
                    Color warmHi = new Color(0.74f, 0.56f, 0.37f, 1f);
                    Color deepCrevice = new Color(0.33f, 0.23f, 0.14f, 1f);

                    Color c = Color.Lerp(warmMid, warmHi, fbm);
                    float pat = Mathf.Clamp01((0.42f - n1) * 2.2f);
                    c = Color.Lerp(c, deepCrevice, pat * 0.55f);

                    float hVal = 0.5f + (micro - 0.5f) * 0.06f;
                    float smooth = Mathf.Lerp(0.38f, 0.49f, n2);

                    if (n2 > 0.76f)
                    {
                        c = Color.Lerp(c, new Color(0.83f, 0.67f, 0.46f, 1f), 0.30f);
                        smooth = Mathf.Min(0.55f, smooth + 0.06f);
                    }

                    int idx = y * s + x;
                    bronzeBase[idx] = c;
                    bronzeHeight[idx] = Mathf.Clamp01(hVal);
                    bronzeMet[idx] = new Color(0.75f, 0.75f, 0.75f, smooth);
                }
            }
            SaveTex(TexDir + "/ShieldbearerBronze_Base.png", s, s, bronzeBase);
            SaveTex(TexDir + "/ShieldbearerBronze_MetGloss.png", s, s, bronzeMet);
            SaveTex(TexDir + "/ShieldbearerBronze_Normal.png", s, s, HeightToNormal(bronzeHeight, s, s, 1.5f));

            int es = 512;
            var eBase = new Color[es * es];
            for (int y = 0; y < es; y++)
            {
                float dy = (y / (float)es - 0.5f) * 2f;
                for (int x = 0; x < es; x++)
                {
                    float dx = (x / (float)es - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color outer = new Color(0.80f, 0.37f, 0.06f, 1f);
                    Color mid = new Color(1.00f, 0.63f, 0.16f, 1f);
                    Color hot = new Color(1.00f, 0.94f, 0.66f, 1f);
                    Color c = Color.Lerp(outer, mid, Mathf.Clamp01(1f - r * 0.75f));
                    c = Color.Lerp(c, hot, Mathf.Pow(Mathf.Clamp01(1f - r * 1.05f), 1.8f));
                    eBase[y * es + x] = c;
                }
            }
            SaveTex(TexDir + "/ShieldbearerEnergy_Base.png", es, es, eBase);
        }

        private static void ConfigureNormalMapImports()
        {
            string[] norms = new string[] {
                TexDir + "/ShieldbearerSteel_Normal.png",
                TexDir + "/ShieldbearerBronze_Normal.png"
            };
            foreach (var p in norms)
            {
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
            }
        }

        private static Color[] HeightToNormal(float[] h, int w, int ht, float strength)
        {
            var outC = new Color[w * ht];
            for (int y = 0; y < ht; y++)
            {
                int ym = (y - 1 + ht) % ht;
                int yp = (y + 1) % ht;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;
                    float dx = (h[y * w + xp] - h[y * w + xm]) * strength;
                    float dy = (h[yp * w + x] - h[ym * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    outC[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return outC;
        }

        private static void SaveTex(string path, int w, int h, Color[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        private static void CreateMaterials(out Material steelMat, out Material bronzeMat, out Material underframeMat, out Material energyMat)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material LoadOrCreate(string path)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                else m.shader = lit;
                return m;
            }

            steelMat = LoadOrCreate(MatDir + "/ShieldbearerSteel_Mat.mat");
            steelMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerSteel_Base.png"));
            steelMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerSteel_Normal.png"));
            steelMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerSteel_MetGloss.png"));
            steelMat.EnableKeyword("_NORMALMAP");
            steelMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            steelMat.SetColor("_BaseColor", Color.white);
            steelMat.SetFloat("_Metallic", 0.78f);
            steelMat.SetFloat("_Smoothness", 0.42f);
            steelMat.SetFloat("_BumpScale", 0.75f);
            steelMat.DisableKeyword("_EMISSION");
            steelMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(steelMat);

            bronzeMat = LoadOrCreate(MatDir + "/ShieldbearerBronze_Mat.mat");
            bronzeMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerBronze_Base.png"));
            bronzeMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerBronze_Normal.png"));
            bronzeMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerBronze_MetGloss.png"));
            bronzeMat.EnableKeyword("_NORMALMAP");
            bronzeMat.EnableKeyword("_METALLICSPECGLOSSMAP");
            bronzeMat.SetColor("_BaseColor", Color.white);
            bronzeMat.SetFloat("_Metallic", 0.75f);
            bronzeMat.SetFloat("_Smoothness", 0.44f);
            bronzeMat.SetFloat("_BumpScale", 0.65f);
            bronzeMat.DisableKeyword("_EMISSION");
            bronzeMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(bronzeMat);

            underframeMat = LoadOrCreate(MatDir + "/ShieldbearerUnderframe_Mat.mat");
            underframeMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerSteel_Base.png"));
            underframeMat.SetColor("_BaseColor", new Color(0.45f, 0.48f, 0.52f, 1f));
            underframeMat.SetFloat("_Metallic", 0.60f);
            underframeMat.SetFloat("_Smoothness", 0.30f);
            underframeMat.DisableKeyword("_EMISSION");
            underframeMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(underframeMat);

            energyMat = LoadOrCreate(MatDir + "/ShieldbearerEnergy_Mat.mat");
            var eTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/ShieldbearerEnergy_Base.png");
            energyMat.SetTexture("_BaseMap", eTex);
            energyMat.SetColor("_BaseColor", new Color(1.0f, 0.78f, 0.32f, 1f));
            energyMat.SetTexture("_EmissionMap", eTex);
            energyMat.EnableKeyword("_EMISSION");
            energyMat.SetColor("_EmissionColor", new Color(1.0f, 0.65f, 0.20f, 1f) * 1.65f);
            energyMat.SetFloat("_Metallic", 0.05f);
            energyMat.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(energyMat);
        }

        private static Dictionary<string, Mesh> GenerateAllMeshes()
        {
            var dict = new Dictionary<string, Mesh>();
            Mesh SaveMesh(string key, Mesh m)
            {
                string path = ModelDir + "/SB_" + key + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null)
                {
                    existing.Clear();
                    existing.vertices = m.vertices;
                    existing.normals = m.normals;
                    existing.tangents = m.tangents;
                    existing.uv = m.uv;
                    existing.triangles = m.triangles;
                    existing.RecalculateBounds();
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(m);
                    dict[key] = existing;
                    return existing;
                }
                AssetDatabase.CreateAsset(m, path);
                dict[key] = m;
                return m;
            }

            SaveMesh("HelmDome", BuildHelmetDome(32, 20));
            SaveMesh("HelmCrest", BuildHelmetCrest(24));
            SaveMesh("Faceplate", BuildBeveledBox(0.24f, 0.20f, 0.16f, 0.03f, 2, new Vector3(0f, 0f, 0.11f)));
            SaveMesh("VisorSlit", BuildRecessedVisorSlit(20));
            SaveMesh("Gorget", BuildGorgetCollar(32));
            SaveMesh("Neck", BuildLatheCylinder(24, 0.14f, 0.15f, 0.20f, 0.02f));
            SaveMesh("Cuirass", BuildCuirassChest());
            SaveMesh("ChestDivider", BuildBeveledBox(0.64f, 0.12f, 0.48f, 0.028f, 2, Vector3.zero));
            SaveMesh("AbdomenSeg", BuildCurvedAbdomenSegment(24, 0.56f, 0.10f, 0.44f));
            SaveMesh("TacticalBelt", BuildSegmentedBelt(10));
            SaveMesh("Pelvis", BuildBeveledBox(0.54f, 0.18f, 0.42f, 0.04f, 2, Vector3.zero));
            SaveMesh("BackVent", BuildBeveledBox(0.30f, 0.26f, 0.08f, 0.02f, 2, Vector3.zero));
            SaveMesh("BackExhaust", BuildRidgedExhaustPipe(28));

            SaveMesh("PauldronShell", BuildClamshellPauldron(32, 16, 0.30f, 0.28f, 0.30f, false));
            SaveMesh("PauldronTrim", BuildClamshellPauldron(32, 10, 0.32f, 0.30f, 0.32f, true));
            SaveMesh("UpperArm", BuildLatheCylinder(24, 0.12f, 0.11f, 0.34f, 0.025f));
            SaveMesh("ElbowJoint", BuildUvSphere(24, 14, 0.11f, 0.10f, 0.11f));
            SaveMesh("Gauntlet", BuildTaperedBeveledLimb(24, 0.14f, 0.11f, 0.34f));
            SaveMesh("WristCuff", BuildLatheCylinder(24, 0.135f, 0.135f, 0.085f, 0.018f));
            SaveMesh("HeavyFist", BuildBeveledBox(0.22f, 0.20f, 0.24f, 0.04f, 3, Vector3.zero));

            SaveMesh("Thigh", BuildTaperedBeveledLimb(24, 0.17f, 0.145f, 0.34f));
            SaveMesh("ThighTrim", BuildBeveledBox(0.07f, 0.30f, 0.22f, 0.018f, 2, Vector3.zero));
            SaveMesh("KneeJoint", BuildUvSphere(24, 14, 0.125f, 0.11f, 0.13f));
            SaveMesh("KneeGuard", BuildFacetedKneeGuard());
            SaveMesh("Greave", BuildSculptedGreave(24, 16));
            SaveMesh("AnkleCuff", BuildLatheCylinder(24, 0.17f, 0.18f, 0.09f, 0.02f));
            SaveMesh("CombatBoot", BuildCombatBoot(false));
            SaveMesh("BootTrim", BuildCombatBoot(true));

            SaveMesh("ShieldPlate", BuildBeveledCoffin(0.92f, 1.56f, 0.11f, 0.035f, false));
            SaveMesh("ShieldFrame", BuildCoffinHollowFrame(0.92f, 1.56f, 1.06f, 1.70f, 0.13f, 0.025f));
            SaveMesh("ShieldXChannels", BuildShieldXChannels(false));
            SaveMesh("ShieldSlits", BuildShieldXChannels(true));
            SaveMesh("ShieldCoreHousing", BuildBeveledOctagon(0.22f, 0.085f, 0.025f));
            SaveMesh("ShieldCoreOrb", BuildUvSphere(28, 16, 0.125f, 0.125f, 0.045f));

            return dict;
        }

        private class MeshBuilder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                UV.Add(ua); UV.Add(ub); UV.Add(uc); UV.Add(ud);
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
                T.Add(i); T.Add(i + 2); T.Add(i + 3);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c);
                UV.Add(ua); UV.Add(ub); UV.Add(uc);
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }

            public void Merge(Mesh other, Matrix4x4 m)
            {
                int baseIdx = V.Count;
                var ov = other.vertices;
                var ouv = other.uv;
                var ot = other.triangles;
                for (int i = 0; i < ov.Length; i++)
                {
                    V.Add(m.MultiplyPoint3x4(ov[i]));
                    UV.Add(i < ouv.Length ? ouv[i] : Vector2.zero);
                }
                for (int i = 0; i < ot.Length; i++) T.Add(baseIdx + ot[i]);
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh();
                mesh.indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.vertices = V.ToArray();
                mesh.uv = UV.ToArray();
                mesh.triangles = T.ToArray();
                mesh.RecalculateNormals();
                SmoothCoincidentNormals(mesh, 42f);
                mesh.RecalculateTangents();
                SanitizeNormalsAndTangents(mesh);
                mesh.RecalculateBounds();
                return mesh;
            }

            private static void SanitizeNormalsAndTangents(Mesh mesh)
            {
                var norms = mesh.normals;
                if (norms != null && norms.Length > 0)
                {
                    for (int i = 0; i < norms.Length; i++)
                    {
                        Vector3 n = norms[i];
                        if (float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z) ||
                            float.IsInfinity(n.x) || float.IsInfinity(n.y) || float.IsInfinity(n.z) ||
                            n.sqrMagnitude < 0.0001f)
                        {
                            norms[i] = Vector3.up;
                        }
                        else
                        {
                            norms[i] = n.normalized;
                        }
                    }
                    mesh.normals = norms;
                }

                var tans = mesh.tangents;
                if (tans != null && tans.Length > 0)
                {
                    for (int i = 0; i < tans.Length; i++)
                    {
                        Vector4 t = tans[i];
                        Vector3 xyz = new Vector3(t.x, t.y, t.z);
                        if (float.IsNaN(t.x) || float.IsNaN(t.y) || float.IsNaN(t.z) || float.IsNaN(t.w) ||
                            float.IsInfinity(t.x) || float.IsInfinity(t.y) || float.IsInfinity(t.z) ||
                            xyz.sqrMagnitude < 0.0001f)
                        {
                            Vector3 n = (norms != null && i < norms.Length) ? norms[i] : Vector3.up;
                            Vector3 fallback = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                            tans[i] = new Vector4(fallback.x, fallback.y, fallback.z, 1f);
                        }
                        else
                        {
                            xyz.Normalize();
                            tans[i] = new Vector4(xyz.x, xyz.y, xyz.z, t.w < 0f ? -1f : 1f);
                        }
                    }
                    mesh.tangents = tans;
                }
            }

            private static void SmoothCoincidentNormals(Mesh mesh, float angleLimitDeg)
            {
                var verts = mesh.vertices;
                var norms = mesh.normals;
                if (verts.Length == 0 || norms.Length != verts.Length) return;
                float cosLimit = Mathf.Cos(angleLimitDeg * Mathf.Deg2Rad);
                var buckets = new Dictionary<long, List<int>>(verts.Length);
                for (int i = 0; i < verts.Length; i++)
                {
                    long kx = Mathf.RoundToInt(verts[i].x * 2000f);
                    long ky = Mathf.RoundToInt(verts[i].y * 2000f);
                    long kz = Mathf.RoundToInt(verts[i].z * 2000f);
                    long key = (kx * 73856093L) ^ (ky * 19349663L) ^ (kz * 83492791L);
                    if (!buckets.TryGetValue(key, out var list))
                    {
                        list = new List<int>(4);
                        buckets[key] = list;
                    }
                    list.Add(i);
                }
                var outNorms = new Vector3[norms.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    long kx = Mathf.RoundToInt(verts[i].x * 2000f);
                    long ky = Mathf.RoundToInt(verts[i].y * 2000f);
                    long kz = Mathf.RoundToInt(verts[i].z * 2000f);
                    long key = (kx * 73856093L) ^ (ky * 19349663L) ^ (kz * 83492791L);
                    var list = buckets[key];
                    Vector3 sum = Vector3.zero;
                    Vector3 n0 = norms[i];
                    for (int k = 0; k < list.Count; k++)
                    {
                        Vector3 nk = norms[list[k]];
                        if (Vector3.Dot(n0, nk) >= cosLimit) sum += nk;
                    }
                    outNorms[i] = sum.sqrMagnitude > 0.0001f ? sum.normalized : n0;
                }
                mesh.normals = outNorms;
            }
        }

        private static Mesh BuildUvSphere(int segU, int segV, float rx, float ry, float rz)
        {
            var mb = new MeshBuilder();
            for (int iv = 0; iv < segV; iv++)
            {
                float v0 = iv / (float)segV;
                float v1 = (iv + 1) / (float)segV;
                float p0 = (v0 - 0.5f) * Mathf.PI;
                float p1 = (v1 - 0.5f) * Mathf.PI;
                for (int iu = 0; iu < segU; iu++)
                {
                    float u0 = iu / (float)segU;
                    float u1 = (iu + 1) / (float)segU;
                    float t0 = u0 * Mathf.PI * 2f;
                    float t1 = u1 * Mathf.PI * 2f;

                    Vector3 a = new Vector3(Mathf.Cos(p0) * Mathf.Cos(t0) * rx, Mathf.Sin(p0) * ry, Mathf.Cos(p0) * Mathf.Sin(t0) * rz);
                    Vector3 b = new Vector3(Mathf.Cos(p0) * Mathf.Cos(t1) * rx, Mathf.Sin(p0) * ry, Mathf.Cos(p0) * Mathf.Sin(t1) * rz);
                    Vector3 c = new Vector3(Mathf.Cos(p1) * Mathf.Cos(t1) * rx, Mathf.Sin(p1) * ry, Mathf.Cos(p1) * Mathf.Sin(t1) * rz);
                    Vector3 d = new Vector3(Mathf.Cos(p1) * Mathf.Cos(t0) * rx, Mathf.Sin(p1) * ry, Mathf.Cos(p1) * Mathf.Sin(t0) * rz);
                    mb.AddQuad(a, b, c, d, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildHelmetDome(int segU, int segV)
        {
            var mb = new MeshBuilder();
            for (int iv = 0; iv < segV; iv++)
            {
                float v0 = iv / (float)segV;
                float v1 = (iv + 1) / (float)segV;
                float p0 = Mathf.Lerp(-0.38f * Mathf.PI, 0.5f * Mathf.PI, v0);
                float p1 = Mathf.Lerp(-0.38f * Mathf.PI, 0.5f * Mathf.PI, v1);

                for (int iu = 0; iu < segU; iu++)
                {
                    float u0 = iu / (float)segU;
                    float u1 = (iu + 1) / (float)segU;
                    float t0 = u0 * Mathf.PI * 2f;
                    float t1 = u1 * Mathf.PI * 2f;

                    Vector3 Eval(float p, float t)
                    {
                        float x = Mathf.Cos(p) * Mathf.Sin(t) * 0.20f;
                        float y = Mathf.Sin(p) * 0.22f;
                        float z = Mathf.Cos(p) * Mathf.Cos(t) * 0.21f;
                        if (Mathf.Abs(x) > 0.14f) x = Mathf.Sign(x) * (0.14f + (Mathf.Abs(x) - 0.14f) * 0.65f);
                        if (z > 0.12f && y > -0.04f && y < 0.055f && Mathf.Abs(x) < 0.14f)
                        {
                            float vDepth = 1f - Mathf.Abs(x) / 0.14f;
                            z -= 0.032f * vDepth;
                        }
                        return new Vector3(x, y, z);
                    }

                    mb.AddQuad(Eval(p0, t0), Eval(p1, t0), Eval(p1, t1), Eval(p0, t1),
                        new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildHelmetCrest(int segs)
        {
            var mb = new MeshBuilder();
            float halfW = 0.042f;
            float thick = 0.022f;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float a0 = Mathf.Lerp(0.12f * Mathf.PI, 0.90f * Mathf.PI, t0);
                float a1 = Mathf.Lerp(0.12f * Mathf.PI, 0.90f * Mathf.PI, t1);

                Vector3 p0In = new Vector3(0f, Mathf.Sin(a0) * 0.215f, Mathf.Cos(a0) * 0.205f);
                Vector3 p1In = new Vector3(0f, Mathf.Sin(a1) * 0.215f, Mathf.Cos(a1) * 0.205f);
                Vector3 n0 = new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0)).normalized;
                Vector3 n1 = new Vector3(0f, Mathf.Sin(a1), Mathf.Cos(a1)).normalized;
                Vector3 p0Out = p0In + n0 * thick;
                Vector3 p1Out = p1In + n1 * thick;

                Vector3 l0 = p0Out - Vector3.right * halfW;
                Vector3 r0 = p0Out + Vector3.right * halfW;
                Vector3 l1 = p1Out - Vector3.right * halfW;
                Vector3 r1 = p1Out + Vector3.right * halfW;
                Vector3 bl0 = p0In - Vector3.right * (halfW * 1.18f);
                Vector3 br0 = p0In + Vector3.right * (halfW * 1.18f);
                Vector3 bl1 = p1In - Vector3.right * (halfW * 1.18f);
                Vector3 br1 = p1In + Vector3.right * (halfW * 1.18f);

                mb.AddQuad(l0, r0, r1, l1, new Vector2(0, t0), new Vector2(1, t0), new Vector2(1, t1), new Vector2(0, t1));
                mb.AddQuad(bl0, l0, l1, bl1, new Vector2(0, t0), new Vector2(0.5f, t0), new Vector2(0.5f, t1), new Vector2(0, t1));
                mb.AddQuad(r0, br0, br1, r1, new Vector2(0.5f, t0), new Vector2(1, t0), new Vector2(1, t1), new Vector2(0.5f, t1));
            }
            return mb.ToMesh();
        }

        private static Mesh BuildRecessedVisorSlit(int segs)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float x0 = Mathf.Lerp(-0.125f, 0.125f, t0);
                float x1 = Mathf.Lerp(-0.125f, 0.125f, t1);

                float yMid0 = -0.022f + Mathf.Abs(x0) * 0.24f;
                float yMid1 = -0.022f + Mathf.Abs(x1) * 0.24f;
                float halfH0 = Mathf.Lerp(0.024f, 0.011f, Mathf.Abs(x0) / 0.125f);
                float halfH1 = Mathf.Lerp(0.024f, 0.011f, Mathf.Abs(x1) / 0.125f);

                float z0 = Mathf.Sqrt(Mathf.Max(0.005f, 0.195f * 0.195f - x0 * x0)) + 0.002f;
                float z1 = Mathf.Sqrt(Mathf.Max(0.005f, 0.195f * 0.195f - x1 * x1)) + 0.002f;

                mb.AddQuad(
                    new Vector3(x0, yMid0 - halfH0, z0),
                    new Vector3(x1, yMid1 - halfH1, z1),
                    new Vector3(x1, yMid1 + halfH1, z1),
                    new Vector3(x0, yMid0 + halfH0, z0),
                    new Vector2(t0, 0f), new Vector2(t1, 0f), new Vector2(t1, 1f), new Vector2(t0, 1f));
            }
            return mb.ToMesh();
        }

        private static Mesh BuildGorgetCollar(int segs)
        {
            var mb = new MeshBuilder();
            float rIn = 0.19f, rOut = 0.29f, h = 0.11f;
            for (int i = 0; i < segs; i++)
            {
                float u0 = i / (float)segs;
                float u1 = (i + 1) / (float)segs;
                float a0 = u0 * Mathf.PI * 2f;
                float a1 = u1 * Mathf.PI * 2f;

                Vector3 c0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0));
                Vector3 c1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));

                Vector3 tIn0 = c0 * rIn + Vector3.up * (h * 0.5f);
                Vector3 tIn1 = c1 * rIn + Vector3.up * (h * 0.5f);
                Vector3 tOut0 = c0 * (rOut * 0.92f) + Vector3.up * (h * 0.45f);
                Vector3 tOut1 = c1 * (rOut * 0.92f) + Vector3.up * (h * 0.45f);
                Vector3 bOut0 = c0 * rOut - Vector3.up * (h * 0.5f);
                Vector3 bOut1 = c1 * rOut - Vector3.up * (h * 0.5f);
                Vector3 bIn0 = c0 * rIn - Vector3.up * (h * 0.5f);
                Vector3 bIn1 = c1 * rIn - Vector3.up * (h * 0.5f);

                mb.AddQuad(tIn0, tIn1, tOut1, tOut0, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 0.33f), new Vector2(u0, 0.33f));
                mb.AddQuad(tOut0, tOut1, bOut1, bOut0, new Vector2(u0, 0.33f), new Vector2(u1, 0.33f), new Vector2(u1, 0.75f), new Vector2(u0, 0.75f));
                mb.AddQuad(bIn1, bIn0, tIn0, tIn1, new Vector2(u1, 0.75f), new Vector2(u0, 0.75f), new Vector2(u0, 1f), new Vector2(u1, 1f));
            }
            return mb.ToMesh();
        }

        private static Mesh BuildClamshellPauldron(int segU, int segV, float rx, float ry, float rz, bool trimOnly)
        {
            var mb = new MeshBuilder();
            float vStart = trimOnly ? 0.0f : 0.14f;
            float vEnd = trimOnly ? 0.22f : 1.0f;
            float thick = trimOnly ? 0.036f : 0.026f;

            for (int iv = 0; iv < segV; iv++)
            {
                float t0 = Mathf.Lerp(vStart, vEnd, iv / (float)segV);
                float t1 = Mathf.Lerp(vStart, vEnd, (iv + 1) / (float)segV);
                float phi0 = Mathf.Lerp(-0.22f * Mathf.PI, 0.48f * Mathf.PI, t0);
                float phi1 = Mathf.Lerp(-0.22f * Mathf.PI, 0.48f * Mathf.PI, t1);

                for (int iu = 0; iu < segU; iu++)
                {
                    float u0 = iu / (float)segU;
                    float u1 = (iu + 1) / (float)segU;
                    float th0 = Mathf.Lerp(-0.42f * Mathf.PI, 0.65f * Mathf.PI, u0);
                    float th1 = Mathf.Lerp(-0.42f * Mathf.PI, 0.65f * Mathf.PI, u1);

                    Vector3 Eval(float p, float th, float rOff)
                    {
                        float x = (Mathf.Cos(p) * Mathf.Cos(th) * (rx + rOff)) + 0.06f;
                        float y = Mathf.Sin(p) * (ry + rOff) - 0.02f;
                        float z = Mathf.Cos(p) * Mathf.Sin(th) * (rz + rOff);
                        if (x < -0.04f) x = -0.04f + (x + 0.04f) * 0.35f;
                        return new Vector3(x, y, z);
                    }

                    Vector3 a = Eval(phi0, th0, 0f);
                    Vector3 b = Eval(phi0, th1, 0f);
                    Vector3 c = Eval(phi1, th1, 0f);
                    Vector3 d = Eval(phi1, th0, 0f);
                    mb.AddQuad(a, d, c, b, new Vector2(u0, t0), new Vector2(u0, t1), new Vector2(u1, t1), new Vector2(u1, t0));

                    if (iv == 0)
                    {
                        Vector3 ai = Eval(phi0, th0, -thick);
                        Vector3 bi = Eval(phi0, th1, -thick);
                        mb.AddQuad(ai, a, b, bi, new Vector2(u0, 0), new Vector2(u0, 0.1f), new Vector2(u1, 0.1f), new Vector2(u1, 0));
                    }
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildCuirassChest()
        {
            var mb = new MeshBuilder();
            float[] ys = new float[] { -0.24f, -0.10f, 0.10f, 0.24f };
            float[] ws = new float[] { 0.34f, 0.43f, 0.46f, 0.38f };
            float[] ds = new float[] { 0.25f, 0.32f, 0.30f, 0.22f };
            int segs = 24;

            for (int iy = 0; iy < ys.Length - 1; iy++)
            {
                for (int i = 0; i < segs; i++)
                {
                    float u0 = i / (float)segs;
                    float u1 = (i + 1) / (float)segs;
                    float a0 = u0 * Mathf.PI * 2f;
                    float a1 = u1 * Mathf.PI * 2f;

                    Vector3 Eval(int row, float a)
                    {
                        float sx = Mathf.Sin(a);
                        float cz = Mathf.Cos(a);
                        float sqX = Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), 0.72f);
                        float sqZ = Mathf.Sign(cz) * Mathf.Pow(Mathf.Abs(cz), 0.72f);
                        float chestBump = (cz > 0f && row == 1) ? 0.045f * cz : 0f;
                        return new Vector3(sqX * ws[row], ys[row], sqZ * ds[row] + chestBump);
                    }

                    mb.AddQuad(Eval(iy, a0), Eval(iy + 1, a0), Eval(iy + 1, a1), Eval(iy, a1),
                        new Vector2(u0, iy / 3f), new Vector2(u0, (iy + 1) / 3f), new Vector2(u1, (iy + 1) / 3f), new Vector2(u1, iy / 3f));
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildCurvedAbdomenSegment(int segs, float w, float h, float d)
        {
            return BuildLatheElliptical(segs, w * 0.5f, d * 0.5f, h, 0.02f);
        }

        private static Mesh BuildSegmentedBelt(int blockCount)
        {
            var mb = new MeshBuilder();
            mb.Merge(BuildLatheElliptical(28, 0.34f, 0.25f, 0.10f, 0.015f), Matrix4x4.identity);
            var block = BuildBeveledBox(0.11f, 0.12f, 0.055f, 0.015f, 2, Vector3.zero);
            for (int i = 0; i < blockCount; i++)
            {
                float a = (i / (float)blockCount) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Sin(a) * 0.35f, 0f, Mathf.Cos(a) * 0.26f);
                Quaternion rot = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                mb.Merge(block, Matrix4x4.TRS(pos, rot, Vector3.one));
            }
            var buckle = BuildBeveledBox(0.17f, 0.145f, 0.075f, 0.02f, 2, Vector3.zero);
            mb.Merge(buckle, Matrix4x4.TRS(new Vector3(0f, 0f, 0.265f), Quaternion.identity, Vector3.one));
            Object.DestroyImmediate(block);
            Object.DestroyImmediate(buckle);
            return mb.ToMesh();
        }

        private static Mesh BuildRidgedExhaustPipe(int segs)
        {
            var mb = new MeshBuilder();
            mb.Merge(BuildLatheCylinder(segs, 0.072f, 0.072f, 0.54f, 0.012f), Matrix4x4.identity);
            var rib = BuildLatheCylinder(segs, 0.092f, 0.092f, 0.036f, 0.010f);
            for (int r = 0; r < 5; r++)
            {
                float y = -0.18f + r * 0.095f;
                mb.Merge(rib, Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.identity, Vector3.one));
            }
            Object.DestroyImmediate(rib);
            return mb.ToMesh();
        }

        private static Mesh BuildTaperedBeveledLimb(int segs, float rTop, float rBot, float h)
        {
            return BuildLatheCylinder(segs, rTop, rBot, h, 0.025f);
        }

        private static Mesh BuildFacetedKneeGuard()
        {
            var mb = new MeshBuilder();
            mb.Merge(BuildBeveledOctagon(0.145f, 0.10f, 0.032f), Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 22.5f), new Vector3(0.92f, 1.05f, 1f)));
            return mb.ToMesh();
        }

        private static Mesh BuildSculptedGreave(int segU, int segV)
        {
            var mb = new MeshBuilder();
            for (int iv = 0; iv < segV; iv++)
            {
                float v0 = iv / (float)segV;
                float v1 = (iv + 1) / (float)segV;
                float y0 = Mathf.Lerp(-0.17f, 0.17f, v0);
                float y1 = Mathf.Lerp(-0.17f, 0.17f, v1);
                float r0 = 0.145f + Mathf.Sin(v0 * Mathf.PI) * 0.042f;
                float r1 = 0.145f + Mathf.Sin(v1 * Mathf.PI) * 0.042f;

                for (int iu = 0; iu < segU; iu++)
                {
                    float u0 = iu / (float)segU;
                    float u1 = (iu + 1) / (float)segU;
                    float a0 = u0 * Mathf.PI * 2f;
                    float a1 = u1 * Mathf.PI * 2f;

                    Vector3 Eval(float y, float r, float a)
                    {
                        float sx = Mathf.Sin(a);
                        float cz = Mathf.Cos(a);
                        float zBoost = cz > 0f ? 1.15f : 1.0f;
                        return new Vector3(sx * r, y, cz * r * zBoost);
                    }

                    mb.AddQuad(Eval(y0, r0, a0), Eval(y1, r1, a0), Eval(y1, r1, a1), Eval(y0, r0, a1),
                        new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildCombatBoot(bool trimOnly)
        {
            var mb = new MeshBuilder();
            if (!trimOnly)
            {
                mb.Merge(BuildBeveledBox(0.28f, 0.12f, 0.42f, 0.03f, 2, new Vector3(0f, 0.08f, 0.02f)), Matrix4x4.identity);
            }
            else
            {
                mb.Merge(BuildBeveledBox(0.32f, 0.045f, 0.46f, 0.015f, 2, new Vector3(0f, 0.0225f, 0.03f)), Matrix4x4.identity);
                mb.Merge(BuildBeveledBox(0.26f, 0.09f, 0.14f, 0.025f, 2, new Vector3(0f, 0.075f, 0.19f)), Matrix4x4.identity);
            }
            return mb.ToMesh();
        }

        private static Mesh BuildLatheCylinder(int segs, float rTop, float rBot, float h, float bevel)
        {
            var mb = new MeshBuilder();
            float hh = h * 0.5f;
            float[] ys = new float[] { -hh, -hh + bevel, hh - bevel, hh };
            float[] rs = new float[] { Mathf.Max(0.01f, rBot - bevel), rBot, rTop, Mathf.Max(0.01f, rTop - bevel) };

            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i < segs; i++)
                {
                    float u0 = i / (float)segs;
                    float u1 = (i + 1) / (float)segs;
                    float a0 = u0 * Mathf.PI * 2f;
                    float a1 = u1 * Mathf.PI * 2f;

                    Vector3 p00 = new Vector3(Mathf.Sin(a0) * rs[r], ys[r], Mathf.Cos(a0) * rs[r]);
                    Vector3 p01 = new Vector3(Mathf.Sin(a1) * rs[r], ys[r], Mathf.Cos(a1) * rs[r]);
                    Vector3 p10 = new Vector3(Mathf.Sin(a0) * rs[r + 1], ys[r + 1], Mathf.Cos(a0) * rs[r + 1]);
                    Vector3 p11 = new Vector3(Mathf.Sin(a1) * rs[r + 1], ys[r + 1], Mathf.Cos(a1) * rs[r + 1]);
                    mb.AddQuad(p00, p10, p11, p01, new Vector2(u0, r / 3f), new Vector2(u0, (r + 1) / 3f), new Vector2(u1, (r + 1) / 3f), new Vector2(u1, r / 3f));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                mb.AddTri(new Vector3(0, hh, 0), new Vector3(Mathf.Sin(a1) * rs[3], hh, Mathf.Cos(a1) * rs[3]), new Vector3(Mathf.Sin(a0) * rs[3], hh, Mathf.Cos(a0) * rs[3]), Vector2.one * 0.5f, Vector2.right, Vector2.up);
                mb.AddTri(new Vector3(0, -hh, 0), new Vector3(Mathf.Sin(a0) * rs[0], -hh, Mathf.Cos(a0) * rs[0]), new Vector3(Mathf.Sin(a1) * rs[0], -hh, Mathf.Cos(a1) * rs[0]), Vector2.one * 0.5f, Vector2.right, Vector2.up);
            }
            return mb.ToMesh();
        }

        private static Mesh BuildLatheElliptical(int segs, float rx, float rz, float h, float bevel)
        {
            var mb = new MeshBuilder();
            float hh = h * 0.5f;
            float[] ys = new float[] { -hh, -hh + bevel, hh - bevel, hh };
            float[] sc = new float[] { 0.90f, 1.0f, 1.0f, 0.90f };
            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i < segs; i++)
                {
                    float u0 = i / (float)segs;
                    float u1 = (i + 1) / (float)segs;
                    float a0 = u0 * Mathf.PI * 2f;
                    float a1 = u1 * Mathf.PI * 2f;
                    Vector3 p00 = new Vector3(Mathf.Sin(a0) * rx * sc[r], ys[r], Mathf.Cos(a0) * rz * sc[r]);
                    Vector3 p01 = new Vector3(Mathf.Sin(a1) * rx * sc[r], ys[r], Mathf.Cos(a1) * rz * sc[r]);
                    Vector3 p10 = new Vector3(Mathf.Sin(a0) * rx * sc[r + 1], ys[r + 1], Mathf.Cos(a0) * rz * sc[r + 1]);
                    Vector3 p11 = new Vector3(Mathf.Sin(a1) * rx * sc[r + 1], ys[r + 1], Mathf.Cos(a1) * rz * sc[r + 1]);
                    mb.AddQuad(p00, p10, p11, p01, new Vector2(u0, r / 3f), new Vector2(u0, (r + 1) / 3f), new Vector2(u1, (r + 1) / 3f), new Vector2(u1, r / 3f));
                }
            }
            return mb.ToMesh();
        }

        private static Mesh BuildBeveledBox(float w, float h, float d, float bevel, int subDiv, Vector3 offset)
        {
            var mb = new MeshBuilder();
            int segs = Mathf.Max(2, subDiv * 4);
            float hx = Mathf.Max(0.005f, w * 0.5f - bevel);
            float hy = Mathf.Max(0.005f, h * 0.5f - bevel);
            float hz = Mathf.Max(0.005f, d * 0.5f - bevel);

            for (int iv = 0; iv < segs; iv++)
            {
                float v0 = iv / (float)segs;
                float v1 = (iv + 1) / (float)segs;
                float p0 = (v0 - 0.5f) * Mathf.PI;
                float p1 = (v1 - 0.5f) * Mathf.PI;
                for (int iu = 0; iu < segs * 2; iu++)
                {
                    float u0 = iu / (float)(segs * 2);
                    float u1 = (iu + 1) / (float)(segs * 2);
                    float t0 = u0 * Mathf.PI * 2f;
                    float t1 = u1 * Mathf.PI * 2f;

                    Vector3 Eval(float p, float t)
                    {
                        Vector3 dir = new Vector3(Mathf.Cos(p) * Mathf.Sin(t), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Cos(t));
                        return offset + new Vector3(
                            Mathf.Sign(dir.x) * hx + dir.x * bevel,
                            Mathf.Sign(dir.y) * hy + dir.y * bevel,
                            Mathf.Sign(dir.z) * hz + dir.z * bevel);
                    }
                    mb.AddQuad(Eval(p0, t0), Eval(p0, t1), Eval(p1, t1), Eval(p1, t0),
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            }
            return mb.ToMesh();
        }

        private static Vector2[] GetCoffinPoly(float w, float h)
        {
            return new Vector2[] {
                new Vector2(0f, h * 0.50f),
                new Vector2(w * 0.42f, h * 0.37f),
                new Vector2(w * 0.50f, h * 0.14f),
                new Vector2(w * 0.44f, -h * 0.34f),
                new Vector2(w * 0.22f, -h * 0.50f),
                new Vector2(-w * 0.22f, -h * 0.50f),
                new Vector2(-w * 0.44f, -h * 0.34f),
                new Vector2(-w * 0.50f, h * 0.14f),
                new Vector2(-w * 0.42f, h * 0.37f)
            };
        }

        private static Mesh BuildBeveledCoffin(float w, float h, float d, float bevel, bool hollow)
        {
            var mb = new MeshBuilder();
            var outer = GetCoffinPoly(w, h);
            var inner = GetCoffinPoly(w - bevel * 2f, h - bevel * 2f);
            int n = outer.Length;
            float hz = d * 0.5f;
            float hzIn = Mathf.Max(0.01f, hz - bevel);

            for (int i = 0; i < n; i++)
            {
                int nx = (i + 1) % n;
                Vector3 fi0 = new Vector3(inner[i].x, inner[i].y, hz);
                Vector3 fi1 = new Vector3(inner[nx].x, inner[nx].y, hz);
                Vector3 fo0 = new Vector3(outer[i].x, outer[i].y, hzIn);
                Vector3 fo1 = new Vector3(outer[nx].x, outer[nx].y, hzIn);
                Vector3 bo0 = new Vector3(outer[i].x, outer[i].y, -hzIn);
                Vector3 bo1 = new Vector3(outer[nx].x, outer[nx].y, -hzIn);
                Vector3 bi0 = new Vector3(inner[i].x, inner[i].y, -hz);
                Vector3 bi1 = new Vector3(inner[nx].x, inner[nx].y, -hz);

                if (!hollow)
                {
                    mb.AddTri(new Vector3(0, 0, hz), fi1, fi0, new Vector2(0.5f, 0.5f),
                        new Vector2(inner[nx].x / w + 0.5f, inner[nx].y / h + 0.5f),
                        new Vector2(inner[i].x / w + 0.5f, inner[i].y / h + 0.5f));
                    mb.AddTri(new Vector3(0, 0, -hz), bi0, bi1, new Vector2(0.5f, 0.5f),
                        new Vector2(inner[i].x / w + 0.5f, inner[i].y / h + 0.5f),
                        new Vector2(inner[nx].x / w + 0.5f, inner[nx].y / h + 0.5f));
                }

                mb.AddQuad(fi0, fi1, fo1, fo0, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.3f), new Vector2(0, 0.3f));
                mb.AddQuad(fo0, fo1, bo1, bo0, new Vector2(0, 0.3f), new Vector2(1, 0.3f), new Vector2(1, 0.7f), new Vector2(0, 0.7f));
                mb.AddQuad(bo0, bo1, bi1, bi0, new Vector2(0, 0.7f), new Vector2(1, 0.7f), new Vector2(1, 1f), new Vector2(0, 1f));
            }
            return mb.ToMesh();
        }

        private static Mesh BuildCoffinHollowFrame(float inW, float inH, float outW, float outH, float d, float bevel)
        {
            var mb = new MeshBuilder();
            var inP = GetCoffinPoly(inW, inH);
            var outP = GetCoffinPoly(outW, outH);
            int n = inP.Length;
            float hz = d * 0.5f;

            for (int i = 0; i < n; i++)
            {
                int nx = (i + 1) % n;
                Vector3 fIn0 = new Vector3(inP[i].x, inP[i].y, hz);
                Vector3 fIn1 = new Vector3(inP[nx].x, inP[nx].y, hz);
                Vector3 fOut0 = new Vector3(outP[i].x, outP[i].y, hz - bevel);
                Vector3 fOut1 = new Vector3(outP[nx].x, outP[nx].y, hz - bevel);
                Vector3 bOut0 = new Vector3(outP[i].x, outP[i].y, -hz + bevel);
                Vector3 bOut1 = new Vector3(outP[nx].x, outP[nx].y, -hz + bevel);
                Vector3 bIn0 = new Vector3(inP[i].x, inP[i].y, -hz);
                Vector3 bIn1 = new Vector3(inP[nx].x, inP[nx].y, -hz);

                mb.AddQuad(fIn0, fIn1, fOut1, fOut0, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.35f), new Vector2(0, 0.35f));
                mb.AddQuad(fOut0, fOut1, bOut1, bOut0, new Vector2(0, 0.35f), new Vector2(1, 0.35f), new Vector2(1, 0.65f), new Vector2(0, 0.65f));
                mb.AddQuad(bOut0, bOut1, bIn1, bIn0, new Vector2(0, 0.65f), new Vector2(1, 0.65f), new Vector2(1, 1f), new Vector2(0, 1f));
                mb.AddQuad(bIn0, bIn1, fIn1, fIn0, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1f), new Vector2(0, 1f));
            }
            return mb.ToMesh();
        }

        private static Mesh BuildShieldXChannels(bool slitsOnly)
        {
            var mb = new MeshBuilder();
            Vector2[] dirs = new Vector2[] {
                new Vector2(-1f, 1f), new Vector2(1f, 1f),
                new Vector2(-1f, -1f), new Vector2(1f, -1f)
            };
            Mesh unit = slitsOnly
                ? BuildBeveledBox(0.042f, 0.28f, 0.022f, 0.008f, 2, Vector3.zero)
                : BuildBeveledBox(0.115f, 0.34f, 0.040f, 0.015f, 2, Vector3.zero);

            for (int i = 0; i < 4; i++)
            {
                float sx = dirs[i].x;
                float sy = dirs[i].y;
                float ang = (sx * sy > 0f) ? -42f : 42f;
                Vector3 pos = new Vector3(sx * 0.255f, sy * 0.285f, 0f);
                mb.Merge(unit, Matrix4x4.TRS(pos, Quaternion.Euler(0f, 0f, ang), Vector3.one));
            }
            Object.DestroyImmediate(unit);
            return mb.ToMesh();
        }

        private static Mesh BuildBeveledOctagon(float radius, float depth, float bevel)
        {
            var mb = new MeshBuilder();
            int n = 8;
            float hz = depth * 0.5f;
            float hzIn = Mathf.Max(0.01f, hz - bevel);
            float rIn = Mathf.Max(0.02f, radius - bevel);

            for (int i = 0; i < n; i++)
            {
                int nx = (i + 1) % n;
                float a0 = (i / (float)n + 0.0625f) * Mathf.PI * 2f;
                float a1 = (nx / (float)n + 0.0625f) * Mathf.PI * 2f;

                Vector3 fi0 = new Vector3(Mathf.Cos(a0) * rIn, Mathf.Sin(a0) * rIn, hz);
                Vector3 fi1 = new Vector3(Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn, hz);
                Vector3 fo0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, hzIn);
                Vector3 fo1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, hzIn);
                Vector3 bo0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, -hzIn);
                Vector3 bo1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, -hzIn);

                mb.AddTri(new Vector3(0, 0, hz), fi1, fi0, Vector2.one * 0.5f, Vector2.right, Vector2.up);
                mb.AddQuad(fi0, fi1, fo1, fo0, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(0, 0.5f));
                mb.AddQuad(fo0, fo1, bo1, bo0, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 1f), new Vector2(0, 1f));
            }
            return mb.ToMesh();
        }
    }
}
