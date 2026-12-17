using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NewWorld.Editor
{
    /// <summary>
    /// Genera el icono pixel-art oficial de NewWorld, compila el juego para Windows
    /// y empaqueta todo en un ÚNICO archivo ejecutable Builds/NewWorld.exe con su icono,
    /// listo para descargar desde GitHub Releases y abrir con doble clic.
    /// </summary>
    public static class NewWorldBuildTool
    {
        private const string ProductName = "NewWorld";
        private const string Version = "1.0.0";
        private const string AppIconPngPath = "Assets/Art/UI/app_icon.png";
        private const string ZipPath = "Builds/NewWorld-v" + Version + "-Windows.zip";
        private const string SingleExePath = "Builds/NewWorld.exe";

        [MenuItem("NewWorld/Build Windows Release (Single EXE)")]
        public static void BuildWindowsRelease()
        {
            Texture2D iconTex = EnsureAppIconExists();
            ConfigurePlayerSettings(iconTex);

            Directory.CreateDirectory("Builds");

            // Compilar en carpeta temporal fuera de OneDrive para evitar bloqueos de sincronización
            string stageFolder = Path.Combine(Path.GetTempPath(), "NewWorld_Win64_Stage_" + DateTime.Now.Ticks);
            Directory.CreateDirectory(stageFolder);
            string innerExePath = Path.Combine(stageFolder, "NewWorld.exe");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = innerExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[NewWorld] Error al generar la build de Windows: {report.summary.result}");
                return;
            }

            if (File.Exists(ZipPath))
            {
                File.Delete(ZipPath);
            }

            ZipFile.CreateFromDirectory(stageFolder, ZipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: false);

            // Empaquetar en un único archivo Builds/NewWorld.exe con el icono pixel-art
            BuildSingleFileLauncher(ZipPath, SingleExePath, AppIconPngPath);

            try { Directory.Delete(stageFolder, recursive: true); } catch { }
            Debug.Log($"[NewWorld] Ejecutable único listo en: {Path.GetFullPath(SingleExePath)}");
        }

        public static void ConfigurePlayerSettings(Texture2D appIcon)
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = "NewWorldStudio";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            if (appIcon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { appIcon }, IconKind.Any);
                int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
                if (sizes != null && sizes.Length > 0)
                {
                    Texture2D[] icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < icons.Length; i++) icons[i] = appIcon;
                    PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
                }
            }

            AssetDatabase.SaveAssets();
        }

        public static Texture2D EnsureAppIconExists()
        {
            Directory.CreateDirectory("Assets/Art/UI");

            // Icono pixel-art 16x16 de una isla de NewWorld escalado nítidamente a 256x256 (sin difuminar)
            Dictionary<char, Color32> pal = new Dictionary<char, Color32>
            {
                { 'A', new Color32(18, 52, 118, 255) },   // Agua profunda
                { 'B', new Color32(46, 130, 206, 255) },  // Agua poco profunda
                { 'S', new Color32(236, 212, 140, 255) }, // Arena dorada
                { 'G', new Color32(108, 186, 74, 255) },  // Pradera bosque
                { 'F', new Color32(44, 118, 54, 255) },   // Arboleda
                { 'M', new Color32(124, 122, 134, 255) }, // Montaña
                { 'W', new Color32(244, 248, 255, 255) }, // Cumbre nevada
                { 'Y', new Color32(246, 206, 88, 255) },  // Tejado paja cabaña
                { 'T', new Color32(124, 78, 42, 255) },   // Madera cabaña
                { 'K', new Color32(24, 20, 28, 255) }     // Contorno
            };

            string[] rows =
            {
                "AAAAAAAAAAAAAAAA",
                "AAABBBBBBBBBBAAA",
                "AABBBBSSSSBBBBAA",
                "ABBBSSGGGGSSBBBA",
                "ABBSSGGWWGGSSBBA",
                "ABBSGGWMMWGGSBBA",
                "ABBSGFMMMMFGSBBA",
                "ABBSGFFGGFFGSBBA",
                "ABBSGFGYYGGFSBBA",
                "ABBSGGKTTKGGSBBA",
                "ABBSGGGTTGGGSBBA",
                "ABBSSGGGGGGSSBBA",
                "ABBBSSGGGGSSBBBA",
                "AABBBBSSSSBBBBAA",
                "AAABBBBBBBBBBAAA",
                "AAAAAAAAAAAAAAAA"
            };

            const int grid = 16;
            const int scale = 16; // 256x256 px
            int size = grid * scale;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            Color32[] pixels = new Color32[size * size];

            for (int ry = 0; ry < grid; ry++)
            {
                string line = rows[ry];
                int gy = grid - 1 - ry;
                for (int rx = 0; rx < grid; rx++)
                {
                    Color32 col = pal[line[rx]];
                    for (int sy = 0; sy < scale; sy++)
                    {
                        int py = gy * scale + sy;
                        int rowOff = py * size;
                        for (int sx = 0; sx < scale; sx++)
                        {
                            pixels[rowOff + rx * scale + sx] = col;
                        }
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(AppIconPngPath, pngBytes);

            AssetDatabase.Refresh();
            TextureImporter importer = AssetImporter.GetAtPath(AppIconPngPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPngPath);
        }

        private static void BuildSingleFileLauncher(string zipPath, string outputExePath, string pngIconPath)
        {
            string cscPath = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe";
            string zipLibPath = @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.IO.Compression.FileSystem.dll";
            if (!File.Exists(cscPath) || !File.Exists(zipLibPath))
            {
                Debug.LogWarning("[NewWorld] No se encontró csc.exe de .NET Framework 4.8; se conserva el ZIP.");
                return;
            }

            string tempDir = Path.Combine(Path.GetTempPath(), "NewWorldPackager");
            Directory.CreateDirectory(tempDir);

            string icoPath = Path.Combine(tempDir, "NewWorld.ico");
            WritePngWrappedIco(pngIconPath, icoPath);

            string launcherCs = Path.Combine(tempDir, "NewWorldLauncher.cs");
            string versionTag = Version;
            string source = @"
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        try
        {
            string appDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                ""NewWorld"",
                ""v" + versionTag + @""");
            string gameExe = Path.Combine(appDir, ""NewWorld.exe"");
            string marker = Path.Combine(appDir, "".ready"");

            if (!File.Exists(gameExe) || !File.Exists(marker))
            {
                if (Directory.Exists(appDir))
                {
                    Directory.Delete(appDir, true);
                }
                Directory.CreateDirectory(appDir);

                string tempZip = Path.Combine(appDir, ""payload.zip"");
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream res = asm.GetManifestResourceStream(""NewWorldPayload.zip""))
                using (FileStream fs = new FileStream(tempZip, FileMode.Create, FileAccess.Write))
                {
                    res.CopyTo(fs);
                }

                ZipFile.ExtractToDirectory(tempZip, appDir);
                File.Delete(tempZip);
                File.WriteAllText(marker, ""ok"");
            }

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = gameExe,
                WorkingDirectory = appDir,
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(
                    Path.Combine(Path.GetTempPath(), ""NewWorld_Launcher_Error.txt""),
                    ex.ToString());
            }
            catch { }
        }
    }
}
";
            File.WriteAllText(launcherCs, source);

            string fullZip = Path.GetFullPath(zipPath);
            string fullOut = Path.GetFullPath(outputExePath);
            if (File.Exists(fullOut))
            {
                File.Delete(fullOut);
            }

            string args = string.Format(
                "/nologo /target:winexe /platform:x64 /optimize+ /out:\"{0}\" /win32icon:\"{1}\" /resource:\"{2}\",NewWorldPayload.zip /r:\"{3}\" \"{4}\"",
                fullOut, icoPath, fullZip, zipLibPath, launcherCs);

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = cscPath,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0)
                {
                    Debug.LogError($"[NewWorld] Error compilando lanzador único: {stdout}\n{stderr}");
                }
            }
        }

        private static void WritePngWrappedIco(string pngPath, string icoPath)
        {
            // Formato .ico estándar de Windows Vista/10/11 con imagen PNG 256x256 incrustada
            byte[] png = File.ReadAllBytes(pngPath);
            using (FileStream fs = new FileStream(icoPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write((ushort)0);          // Reservado
                bw.Write((ushort)1);          // Tipo: 1 = ICO
                bw.Write((ushort)1);          // 1 imagen
                bw.Write((byte)0);            // 0 = 256 px ancho
                bw.Write((byte)0);            // 0 = 256 px alto
                bw.Write((byte)0);            // Paleta
                bw.Write((byte)0);            // Reservado
                bw.Write((ushort)1);          // Planos de color
                bw.Write((ushort)32);         // Bits por píxel
                bw.Write((uint)png.Length);   // Tamaño de los datos PNG
                bw.Write((uint)22);           // Offset de inicio (6 + 16 = 22)
                bw.Write(png);
            }
        }
    }
}
