using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace WebAgentManagerApp
{
    public static class UninstallService
    {
        public static List<string> GetShortcutCandidates()
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] dirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Escritorio"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Desktop"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Escritorio"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "WebAgent Manager")
            };

            foreach (string dir in dirs)
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try { paths.Add(Path.Combine(dir, "WebAgent Manager.lnk")); } catch { }
            }

            return new List<string>(paths);
        }

        public static string BuildDelayedFolderCleanupCommand(string dataRoot, string currentExePath, bool removeEntireRoot, int waitSeconds = 3)
        {
            int pingCount = Math.Max(2, waitSeconds + 1);
            string cmd = "/c ping 127.0.0.1 -n " + pingCount + " >nul";

            if (removeEntireRoot && !string.IsNullOrWhiteSpace(dataRoot))
            {
                cmd += " & if exist \"" + dataRoot + "\" rmdir /s /q \"" + dataRoot + "\"";
            }
            else if (!string.IsNullOrWhiteSpace(dataRoot))
            {
                string permExe = Path.Combine(dataRoot, "WebAgentManager.exe");
                cmd += " & if exist \"" + permExe + "\" del /f /q \"" + permExe + "\" >nul 2>&1";
            }

            if (!string.IsNullOrWhiteSpace(currentExePath) &&
                !string.IsNullOrWhiteSpace(dataRoot) &&
                !currentExePath.StartsWith(dataRoot.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Path.GetDirectoryName(currentExePath), dataRoot.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                string exeDir = Path.GetDirectoryName(currentExePath) ?? "";
                string fileName = Path.GetFileName(currentExePath);
                // Nunca borrar el .exe dentro de la carpeta del proyecto/repositorio fuente
                if (!File.Exists(Path.Combine(exeDir, "build.ps1")) &&
                    string.Equals(fileName, "WebAgentManager.exe", StringComparison.OrdinalIgnoreCase))
                {
                    cmd += " & if exist \"" + currentExePath + "\" del /f /q \"" + currentExePath + "\" >nul 2>&1";
                }
            }

            return cmd;
        }

        public static void CleanTempArtifacts()
        {
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (string lockFile in Directory.GetFiles(tempDir, "wam_port_*.lock"))
                {
                    try { File.Delete(lockFile); } catch { }
                }
                foreach (string extDir in Directory.GetDirectories(tempDir, "wa_ext_*"))
                {
                    try { Directory.Delete(extDir, true); } catch { }
                }
            }
            catch { }
        }

        public static void ExecuteCleanUninstall(bool deleteVersionsAndConfig)
        {
            foreach (var proc in Process.GetProcessesByName("web-agent"))
            {
                try { proc.Kill(); proc.WaitForExit(1500); } catch { }
            }

            RegistryService.RemoveRegistryProtocol();

            foreach (string lnk in GetShortcutCandidates())
            {
                try
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
                catch { }
            }

            string startMenuFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "WebAgent Manager");
            try
            {
                if (Directory.Exists(startMenuFolder) && Directory.GetFiles(startMenuFolder).Length == 0)
                {
                    Directory.Delete(startMenuFolder, true);
                }
            }
            catch { }

            CleanTempArtifacts();

            string dataRoot = PathHelper.GetDataRoot();
            string currentExe = "";
            try { currentExe = Process.GetCurrentProcess().MainModule.FileName; } catch { }

            bool launchedInnoUninst = false;
            if (deleteVersionsAndConfig)
            {
                string innoUninst = Path.Combine(dataRoot, "unins000.exe");
                if (File.Exists(innoUninst))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = innoUninst,
                            Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART",
                            WindowStyle = ProcessWindowStyle.Hidden,
                            CreateNoWindow = true
                        });
                        launchedInnoUninst = true;
                    }
                    catch { }
                }
            }
            else
            {
                foreach (string sub in new[] { "tools", "src" })
                {
                    string dir = Path.Combine(dataRoot, sub);
                    try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
                }
                foreach (string file in new[] { "crash.log", "Abrir WebAgent Manager.bat", "Iniciar.vbs" })
                {
                    string path = Path.Combine(dataRoot, file);
                    try { if (File.Exists(path)) File.Delete(path); } catch { }
                }
            }

            string cmdArgs = BuildDelayedFolderCleanupCommand(dataRoot, currentExe, deleteVersionsAndConfig, launchedInnoUninst ? 5 : 2);
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = cmdArgs,
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true
            });
        }
    }
}
