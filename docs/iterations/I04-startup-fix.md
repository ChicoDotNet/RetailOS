# I04 — QA startup incident (candidate)

Physical Windows QA: WinForms launched; WinUI exited before displaying a window. WER event 1000 reported Microsoft.UI.Xaml.dll, status 0xC000027B; event 1001 reported 0x80004005 and an earlier attempt 0x80040111. Reproduced in both build and publish output. No private paths, event identifiers or full logs committed. Root cause is not yet confirmed.

Hypothesis: unpackaged XAML resource/PRI deployment and framework initialization. Related upstream reports: https://github.com/microsoft/WindowsAppSDK/issues/6673 and https://github.com/microsoft/WindowsAppSDK/issues/6720. Candidate enables MSIX build tooling while retaining WindowsPackageType=None and uses self-contained .NET for WinUI alongside self-contained Windows App SDK. Separate issue: unused WebView2 WPF reference causing MSB3277 (https://github.com/MicrosoftEdge/WebView2Feedback/issues/4860); exclude only WPF reference in WinForms. No runtime downgrade or changes to installed system packages. The accessibility COM API is optional for startup; fall back to native theme resources if unavailable.

Regression acceptance:
- CI build, tests, publish and presence of nonempty app PRI.
- Local Windows QA: run scripts/run-hybrid.ps1; process must remain running and show main window. Check price calculator, WinForms launch, local WebView2 and themes.
- Script now detects early exit or missing main window and reports exit code. Managed startup logs in LocalAppData/RetailOS/Logs/winui-startup.log; native failure before managed startup may produce no log. Do not publish full logs.
- No declaration of runtime fix or full UX validation until QA confirms. CI packaging checks alone are not sufficient.

## QA confirmation
The owner reported that the WinUI application starts, looks good, the calculator works and the price simulator opens. Physical startup regression confirmed resolved for the candidate commit. No assertion of full accessibility, hardware or production certification. CI runs 46223126432 and 46223130457 succeeded. The exact underlying cause was not isolated because several deployment and diagnostic changes were made together.
