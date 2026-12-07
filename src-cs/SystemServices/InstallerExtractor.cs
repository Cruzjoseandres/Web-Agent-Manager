using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WebAgentManagerApp
{
    public static class InstallerExtractor
    {
        public class ExtractionResult
        {
            public bool Success;
            public string ResolvedFolderName;
            public string ErrorMessage;
            public bool UsedSilentFallback;
            public bool MissingSevenZip;
        }

        public static List<WebAgentVersion> ScanAllVersions(string versionsDir, string exeDir, string toolsDir)
        {
            Dictionary<string, WebAgentVersion> foundMap = new Dictionary<string, WebAgentVersion>(StringComparer.OrdinalIgnoreCase);

            string[] versionRoots = new string[]
            {
                versionsDir,
                Path.Combine(exeDir, "versions"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs")
            };

            foreach (string vRoot in versionRoots)
            {
                if (Directory.Exists(vRoot))
                {
                    foreach (string dir in Directory.GetDirectories(vRoot, "web-agent*"))
                    {
                        string exe = Path.Combine(dir, "web-agent.exe");
                        if (File.Exists(exe))
                        {
                            BinaryPatcher.DisableAutoUpdate(exe);
                            var v = ParseVersionFromFolder(dir, exe);
                            if (!foundMap.ContainsKey(v.FolderName))
                            {
                                string targetDir = Path.Combine(versionsDir, v.FolderName);
                                if (!Directory.Exists(targetDir))
                                {
                                    try { CopyDirectory(dir, targetDir); } catch { }
                                }
                                string targetExe = Path.Combine(targetDir, "web-agent.exe");
                                if (File.Exists(targetExe))
                                {
                                    BinaryPatcher.DisableAutoUpdate(targetExe);
                                    v.ExecutablePath = targetExe;
                                }
                                foundMap[v.FolderName] = v;
                            }
                        }
                    }
                }
            }

            string[] downloadDirs = new string[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Downloads"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Descargas"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Descargas")
            };

            foreach (string d in downloadDirs)
            {
                if (Directory.Exists(d))
                {
                    foreach (string f in Directory.GetFiles(d, "web-agent*.exe"))
                    {
                        Match m = Regex.Match(Path.GetFileName(f), @"web-agent-([0-9.]+)-windows-(x64|x86)", RegexOptions.IgnoreCase);
                        if (m.Success)
                        {
                            string ver = m.Groups[1].Value;
                            string arch = m.Groups[2].Value.ToLower();
                            string folderName = "web-agent-" + ver + "-" + arch;
                            string targetExe = Path.Combine(versionsDir, folderName, "web-agent.exe");
                            if (!File.Exists(targetExe) || !foundMap.ContainsKey(folderName))
                            {
                                bool ok = ExtractInstaller(toolsDir, versionsDir, f, folderName);
                                if (ok)
                                {
                                    foundMap[folderName] = new WebAgentVersion
                                    {
                                        FolderName = folderName,
                                        Version = ver,
                                        Architecture = arch,
                                        ExecutablePath = targetExe,
                                        DisplayName = "WebAgent " + ver + " (" + arch + ")"
                                    };
                                }
                            }
                        }
                    }
                }
            }

            return foundMap.Values.OrderBy(v => v.FolderName).ToList();
        }

        public static string DetectPeArchitecture(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;
            try
            {
                using (var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var br = new BinaryReader(fs))
                {
                    if (fs.Length < 0x40) return null;
                    if (br.ReadUInt16() != 0x5A4D) return null; // MZ
                    fs.Seek(0x3C, SeekOrigin.Begin);
                    int peOffset = br.ReadInt32();
                    if (peOffset < 0 || peOffset + 6 > fs.Length) return null;
                    fs.Seek(peOffset, SeekOrigin.Begin);
                    uint peSig = br.ReadUInt32();
                    if (peSig != 0x00004550) return null; // PE\0\0
                    ushort machine = br.ReadUInt16();
                    if (machine == 0x014C) return "x86";
                    if (machine == 0x8664) return "x64";
                }
            }
            catch { }
            return null;
        }

        public static string BuildSilentInstallArgs()
        {
            return "/S /currentuser";
        }

        public static bool IsOfficialWebAgentInstaller(string installerPath)
        {
            if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath)) return false;
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(installerPath);
                string product = (fvi.ProductName ?? "").Trim();
                string company = (fvi.CompanyName ?? "").Trim();
                string desc = (fvi.FileDescription ?? "").Trim();
                bool matchesProduct = product.IndexOf("web-agent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      product.IndexOf("web agent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      product.IndexOf("webagent", StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesVendor = company.IndexOf("TOTVS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     desc.IndexOf("Web Agent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     desc.IndexOf("WebAgent", StringComparison.OrdinalIgnoreCase) >= 0;
                return matchesProduct && matchesVendor;
            }
            catch
            {
                return false;
            }
        }

        private static string DescribeFileMetadata(string installerPath)
        {
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(installerPath);
                string p = string.IsNullOrWhiteSpace(fvi.ProductName) ? "(vacío)" : fvi.ProductName.Trim();
                string c = string.IsNullOrWhiteSpace(fvi.CompanyName) ? "(vacío)" : fvi.CompanyName.Trim();
                return "Producto: " + p + ", Empresa: " + c;
            }
            catch
            {
                return "Metadatos no legibles";
            }
        }

        public static string ResolveTargetFolderName(string requestedFolderName, string extractedDir, string installerPath)
        {
            string exePath = Path.Combine(extractedDir, "web-agent.exe");
            var parsed = ParseVersionFromFolder(extractedDir, exePath);
            string arch = parsed.Architecture;
            string ver = parsed.Version;

            if (ver == "Desconocida" && !string.IsNullOrEmpty(installerPath) && File.Exists(installerPath))
            {
                try
                {
                    Match mf = Regex.Match(Path.GetFileName(installerPath), @"web-agent-([0-9]+\.[0-9]+\.[0-9]+)", RegexOptions.IgnoreCase);
                    if (mf.Success) ver = mf.Groups[1].Value;
                }
                catch { }
            }

            if (ver == "Desconocida" && File.Exists(exePath))
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(exePath);
                    if (!string.IsNullOrWhiteSpace(fvi.ProductVersion))
                    {
                        Match mp = Regex.Match(fvi.ProductVersion, @"^([0-9]+\.[0-9]+\.[0-9]+)");
                        if (mp.Success) ver = mp.Groups[1].Value;
                    }
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(requestedFolderName) ||
                requestedFolderName.StartsWith("web-agent-importado-", StringComparison.OrdinalIgnoreCase))
            {
                if (ver != "Desconocida")
                {
                    return "web-agent-" + ver + "-" + arch;
                }
                if (!string.IsNullOrWhiteSpace(requestedFolderName))
                {
                    return requestedFolderName;
                }
                return "web-agent-importado-" + DateTime.Now.ToString("yyyyMMdd");
            }

            if (requestedFolderName.EndsWith("-x64", StringComparison.OrdinalIgnoreCase) ||
                requestedFolderName.EndsWith("-x86", StringComparison.OrdinalIgnoreCase))
            {
                return requestedFolderName.Substring(0, requestedFolderName.Length - 3) + arch;
            }

            return requestedFolderName;
        }

        public static WebAgentVersion ParseVersionFromFolder(string folderPath, string exePath)
        {
            string folderName = Path.GetFileName(folderPath);
            string ver = "Desconocida";
            string peArch = DetectPeArchitecture(exePath);
            string arch = !string.IsNullOrEmpty(peArch)
                ? peArch
                : (folderName.IndexOf("x86", StringComparison.OrdinalIgnoreCase) >= 0 ? "x86" : "x64");

            string pkgJson = Path.Combine(folderPath, "package.json");
            if (File.Exists(pkgJson))
            {
                try
                {
                    string content = File.ReadAllText(pkgJson);
                    Match m = Regex.Match(content, @"""version""\s*:\s*""([^""]+)""");
                    if (m.Success) ver = m.Groups[1].Value;
                }
                catch { }
            }

            if (ver == "Desconocida")
            {
                Match m = Regex.Match(folderName, @"web-agent-([0-9.]+)");
                if (m.Success) ver = m.Groups[1].Value;
            }

            string cleanFolderName = folderName.Equals("web-agent", StringComparison.OrdinalIgnoreCase)
                ? "web-agent-" + ver + "-" + arch
                : folderName;

            return new WebAgentVersion
            {
                FolderName = cleanFolderName,
                Version = ver,
                Architecture = arch,
                ExecutablePath = exePath,
                DisplayName = "WebAgent " + ver + " (" + arch + ")"
            };
        }

        public static bool ExtractInstaller(string toolsDir, string versionsDir, string installerPath, string targetFolderName)
        {
            return ExtractInstallerDetailed(toolsDir, versionsDir, installerPath, targetFolderName, false).Success;
        }

        public static ExtractionResult ExtractInstallerDetailed(string toolsDir, string versionsDir, string installerPath, string targetFolderName, bool allowSilentFallback = false)
        {
            if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath))
            {
                return new ExtractionResult
                {
                    Success = false,
                    ErrorMessage = "No se encontró el archivo instalador seleccionado."
                };
            }

            PathHelper.EnsureEmbeddedTools(toolsDir);
            string sevenZip = PathHelper.Resolve7zExe(toolsDir);
            if (!string.IsNullOrEmpty(sevenZip) && File.Exists(sevenZip))
            {
                return ExtractViaSevenZip(sevenZip, versionsDir, installerPath, targetFolderName);
            }

            if (!allowSilentFallback)
            {
                return new ExtractionResult
                {
                    Success = false,
                    MissingSevenZip = true,
                    ErrorMessage = "No se encontró 7z.exe ni 7-Zip instalado para extraer el instalador."
                };
            }

            if (!IsOfficialWebAgentInstaller(installerPath))
            {
                return new ExtractionResult
                {
                    Success = false,
                    MissingSevenZip = true,
                    ErrorMessage = "No se encontró 7z.exe (carpeta 'tools' o 7-Zip instalado) y el archivo seleccionado no coincide con un instalador oficial de TOTVS WebAgent (" + DescribeFileMetadata(installerPath) + ")."
                };
            }

            return ExtractViaOfficialSilentInstall(versionsDir, installerPath, targetFolderName);
        }

        private static ExtractionResult ExtractViaSevenZip(string sevenZip, string versionsDir, string installerPath, string targetFolderName)
        {
            string[] candidates = (!string.IsNullOrEmpty(targetFolderName) && targetFolderName.IndexOf("x86", StringComparison.OrdinalIgnoreCase) >= 0)
                ? new string[] { "app-32.7z", "app-64.7z" }
                : new string[] { "app-64.7z", "app-32.7z" };

            string tempDir = Path.Combine(Path.GetTempPath(), "wa_ext_" + Guid.NewGuid().ToString("N"));
            string stagingDir = Path.Combine(tempDir, "stage");

            try
            {
                Directory.CreateDirectory(tempDir);
                Directory.CreateDirectory(stagingDir);

                string innerPath = null;
                foreach (string innerArchiveName in candidates)
                {
                    using (var p1 = Process.Start(new ProcessStartInfo
                    {
                        FileName = sevenZip,
                        Arguments = string.Format("e \"{0}\" \"$PLUGINSDIR\\{1}\" \"-o{2}\" -y", installerPath, innerArchiveName, tempDir),
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true
                    }))
                    {
                        if (p1 != null) p1.WaitForExit(30000);
                    }

                    string candidatePath = Path.Combine(tempDir, innerArchiveName);
                    if (File.Exists(candidatePath))
                    {
                        innerPath = candidatePath;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(innerPath) || !File.Exists(innerPath))
                {
                    return new ExtractionResult
                    {
                        Success = false,
                        ErrorMessage = "No se pudo extraer el instalador seleccionado. Asegúrate de que sea un archivo de instalación oficial de WebAgent."
                    };
                }

                using (var p2 = Process.Start(new ProcessStartInfo
                {
                    FileName = sevenZip,
                    Arguments = string.Format("x \"{0}\" \"-o{1}\" -y", innerPath, stagingDir),
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true
                }))
                {
                    if (p2 != null) p2.WaitForExit(45000);
                }

                string stagedExe = Path.Combine(stagingDir, "web-agent.exe");
                if (!File.Exists(stagedExe))
                {
                    return new ExtractionResult
                    {
                        Success = false,
                        ErrorMessage = "El archivo extraído no contiene web-agent.exe. Asegúrate de que sea un instalador oficial de WebAgent."
                    };
                }

                string resolvedFolder = ResolveTargetFolderName(targetFolderName, stagingDir, installerPath);
                string targetDir = Path.Combine(versionsDir, resolvedFolder);
                KillProcessesInsideDir(targetDir);
                CopyDirectory(stagingDir, targetDir);

                string hash = CalculateMD5(installerPath);
                string iniContent = string.Format("[AGENT]\r\nCMDLINE={0}\r\nINSTDIR={1}\r\nINSTHASH={2}\r\n[UPDATE]\r\n", installerPath, targetDir, hash);
                File.WriteAllText(Path.Combine(targetDir, "web-agent.ini"), iniContent);

                string extractedExe = Path.Combine(targetDir, "web-agent.exe");
                BinaryPatcher.DisableAutoUpdate(extractedExe);

                if (!File.Exists(extractedExe))
                {
                    return new ExtractionResult
                    {
                        Success = false,
                        ErrorMessage = "No se pudo copiar web-agent.exe al directorio de versiones."
                    };
                }

                return new ExtractionResult
                {
                    Success = true,
                    ResolvedFolderName = resolvedFolder
                };
            }
            catch (Exception ex)
            {
                return new ExtractionResult
                {
                    Success = false,
                    ErrorMessage = "Error al extraer el instalador con 7-Zip: " + ex.Message
                };
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static ExtractionResult ExtractViaOfficialSilentInstall(string versionsDir, string installerPath, string targetFolderName)
        {
            string localGlobalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "web-agent");
            string[] candidateInstallDirs = new string[]
            {
                localGlobalDir,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "web-agent"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "web-agent")
            };

            try
            {
                // Resguardar instalación global previa y detener web-agent activos para que NSIS no falle por archivo bloqueado
                CleanupRogueGlobalInstall(versionsDir);
                KillAllWebAgentProcesses();

                int exitCode = -1;
                using (var ps = Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = BuildSilentInstallArgs(),
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true
                }))
                {
                    if (ps == null)
                    {
                        return new ExtractionResult
                        {
                            Success = false,
                            MissingSevenZip = true,
                            ErrorMessage = "No se pudo iniciar el instalador oficial en modo silencioso."
                        };
                    }
                    if (!ps.WaitForExit(60000))
                    {
                        try { ps.Kill(); } catch { }
                        return new ExtractionResult
                        {
                            Success = false,
                            MissingSevenZip = true,
                            ErrorMessage = "El instalador oficial tardó demasiado en completar la extracción (timeout 60s)."
                        };
                    }
                    exitCode = ps.ExitCode;
                }

                string detectedDir = null;
                for (int i = 0; i < 20 && detectedDir == null; i++)
                {
                    foreach (string dir in candidateInstallDirs)
                    {
                        if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "web-agent.exe")))
                        {
                            detectedDir = dir;
                            break;
                        }
                    }
                    if (detectedDir == null) System.Threading.Thread.Sleep(150);
                }

                if (detectedDir == null)
                {
                    return new ExtractionResult
                    {
                        Success = false,
                        MissingSevenZip = true,
                        ErrorMessage = "No se encontró 7z.exe en esta PC y el instalador silencioso (/S /currentuser) terminó con código " + exitCode + " sin generar web-agent.exe (puede haber sido bloqueado por SmartScreen/antivirus o UAC)."
                    };
                }

                System.Threading.Thread.Sleep(400);
                KillProcessesInsideDir(detectedDir);

                string resolvedFolder = ResolveTargetFolderName(targetFolderName, detectedDir, installerPath);
                string targetDir = Path.Combine(versionsDir, resolvedFolder);
                KillProcessesInsideDir(targetDir);
                CopyDirectory(detectedDir, targetDir, new[] { "Uninstall web-agent.exe" });

                string hash = CalculateMD5(installerPath);
                string iniContent = string.Format("[AGENT]\r\nCMDLINE={0}\r\nINSTDIR={1}\r\nINSTHASH={2}\r\n[UPDATE]\r\n", installerPath, targetDir, hash);
                File.WriteAllText(Path.Combine(targetDir, "web-agent.ini"), iniContent);

                string extractedExe = Path.Combine(targetDir, "web-agent.exe");
                BinaryPatcher.DisableAutoUpdate(extractedExe);

                // Limpiar la instalación temporal global
                KillProcessesInsideDir(detectedDir);
                string uninst = Path.Combine(detectedDir, "Uninstall web-agent.exe");
                if (File.Exists(uninst))
                {
                    try
                    {
                        using (var pu = Process.Start(new ProcessStartInfo
                        {
                            FileName = uninst,
                            Arguments = "/S",
                            CreateNoWindow = true,
                            WindowStyle = ProcessWindowStyle.Hidden
                        }))
                        {
                            if (pu != null) pu.WaitForExit(10000);
                        }
                    }
                    catch { }
                }
                KillProcessesInsideDir(detectedDir);
                if (string.Equals(detectedDir, localGlobalDir, StringComparison.OrdinalIgnoreCase))
                {
                    try { if (Directory.Exists(detectedDir)) Directory.Delete(detectedDir, true); } catch { }
                }

                if (!File.Exists(extractedExe))
                {
                    return new ExtractionResult
                    {
                        Success = false,
                        MissingSevenZip = true,
                        ErrorMessage = "No se pudo copiar web-agent.exe al directorio aislado de versiones."
                    };
                }

                return new ExtractionResult
                {
                    Success = true,
                    ResolvedFolderName = resolvedFolder,
                    UsedSilentFallback = true
                };
            }
            catch (Exception ex)
            {
                return new ExtractionResult
                {
                    Success = false,
                    MissingSevenZip = true,
                    ErrorMessage = "No se encontró 7z.exe y falló la importación silenciosa nativa: " + ex.Message
                };
            }
        }

        private static void KillAllWebAgentProcesses()
        {
            foreach (var proc in Process.GetProcessesByName("web-agent"))
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(1500);
                }
                catch { }
            }
        }

        private static void KillProcessesInsideDir(string rootDir)
        {
            if (string.IsNullOrEmpty(rootDir)) return;
            foreach (var proc in Process.GetProcessesByName("web-agent"))
            {
                try
                {
                    string exePath = proc.MainModule != null ? proc.MainModule.FileName : "";
                    if (!string.IsNullOrEmpty(exePath) && exePath.StartsWith(rootDir, StringComparison.OrdinalIgnoreCase))
                    {
                        proc.Kill();
                        proc.WaitForExit(1500);
                    }
                }
                catch { }
            }
        }

        public static string CalculateMD5(string filename)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                using (var stream = File.OpenRead(filename))
                {
                    var hash = md5.ComputeHash(stream);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
        }

        public static void CopyDirectory(string sourceDir, string destDir, string[] excludedFileNames = null)
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string fileName = Path.GetFileName(file);
                if (excludedFileNames != null && excludedFileNames.Any(x => string.Equals(x, fileName, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                File.Copy(file, Path.Combine(destDir, fileName), true);
            }
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)), excludedFileNames);
            }
        }

        public static void CleanupRogueGlobalInstall(string versionsDir)
        {
            try
            {
                string globalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "web-agent");
                if (Directory.Exists(globalDir))
                {
                    string exe = Path.Combine(globalDir, "web-agent.exe");
                    if (File.Exists(exe))
                    {
                        var v = ParseVersionFromFolder(globalDir, exe);
                        string isolatedDir = Path.Combine(versionsDir, v.FolderName);
                        if (!Directory.Exists(isolatedDir))
                        {
                            try { CopyDirectory(globalDir, isolatedDir, new[] { "Uninstall web-agent.exe" }); } catch { }
                        }
                    }

                    KillProcessesInsideDir(globalDir);

                    string uninst = Path.Combine(globalDir, "Uninstall web-agent.exe");
                    if (File.Exists(uninst))
                    {
                        try
                        {
                            using (var pu = Process.Start(new ProcessStartInfo
                            {
                                FileName = uninst,
                                Arguments = "/S",
                                CreateNoWindow = true,
                                WindowStyle = ProcessWindowStyle.Hidden
                            }))
                            {
                                if (pu != null) pu.WaitForExit(3000);
                            }
                        }
                        catch { }
                    }

                    try { Directory.Delete(globalDir, true); } catch { }
                }
            }
            catch { }
        }
    }
}

