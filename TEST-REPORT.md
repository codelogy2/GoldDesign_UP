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
