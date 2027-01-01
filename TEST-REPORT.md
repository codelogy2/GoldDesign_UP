# گزارش تست (۲۰۲۶-۱۲-۳۱)
## تست‌های هسته (Mono روی Linux)
    PASS six-field manifest accepted
    PASS extra field rejected
    PASS string null rejected
    PASS traversal rejected
    PASS alias 'data.' rejected
    PASS delta ADD/REPLACE/DELETE
    PASS protected REPLACE/DELETE ignored
    PASS full skips versions, removes obsolete, keeps unknown
    PASS modified file is a conflict and untouched
    PASS failure mid-apply rolls back
    PASS rolled-back journal is not restored again
    PASS bad staged hash changes nothing
    PASS nested data/db/history protected
    PASS offline delta
    PASS same version: nothing to do
    PASS offline full from older version
    PASS delta-only ZIP on wrong base changes nothing
    PASS tampered payload changes nothing
    PASS app not closed: nothing changes
    PASS GitHub URL pinned and encoded
    PASS ZIP self update: bad hash changes nothing
    PASS ZIP self update: older version ignored
    PASS ZIP self update: staged, helper replaced, zip path kept
    PASS ZIP self update: failed build not retried
    PASS helper forwards zip argument
    PASS process-kill simulation (not a power cut): next run restores files
    PASS download resumes at offset 4
    PASS helper swap rolls back unhealthy build
    PASS helper swap keeps healthy build
    PASS helper rejects wrong hash
    30 passed, 0 failed

## شبیه‌سازی‌شده
- کشتن پردازه وسط Apply: PASS. این تست قطع برق نیست و رفتار دیسک و Cache ویندوز هنگام قطع برق آزمایش نشده.
- Resume: منبع ساختگی (نه سرور واقعی): PASS
- Swap و Rollback در Helper: تابع Swap با اجرای ساختگی: PASS
- رابط: فقط کنترل نوع با Stub و درستی XML در XAML

## اجرا نشده
Build ویندوز و build.cmd، اجرا و ظاهر WPF، Windows 7، Windows 10/11، دانلود و Range واقعی از GitHub،
اجرای کامل UpdateHelper.exe، دسترسی ادمین و اجرای غیرادمین، بستن و اجرای GoldDesign.

## محدودیت‌ها
- مسیرهای حفاظتی با بسته واقعی GoldDesign بررسی نشده‌اند.
- در Self Update، اگر تعویض Updater.exe شکست بخورد، UpdateHelper.exe جدید باقی می‌ماند (نسخه قبلی با پسوند .bak).
- هنگام بررسی آنلاین (حداکثر حدود ۵۰ ثانیه) دکمه ZIP غیرفعال است.
- فونت Vazirmatn همراه بسته نیست؛ انیمیشن و آیکون اختصاصی اضافه نشده.
- پشتیبان‌های قدیمی در Updater\work پاک نمی‌شوند.


## اصلاح Self Update پس از گزارش اولیه (۲۰۲۷-۰۱-۰۱)

- جایگزینی `UpdateHelper.exe` از مرحله پیش از تعویض `Updater.exe` به بعد از اجرای نسخه جدید و دریافت health handshake منتقل شد.
- فایل کمکی فقط وقتی جایگزین می‌شود که SHA-256 نسخه در حال اجرا با `updaterSha256` ثبت‌شده در marker تطبیق داشته باشد.
- تعویض Helper با staging، بررسی SHA-256 و backup انجام می‌شود؛ marker امکان تکمیل عملیات پس از اجرای مجدد را فراهم می‌کند.
- تست‌های جدید برای تأخیر تعویض Helper تا تطبیق نسخه Updater و رد فایل stage خراب اضافه شده‌اند.
- **این تغییرات هنوز Build یا اجرا نشده‌اند.** تست‌های ۳۰گانه بخش بالایی مربوط به سورس پیش از این اصلاح هستند و PASS آن‌ها به نسخه جدید تعمیم داده نمی‌شود.
- تست بعدی لازم: اجرای `build.cmd` روی Windows 11، سپس تست Self Update آنلاین و ZIP، و بررسی شکست/توقف فرایند در مراحل مختلف جایگزینی.
