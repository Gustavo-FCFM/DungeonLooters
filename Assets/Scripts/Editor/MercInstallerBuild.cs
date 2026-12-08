using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ============================================================
// MercInstallerBuild
//
// "Mercenarios ▸ Build ▸ Hacer el instalador" (25 de noviembre de 2026, sobre el generador que aportó
// vampireduke en el pull request #3). Toma una build de Windows ya hecha y arma con ella un instalador,
// "<juego> Setup <versión>.exe", en Builds/Instaladores (que no se sube a git).
//
//   1. Elegir la carpeta de la build (arranca en la de la última build de Windows).
//   2. La receta es Tools/Installer/DungeonLooters.iss; esta herramienta le pasa lo que cambia: el nombre
//      del juego y del .exe (se leen de la build misma: la carpeta "<nombre>_Data" dice cuál es el .exe,
//      así sirve también para una build vieja), la versión (Project Settings ▸ Player ▸ Version) y las
//      carpetas. La receta no se toca en cada build.
//   3. Lo compila Inno Setup 6 (ISCC.exe). Tiene que estar instalado: si no lo encuentra, ofrece la página
//      de descarga o buscarlo a mano (la ruta elegida se recuerda en esta PC).
//
// Solo desde el menú: NO corre sola al terminar cada build (a pedido de Gustavo).
// ============================================================
public static class MercInstallerBuild
{
    private const string RecipePath     = "Tools/Installer/DungeonLooters.iss";
    private const string IsccPrefKey    = "Merc.Installer.IsccPath";
    private const string InstallersName = "Instaladores";
    private const string DownloadUrl    = "https://jrsoftware.org/isdl.php";

    [MenuItem("Mercenarios/Build/Hacer el instalador")]
    public static void Run()
    {
        string recipe = Path.GetFullPath(RecipePath);
        if (!File.Exists(recipe))
        {
            EditorUtility.DisplayDialog("Instalador", $"No encuentro la receta del instalador:\n{RecipePath}", "OK");
            return;
        }

        string iscc = FindIscc();
        if (iscc == null) return;

        string buildDir = ChooseBuildFolder();
        if (buildDir == null) return;

        if (!FindGameExe(buildDir, out string appName, out string appExe))
        {
            EditorUtility.DisplayDialog("Instalador",
                "Esa carpeta no parece una build de Windows: no tiene un .exe con su carpeta \"<nombre>_Data\" al lado.\n\n" +
                "Elige la carpeta donde está el .exe del juego.", "OK");
            return;
        }

        // Los instaladores, al lado de las builds: Builds/Instaladores.
        string outputDir = Path.Combine(Path.GetDirectoryName(buildDir.TrimEnd('\\', '/')) ?? buildDir, InstallersName);
        Directory.CreateDirectory(outputDir);

        string version = string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion) ? "0.0" : PlayerSettings.bundleVersion.Trim();

        var args = new StringBuilder();
        args.Append("/Qp ");   // sin el detalle de cada archivo, solo el avance
        args.Append(Define("AppName", appName));
        args.Append(Define("AppExe", appExe));
        args.Append(Define("AppVersion", version));
        args.Append(Define("SourceDir", buildDir));
        args.Append(Define("OutputDir", outputDir));
        args.Append(Quote(recipe));

        Debug.Log($"[Instalador] Armando el de '{appName}' {version} desde {buildDir}…");
        if (!Compile(iscc, args.ToString(), out string log))
        {
            Debug.LogError($"[Instalador] Inno Setup falló. Su salida:\n{log}");
            EditorUtility.DisplayDialog("Instalador", "Inno Setup falló. El detalle está en la consola.", "OK");
            return;
        }

        string setup = Path.Combine(outputDir, $"{appName} Setup {version}.exe");
        string size  = File.Exists(setup) ? $" ({new FileInfo(setup).Length / (1024f * 1024f):0} MB)" : "";
        Debug.Log($"[Instalador] Listo: {setup}{size}");
        EditorUtility.RevealInFinder(File.Exists(setup) ? setup : outputDir);
    }

    // =========================================================
    // INNO SETUP
    // =========================================================

    // ISCC.exe: el guardado en esta PC, o donde lo deja el instalador de Inno Setup 6 (para todos o solo
    // para este usuario). Si no está, ofrece descargarlo o buscarlo a mano.
    private static string FindIscc()
    {
        string saved = EditorPrefs.GetString(IsccPrefKey, "");
        if (File.Exists(saved)) return saved;

        string[] candidates =
        {
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFilesX86), "Inno Setup 6", "ISCC.exe"),
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ProgramFiles), "Inno Setup 6", "ISCC.exe"),
            Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Programs", "Inno Setup 6", "ISCC.exe"),
        };
        foreach (string c in candidates)
            if (File.Exists(c)) return c;

        int choice = EditorUtility.DisplayDialogComplex("Instalador",
            "Para hacer el instalador hace falta Inno Setup 6 (gratis), y no lo encuentro en esta PC.\n\n" +
            "Descárgalo, instálalo con las opciones por defecto y vuelve a usar este menú.",
            "Abrir la descarga", "Cancelar", "Ya lo tengo: buscar ISCC.exe");
        if (choice == 0) { Application.OpenURL(DownloadUrl); return null; }
        if (choice == 1) return null;

        string picked = EditorUtility.OpenFilePanel("¿Dónde está ISCC.exe?", "C:\\", "exe");
        if (string.IsNullOrEmpty(picked) || !Path.GetFileName(picked).Equals("ISCC.exe", System.StringComparison.OrdinalIgnoreCase))
            return null;
        EditorPrefs.SetString(IsccPrefKey, picked);
        return picked;
    }

    private static bool Compile(string iscc, string arguments, out string log)
    {
        var output = new StringBuilder();
        var info = new ProcessStartInfo(iscc, arguments)
        {
            UseShellExecute        = false,
            CreateNoWindow         = true,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding  = Encoding.UTF8,
        };

        try
        {
            using (Process p = Process.Start(info))
            {
                p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.ErrorDataReceived  += (_, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                // Comprimir una build entera tarda (un minuto o más): la barra deja ver que sigue vivo.
                float started = (float)EditorApplication.timeSinceStartup;
                while (!p.WaitForExit(250))
                {
                    float seconds = (float)EditorApplication.timeSinceStartup - started;
                    if (EditorUtility.DisplayCancelableProgressBar("Instalador",
                            $"Comprimiendo la build… ({seconds:0} s)", Mathf.Repeat(seconds / 60f, 1f)))
                    {
                        p.Kill();
                        log = "Cancelado.";
                        return false;
                    }
                }
                p.WaitForExit();
                lock (output) log = output.ToString();
                return p.ExitCode == 0;
            }
        }
        catch (System.Exception e)
        {
            log = e.Message;
            return false;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // =========================================================
    // LA BUILD
    // =========================================================

    private static string ChooseBuildFolder()
    {
        string last  = EditorUserBuildSettings.GetBuildLocation(BuildTarget.StandaloneWindows64);
        string start = !string.IsNullOrEmpty(last) ? Path.GetDirectoryName(last) : Path.GetFullPath("Builds");
        string dir   = EditorUtility.OpenFolderPanel("Carpeta de la build (la que tiene el .exe)", start, "");
        return string.IsNullOrEmpty(dir) ? null : Path.GetFullPath(dir);
    }

    // El .exe del juego es el que tiene su carpeta "<nombre>_Data" al lado (así se distingue del
    // UnityCrashHandler64.exe). El nombre del juego es el de esa carpeta.
    private static bool FindGameExe(string buildDir, out string appName, out string appExe)
    {
        appName = appExe = null;
        foreach (string data in Directory.GetDirectories(buildDir, "*_Data"))
        {
            string name = Path.GetFileName(data);
            name = name.Substring(0, name.Length - "_Data".Length);
            if (!File.Exists(Path.Combine(buildDir, name + ".exe"))) continue;
            appName = name;
            appExe  = name + ".exe";
            return true;
        }
        return false;
    }

    private static string Define(string name, string value) => $"\"/D{name}={value}\" ";

    private static string Quote(string path) => $"\"{path}\"";
}
