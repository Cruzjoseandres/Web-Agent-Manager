using System;

namespace WebAgentManagerApp.Tests
{
    public static class UpdateServiceTests
    {
        private const string DownloadUrl =
            "https://github.com/Cruzjoseandres/Web-Agent-Manager/releases/download/v1.2.3/WebAgentManager-Setup.exe";
        private const string InstallerName = "WebAgentManager-Setup.exe";

        public static int Main()
        {
            try
            {
                RunAll();
                Console.WriteLine("OK: pruebas del servicio de actualizacion superadas.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        public static void RunAll()
        {
            TestVersionComparison();
            TestInvalidVersions();
            TestInstallerSelection();
            TestMissingInstaller();
            TestMalformedRelease();
            TestSilentArguments();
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
