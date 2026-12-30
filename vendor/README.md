# Microsoft Edge WebView2 SDK

The bundled files come from [Microsoft.Web.WebView2 1.0.4402.50 on NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50).
The original [NuGet package](https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4402.50/microsoft.web.webview2.1.0.4402.50.nupkg) has SHA-256 digest `CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B`.

The build uses the following files from that package offline.

| SDK path | Project path |
| --- | --- |
| lib/net462/Microsoft.Web.WebView2.Core.dll | WebView2/Microsoft.Web.WebView2.Core.dll |
| lib/net462/Microsoft.Web.WebView2.WinForms.dll | WebView2/Microsoft.Web.WebView2.WinForms.dll |
| runtimes/win-x64/native/WebView2Loader.dll | WebView2/WebView2Loader.dll |
| LICENSE.txt | WebView2/WebView2.LICENSE.txt |
| NOTICE.txt | WebView2/WebView2.NOTICE.txt |

Keep both notices with redistributed binaries. The app uses the Windows installation of the [Evergreen WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
