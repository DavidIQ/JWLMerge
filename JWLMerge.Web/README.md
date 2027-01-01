# JWLMerge.Web

ASP.NET Core Razor Pages frontend for merging two JW Library `.jwlibrary` backups. The web app calls `JWLMerge.BackupFileServices` directly; it does not launch the CLI.

## Build and run

From the repository root:

```powershell
dotnet build .\JWLMerge.Web\JWLMerge.Web.csproj
dotnet run --project .\JWLMerge.Web\JWLMerge.Web.csproj
```

Open the local URL printed by `dotnet run`.

## Upload handling

- Two separate file selectors each accept one `.jwlibrary` file; multiple selection is not enabled.
- Upload progress is shown as a percentage; while the server merges the backups, the indicator switches to an indeterminate progress state.
- Each file is limited to 512 MiB; the total HTTP request is limited to 1,100 MiB.
- Uploads are streamed to a unique temporary folder rather than buffered as form files in memory.
- The merged archive is returned as a streamed file response. Temporary files are removed when the response completes or when processing fails.
- Temporary storage must have enough free space for the uploads, extracted media, and generated result.
- Kestrel, IIS, and the included IIS request-filtering configuration are set to the same request limit. Configure any additional reverse proxy or hosting platform to allow that size too.

Backups can contain private personal study data. This project does not add user authentication or abuse controls; deploy only behind trusted access controls. HTTPS is enabled outside Development.
