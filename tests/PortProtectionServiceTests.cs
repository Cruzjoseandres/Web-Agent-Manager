using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WebAgentManagerApp.Tests
{
    public static class PortProtectionServiceTests
    {
        internal static void RunAll(Action<string, Action> run)
        {
            run("CollectsValidPortsFromClientsAndJson", CollectsValidPortsFromClientsAndJson);
            run("BuildsOrderedCommandsBelowDynamicRange", BuildsOrderedCommandsBelowDynamicRange);
            run("OmitsDynamicRangeAtThreshold", OmitsDynamicRangeAtThreshold);
            run("MovesDynamicRangeBeforeHighPortExclusion", MovesDynamicRangeBeforeHighPortExclusion);
            run("ComputesDynamicRangeBoundaries", ComputesDynamicRangeBoundaries);
            run("ParsesManagedExclusionsAndSkipsExistingPorts", ParsesManagedExclusionsAndSkipsExistingPorts);
            run("ParsesActiveTcpConnections", ParsesActiveTcpConnections);
            run("ValidatesDynamicRangeCommands", ValidatesDynamicRangeCommands);
            run("RejectsUnexpectedShellCommands", RejectsUnexpectedShellCommands);
            run("RejectsInvalidFailedPortBeforeElevation", RejectsInvalidFailedPortBeforeElevation);
            run("ConvertsNetworkPortsToHost", ConvertsNetworkPortsToHost);
            run("BuildsAndParsesElevatedWorkerArguments", BuildsAndParsesElevatedWorkerArguments);
            run("RejectsInvalidElevatedWorkerBuildPorts", RejectsInvalidElevatedWorkerBuildPorts);
            run("RejectsInvalidElevatedWorkerArguments", RejectsInvalidElevatedWorkerArguments);
            run("RejectsElevatedWorkerArgumentInjection", RejectsElevatedWorkerArgumentInjection);
            run("RejectsInvalidPortsWithoutNativeRepair", RejectsInvalidPortsWithoutNativeRepair);
        }

        private static void ConvertsNetworkPortsToHost()
        {
            // Literal DWORD values as read from the native table on Windows.
            AssertSequence(new[] { 55141, 80, 1, 65535, 0 }, new[]
            {
                PortProcessHelper.ConvertNetworkPortToHost(0x65D7),
                PortProcessHelper.ConvertNetworkPortToHost(0x5000),
                PortProcessHelper.ConvertNetworkPortToHost(0x0100),
                PortProcessHelper.ConvertNetworkPortToHost(0xFFFF),
                PortProcessHelper.ConvertNetworkPortToHost(0)
            });
        }

        private static void BuildsAndParsesElevatedWorkerArguments()
        {
            string arguments = PortProtectionService.BuildElevatedWorkerArguments(55141, new[] { 65535, 80, 1, 80 });
            if (arguments != "--repair-ports 55141 1,80,55141,65535")
                throw new InvalidOperationException("Unexpected worker arguments: " + arguments);
            int failedPort;
            IList<int> ports;
            if (!PortProtectionService.TryParseElevatedWorkerArguments(arguments.Split(' '), out failedPort, out ports)
                || failedPort != 55141) throw new InvalidOperationException("Worker arguments did not round trip.");
            AssertSequence(new[] { 1, 80, 55141, 65535 }, ports);
            if (!PortProtectionService.TryParseElevatedWorkerArguments(new[] { "--REPAIR-PORTS", "80", "80,1,80" }, out failedPort, out ports))
                throw new InvalidOperationException("Case-insensitive switch or duplicate ports rejected.");
            AssertSequence(new[] { 1, 80 }, ports);
            if (PortProtectionService.BuildElevatedWorkerArguments(80, new int[0]) != "--repair-ports 80 80")
                throw new InvalidOperationException("Failed port must always be protected.");
        }

        private static void RejectsInvalidElevatedWorkerBuildPorts()
        {
            foreach (int port in new[] { int.MinValue, -1, 0, 65536, int.MaxValue })
            {
                AssertArgumentRejected(delegate { PortProtectionService.BuildElevatedWorkerArguments(port, new[] { 80 }); });
                AssertArgumentRejected(delegate { PortProtectionService.BuildElevatedWorkerArguments(80, new[] { port }); });
            }
            AssertArgumentRejected(delegate { PortProtectionService.BuildElevatedWorkerArguments(80, null); });
        }

        private static void AssertArgumentRejected(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Invalid argument accepted.");
        }

        private static void AssertWorkerRejected(string[] args)
        {
            int failedPort;
            IList<int> ports;
            if (PortProtectionService.TryParseElevatedWorkerArguments(args, out failedPort, out ports)
                || failedPort != 0 || ports == null || ports.Count != 0)
                throw new InvalidOperationException("Invalid worker arguments accepted or partial result exposed.");
        }

        private static void RejectsInvalidElevatedWorkerArguments()
        {
            AssertWorkerRejected(null);
            AssertWorkerRejected(new string[0]);
            AssertWorkerRejected(new[] { "--repair-ports", "80" });
            AssertWorkerRejected(new[] { "--repair-ports", "80", "80", "extra" });
            AssertWorkerRejected(new[] { "--other", "80", "80" });
            AssertWorkerRejected(new[] { "--repair-ports", "80", "81" });
            foreach (string token in new[] { null, "", "0", "-1", "65536", "999999999999999999", "+80", " 80", "80 ", "80\0" })
            {
                AssertWorkerRejected(new[] { "--repair-ports", token, "80" });
                AssertWorkerRejected(new[] { "--repair-ports", "80", token });
            }
            foreach (string ports in new[] { ",80", "80,", "80,,81", "80,0", "80,65536", "80,null" })
                AssertWorkerRejected(new[] { "--repair-ports", "80", ports });
        }

        private static void RejectsElevatedWorkerArgumentInjection()
        {
            foreach (string token in new[] { "80 & whoami", "80|whoami", "80;whoami", "80\n", "80\r\n", "\"80\"", "%PATH%", "$(whoami)", "80,81 & whoami" })
            {
                AssertWorkerRejected(new[] { "--repair-ports", token, "80" });
                AssertWorkerRejected(new[] { "--repair-ports", "80", token });
            }
        }

        private static void RejectsInvalidPortsWithoutNativeRepair()
        {
            if (PortProtectionService.RunElevatedRepairWorker(new[] { "--repair-ports", "80&whoami", "80" }) == 0
                || PortProcessHelper.CloseActiveTcpConnectionsOnPort(0) != 0
                || PortProcessHelper.CloseActiveTcpConnectionsOnPort(65536) != 0)
                throw new InvalidOperationException("Invalid repair request accepted.");
        }

        private static void CollectsValidPortsFromClientsAndJson()
        {
            var clients = new List<ClientItem>
            {
                Client("443, 8080\t444\n65535,65536 0 -1 incorrecto"),
                Client("8080 80,,1")
            };
            int[] expected = { 1, 80, 443, 444, 8080, 65535 };
            AssertSequence(expected, PortProtectionService.CollectProtectedPorts(443, clients));
            AssertSequence(new[] { 1234 }, PortProtectionService.CollectProtectedPorts(1234, new[] { (ClientItem)null }));

            string configPath = Path.GetTempFileName();
            try
            {
                ConfigService.SaveClients(configPath, clients);
                AssertSequence(expected, PortProtectionService.CollectProtectedPorts(443, configPath));
            }
            finally
            {
                File.Delete(configPath);
            }
        }

        private static void BuildsOrderedCommandsBelowDynamicRange()
        {
            string[] expected =
            {
                "net stop winnat",
                "netsh int ipv4 set dynamicportrange protocol=tcp startport=55000 numberofports=10000 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=54999 numberofports=1 store=persistent",
                "net start winnat"
            };
            var commands = PortProtectionService.BuildProtectionCommands(8080, new[] { Client("54999,8080") });
            AssertSequence(expected, commands);
            string arguments = "/d /v:off /s /c \"" + string.Join(" & ", expected) + "\"";
            AssertSequence(new[] { arguments }, new[] { PortProtectionService.BuildElevatedCommandArguments(commands) });
        }

        private static void OmitsDynamicRangeAtThreshold()
        {
            string[] expected =
            {
                "net stop winnat",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=55000 numberofports=1 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=65535 numberofports=1 store=persistent",
                "net start winnat"
            };
            AssertSequence(expected, PortProtectionService.BuildProtectionCommands(55000, new[] { Client("65535 8080") }));
            if (PortProtectionService.BuildProtectionCommands(65000, new ClientItem[0]).Any(c => c.Contains("set dynamicportrange")))
                throw new InvalidOperationException("No cabe un rango dinámico encima de 65000.");
        }

        private static void MovesDynamicRangeBeforeHighPortExclusion()
        {
            string[] expected =
            {
                "net stop winnat",
                "netsh int ipv4 set dynamicportrange protocol=tcp startport=56000 numberofports=9536 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=55141 numberofports=1 store=persistent",
                "net start winnat"
            };
            var commands = PortProtectionService.BuildProtectionCommands(55141, new[] { Client("8080") });
            AssertSequence(expected, commands);
            PortProtectionService.BuildElevatedCommandArguments(commands);
        }

        private static void ComputesDynamicRangeBoundaries()
        {
            int[] ports = { 54999, 55000, 55141, 55999, 56000, 64999, 65000, 65535 };
            int[] starts = { 55000, 56000, 56000, 56000, 57000, 65000, 0, 0 };
            int[] counts = { 10000, 9536, 9536, 9536, 8536, 536, 0, 0 };
            for (int i = 0; i < ports.Length; i++)
            {
                int start;
                int count;
                bool computed = PortProtectionService.ComputeDynamicPortRange(new[] { 8080, ports[i] }, out start, out count);
                if (computed != (ports[i] < 65000) || start != starts[i] || count != counts[i])
                    throw new InvalidOperationException("Rango incorrecto para " + ports[i]);
            }
        }

        private static void ParsesManagedExclusionsAndSkipsExistingPorts()
        {
            string spanish = "Protocolo tcp Intervalos de exclusión de puertos\r\nPuerto inicial Puerto final\r\n"
                + " 8080 8082 *\r\n 9000 9001\r\n 55141 55141 *\r\n* - Exclusiones de puertos administradas.\r\n";
            string english = "Protocol tcp Port Exclusion Ranges\nStart Port End Port\n"
                + " 8080 8082 *\n 9000 9001\n 55141 55141 *\n* - Administered port exclusions.\n";
            int[] expected = { 8080, 8081, 8082, 55141 };
            foreach (string output in new[] { spanish, english })
            {
                var excluded = PortProtectionService.ParseExistingManagedExcludedPorts(output);
                AssertSequence(expected, excluded.OrderBy(p => p));
                var commands = PortProtectionService.BuildProtectionCommands(55141, new[] { Client("8080 8081 8082 9000") }, excluded);
                AssertSequence(new[]
                {
                    "net stop winnat",
                    "netsh int ipv4 set dynamicportrange protocol=tcp startport=56000 numberofports=9536 store=persistent",
                    "netsh int ipv4 add excludedportrange protocol=tcp startport=9000 numberofports=1 store=persistent",
                    "net start winnat"
                }, commands);
            }
            AssertSequence(new int[0], PortProtectionService.ParseExistingManagedExcludedPorts(null));
            AssertSequence(new int[0], PortProtectionService.ParseExistingManagedExcludedPorts("0 2 *\n65535 65536 *\n9 8 *\n1 2\n999999999999 9 *"));
        }

        private static void ParsesActiveTcpConnections()
        {
            string output = "Active Connections\r\n"
                + " TCP 192.168.1.2:55141 20.1.2.3:443 ESTABLISHED 4412\r\n"
                + " TCP 0.0.0.0:55141 0.0.0.0:0 LISTENING 123\r\n"
                + " TCP [::1]:55141 [::1]:443 TIME_WAIT 0\r\n"
                + " TCP [::]:55141 [2001:db8::1]:443 CLOSE_WAIT 456\r\n"
                + " TCP 127.0.0.1:1234 127.0.0.1:55141 ESTABLISHED 789\r\n"
                + " UDP 0.0.0.0:55141 *:* 4412\r\n"
                + " TCP 127.0.0.1:55141 remote ESTABLISHED 999999999999\r\n";
            var connections = PortProcessHelper.ParseNetstatPortConnections(output, 55141);
            AssertSequence(new[] { "ESTABLISHED", "LISTENING", "TIME_WAIT", "CLOSE_WAIT" }, connections.Select(c => c.State));
            AssertSequence(new[] { 4412, 123, 0, 456 }, connections.Select(c => c.Pid));
            if (connections.Any(c => c.Port != 55141) || connections[0].RemoteEndpoint != "20.1.2.3:443")
                throw new InvalidOperationException("No se extrajeron los extremos TCP correctamente.");
            if (PortProcessHelper.ParseNetstatPortConnections(null, 55141).Count != 0
                || PortProcessHelper.ParseNetstatPortConnections(output, 65536).Count != 0)
                throw new InvalidOperationException("Se aceptó una entrada inválida.");
        }

        private static void ValidatesDynamicRangeCommands()
        {
            string prefix = "netsh int ipv4 set dynamicportrange protocol=tcp startport=";
            foreach (string range in new[] { "1025 numberofports=256", "56000 numberofports=9536", "65279 numberofports=257" })
                PortProtectionService.BuildElevatedCommandArguments(new[] { prefix + range + " store=persistent" });
            foreach (string range in new[] { "1024 numberofports=256", "65280 numberofports=256", "56000 numberofports=255",
                "56000 numberofports=9537", "56000 numberofports=2147483647", "999999999999 numberofports=256" })
                AssertRejectedCommand(prefix + range + " store=persistent");
            AssertRejectedCommand(prefix + "56000 numberofports=9536 store=persistent & echo test");
            AssertRejectedCommand(prefix + "56000 numberofports=9536 store=persistent\n");
        }

        private static void AssertRejectedCommand(string command)
        {
            try { PortProtectionService.BuildElevatedCommandArguments(new[] { command }); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Se aceptó un comando inválido: " + command);
        }

        private static void RejectsUnexpectedShellCommands()
        {
            try
            {
                PortProtectionService.BuildElevatedCommandArguments(new[] { "net stop winnat & echo inesperado" });
            }
            catch (ArgumentException)
            {
                return;
            }
            throw new InvalidOperationException("Se aceptó un comando ajeno al plan de reparación.");
        }

        private static void RejectsInvalidFailedPortBeforeElevation()
        {
            PortProtectionResult result = PortProtectionService.RepairAndProtectPorts(65536, new[] { Client("8080") });
            if (result.Success || result.WasCancelled || result.Commands.Count != 0 || string.IsNullOrEmpty(result.Message))
                throw new InvalidOperationException("Se preparó una reparación para un puerto inválido.");
        }

        private static ClientItem Client(string ports)
        {
            return new ClientItem
            {
                Name = "Cliente de prueba",
                Environments = new List<EnvironmentItem> { new EnvironmentItem { AgentPort = ports } }
            };
        }

        private static void AssertSequence<T>(IEnumerable<T> expected, IEnumerable<T> actual)
        {
            if (!expected.SequenceEqual(actual))
                throw new InvalidOperationException("Esperado [" + string.Join(", ", expected)
                    + "], obtenido [" + string.Join(", ", actual) + "].");
        }
    }
}
