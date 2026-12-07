using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WebAgentManagerApp
{
    public sealed class UpdateReleaseInfo
    {
        public string TagName { get; internal set; }
        public Version LatestVersion { get; internal set; }
        public Version CurrentVersion { get; internal set; }
        public bool IsUpdateAvailable { get; internal set; }
        public string AssetName { get; internal set; }
        public string DownloadUrl { get; internal set; }
        public string ReleaseNotes { get; internal set; }
        public string HtmlUrl { get; internal set; }
        public string ErrorMessage { get; internal set; }
    }

    public sealed class UpdateInstallResult
    {
        public bool Success { get; internal set; }
        public string ErrorMessage { get; internal set; }
    }

    public static class UpdateService
    {
        private const string PrimaryLatestReleaseUrl =
            "https://webagent-manager.764409.workers.dev/api/latest";
        private const string FallbackLatestReleaseUrl =
            "https://api.github.com/repos/Cruzjoseandres/Web-Agent-Manager/releases/latest";
        private const string InstallerName = "WebAgentManager-Setup.exe";
        private static readonly Regex VersionPattern = new Regex(
            @"\A[vV]?([0-9]+(?:\.[0-9]+){1,3})(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");
        private static readonly Regex NumericIdentifier = new Regex(@"\A[0-9]+\z");

        // System.Version holds the numeric components. String comparisons retain prerelease ordering.
        public static bool TryParseSemanticVersion(string raw, out Version version)
        {
            string prerelease;
            return TryParseSemanticVersion(raw, out version, out prerelease);
        }

        private static bool TryParseSemanticVersion(string raw, out Version version, out string prerelease)
        {
            version = null;
            prerelease = null;
            Match match = VersionPattern.Match((raw ?? string.Empty).Trim());
            Version parsed;
            if (!match.Success || !Version.TryParse(match.Groups[1].Value, out parsed))
                return false;

            string suffix = match.Groups[2].Value;
            foreach (string identifier in suffix.Split('.'))
            {
                if (identifier.Length > 1 && identifier[0] == '0' && NumericIdentifier.IsMatch(identifier))
                    return false;
            }

            version = NormalizeVersion(parsed);
            prerelease = suffix;
            return true;
        }

        private static Version NormalizeVersion(Version version)
        {
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        }

        public static bool IsNewerVersion(Version current, Version candidate)
        {
            return current != null && candidate != null && NormalizeVersion(candidate) > NormalizeVersion(current);
        }

        public static bool IsNewerVersion(string current, string candidate)
        {
            Version currentVersion;
            Version candidateVersion;
            string currentPrerelease;
            string candidatePrerelease;
            if (!TryParseSemanticVersion(current, out currentVersion, out currentPrerelease) ||
                !TryParseSemanticVersion(candidate, out candidateVersion, out candidatePrerelease))
                return false;

            int comparison = candidateVersion.CompareTo(currentVersion);
            return comparison != 0 ? comparison > 0 : ComparePrereleases(candidatePrerelease, currentPrerelease) > 0;
        }

        private static int ComparePrereleases(string left, string right)
        {
            if (left.Length == 0 || right.Length == 0)
                return right.Length.CompareTo(left.Length);

            string[] leftParts = left.Split('.');
            string[] rightParts = right.Split('.');
            for (int i = 0; i < Math.Min(leftParts.Length, rightParts.Length); i++)
            {
                string leftPart = leftParts[i];
                string rightPart = rightParts[i];
                bool leftNumeric = NumericIdentifier.IsMatch(leftPart);
                bool rightNumeric = NumericIdentifier.IsMatch(rightPart);
                if (leftNumeric != rightNumeric)
                    return leftNumeric ? -1 : 1;
                if (leftNumeric && leftPart.Length != rightPart.Length)
                    return leftPart.Length.CompareTo(rightPart.Length);

                int comparison = string.CompareOrdinal(leftPart, rightPart);
                if (comparison != 0)
                    return comparison;
            }
            return leftParts.Length.CompareTo(rightParts.Length);
        }

        public static UpdateReleaseInfo ParseLatestReleaseJson(string json, Version currentVersion)
        {
            var result = new UpdateReleaseInfo { CurrentVersion = currentVersion };
            IDictionary<string, object> release;
            try
            {
                release = new JavaScriptSerializer().DeserializeObject(json ?? string.Empty) as IDictionary<string, object>;
            }
            catch (ArgumentException)
            {
                release = null;
            }
            catch (InvalidOperationException)
            {
                release = null;
            }

            if (release == null)
            {
                result.ErrorMessage = "El servidor devolvió una respuesta de versión inválida.";
                return result;
            }

            result.TagName = GetString(release, "tag_name");
            result.ReleaseNotes = GetString(release, "body");
            result.HtmlUrl = GetString(release, "html_url");
            Version latestVersion;
            if (!TryParseSemanticVersion(result.TagName, out latestVersion))
            {
                result.ErrorMessage = "El servidor devolvió un número de versión inválido.";
                return result;
            }

            result.LatestVersion = latestVersion;
            result.IsUpdateAvailable = currentVersion != null &&
                IsNewerVersion(currentVersion.ToString(), result.TagName);

            object assetsValue;
            if (release.TryGetValue("assets", out assetsValue))
            {
                var assets = assetsValue as object[];
                if (assets != null)
                {
                    foreach (object item in assets)
                    {
                        var asset = item as IDictionary<string, object>;
                        if (asset == null)
                            continue;

                        string name = GetString(asset, "name");
                        string url = GetString(asset, "browser_download_url");
                        Uri downloadUri;
                        if (string.Equals(name, InstallerName, StringComparison.OrdinalIgnoreCase) &&
                            TryGetHttpsUri(url, out downloadUri))
                        {
                            result.AssetName = name;
                            result.DownloadUrl = url;
                            break;
                        }
                    }
                }
            }

            if (result.IsUpdateAvailable && result.DownloadUrl == null)
                result.ErrorMessage = "La release no incluye un instalador WebAgentManager-Setup.exe con URL HTTPS.";

            return result;
        }

        private static string GetString(IDictionary<string, object> fields, string key)
        {
            object value;
            return fields.TryGetValue(key, out value) ? value as string : null;
        }

        private static bool TryGetHttpsUri(string url, out Uri uri)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out uri) &&
                uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0 && uri.UserInfo.Length == 0;
        }

        public static string BuildSilentInstallerArguments()
        {
            return "/SILENT /CLOSEAPPLICATIONS";
        }

        public static Task<UpdateReleaseInfo> CheckForUpdatesAsync(Version currentVersion = null)
        {
            Version version = currentVersion ?? Assembly.GetExecutingAssembly().GetName().Version;
            return Task.Run(() => CheckForUpdatesWithFallback(FetchLatestRelease, version));
        }

        public static UpdateReleaseInfo CheckForUpdatesWithFallback(Func<string, string> fetcher, Version currentVersion)
        {
            if (fetcher == null)
                throw new ArgumentNullException("fetcher");

            var primary = CheckReleaseEndpoint(fetcher, PrimaryLatestReleaseUrl, currentVersion);
            if (string.IsNullOrEmpty(primary.ErrorMessage))
                return primary;

            var fallback = CheckReleaseEndpoint(fetcher, FallbackLatestReleaseUrl, currentVersion);
            if (string.IsNullOrEmpty(fallback.ErrorMessage))
                return fallback;

            return new UpdateReleaseInfo
            {
                CurrentVersion = currentVersion,
                ErrorMessage = primary.ErrorMessage == fallback.ErrorMessage ? primary.ErrorMessage
                    : "Cloudflare: " + primary.ErrorMessage + " GitHub: " + fallback.ErrorMessage
            };
        }

        private static UpdateReleaseInfo CheckReleaseEndpoint(Func<string, string> fetcher, string url, Version currentVersion)
        {
            try
            {
                return ParseLatestReleaseJson(fetcher(url), currentVersion);
            }
            catch (Exception ex)
            {
                return new UpdateReleaseInfo { CurrentVersion = currentVersion, ErrorMessage = FormatAndCloseUpdateError(ex) };
            }
        }

        private static string FetchLatestRelease(string url)
        {
            string accept = url == FallbackLatestReleaseUrl ? "application/vnd.github+json" : "application/json";
            using (var response = OpenHttpsResponse(new Uri(url), accept))
            using (var stream = response.GetResponseStream())
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        public static string FormatUpdateError(Exception ex)
        {
            var webError = ex as WebException;
            if (webError != null)
            {
                var response = webError.Response as HttpWebResponse;
                if (response != null)
                    return FormatUpdateError(response.StatusCode);

                switch (webError.Status)
                {
                    case WebExceptionStatus.TrustFailure:
                    case WebExceptionStatus.SecureChannelFailure:
                        return "Error de certificado SSL/TLS (posible firewall o antivirus).";
                    case WebExceptionStatus.NameResolutionFailure:
                    case WebExceptionStatus.ProxyNameResolutionFailure:
                    case WebExceptionStatus.ConnectFailure:
                    case WebExceptionStatus.Timeout:
                        return "Sin conexión con el servidor de actualizaciones.";
                }
            }

            string message = Regex.Replace(ex.Message, @"\s+", " ").Trim();
            return message.Length > 0 ? message : "Error al comunicarse con el servidor de actualizaciones.";
        }

        internal static string FormatUpdateError(HttpStatusCode statusCode)
        {
            switch (statusCode)
            {
                case HttpStatusCode.Forbidden:
                    return "Límite de consultas excedido o acceso bloqueado (HTTP 403).";
                case HttpStatusCode.ProxyAuthenticationRequired:
                    return "El proxy de red requiere autenticación (HTTP 407).";
                case HttpStatusCode.NotFound:
                    return "No hay una versión publicada disponible (HTTP 404).";
                default:
                    return "El servidor devolvió un error (HTTP " + (int)statusCode + ").";
            }
        }

        private static string FormatAndCloseUpdateError(Exception ex)
        {
            var webError = ex as WebException;
            using (webError == null ? null : webError.Response)
                return FormatUpdateError(ex);
        }

        // Progress runs on the download thread. The exit callback resumes on the caller's context.
        public static async Task<UpdateInstallResult> DownloadAndStartInstallerAsync(
            UpdateReleaseInfo release, Action<int> onProgress = null, Action onBeforeExit = null)
        {
            UpdateInstallResult result = await Task.Run(() => DownloadAndStartInstaller(release, onProgress));
            if (result.Success && onBeforeExit != null)
                onBeforeExit();
            return result;
        }

        private static UpdateInstallResult DownloadAndStartInstaller(UpdateReleaseInfo release, Action<int> onProgress)
        {
            Uri uri;
            if (release == null ||
                !string.Equals(release.AssetName, InstallerName, StringComparison.OrdinalIgnoreCase) ||
                !TryGetHttpsUri(release.DownloadUrl, out uri))
                return new UpdateInstallResult { ErrorMessage = "No hay un instalador valido para descargar." };

            string installerPath = null;
            bool started = false;
            bool created = false;
            try
            {
                installerPath = Path.Combine(Path.GetTempPath(), "WebAgentManager-Setup-" + Guid.NewGuid().ToString("N") + ".exe");
                using (var response = OpenHttpsResponse(uri, "application/octet-stream"))
                using (var source = response.GetResponseStream())
                using (var destination = new FileStream(installerPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    CopyInstaller(source, destination, response.ContentLength, onProgress);
                }

                var installer = new FileInfo(installerPath);
                if (!installer.Exists || installer.Length == 0)
                    throw new IOException("El instalador descargado esta vacio.");
                if (onProgress != null)
                    onProgress(100);

                var startInfo = new ProcessStartInfo(installerPath, BuildSilentInstallerArguments());
                startInfo.UseShellExecute = true;
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                        throw new InvalidOperationException("No se pudo iniciar el instalador.");
                    started = true;
                }
                return new UpdateInstallResult { Success = true };
            }
            catch (Exception ex)
            {
                return new UpdateInstallResult { ErrorMessage = FormatAndCloseUpdateError(ex) };
            }
            finally
            {
                if (created && !started)
                {
                    try { File.Delete(installerPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static void CopyInstaller(Stream source, Stream destination, long contentLength, Action<int> onProgress)
        {
            const int bufferSize = 81920;
            var buffer = new byte[bufferSize];
            int lastPercentage = 0;
            long totalBytes = 0;
            if (onProgress != null)
                onProgress(0);

            int count;
            while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                destination.Write(buffer, 0, count);
                totalBytes += count;
                if (onProgress != null && contentLength > 0)
                {
                    int percentage = (int)Math.Min(99, totalBytes * 100.0 / contentLength);
                    if (percentage > lastPercentage)
                    {
                        lastPercentage = percentage;
                        onProgress(percentage);
                    }
                }
            }

            if (contentLength >= 0 && totalBytes != contentLength)
                throw new IOException("La descarga del instalador esta incompleta.");
        }

        private static HttpWebResponse OpenHttpsResponse(Uri uri, string accept)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)12288;
            }
            catch (NotSupportedException) { }

            for (int redirects = 0; redirects <= 5; redirects++)
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                if (request.Proxy != null)
                    request.Proxy.Credentials = CredentialCache.DefaultNetworkCredentials;
                request.UserAgent = "WebAgentManager/" + Assembly.GetExecutingAssembly().GetName().Version;
                request.Accept = accept;
                request.AllowAutoRedirect = false;
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;

                var response = (HttpWebResponse)request.GetResponse();
                if (response.StatusCode == HttpStatusCode.OK)
                    return response;

                using (response)
                {
                    int statusCode = (int)response.StatusCode;
                    if (statusCode != 301 && statusCode != 302 && statusCode != 303 &&
                        statusCode != 307 && statusCode != 308)
                        throw new IOException(FormatUpdateError(response.StatusCode));
                    Uri redirect;
                    string location = response.Headers[HttpResponseHeader.Location];
                    if (string.IsNullOrWhiteSpace(location) || !Uri.TryCreate(uri, location, out redirect) ||
                        !TryGetHttpsUri(redirect.AbsoluteUri, out uri))
                        throw new IOException("La redireccion de la descarga no tiene una URL HTTPS valida.");
                }
            }
            throw new IOException("Se supero el limite de redirecciones HTTPS.");
        }
    }
}
