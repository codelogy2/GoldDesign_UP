# Build

روی Windows 10/11 با .NET Framework 4.8 و ابزار کامپایلر x64 مربوط به .NET Framework، فایل `build.cmd` را اجرا کنید.

خروجی:
- `out/Updater/GoldDesignLauncher.exe`
- `out/Updater/UpdateHelper.exe`
- `out/Updater/updater.settings.json`
- `out/Tests.exe` و `out/Win7Probe.exe` (ابزارهای Build/Test؛ جزو بسته مشتری نیستند)

اسکریپت ابتدا Helper و ابزارهای تست را می‌سازد، تست‌ها را اجرا می‌کند و فقط در صورت موفقیت آن‌ها Updater را کامپایل می‌کند. هر خطای کامپایل، کپی تنظیمات یا تست با Exit Code غیرصفر Build را متوقف می‌کند. خروجی‌های قبلی پاک نمی‌شوند.

## چیدمان نصب مشتری

پوشه `out/Updater` را به‌صورت کامل در ریشه نصب GoldDesign کپی کنید:

```text
GoldDesign/
├── GoldDesign.exe
├── GoldDesign.exe.config
├── backend/
├── frontend/
├── Python/
├── WebView2Runtime/
└── Updater/
    ├── GoldDesignLauncher.exe
    ├── UpdateHelper.exe
    ├── updater.settings.json
    ├── work/
    └── updater.log
```

`root` در Updater باید ریشه GoldDesign و `here` باید پوشه `GoldDesign/Updater` باشد. مقدار `appExecutable` برابر `GoldDesign.exe` و نسبت به ریشه برنامه تفسیر می‌شود. فایل‌های State، Work و Log داخل پوشه Updater نگهداری می‌شوند.

WebView2 Fixed Runtime بخشی از بسته اصلی GoldDesign است و باید در `GoldDesign/WebView2Runtime` باقی بماند؛ این اسکریپت آن را دوباره کپی یا داخل پوشه Updater بسته‌بندی نمی‌کند. مسیر Runtime در خود برنامه باید نسبت به ریشه GoldDesign باشد.

**پیش‌نیاز مهم:** این خروجی self-contained کامل نیست. Updater با WPF و .NET Framework ساخته می‌شود و سیستم مقصد باید .NET Framework 4.8 را داشته باشد. WebView2 Fixed Runtime همراه بسته GoldDesign ارائه می‌شود و جایگزین .NET Framework نیست.

# انتشار

ریشه: `release.json`، `manifest-<platform>.json`، `full-<platform>.json`، `history/<version>/<platform>.json`،
`<platform>/` و `updater/` (با `manifest-updater.json` شامل دو رکورد ADD برای `GoldDesignLauncher.exe` و `UpdateHelper.exe`).

`release.json`: schema=1، version، date، notes، commit (۴۰ نویسه؛ کامیت فایل‌ها)،
`platforms.<p>.delta{baseVersion,sha256}`، `full{sha256}`، `history[{version,sha256}]`، `updater{version,sha256}`.
هر sha256 متعلق به فایل JSON مربوط است. `.gitattributes` با `* -text` لازم است.
نسخه Updater از AssemblyVersion در `src/Updater/Program.cs` می‌آید.

ZIP آفلاین: همین ساختار، `release.json` در ریشه ZIP.
