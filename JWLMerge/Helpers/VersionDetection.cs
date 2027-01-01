using System;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Serilog;

namespace JWLMerge.Helpers;

internal static class VersionDetection
{
    private static readonly HttpClient HttpClient = new();

    public static async Task<Version?> GetLatestReleaseVersionAsync(
        string latestReleaseUrl,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await HttpClient
                .GetAsync(new Uri(latestReleaseUrl), cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var latestVersionUri = response.RequestMessage?.RequestUri;
            if (latestVersionUri == null)
            {
                return null;
            }

            var segment = latestVersionUri.Segments.Length == 0
                ? string.Empty
                : latestVersionUri.Segments[^1].Trim().Trim('/');

            var versionText = segment.StartsWith('v')
                ? segment[1..]
                : segment;

            return Version.TryParse(versionText, out var version) ? version : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Logger.Error(ex, "Getting latest release version");
            return null;
        }
    }

    public static Version GetCurrentVersion()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        return ver != null
            ? new Version($"{ver.Major}.{ver.Minor}.{ver.Build}.{ver.Revision}")
            : new Version();
    }
}