---
page_type: sample
languages:
  - csharp
  - xaml
products:
  - windows
  - windows-app-sdk
statusNotificationTargets:
- controlsgallery@microsoft.com 
description: Demonstrates the usage of all XAML/WinUI controls in an interactive format.
---

# WinUI 3 Gallery

![Xaml Gallery Screenshot](README_Images/XamlGalleryLanding.PNG)

[![Build Status](https://dev.azure.com/stmoy/Xaml%20Controls%20Gallery/_apis/build/status/XAML%20Controls%20%20Gallery%20-%20CI%20Tests?branchName=master)](https://dev.azure.com/stmoy/Xaml%20Controls%20Gallery/_build/latest?definitionId=2&branchName=master)

Shows all of the XAML controls in an interactive format. This app is the interactive companion to the [Fluent Design Guidelines](https://learn.microsoft.com/windows/apps/design/) and shows the usage of [WinUI 3](https://learn.microsoft.com/windows/apps/winui/winui3/) APIs.

This branch is the WinUI 2 Gallery (the `winui2` branch) migrated to WinUI 3 and the Windows App SDK. See [Differences from the WinUI 2 Gallery](#differences-from-the-winui-2-gallery).


## The Gallery shows how to:

- **Specify XAML controls in markup:** Each control page shows the markup used to create each example.
- **Use WinUI 3:** The app uses the Windows App SDK NuGet package and shows how to use [WinUI](https://learn.microsoft.com/windows/apps/winui/) controls like NavigationView, SwipeControl, and more.

- **Basic layout:** This sample will show all of the possible layout options for your app and allow you to interact with the panels to show how to achieve any layout you are looking for.
- **Adaptive UI:** In addition to showing how each control responds to different form factors, the app itself is responsive and shows various methods for achieving adaptive UI.
- **Version adaptive code:** This sample shows how to write version adaptive code so that the app can run on previous versions of Windows while also using the latest capabilities on the most recent version of Windows.

## Further information

>**Note**: Building this branch requires Visual Studio 2026 with the WinUI application development workload, which includes the .NET 10 SDK. The app runs on Windows 10 version 1809 (build 17763) or later, on x86, x64 and ARM64 devices.

To obtain information about Windows 10 & 11 development, go to the [Windows Dev Center](https://developer.microsoft.com/windows)

To obtain information about Microsoft Visual Studio and the tools for developing Windows apps, go to [Visual Studio](http://go.microsoft.com/fwlink/?LinkID=532422)

## 🐞 Found a bug? Want a new sample?

If you find a bug **within the Xaml Controls Gallery** or want to request a new sample, please [file an issue](https://github.com/microsoft/Xaml-Controls-Gallery/issues/new/choose).

If you find a bug **within your app (not in the Xaml Controls Gallery)** and need help, please [file an issue on the WinUI repo](https://github.com/microsoft/microsoft-ui-xaml/issues/new/choose).


## Differences from the WinUI 2 Gallery

Every page of the WinUI 2 Gallery is included. These work differently because WinUI 3, or the stable Windows App SDK, does not have the original feature:

| Area | WinUI 2 Gallery | This app |
|---|---|---|
| InkCanvas and InkToolbar pages | Ink with pen pressure, handwriting recognition, selection and saving | Simple line drawing with a pen, highlighter, eraser and color toolbar. The ink controls are only in experimental Windows App SDK releases. |
| Acrylic page, background acrylic samples | See-through to the desktop behind the window (`HostBackdrop`) | In-app acrylic. A whole window can use `DesktopAcrylicBackdrop` instead. |
| Reveal page and Reveal styles | Reveal light effect | The same styles without the light effect |
| WebView page | WebView (EdgeHTML) | WebView2 (Microsoft Edge, Chromium) |
| MediaPlayerElement page, legacy sample | MediaElement | MediaPlayerElement |
| Back button | System back button in the title bar | In-app back button, Alt+Left and the mouse back button |
| Saving the current page | When the app is suspended | When the window closes |
| Processor types | x86, x64, ARM and ARM64 | x86, x64 and ARM64. The Windows App SDK does not support 32-bit ARM. |

## Related topics

[Get started with WinUI](https://aka.ms/winui-getstarted)  

[Install the WinUI 2 Gallery from Microsoft Store](https://www.microsoft.com/store/productId/9MSVH128X2ZT). Each control page in the application has links to relevant Microsoft Docs for that control.

[WinUI](https://learn.microsoft.com/windows/apps/winui/)

## Related samples

[RSS reader sample](https://github.com/Microsoft/Windows-appsample-rssreader)  
[Lunch Scheduler app sample](https://github.com/Microsoft/Windows-appsample-lunch-scheduler)  
[Customers Orders Database sample](https://github.com/Microsoft/Windows-appsample-customers-orders-database)  
[Universal Windows Platform (UWP) Samples](https://github.com/Microsoft/Windows-universal-samples/tree/dev)
