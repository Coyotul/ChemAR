using System.IO;
using ChemAR.Core;
using UnityEditor;
using UnityEngine;

namespace ChemAR.Editor
{
    public class ChemARCardGeneratorWindow : EditorWindow
    {
        private string elementSymbol = "Fe";
        private string elementName = "FIER";
        private int atomicNumber = 26;
        private float atomicMass = 55.845f;
        private int valence = 2;
        private float electronegativity = 1.83f;
        private Color themeColor = new Color(0.8f, 0.45f, 0.2f);
        private bool addToDatabase = true;

        [MenuItem("ChemAR/🎨 Generator Cartonaș Marker Nou (PNG)", false, 11)]
        public static void ShowWindow()
        {
            var win = GetWindow<ChemARCardGeneratorWindow>("Generator Marker ChemAR");
            win.minSize = new Vector2(420, 520);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("<b>Generator de Cartonașe AR ChemAR</b>", new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, richText = true });
            EditorGUILayout.HelpBox("Acest utilitar generează un cartonaș grafic (1024x1024 PNG) cu repere asimetrice de colț optimizate pentru detecția ARKit și ARCore, salvându-l în Assets/ChemAR/Textures/Markers/.", MessageType.Info);
            EditorGUILayout.Space(10);

            elementSymbol = EditorGUILayout.TextField("Simbol Chimic (ex: Fe, Cu):", elementSymbol);
            elementName = EditorGUILayout.TextField("Nume Element (ex: FIER):", elementName);
            atomicNumber = EditorGUILayout.IntField("Număr Atomic (Z):", atomicNumber);
            atomicMass = EditorGUILayout.FloatField("Masă Atomică (u):", atomicMass);
            valence = EditorGUILayout.IntField("Valență Standard:", valence);
            electronegativity = EditorGUILayout.FloatField("Electronegativitate:", electronegativity);
            themeColor = EditorGUILayout.ColorField("Culoare Element (CPK):", themeColor);
            addToDatabase = EditorGUILayout.Toggle("Adaugă în Baza de Date ScriptableObject", addToDatabase);

            EditorGUILayout.Space(20);

            if (GUILayout.Button("🎨 Generează Cartonaș PNG & Salvează", GUILayout.Height(42)))
            {
                GenerateCardPNG();
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("📂 Deschide Dosarul cu Cartonașe (Explorer)", GUILayout.Height(30)))
            {
                string folder = Path.Combine(Application.dataPath, "ChemAR", "Textures", "Markers");
                if (Directory.Exists(folder))
                {
                    EditorUtility.RevealInFinder(folder);
                }
            }
        }

        private void GenerateCardPNG()
        {
            if (string.IsNullOrWhiteSpace(elementSymbol))
            {
                EditorUtility.DisplayDialog("Eroare", "Simbolul chimic nu poate fi gol!", "OK");
                return;
            }

            string cleanSymbol = elementSymbol.Trim();
            int W = 1024;
            int H = 1024;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);

            Color bgCard = Color.white;
            Color darkBorder = new Color(
                Mathf.Clamp01(themeColor.r * 0.35f),
                Mathf.Clamp01(themeColor.g * 0.35f),
                Mathf.Clamp01(themeColor.b * 0.35f)
            );
            Color accent = themeColor;

            // Deterministic per-symbol hash so each generated card has unique asymmetric Vuforia features
            int seed = 17;
            foreach (char ch in cleanSymbol) seed = seed * 31 + ch;

            // Fill background & segmented outer border
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    bool onBorder = (x < 28 || x >= W - 28 || y < 28 || y >= H - 28);
                    if (onBorder)
                    {
                        bool segment = (((x + y) / 64) + seed) % 2 == 0;
                        tex.SetPixel(x, y, segment ? darkBorder : accent);
                    }
                    else
                    {
                        tex.SetPixel(x, y, bgCard);
                    }
                }
            }

            // Draw 4 unique asymmetric 5x5 binary fiducial matrices seeded by elementSymbol
            DrawUniqueBinaryMatrix(tex, 52, H - 180, 128, seed + 1, darkBorder);
            DrawUniqueBinaryMatrix(tex, W - 180, H - 180, 128, seed + 2, accent);
            DrawUniqueBinaryMatrix(tex, 52, 52, 128, seed + 3, accent);
            DrawUniqueBinaryMatrix(tex, W - 180, 52, 128, seed + 4, darkBorder);

            // Asymmetric Header & Footer
            DrawRectangle(tex, 210, H - 166, W - 420, 96, darkBorder, 6, accent);
            DrawRectangle(tex, 210, 62, W - 420, 90, darkBorder, 6, darkBorder);

            // Lateral high-contrast asymmetric feature strips
            for (int i = 0; i < 4; i++)
            {
                int wLeft = 70 + ((seed + i * 29) % 55);
                int wRight = 70 + ((seed + i * 43) % 55);
                int yy = 280 + i * 125;
                DrawRectangle(tex, 54, yy, wLeft, 36, darkBorder, 0, (i % 2 == 0) ? accent : darkBorder);
                DrawRectangle(tex, W - 54 - wRight, yy + 30, wRight, 36, darkBorder, 0, (i % 2 == 0) ? darkBorder : accent);
            }

            // Center Symbol Box with offset shadow for strong corners
            int boxSize = 350;
            int bx = (W - boxSize) / 2;
            int by = (H - boxSize) / 2;
            DrawRectangle(tex, bx + 20, by - 20, boxSize, boxSize, darkBorder, 0, darkBorder);
            DrawRectangle(tex, bx, by, boxSize, boxSize, accent, 14, Color.white);

            tex.Apply();

            // Save to PNG
            byte[] bytes = UnityEngine.ImageConversion.EncodeToPNG(tex);
            DestroyImmediate(tex);

            string folder = Path.Combine(Application.dataPath, "ChemAR", "Textures", "Markers");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            string folderTargets = Path.Combine(Application.dataPath, "ChemAR", "Textures", "VuforiaTargets");
            if (!Directory.Exists(folderTargets)) Directory.CreateDirectory(folderTargets);

            string folderRes = Path.Combine(Application.dataPath, "ChemAR", "Resources", "Textures", "Markers");
            if (!Directory.Exists(folderRes)) Directory.CreateDirectory(folderRes);

            string fileName = $"Marker_{cleanSymbol}.png";
            string targetFileName = $"Target_{cleanSymbol}.png";
            string fullPath = Path.Combine(folder, fileName);
            string targetFullPath = Path.Combine(folderTargets, targetFileName);
            string resFullPath = Path.Combine(folderRes, fileName);
            File.WriteAllBytes(fullPath, bytes);
            File.WriteAllBytes(targetFullPath, bytes);
            File.WriteAllBytes(resFullPath, bytes);

            string relativePath = $"Assets/ChemAR/Textures/Markers/{fileName}";
            string relativeTargetPath = $"Assets/ChemAR/Textures/VuforiaTargets/{targetFileName}";
            string relativeResPath = $"Assets/ChemAR/Resources/Textures/Markers/{fileName}";
            AssetDatabase.ImportAsset(relativePath);
            AssetDatabase.ImportAsset(relativeTargetPath);
            AssetDatabase.ImportAsset(relativeResPath);

            // Configure texture import settings for AR tracking
            ConfigureImporter(relativePath);
            ConfigureImporter(relativeTargetPath);
            ConfigureImporter(relativeResPath);

            // Optionally add to ScriptableObject
            if (addToDatabase)
            {
                string configPath = "Assets/ChemAR/Resources/ChemAR_Configuration.asset";
                var config = AssetDatabase.LoadAssetAtPath<ChemistryConfigurationSO>(configPath);
                if (config != null)
                {
                    var existingEl = config.GetElement(cleanSymbol);
                    if (existingEl == null)
                    {
                        var newEl = new ElementData(
                            cleanSymbol,
                            elementName,
                            atomicNumber,
                            atomicMass,
                            valence,
                            electronegativity,
                            themeColor,
                            0.055f,
                            ElementCategory.TransitionMetal,
                            $"Element adăugat prin Generatorul ChemAR."
                        );
                        config.elements.Add(newEl);
                        EditorUtility.SetDirty(config);
                        AssetDatabase.SaveAssets();
                        Debug.Log($"[ChemAR] Elementul '{cleanSymbol}' a fost adăugat automat în ChemAR_Configuration.asset!");
                    }
                }
            }

            EditorUtility.DisplayDialog("Succes!", 
                $"Cartonașul marker '{fileName}' a fost generat și salvat în:\n{relativePath}\n\n" +
                (addToDatabase ? "Elementul a fost adăugat și în baza de date ScriptableObject!" : ""), 
                "OK");

            var obj = AssetDatabase.LoadAssetAtPath<Object>(relativePath);
            Selection.activeObject = obj;
            EditorGUIUtility.PingObject(obj);
        }

        private static void ConfigureImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.isReadable = true;
                importer.maxTextureSize = 1024;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        private void DrawRectangle(Texture2D tex, int x, int y, int w, int h, Color borderCol, int borderWidth, Color fillCol)
        {
            for (int j = y; j < y + h; j++)
            {
                for (int i = x; i < x + w; i++)
                {
                    if (i < 0 || i >= tex.width || j < 0 || j >= tex.height) continue;
                    if (borderWidth > 0 && (i < x + borderWidth || i >= x + w - borderWidth || j < y + borderWidth || j >= y + h - borderWidth))
                    {
                        tex.SetPixel(i, j, borderCol);
                    }
                    else
                    {
                        tex.SetPixel(i, j, fillCol);
                    }
                }
            }
        }

        private void DrawUniqueBinaryMatrix(Texture2D tex, int x, int y, int size, int seed, Color darkCol)
        {
            DrawRectangle(tex, x - 4, y - 4, size + 8, size + 8, darkCol, 4, Color.white);
            int n = 5;
            int cell = size / n;
            uint state = (uint)(seed * 747796405 + 2891336453);
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    bool filled = (state & 1u) != 0 || (r == 0 && c == 0);
                    DrawRectangle(tex, x + c * cell, y + r * cell, cell, cell, darkCol, 0, filled ? darkCol : Color.white);
                }
            }
        }

        private void DrawSquareFiducial(Texture2D tex, int x, int y, int size, bool nested)
        {
            DrawRectangle(tex, x, y, size, size, Color.black, 0, Color.black);
            DrawRectangle(tex, x + 20, y + 20, size - 40, size - 40, Color.white, 0, Color.white);
            if (nested)
            {
                DrawRectangle(tex, x + 40, y + 40, size - 80, size - 80, Color.black, 0, Color.black);
            }
        }

        private void DrawCircleFiducial(Texture2D tex, int x, int y, int size)
        {
            DrawRectangle(tex, x, y, size, size, Color.black, 0, Color.black);
            float cx = x + size * 0.5f;
            float cy = y + size * 0.5f;
            float rOuter = size * 0.38f;
            float rInner = size * 0.20f;

            for (int j = y; j < y + size; j++)
            {
                for (int i = x; i < x + size; i++)
                {
                    float dist = Mathf.Sqrt((i - cx) * (i - cx) + (j - cy) * (j - cy));
                    if (dist <= rOuter && dist > rInner)
                    {
                        tex.SetPixel(i, j, Color.white);
                    }
                }
            }
        }
    }
}
