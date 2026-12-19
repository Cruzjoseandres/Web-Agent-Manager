using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace WebAgentManagerApp
{
    public static class PortProcessHelper
    {
        public class ActivePortConnectionInfo
        {
            public int Port { get; set; }
            public int Pid { get; set; }
            public string ProcessName { get; set; }
            public string State { get; set; }
            public string RemoteEndpoint { get; set; }
        }

        public static List<ActivePortConnectionInfo> ParseNetstatPortConnections(string netstatOutput, int port)
        {
            var result = new List<ActivePortConnectionInfo>();
            if (port < 1 || port > 65535 || string.IsNullOrEmpty(netstatOutput)) return result;
            foreach (string line in netstatOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Match match = Regex.Match(line, @"^\s*TCP\s+\S+:(\d+)\s+(\S+)\s+(\S+)\s+(\d+)\s*$", RegexOptions.IgnoreCase);
                int localPort;
                int pid;
                if (!match.Success || !int.TryParse(match.Groups[1].Value, out localPort)
                    || localPort != port || !int.TryParse(match.Groups[4].Value, out pid)) continue;
                result.Add(new ActivePortConnectionInfo
                {
                    Port = localPort,
                    Pid = pid,
                    ProcessName = "PID " + pid,
                    RemoteEndpoint = match.Groups[2].Value,
                    State = match.Groups[3].Value.ToUpperInvariant()
                });
            }
            return result;
        }

        public static List<ActivePortConnectionInfo> GetActiveConnectionsOnPort(int port)
        {
            var result = new List<ActivePortConnectionInfo>();
            if (port < 1 || port > 65535) return result;
            try
            {
                result = ParseNetstatPortConnections(RunNetstatTcpOutput(), port);
                foreach (var connection in result)
                {
                    try
                    {
                        using (var process = Process.GetProcessById(connection.Pid))
                            connection.ProcessName = process.ProcessName ?? connection.ProcessName;
                    }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch { }
            return result;
        }

        public class PortOwnerInfo
        {
            public int Port;
            public int Pid;
            public bool HasEstablishedConnection;
            public string ExecutablePath;
        }

        public class ListeningPortInfo
        {
            public int Port;
            public int Pid;
            public string ProcessName;
            public string ExecutablePath;
            public bool IsWebAgent;
            public bool IsAccessDenied;
        }

        private static string RunNetstatTcpOutput()
        {
            using (var pNetstat = Process.Start(new ProcessStartInfo
            {
                FileName = "netstat.exe",
                Arguments = "-ano -p tcp",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }))
            {
                if (pNetstat == null) return "";
                string output = pNetstat.StandardOutput.ReadToEnd();
                pNetstat.WaitForExit(2000);
                return output ?? "";
            }
        }

        public static bool ParseNetstatListeningLine(string line, out int port, out int pid)
        {
            port = 0;
            pid = 0;
            if (string.IsNullOrWhiteSpace(line)) return false;

            Match m = Regex.Match(line, @"^\s*TCP\s+\S+:(\d+)\s+\S+\s+(\S+)\s+(\d+)", RegexOptions.IgnoreCase);
            if (!m.Success) return false;
            if (!string.Equals(m.Groups[2].Value, "LISTENING", StringComparison.OrdinalIgnoreCase)) return false;

            return int.TryParse(m.Groups[1].Value, out port) && int.TryParse(m.Groups[3].Value, out pid);
        }

        public static List<ListeningPortInfo> GetListeningProcessesOnPort(int port)
        {
            var result = new List<ListeningPortInfo>();
            if (port <= 0) return result;

            try
            {
                string output = RunNetstatTcpOutput();
                var seenPids = new HashSet<int>();
                string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string line in lines)
                {
                    int localPort;
                    int pid;
                    if (!ParseNetstatListeningLine(line, out localPort, out pid)) continue;
                    if (localPort != port || pid <= 0 || !seenPids.Add(pid)) continue;

                    var info = new ListeningPortInfo
                    {
                        Port = localPort,
                        Pid = pid,
                        ProcessName = "PID " + pid,
                        ExecutablePath = "",
                        IsWebAgent = false,
                        IsAccessDenied = false
                    };

                    try
                    {
                        using (var proc = Process.GetProcessById(pid))
                        {
                            info.ProcessName = proc.ProcessName ?? info.ProcessName;
                            info.IsWebAgent = string.Equals(info.ProcessName, "web-agent", StringComparison.OrdinalIgnoreCase);
                            try
                            {
                                info.ExecutablePath = proc.MainModule != null ? (proc.MainModule.FileName ?? "") : "";
                            }
                            catch (System.ComponentModel.Win32Exception)
                            {
                                info.IsAccessDenied = true;
                            }
                            catch (UnauthorizedAccessException)
                            {
                                info.IsAccessDenied = true;
                            }
                            catch { }
                        }
                    }
                    catch { }

                    result.Add(info);
                }
            }
            catch { }

            return result;
        }

        public static bool IsPortListening(int port)
        {
            return GetListeningProcessesOnPort(port).Count > 0;
        }

        public static bool WaitForPortFree(int port, int timeoutMs = 2000)
        {
            if (port <= 0) return true;
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (!IsPortListening(port)) return true;
                System.Threading.Thread.Sleep(100);
            }
            return !IsPortListening(port);
        }

        public static bool CanBindLocalPort(int port, out int socketErrorCode)
        {
            socketErrorCode = 0;
            if (port <= 0 || port > 65535) return false;
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    socket.ExclusiveAddressUse = true;
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                    return true;
                }
            }
            catch (SocketException ex)
            {
                socketErrorCode = ex.ErrorCode;
                return false;
            }
            catch
            {
                return false;
            }
        }

        public static List<PortOwnerInfo> GetWebAgentPorts()
        {
            try
            {
                var webAgentProcs = new Dictionary<int, string>();
                foreach (var p in Process.GetProcessesByName("web-agent"))
                {
                    try { webAgentProcs[p.Id] = p.MainModule.FileName ?? ""; }
                    catch { webAgentProcs[p.Id] = ""; }
                }
                if (webAgentProcs.Count == 0) return new List<PortOwnerInfo>();

                string output = RunNetstatTcpOutput();
                return ParseWebAgentPortsOutput(output, webAgentProcs);
            }
            catch
            {
                return new List<PortOwnerInfo>();
            }
        }

        public static List<PortOwnerInfo> ParseWebAgentPortsOutput(string output, Dictionary<int, string> webAgentProcs)
        {
            var result = new List<PortOwnerInfo>();
            if (string.IsNullOrEmpty(output) || webAgentProcs == null || webAgentProcs.Count == 0) return result;

            try
            {
                var listenMap = new Dictionary<int, PortOwnerInfo>();
                var establishedPorts = new HashSet<int>();

                string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string line in lines)
                {
                    Match m = Regex.Match(line, @"^\s*TCP\s+\S+:(\d+)\s+\S+:(\d+)\s+(\S+)\s+(\d+)", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        int localPort;
                        int pid;
                        if (int.TryParse(m.Groups[1].Value, out localPort) &&
                            int.TryParse(m.Groups[4].Value, out pid))
                        {
                            string state = m.Groups[3].Value.ToUpperInvariant();
                            if (state == "LISTENING" && webAgentProcs.ContainsKey(pid))
                            {
                                listenMap[localPort] = new PortOwnerInfo
                                {
                                    Port = localPort,
                                    Pid = pid,
                                    ExecutablePath = webAgentProcs[pid],
                                    HasEstablishedConnection = false
                                };
                            }
                            else if (state == "ESTABLISHED")
                            {
                                establishedPorts.Add(localPort);
                            }
                        }
                    }
                }

                foreach (var kv in listenMap)
                {
                    if (establishedPorts.Contains(kv.Key))
                    {
                        kv.Value.HasEstablishedConnection = true;
                    }
                    result.Add(kv.Value);
                }
            }
            catch { }
            return result;
        }

        public static int KillUnconnectedWebAgents()
        {
            int killed = 0;
            try
            {
                var ports = GetWebAgentPorts();
                var connectedPids = new HashSet<int>(ports.Where(x => x.HasEstablishedConnection).Select(x => x.Pid));

                foreach (var p in Process.GetProcessesByName("web-agent"))
                {
                    try
                    {
                        if (!connectedPids.Contains(p.Id))
                        {
                            bool recentlyStarted = false;
                            try
                            {
                                if ((DateTime.Now - p.StartTime).TotalSeconds < 12) recentlyStarted = true;
                            }
                            catch { }

                            if (!recentlyStarted)
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                                killed++;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return killed;
        }

        public static bool TryKillProcessByIdSafe(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    if (p.HasExited) return true;
                    p.Kill();
                    bool exited = p.WaitForExit(2000);
                    System.Threading.Thread.Sleep(150);
                    return exited || p.HasExited;
                }
            }
            catch (ArgumentException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void KillProcessByIdSafe(int pid)
        {
            TryKillProcessByIdSafe(pid);
        }
    }
}

