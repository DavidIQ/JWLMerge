using System.Buffers;
using System.Data.Common;
using JWLMerge.BackupFileServices;
using JWLMerge.BackupFileServices.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json;

namespace JWLMerge.Web.Pages;

public sealed class IndexModel(ILogger<IndexModel> logger) : PageModel
{
    private const long MaximumFileBytes = 512L * 1024 * 1024;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostMergeAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentType is not { } requestContentType ||
            !MediaTypeHeaderValue.TryParse(requestContentType, out var contentType) ||
            !string.Equals(contentType.MediaType.Value, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Upload two .jwlibrary files using the file picker." });
        }

        var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value;
        if (string.IsNullOrWhiteSpace(boundary) || boundary.Length > 128)
        {
            return BadRequest(new { error = "The upload request has an invalid multipart boundary." });
        }

        var workingDirectory = Path.Combine(Path.GetTempPath(), "JWLMerge.Web", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workingDirectory);
        var cleanupAfterResponse = false;

        try
        {
            var uploadedFiles = await SaveUploadsAsync(boundary, workingDirectory, cancellationToken);
            if (uploadedFiles.Count != 2)
            {
                return BadRequest(new { error = "Select exactly two backup files." });
            }

            var outputPath = Path.Combine(workingDirectory, "JWLMerge.jwlibrary");
            var backupService = new BackupFileService();
            var mergedBackup = backupService.Merge(uploadedFiles);
            backupService.WriteNewBackup(mergedBackup, outputPath, mergedBackup.FilePath, uploadedFiles);

            Response.OnCompleted(() => DeleteWorkingDirectoryAsync(workingDirectory));
            cleanupAfterResponse = true;

            return PhysicalFile(outputPath, "application/zip", "JWLMerge.jwlibrary");
        }
        catch (UploadTooLargeException ex)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = ex.Message });
        }
        catch (UploadValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { error = $"The upload is not a valid multipart request or backup archive: {ex.Message}" });
        }
        catch (BackupFileServicesException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DbException ex)
        {
            IndexModelLog.RejectedUnreadableBackupDatabase(logger, ex);
            return BadRequest(new { error = "One of the selected files does not contain a readable JW Library database." });
        }
        catch (JsonException ex)
        {
            IndexModelLog.RejectedInvalidBackupManifest(logger, ex);
            return BadRequest(new { error = "One of the selected files has an invalid JW Library manifest." });
        }
        catch (Exception ex)
        {
            IndexModelLog.MergeFailed(logger, ex);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "The backups could not be merged. Please try again or contact us." });
        }
        finally
        {
            if (!cleanupAfterResponse)
            {
                await DeleteWorkingDirectoryAsync(workingDirectory);
            }
        }
    }

    private async Task<List<string>> SaveUploadsAsync(string boundary, string workingDirectory, CancellationToken cancellationToken)
    {
        var reader = new MultipartReader(boundary, Request.Body)
        {
            BodyLengthLimit = null,
        };
        var uploadedFiles = new List<string>(2);

        MultipartSection? section;
        while ((section = await reader.ReadNextSectionAsync(cancellationToken)) is not null)
        {
            if (uploadedFiles.Count == 2)
            {
                throw new UploadValidationException("Select exactly two backup files; extra form fields are not accepted.");
            }

            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition) ||
                !string.Equals(disposition.DispositionType.Value, "form-data", StringComparison.OrdinalIgnoreCase))
            {
                throw new UploadValidationException("The upload contains an invalid file section.");
            }

            var fileNameSegment = disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName;
            var fileName = HeaderUtilities.RemoveQuotes(fileNameSegment).Value;
            if (string.IsNullOrWhiteSpace(fileName) ||
                !Path.GetExtension(fileName).Equals(".jwlibrary", StringComparison.OrdinalIgnoreCase))
            {
                throw new UploadValidationException("Both selected files must have a .jwlibrary extension.");
            }

            var filePath = Path.Combine(workingDirectory, $"backup-{uploadedFiles.Count + 1}.jwlibrary");
            await CopyUploadToFileAsync(section.Body, filePath, cancellationToken);
            uploadedFiles.Add(filePath);
        }

        return uploadedFiles;
    }

    private static async Task CopyUploadToFileAsync(Stream source, string destinationPath, CancellationToken cancellationToken)
    {
        await using var destination = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            128 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var buffer = ArrayPool<byte>.Shared.Rent(128 * 1024);
        long bytesWritten = 0;
        try
        {
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) != 0)
            {
                bytesWritten += bytesRead;
                if (bytesWritten > MaximumFileBytes)
                {
                    throw new UploadTooLargeException("Each backup file must be no larger than 512 MiB.");
                }

                await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private Task DeleteWorkingDirectoryAsync(string workingDirectory)
    {
        try
        {
            if (Directory.Exists(workingDirectory))
            {
                Directory.Delete(workingDirectory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            IndexModelLog.TemporaryDirectoryCleanupFailed(logger, ex, workingDirectory);
        }

        return Task.CompletedTask;
    }

    private sealed class UploadTooLargeException(string message) : Exception(message);

    private sealed class UploadValidationException(string message) : Exception(message);
}

internal static partial class IndexModelLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Rejected an unreadable backup database")]
    internal static partial void RejectedUnreadableBackupDatabase(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rejected an invalid backup manifest")]
    internal static partial void RejectedInvalidBackupManifest(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not merge uploaded JW Library backups")]
    internal static partial void MergeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not remove temporary upload directory {WorkingDirectory}")]
    internal static partial void TemporaryDirectoryCleanupFailed(ILogger logger, Exception exception, string workingDirectory);
}
