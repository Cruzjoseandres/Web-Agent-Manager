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
            run("RejectsUnexpectedShellCommands", RejectsUnexpectedShellCommands);
            run("RejectsInvalidFailedPortBeforeElevation", RejectsInvalidFailedPortBeforeElevation);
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
                "netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent",
                "netsh int ipv4 add excludedportrange protocol=tcp startport=54999 numberofports=1 store=persistent",
                "netsh int ipv4 set dynamicportrange protocol=tcp startport=55000 numberofports=10000 store=persistent",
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
