QUICKGRID — BUILD THE WINDOWS EXE USING GITHUB ACTIONS

This repository is configured so GitHub's Windows runner compiles QuickGrid for you.
You do NOT need Visual Studio or the .NET SDK on your PC.

1) Create a new repository on https://github.com/new
   Suggested name: QuickGrid
   Set it to Private if you prefer. Do not initialize it with a README.

2) Upload the contents of this ZIP to the repository's main branch.
   IMPORTANT: Upload the .github folder too. It contains the automated Windows build.
   The repository root should contain:
      .github/workflows/build-windows.yml
      QuickGrid/QuickGrid.csproj
      QuickGrid/App.xaml
      QuickGrid/MainWindow.xaml
      ...other QuickGrid source files...

   On the new GitHub repository page choose "uploading an existing file" and upload
   the extracted contents, including the .github folder. If the web uploader doesn't
   preserve .github, create .github/workflows/build-windows.yml in GitHub's web editor.

3) Open the repository's Actions tab. Select "Build QuickGrid for Windows".
   If it has not started automatically, choose "Run workflow" > "Run workflow".

4) Wait for the workflow to finish with a green check mark. Open the successful run,
   scroll to Artifacts, and download QuickGrid-Windows-x64.

5) Extract that artifact and double-click QuickGrid.exe. It is self-contained for
   Windows x64; no .NET runtime installation is required.

LOG FILE:
   %LOCALAPPDATA%\QuickGrid\QuickGrid.log

IMPORTANT: This ZIP contains source code and an automated Windows build workflow,
not a prebuilt EXE. The GitHub Actions run is the first real Windows compilation.
If it fails, send the first red compiler error section from the Actions log.
