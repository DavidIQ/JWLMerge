# JWLMerge.Web

ASP.NET Core Razor Pages frontend for merging two JW Library `.jwlibrary` backups. The web app calls `JWLMerge.BackupFileServices` directly; it does not launch the CLI.

## Build, publish, and run

Build and run locally from the repository root:

```powershell
dotnet build .\JWLMerge.sln -c Release
dotnet run --project .\JWLMerge.Web\JWLMerge.Web.csproj
```

The `FolderProfile` publish profile is configured for repeatable Release publishing to `JWLMerge.Web\bin\Release\net10.0\publish\`. In Visual Studio, right-click **JWLMerge.Web**, choose **Publish**, select the **FolderProfile** profile, then click **Publish** whenever you want to rebuild the deployment folder. From PowerShell, rerun it with:

```powershell
dotnet publish .\JWLMerge.Web\JWLMerge.Web.csproj -p:PublishProfile=FolderProfile
```

Copy the published folder to the web host and run `JWLMerge.Web.exe` or `dotnet JWLMerge.Web.dll` as appropriate. For IIS, install the .NET 10 Hosting Bundle and point the site to the published folder. Configure HTTPS and trusted access controls before exposing the app; backups can contain private study data and the project does not add authentication.

## Upload handling

- Two separate file selectors each accept one `.jwlibrary` file; multiple selection is not enabled.
- Upload progress is shown as a percentage; while the server merges the backups, the indicator switches to an indeterminate progress state.
- Each file is limited to 512 MiB; the total HTTP request is limited to 1,100 MiB.
- Uploads are streamed to a unique temporary folder rather than buffered as form files in memory.
- The merged archive is returned as a streamed file response. Temporary files are removed when the response completes or when processing fails.
- Temporary storage must have enough free space for the uploads, extracted media, and generated result.
- Kestrel, IIS, and the included IIS request-filtering configuration are set to the same request limit. Configure any additional reverse proxy or hosting platform to allow that size too.

Backups can contain private personal study data. This project does not add user authentication or abuse controls; deploy only behind trusted access controls. HTTPS is enabled outside Development.
