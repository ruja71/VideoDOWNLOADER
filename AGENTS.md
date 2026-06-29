# Project conventions

## Test folder
- Test folder path: `C:\Users\Admin\Desktop\DELJENJE\VideoDOWNLOADER`
- Before copying, clean the test folder: `Remove-Item "$dst\*" -Recurse -Force`
- Build: `dotnet build VideoDownloader.UI\VideoDownloader.UI.csproj`
- Copy: `Copy-Item -Path "$src\*" -Destination $dst -Recurse -Force`
  - Source: `VideoDownloader.UI\bin\Debug\net8.0-windows`
