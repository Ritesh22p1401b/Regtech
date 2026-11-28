# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

Regtech is an ASP.NET **Web Forms** application on **.NET Framework 4.7.2** (not .NET Core/.NET 5+). It is currently the unmodified Visual Studio Web Forms template (Default/About/Contact pages), so it has no domain logic, data access or tests yet. The solution file is `Regtech.slnx` (the new XML solution format) and holds a single project, `Regtech.csproj`, an old-style (non-SDK) web application project that uses `packages.config`.

## Build and run

The `dotnet` CLI cannot build this project. Use Visual Studio's MSBuild, run from a Developer PowerShell or Developer Command Prompt:

```powershell
nuget restore Regtech.slnx          # restores into ./packages (packages.config style)
msbuild Regtech.csproj /p:Configuration=Debug
```

- The build fails early through the `EnsureNuGetPackageBuildImports` target if packages are missing, so restore first.
- To run it, use IIS Express (F5 in Visual Studio). The project URL is `https://localhost:44360/`.
- There is no test project and no linter set up.

## Architecture

- **Startup**: `Global.asax.cs` → `Application_Start` calls `RouteConfig.RegisterRoutes` and `BundleConfig.RegisterBundles` (both in `App_Start/`).
- **Routing**: `Microsoft.AspNet.FriendlyUrls` is enabled with `RedirectMode.Permanent`, so pages are served without the `.aspx` extension (`/About` maps to `About.aspx`). Link to pages by their friendly URLs.
- **Mobile views**: FriendlyUrls also chooses `Site.Mobile.Master` for mobile browsers. `ViewSwitcher.ascx` lets users switch between the desktop and mobile views. Any change to `Site.Master` usually needs a matching change in `Site.Mobile.Master`.
- **Pages**: every page has three files: `X.aspx` (markup), `X.aspx.cs` (code-behind) and `X.aspx.designer.cs` (generated control fields). Pages use `MasterPageFile="~/Site.Master"` and fill `ContentPlaceHolderID="MainContent"`. When you add controls to markup by hand, also add the matching `protected` fields to the designer file.
- **New files must be registered in `Regtech.csproj`**: markup and static assets go in `<Content Include>`, and `.cs` files go in `<Compile Include>` with `<DependentUpon>`. This style of project does not pick up files by wildcard.
- **Bundling** (`System.Web.Optimization`):
  - CSS bundles are declared in `Bundle.config` (`~/Content/css` = bootstrap.css + Site.css) and referenced through `<webopt:bundlereference>` in the master page.
  - Script bundles (`~/bundles/WebFormsJs`, `~/bundles/MsAjaxJs`, `~/bundles/modernizr`) are declared in `App_Start/BundleConfig.cs` and loaded through `<asp:ScriptManager>` in `Site.Master`. The MsAjax bundle's include order matters.
  - jQuery is registered as a ScriptManager resource mapping (`"jquery"` → `Scripts/jquery-3.7.0*.js`). If you upgrade jQuery, update the version-specific paths here.
- **Front end**: Bootstrap 5.2.3 and jQuery 3.7.0 come in as NuGet content packages and are committed under `Content/` and `Scripts/`. Treat those as vendored files. Custom styles go in `Content/Site.css`.
- **Config**: `Web.config`, with `Web.Debug.config` and `Web.Release.config` transforms applied on publish. C# in pages is compiled at runtime by the Roslyn CodeDom provider (`Microsoft.CodeDom.Providers.DotNetCompilerPlatform`).
