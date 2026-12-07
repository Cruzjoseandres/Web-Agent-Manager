using System;
using System.Collections.Generic;
using System.Net;

namespace WebAgentManagerApp.Tests
{
    public static class UpdateServiceTests
    {
        private const string DownloadUrl =
            "https://github.com/Cruzjoseandres/Web-Agent-Manager/releases/download/v1.2.3/WebAgentManager-Setup.exe";
        private const string InstallerName = "WebAgentManager-Setup.exe";
        private const string WorkerLatestUrl = "https://webagent-manager.764409.workers.dev/api/latest";
        private const string WorkerDownloadUrl = "https://webagent-manager.764409.workers.dev/download/setup";
        private const string GitHubLatestUrl = "https://api.github.com/repos/Cruzjoseandres/Web-Agent-Manager/releases/latest";

        internal static void RunAll(Action<string, Action> run)
        {
            run("TestVersionComparison", TestVersionComparison);
            run("TestInvalidVersions", TestInvalidVersions);
            run("TestInstallerSelection", TestInstallerSelection);
            run("TestMissingInstaller", TestMissingInstaller);
            run("TestMalformedRelease", TestMalformedRelease);
            run("TestSilentArguments", TestSilentArguments);
            run("TestWorkerRelease", TestWorkerRelease);
            run("TestUpdateFallback", TestUpdateFallback);
            run("TestBothUpdateEndpointsFail", TestBothUpdateEndpointsFail);
            run("TestUpdateErrorMessages", TestUpdateErrorMessages);
        }

        private static void TestVersionComparison()
        {
            AssertEqual(false, UpdateService.IsNewerVersion("1.0.0.0", "v1.0.0"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.0.0.0", "v1.0.1"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.1.9", "1.2.0"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.9.9", "2.0"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.2.3", "v1.2.3.4"));
            AssertEqual(false, UpdateService.IsNewerVersion("1.0.0", "v1.0.0-rc1"));
            AssertEqual(true, UpdateService.IsNewerVersion("v1.0.0-rc1", "1.0.0"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.0.0", "v1.2.3-beta.1"));
            AssertEqual(true, UpdateService.IsNewerVersion("1.2.3-beta.2", "1.2.3-beta.10"));
            AssertEqual(false, UpdateService.IsNewerVersion("1.2.3", "1.2.3+build.1"));
            AssertEqual(false, UpdateService.IsNewerVersion(new Version(1, 2, 0), new Version(1, 2, 0, 0)));
            AssertEqual(true, UpdateService.IsNewerVersion(new Version(1, 2, 0, 0), new Version(1, 2, 1)));

            Version version;
            AssertEqual(true, UpdateService.TryParseSemanticVersion("v1.2.3-beta.1", out version));
            AssertEqual(new Version(1, 2, 3, 0), version);
        }

        private static void TestInvalidVersions()
        {
            foreach (string raw in new[] { null, "", "latest", "v1", "1.2.3.4.5", "1.2.-3", "1.2.3-", "1.2.3-beta..1", "1.2.3-01", "1.2147483648" })
            {
                Version version;
                AssertEqual(false, UpdateService.TryParseSemanticVersion(raw, out version));
                AssertEqual<Version>(null, version);
                AssertEqual(false, UpdateService.IsNewerVersion("1.0.0", raw));
            }
        }

        private static void TestInstallerSelection()
        {
            string json = ReleaseJson("v1.2.3",
                Asset("WebAgentManager-Full-Setup.exe", DownloadUrl),
                Asset("WebAgentManager-Setup.zip", DownloadUrl),
                Asset("WebAgentManager-Setup.exe.sha256", DownloadUrl),
                Asset(InstallerName, "http://example.com/installer.exe"),
                Asset("WEBAGENTMANAGER-SETUP.EXE", DownloadUrl));

            var current = new Version(1, 0, 0, 0);
            UpdateReleaseInfo release = UpdateService.ParseLatestReleaseJson(json, current);
            AssertEqual("v1.2.3", release.TagName);
            AssertEqual(new Version(1, 2, 3, 0), release.LatestVersion);
            AssertEqual(current, release.CurrentVersion);
            AssertEqual(true, release.IsUpdateAvailable);
            AssertEqual("WEBAGENTMANAGER-SETUP.EXE", release.AssetName);
            AssertEqual(DownloadUrl, release.DownloadUrl);
            AssertEqual("Release notes", release.ReleaseNotes);
            AssertEqual("https://github.com/Cruzjoseandres/Web-Agent-Manager/releases/tag/v1.2.3", release.HtmlUrl);
            AssertEqual<string>(null, release.ErrorMessage);
        }

        private static void TestMissingInstaller()
        {
            foreach (string asset in new[]
            {
                Asset("WebAgentManager-Full-Setup.exe", DownloadUrl),
                Asset(InstallerName, "http://example.com/installer.exe"),
                Asset(InstallerName, "installer.exe")
            })
            {
                UpdateReleaseInfo release = UpdateService.ParseLatestReleaseJson(ReleaseJson("1.2.3", asset), new Version(1, 0));
                AssertEqual(true, release.IsUpdateAvailable);
                AssertEqual<string>(null, release.AssetName);
                AssertEqual<string>(null, release.DownloadUrl);
                AssertEqual(false, string.IsNullOrEmpty(release.ErrorMessage));
            }
        }

        private static void TestMalformedRelease()
        {
            var current = new Version(1, 0, 0, 0);
            foreach (string json in new[] { null, "{", "[]", ReleaseJson("latest") })
            {
                UpdateReleaseInfo release = UpdateService.ParseLatestReleaseJson(json, current);
                AssertEqual(false, release.IsUpdateAvailable);
                AssertEqual(false, string.IsNullOrEmpty(release.ErrorMessage));
            }

            UpdateReleaseInfo prerelease = UpdateService.ParseLatestReleaseJson(
                ReleaseJson("v1.0.0-rc1", Asset(InstallerName, DownloadUrl)), current);
            AssertEqual(false, prerelease.IsUpdateAvailable);
            AssertEqual(DownloadUrl, prerelease.DownloadUrl);
        }

        private static void TestSilentArguments()
        {
            AssertEqual("/SILENT /CLOSEAPPLICATIONS", UpdateService.BuildSilentInstallerArguments());
        }

        private static void TestWorkerRelease()
        {
            var urls = new List<string>();
            UpdateReleaseInfo release = UpdateService.CheckForUpdatesWithFallback(url =>
            {
                urls.Add(url);
                return ReleaseJson("v1.2.3", Asset(InstallerName, WorkerDownloadUrl));
            }, new Version(1, 0));

            AssertEqual(WorkerLatestUrl, string.Join(",", urls));
            AssertEqual("v1.2.3", release.TagName);
            AssertEqual(true, release.IsUpdateAvailable);
            AssertEqual(InstallerName, release.AssetName);
            AssertEqual(WorkerDownloadUrl, release.DownloadUrl);
            AssertEqual("Release notes", release.ReleaseNotes);
            AssertEqual<string>(null, release.ErrorMessage);
        }

        private static void TestUpdateFallback()
        {
            foreach (Func<string> failPrimary in new Func<string>[]
            {
                () => { throw new WebException("Timeout", WebExceptionStatus.Timeout); },
                () => { throw new WebException("HTTP 403", WebExceptionStatus.ProtocolError); },
                () => "{"
            })
            {
                var urls = new List<string>();
                UpdateReleaseInfo release = UpdateService.CheckForUpdatesWithFallback(url =>
                {
                    urls.Add(url);
                    return url == WorkerLatestUrl ? failPrimary() : ReleaseJson("v1.2.3", Asset(InstallerName, DownloadUrl));
                }, new Version(1, 0));

                AssertEqual(WorkerLatestUrl + "," + GitHubLatestUrl, string.Join(",", urls));
                AssertEqual(true, release.IsUpdateAvailable);
                AssertEqual(DownloadUrl, release.DownloadUrl);
                AssertEqual<string>(null, release.ErrorMessage);
            }
        }

        private static void TestBothUpdateEndpointsFail()
        {
            var current = new Version(1, 0);
            var urls = new List<string>();
            UpdateReleaseInfo release = UpdateService.CheckForUpdatesWithFallback(url =>
            {
                urls.Add(url);
                if (url == WorkerLatestUrl)
                    return "{";
                throw new WebException("Timeout", WebExceptionStatus.Timeout);
            }, current);

            AssertEqual(WorkerLatestUrl + "," + GitHubLatestUrl, string.Join(",", urls));
            AssertEqual(current, release.CurrentVersion);
            AssertEqual(false, release.IsUpdateAvailable);
            AssertEqual(true, release.ErrorMessage.Contains("respuesta de versión inválida"));
            AssertEqual(true, release.ErrorMessage.Contains("Sin conexión"));
        }

        private static void TestUpdateErrorMessages()
        {
            AssertEqual("Límite de consultas excedido o acceso bloqueado (HTTP 403).",
                UpdateService.FormatUpdateError(HttpStatusCode.Forbidden));
            AssertEqual("El proxy de red requiere autenticación (HTTP 407).",
                UpdateService.FormatUpdateError(HttpStatusCode.ProxyAuthenticationRequired));
            AssertEqual("No hay una versión publicada disponible (HTTP 404).",
                UpdateService.FormatUpdateError(HttpStatusCode.NotFound));
            AssertEqual("El servidor devolvió un error (HTTP 500).",
                UpdateService.FormatUpdateError(HttpStatusCode.InternalServerError));
            AssertEqual("Error de certificado SSL/TLS (posible firewall o antivirus).",
                UpdateService.FormatUpdateError(new WebException("TLS", WebExceptionStatus.TrustFailure)));
            AssertEqual("Sin conexión con el servidor de actualizaciones.",
                UpdateService.FormatUpdateError(new WebException("Timeout", WebExceptionStatus.Timeout)));
        }

        private static string ReleaseJson(string tag, params string[] assets)
        {
            return "{\"tag_name\":\"" + tag + "\",\"body\":\"Release notes\"," +
                "\"html_url\":\"https://github.com/Cruzjoseandres/Web-Agent-Manager/releases/tag/" + tag + "\"," +
                "\"assets\":[" + string.Join(",", assets) + "]}";
        }

        private static string Asset(string name, string url)
        {
            return "{\"name\":\"" + name + "\",\"browser_download_url\":\"" + url + "\"}";
        }

        private static void AssertEqual<T>(T expected, T actual)
        {
            if (!object.Equals(expected, actual))
                throw new InvalidOperationException("Se esperaba <" + expected + "> pero se obtuvo <" + actual + ">.");
        }
    }
}
