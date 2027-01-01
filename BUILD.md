# Build
ویندوز 10/11 با .NET Framework 4.8: `build.cmd` را اجرا کنید. خروجی در `out`.
ترتیب: UpdateHelper.exe، Win7Probe.exe (ابزار تست)، Tests.exe و اجرای آن، Updater.exe.
نصب: Updater.exe، UpdateHelper.exe و updater.settings.json در `GoldDesign\Updater\`. میانبر مشتری به Updater.exe باشد.

# انتشار
ریشه: release.json، manifest-<platform>.json، full-<platform>.json، history/<version>/<platform>.json،
<platform>/ و updater/ (manifest-updater.json با دو رکورد ADD، Updater.exe و UpdateHelper.exe).
release.json: schema=1، version، date، notes، commit (۴۰ نویسه؛ کامیت فایل‌ها)،
platforms.<p>.delta{baseVersion,sha256}، full{sha256}، history[{version,sha256}]، updater{version,sha256}.
هر sha256 متعلق به فایل JSON مربوط است. `.gitattributes` با `* -text` لازم است.
نسخه Updater از AssemblyVersion در src/Updater/Program.cs می‌آید.
ZIP آفلاین: همین ساختار، release.json در ریشه ZIP.
