using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace WebAgentManagerApp
{
    public sealed class PortProtectionResult
    {
        public bool Success { get; internal set; }
        public bool WasCancelled { get; internal set; }
        public bool CanBindAfterRepair { get; internal set; }
        public int SocketErrorCode { get; internal set; }
        public IList<int> ProtectedPorts { get; internal set; }
        public bool ConfiguredDynamicRange { get; internal set; }
        public IList<string> Commands { get; internal set; }
        public string Message { get; internal set; }
    }

    public static class PortProtectionService
    {
        private const int DynamicRangeStart = 55000;
        private const string SetDynamicRange =
            "netsh int ipv4 set dynamicportrange protocol=tcp startport=55000 numberofports=10000 store=persistent";
        private const string AddExclusion = "netsh int ipv4 add excludedportrange protocol=tcp startport=";
        private const string ExclusionSuffix = " numberofports=1 store=persistent";
        private const string StopWinNat = "net stop winnat";
        private const string StartWinNat = "net start winnat";
        private const int DynamicRangeFailure = 2;
        private const int RepairExitCodeBase = 32;
        private static readonly object RepairLock = new object();

        public static IList<int> CollectProtectedPorts(int failedPort, IEnumerable<ClientItem> clients)
        {
            var ports = new SortedSet<int>();
            if (failedPort >= 1 && failedPort <= 65535)
                ports.Add(failedPort);

            foreach (var client in clients ?? new ClientItem[0])
            {
                if (client == null || client.Environments == null)
                    continue;

                foreach (var environment in client.Environments)
                {
                    if (environment == null || string.IsNullOrWhiteSpace(environment.AgentPort))
                        continue;

                    foreach (string token in Regex.Split(environment.AgentPort, @"[,\s]+"))
                    {
                        int port;
                        if (TryParsePort(token, out port))
                            ports.Add(port);
                    }
                }
            }
            return new List<int>(ports).AsReadOnly();
        }

        public static IList<int> CollectProtectedPorts(int failedPort, string configFilePath)
        {
            return CollectProtectedPorts(failedPort, ConfigService.LoadClients(configFilePath));
        }

        public static bool ShouldConfigureDynamicPortRange(IEnumerable<int> protectedPorts)
        {
            foreach (int port in protectedPorts)
            {
                if (port >= DynamicRangeStart)
                    return false;
            }
            return true;
        }

        public static IList<string> BuildProtectionCommands(int failedPort, IEnumerable<ClientItem> clients)
        {
            return BuildProtectionCommands(CollectProtectedPorts(failedPort, clients));
        }

        public static string BuildElevatedCommandArguments(IList<string> commands)
        {
            if (commands == null)
                throw new ArgumentNullException("commands");
            if (commands.Count == 0)
                throw new ArgumentException("El plan de reparación está vacío.", "commands");

            foreach (string command in commands)
            {
                if (!IsProtectionCommand(command))
                    throw new ArgumentException("Comando de reparación no válido.", "commands");
            }
            return "/d /v:off /s /c \"" + string.Join(" & ", commands) + "\"";
        }

        public static PortProtectionResult RepairAndProtectPorts(int failedPort, string configFilePath)
        {
            return RepairAndProtectPorts(failedPort, CollectProtectedPorts(failedPort, configFilePath));
        }

        public static PortProtectionResult RepairAndProtectPorts(int failedPort, IEnumerable<ClientItem> clients)
        {
            return RepairAndProtectPorts(failedPort, CollectProtectedPorts(failedPort, clients));
        }

        private static bool TryParsePort(string token, out int port)
        {
            return int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out port)
                && port >= 1 && port <= 65535;
        }

        private static IList<string> BuildProtectionCommands(IList<int> ports)
        {
            var commands = new List<string> { StopWinNat };
            foreach (int port in ports)
                commands.Add(AddExclusion + port.ToString(CultureInfo.InvariantCulture) + ExclusionSuffix);

            if (ShouldConfigureDynamicPortRange(ports))
                commands.Add(SetDynamicRange);
            commands.Add(StartWinNat);
            return commands.AsReadOnly();
        }

        private static bool IsProtectionCommand(string command)
        {
            if (command == StopWinNat || command == StartWinNat || command == SetDynamicRange)
                return true;
            if (command == null || command.Length <= AddExclusion.Length + ExclusionSuffix.Length
                || !command.StartsWith(AddExclusion, StringComparison.Ordinal)
                || !command.EndsWith(ExclusionSuffix, StringComparison.Ordinal))
                return false;

            int port;
            string token = command.Substring(AddExclusion.Length,
                command.Length - AddExclusion.Length - ExclusionSuffix.Length);
            // A round trip also rejects shell metacharacters and trailing NULs.
            return TryParsePort(token, out port) && token == port.ToString(CultureInfo.InvariantCulture);
        }

        private static PortProtectionResult RepairAndProtectPorts(int failedPort, IList<int> ports)
        {
            var result = new PortProtectionResult
            {
                ProtectedPorts = ports,
                Commands = new List<string>().AsReadOnly()
            };
            if (failedPort < 1 || failedPort > 65535)
            {
                result.Message = "El puerto debe estar entre 1 y 65535.";
                return result;
            }

            result.Commands = BuildProtectionCommands(ports);
            lock (RepairLock)
            {
                int exitCode;
                try
                {
                    exitCode = RunElevatedRepair(result.Commands);
                }
                catch (Win32Exception ex)
                {
                    result.WasCancelled = ex.NativeErrorCode == 1223;
                    result.Message = result.WasCancelled
                        ? "Se canceló la solicitud de permisos de administrador para reparar los puertos."
                        : "No se pudo ejecutar la reparación de puertos: " + ex.Message;
                    return result;
                }
                catch (IOException ex)
                {
                    result.Message = "No se pudo preparar la reparación de puertos: " + ex.Message;
                    return result;
                }
                catch (UnauthorizedAccessException ex)
                {
                    result.Message = "No se pudo preparar la reparación de puertos: " + ex.Message;
                    return result;
                }

                int socketErrorCode;
                result.CanBindAfterRepair = PortProcessHelper.CanBindLocalPort(failedPort, out socketErrorCode);
                result.SocketErrorCode = socketErrorCode;
                bool scriptCompleted = exitCode >= RepairExitCodeBase && exitCode <= RepairExitCodeBase + 3;
                result.ConfiguredDynamicRange = scriptCompleted && ShouldConfigureDynamicPortRange(ports)
                    && (exitCode & DynamicRangeFailure) == 0;
                result.Success = exitCode == RepairExitCodeBase && result.CanBindAfterRepair;
                if (exitCode != RepairExitCodeBase)
                    result.Message = "La reparación de puertos no se completó (código " + exitCode + ").";
                else if (result.CanBindAfterRepair)
                    result.Message = "Se protegieron los puertos y el puerto " + failedPort + " está disponible.";
                else
                    result.Message = "El puerto " + failedPort + " sigue sin estar disponible (error " + socketErrorCode + ").";
            }
            return result;
        }

        private static int RunElevatedRepair(IList<string> commands)
        {
            // A batch file handles plans larger than cmd.exe's command-line limit.
            string scriptPath = Path.Combine(Path.GetTempPath(), "WebAgentPortRepair-" + Guid.NewGuid().ToString("N") + ".cmd");
            if (scriptPath.IndexOf('%') >= 0)
                throw new IOException("La ruta temporal contiene un carácter que cmd.exe puede expandir.");

            string systemDirectory = Environment.SystemDirectory;
            var script = new StringBuilder("@echo off\r\nsetlocal EnableExtensions EnableDelayedExpansion\r\nset repairCode=");
            script.AppendLine(RepairExitCodeBase.ToString(CultureInfo.InvariantCulture));
            foreach (string command in commands)
            {
                int separator = command.IndexOf(' ');
                string executable = command.Substring(0, separator) + ".exe";
                int failureBit = command == SetDynamicRange ? DynamicRangeFailure : 1;
                script.Append("\"%SystemRoot%\\System32\\").Append(executable).Append('"')
                    .Append(command.Substring(separator))
                    .Append(" || set /a \"repairCode=repairCode|").Append(failureBit).AppendLine("\" >nul");
            }
            script.AppendLine("exit /b !repairCode!");

            try
            {
                File.WriteAllText(scriptPath, script.ToString(), Encoding.ASCII);
                using (var scriptLock = File.Open(scriptPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var process = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(systemDirectory, "cmd.exe"),
                    Arguments = "/d /v:off /s /c \"\"" + scriptPath + "\"\"",
                    WorkingDirectory = systemDirectory,
                    UseShellExecute = true,
                    Verb = "runas"
                }))
                {
                    if (process == null)
                        throw new IOException("Windows no devolvió el proceso de reparación.");

                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
            finally
            {
                try { File.Delete(scriptPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
