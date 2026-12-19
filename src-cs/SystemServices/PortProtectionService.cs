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
        public int DynamicRangeStart { get; internal set; }
        public int DynamicRangeCount { get; internal set; }
        public IList<PortProcessHelper.ActivePortConnectionInfo> BlockingConnections { get; internal set; }
        public IList<string> Commands { get; internal set; }
        public string Message { get; internal set; }
    }

    public static class PortProtectionService
    {
        private const string SetDynamicRangePrefix = "netsh int ipv4 set dynamicportrange protocol=tcp startport=";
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
            int startPort;
            int numberOfPorts;
            return ComputeDynamicPortRange(protectedPorts, out startPort, out numberOfPorts);
        }

        public static bool ComputeDynamicPortRange(IEnumerable<int> protectedPorts, out int startPort, out int numberOfPorts)
        {
            int maxPort = 0;
            foreach (int port in protectedPorts ?? new int[0])
                maxPort = Math.Max(maxPort, port);
            startPort = 0;
            numberOfPorts = 0;
            if (maxPort >= 65000) return false;
            startPort = maxPort < 55000 ? 55000 : ((maxPort / 1000) + 1) * 1000;
            numberOfPorts = Math.Min(10000, 65535 - startPort + 1);
            return startPort <= 65000 && numberOfPorts >= 256;
        }

        public static ISet<int> ParseExistingManagedExcludedPorts(string netshOutput)
        {
            var ports = new HashSet<int>();
            foreach (string line in (netshOutput ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Match match = Regex.Match(line, @"^\s*(\d+)\s+(\d+)\s+\*\s*$");
                int first;
                int last;
                if (!match.Success || !TryParsePort(match.Groups[1].Value, out first)
                    || !TryParsePort(match.Groups[2].Value, out last) || first > last) continue;
                for (int port = first; port <= last; port++) ports.Add(port);
            }
            return ports;
        }

        public static ISet<int> GetExistingManagedExcludedPorts()
        {
            try
            {
                using (var process = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe"),
                    Arguments = "int ipv4 show excludedportrange protocol=tcp",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    if (process == null) return new HashSet<int>();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    return process.ExitCode == 0 ? ParseExistingManagedExcludedPorts(output) : new HashSet<int>();
                }
            }
            catch { return new HashSet<int>(); }
        }

        public static IList<string> BuildProtectionCommands(int failedPort, IEnumerable<ClientItem> clients)
        {
            return BuildProtectionCommands(failedPort, clients, null);
        }

        public static IList<string> BuildProtectionCommands(int failedPort, IEnumerable<ClientItem> clients, ISet<int> alreadyExcludedPorts)
        {
            return BuildProtectionCommands(CollectProtectedPorts(failedPort, clients), alreadyExcludedPorts);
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

        public static string BuildElevatedWorkerArguments(int failedPort, IList<int> protectedPorts)
        {
            if (failedPort < 1 || failedPort > 65535)
                throw new ArgumentOutOfRangeException("failedPort");
            if (protectedPorts == null) throw new ArgumentNullException("protectedPorts");
            var ports = new SortedSet<int> { failedPort };
            foreach (int port in protectedPorts)
            {
                if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException("protectedPorts");
                ports.Add(port);
            }
            var tokens = new List<string>();
            foreach (int port in ports) tokens.Add(port.ToString(CultureInfo.InvariantCulture));
            return "--repair-ports " + failedPort.ToString(CultureInfo.InvariantCulture) + " " + string.Join(",", tokens);
        }

        public static bool TryParseElevatedWorkerArguments(string[] args, out int failedPort, out IList<int> protectedPorts)
        {
            failedPort = 0;
            protectedPorts = new List<int>().AsReadOnly();
            int parsedFailedPort;
            if (args == null || args.Length != 3
                || !string.Equals(args[0], "--repair-ports", StringComparison.OrdinalIgnoreCase)
                || !TryParseWorkerPort(args[1], out parsedFailedPort) || string.IsNullOrEmpty(args[2])) return false;
            var ports = new SortedSet<int>();
            foreach (string token in args[2].Split(','))
            {
                int port;
                if (!TryParseWorkerPort(token, out port)) return false;
                ports.Add(port);
            }
            // The failed port must also be protected against immediate reallocation.
            if (!ports.Contains(parsedFailedPort)) return false;
            failedPort = parsedFailedPort;
            protectedPorts = new List<int>(ports).AsReadOnly();
            return true;
        }

        private static bool TryParseWorkerPort(string token, out int port)
        {
            port = 0;
            return token != null && Regex.IsMatch(token, @"\A[0-9]+\z") && TryParsePort(token, out port);
        }

        public static int RunElevatedRepairWorker(string[] args)
        {
            int failedPort;
            IList<int> ports;
            if (!TryParseElevatedWorkerArguments(args, out failedPort, out ports)) return 1;
            var alreadyExcludedPorts = GetExistingManagedExcludedPorts();
            try
            {
                RunHiddenProtectionCommand(StopWinNat);
                int startPort;
                int numberOfPorts;
                if (ComputeDynamicPortRange(ports, out startPort, out numberOfPorts))
                    RunHiddenProtectionCommand(SetDynamicRangePrefix + startPort.ToString(CultureInfo.InvariantCulture)
                        + " numberofports=" + numberOfPorts.ToString(CultureInfo.InvariantCulture) + " store=persistent");

                for (int attempt = 0; attempt <= 3; attempt++)
                {
                    PortProcessHelper.CloseActiveTcpConnectionsOnPort(failedPort);
                    int error;
                    if (PortProcessHelper.CanBindLocalPort(failedPort, out error)) break;
                    if (attempt < 3) System.Threading.Thread.Sleep(250);
                }

                foreach (int port in ports)
                    if (!alreadyExcludedPorts.Contains(port))
                        RunHiddenProtectionCommand(AddExclusion + port.ToString(CultureInfo.InvariantCulture) + ExclusionSuffix);
            }
            catch { }
            finally
            {
                RunHiddenProtectionCommand(StartWinNat);
            }
            int socketError;
            return PortProcessHelper.CanBindLocalPort(failedPort, out socketError) ? 0 : 1;
        }

        private static int RunHiddenProtectionCommand(string command)
        {
            try
            {
                if (!IsProtectionCommand(command)) return 1;
                int separator = command.IndexOf(' ');
                using (var process = Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, command.Substring(0, separator) + ".exe"),
                    Arguments = command.Substring(separator + 1),
                    UseShellExecute = false,
                    CreateNoWindow = true
                }))
                {
                    if (process == null) return 1;
                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
            catch { return 1; }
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

        private static IList<string> BuildProtectionCommands(IList<int> ports, ISet<int> alreadyExcludedPorts)
        {
            var commands = new List<string> { StopWinNat };
            int startPort;
            int numberOfPorts;
            if (ComputeDynamicPortRange(ports, out startPort, out numberOfPorts))
                commands.Add(SetDynamicRangePrefix + startPort.ToString(CultureInfo.InvariantCulture)
                    + " numberofports=" + numberOfPorts.ToString(CultureInfo.InvariantCulture) + " store=persistent");
            foreach (int port in ports)
                if (alreadyExcludedPorts == null || !alreadyExcludedPorts.Contains(port))
                    commands.Add(AddExclusion + port.ToString(CultureInfo.InvariantCulture) + ExclusionSuffix);

            commands.Add(StartWinNat);
            return commands.AsReadOnly();
        }

        private static bool IsProtectionCommand(string command)
        {
            if (command == StopWinNat || command == StartWinNat)
                return true;
            if (command != null && command.StartsWith(SetDynamicRangePrefix, StringComparison.Ordinal))
            {
                Match match = Regex.Match(command, @"\Anetsh int ipv4 set dynamicportrange protocol=tcp startport=([0-9]+) numberofports=([0-9]+) store=persistent\z");
                int start;
                int count;
                return match.Success && int.TryParse(match.Groups[1].Value, out start)
                    && int.TryParse(match.Groups[2].Value, out count)
                    && start >= 1025 && start <= 65279 && count >= 256 && count <= 65536 - start;
            }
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
                BlockingConnections = new List<PortProcessHelper.ActivePortConnectionInfo>().AsReadOnly(),
                Commands = new List<string>().AsReadOnly()
            };
            if (failedPort < 1 || failedPort > 65535)
            {
                result.Message = "El puerto debe estar entre 1 y 65535.";
                return result;
            }

            lock (RepairLock)
            {
                result.Commands = BuildProtectionCommands(ports, GetExistingManagedExcludedPorts());
                int rangeStart;
                int rangeCount;
                bool hasDynamicRange = ComputeDynamicPortRange(ports, out rangeStart, out rangeCount);
                result.DynamicRangeStart = rangeStart;
                result.DynamicRangeCount = rangeCount;
                int exitCode;
                try
                {
                    exitCode = RunElevatedRepair(failedPort, ports, result.Commands);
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
                // The executable worker's exit code reports bind availability only.
                // Only the legacy fallback provides per-command status bits.
                result.ConfiguredDynamicRange = scriptCompleted && hasDynamicRange
                    && (exitCode & DynamicRangeFailure) == 0;
                result.Success = result.CanBindAfterRepair;
                if (result.CanBindAfterRepair)
                    result.Message = "La reparación terminó y el puerto " + failedPort + " está disponible.";
                else
                {
                    result.BlockingConnections = PortProcessHelper.GetActiveConnectionsOnPort(failedPort).AsReadOnly();
                    result.Message = "El puerto " + failedPort + " sigue sin estar disponible (error " + socketErrorCode + ").";
                    foreach (var connection in result.BlockingConnections)
                    {
                        result.Message = "El proceso " + connection.ProcessName + " (PID " + connection.Pid
                            + ") mantiene o vuelve a abrir una conexión " + connection.State + " en el puerto " + failedPort + ". "
                            + (result.ConfiguredDynamicRange
                                ? "El rango dinámico ya se movió a " + result.DynamicRangeStart + "+ para que no vuelva a ocurrir. "
                                : "No se pudo confirmar el cambio del rango dinámico. ")
                            + "La reparación no pudo liberar el puerto; revise el proceso indicado.";
                        break;
                    }
                }
            }
            return result;
        }

        private static int RunElevatedRepair(int failedPort, IList<int> ports, IList<string> commands)
        {
            string executable;
            using (var current = Process.GetCurrentProcess())
                executable = current.MainModule.FileName;
            if (!string.Equals(Path.GetFileName(executable), "WebAgentManager.exe", StringComparison.OrdinalIgnoreCase))
                return RunElevatedRepairFallback(commands);
            using (var process = Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = BuildElevatedWorkerArguments(failedPort, ports),
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            }))
            {
                if (process == null) throw new IOException("Windows no devolvió el proceso de reparación.");
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private static int RunElevatedRepairFallback(IList<string> commands)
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
                int failureBit = command.StartsWith(SetDynamicRangePrefix, StringComparison.Ordinal) ? DynamicRangeFailure : 1;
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
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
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
