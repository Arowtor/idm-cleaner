<div dir="rtl">

# IDM Cleaner — پاک‌سازی هوشمند لیست دانلودهای IDM

برنامه‌ای برای ویندوز که لیست دانلودهای **Internet Download Manager (IDM)** را با فایل‌های واقعی روی دیسک تطبیق می‌دهد، رکوردهای بی‌استفاده را پیدا می‌کند، مسیر فایل‌های جابه‌جا‌شده را داخل IDM اصلاح می‌کند و پوشه موقت (DwnlData) را سازماندهی می‌کند — همه با بکاپ و تأیید شما.

![پنجره اصلی برنامه](screenshots/01-main-window.png)

## امکانات

- **استخراج خودکار پوشه‌ها از IDM**: پوشه اصلی دانلود + پوشه همه دسته‌ها (موزیک، ویدیو، عکس/سند، برنامه‌ها، فشرده و...) از تنظیمات رجیستری خود IDM خوانده می‌شود؛ اگر دسته‌ای روی درایو دیگری باشد همان‌جا اسکن می‌شود.
- **اسکن سریع به سبک Everything**: ایندکس فقط نام/مسیر فایل‌ها با پیمایش موازی ساخته می‌شود (حجم فایل‌ها lazy خوانده می‌شوند)؛ اگر Everything نصب باشد از ایندکس آماده آن (`es.exe`) استفاده می‌شود.
- **تطبیق دقیق با مسیر ذخیره‌شده واقعی IDM** (مقدار `EncLNFSW` در رجیستری، با رمزگشایی XOR-15): هر رکورد در یکی از چهار دسته قرار می‌گیرد:
  - 🟩 **موجود**: فایل سر جای ذخیره‌شده خودش در IDM هست.
  - 🟦 **در مسیر دیگر**: فایل با اسم و حجم دقیق پیدا شده ولی جابه‌جا شده؛ مسیرش داخل IDM **قابل اصلاح** است.
  - 🟨 **مشکوک**: هم‌نام یا هم‌حجم هست ولی مطمئن نیست (مثلاً نسخه جدیدتر جایگزین شده). با نمایش تاریخ ساخت فایل روی دیسک و تاریخ دانلود رکورد، دستی راستی‌آزمایی و اصلاح می‌شود.
  - 🟥 **ناموجود**: هیچ فایلی با آن اسم در پوشه‌های اسکن‌شده نیست؛ کاندید حذف از لیست.
- **حذف امن از لیست IDM**: حذف رکوردها با بکاپ‌گیری اجباری `.reg`، بستن IDM حین عملیات (و بازکردن دوباره بعدش) و گزارش کار. فایل‌های واقعی روی دیسک دست نمی‌خورند.
- **اصلاح مسیر در IDM**: برای فایل‌های جابه‌جا‌شده، مسیر ذخیره‌شده داخل IDM با مسیر واقعی جایگزین می‌شود.
- **تأیید دستی مشکوک‌ها**: اگر مطمئن شدید فایل پیداشده همان دانلود است (مثلاً نسخه جدیدتر)، مسیر و حجم رکورد با فایل واقعی یکی می‌شود.
- **مدیریت پوشه موقت IDM (DwnlData)**: پوشه‌های موقت به سه دسته تقسیم می‌شوند — یتیم (بدون رکورد، امن برای حذف)، باقی‌مانده دانلود تمام‌شده (امن)، و ناتمام (داده ادامه دانلود؛ فقط همراه با حذف رکوردش از IDM و با بکاپ حذف می‌شود).
- **حالت خودکار هوشمند**: اسکن خودکار هنگام باز شدن + دکمه اجرای خودکار که اصلاح مسیرهای مطمئن و پاک‌سازی پوشه موقت امن را یکجا انجام می‌دهد. دانلودها همچنین می‌توانند بر اساس سایت مبدأ به‌صورت خودکار در دسته‌های IDM گروه‌بندی شوند (مثل پکیج‌های JDownloader) — این گزینه پیش‌فرض **خاموش** است، چون برای هر سایت یک دسته در IDM می‌سازد. حذف خودکار ناموجودها گزینه‌ای جدا و پیش‌فرض خاموش است. مشکوک‌ها هیچ‌وقت خودکار دست نمی‌خورند.
- گزینه‌های قابل تنظیم (ذخیره در `settings.json`): اسکن خودکار، شامل همه درایوها، اصلاح خودکار مسیرها، پاک‌سازی خودکار موقت، حذف خودکار ناموجودها.
- **زبان رابط کاربری**: انگلیسی (پیش‌فرض) و فارسی — انتخاب از کمبوی `Language` بالای برنامه؛ انتخاب ذخیره می‌شود و با یک بار Restart برنامه اعمال می‌شود. راهنمای داخلی (F1) و تول‌تیپ‌ها هم به هر دو زبان‌اند.
- **بکاپ کامل تک‌فایلی و ریستور** (`.idmbak`): Export کامل رجیستری IDM + فایل‌های دیتای IDM + مانیفست مرتب‌شده همه دانلودها (اسم فایل + مسیر + لینک دانلود + صفحه مبدأ + حجم + تاریخ) + لینک‌ها و پسوردها داخل **یک فایل**؛ ریستور از همان یک فایل (با بکاپ ایمنی خودکار از وضعیت فعلی). پسورد بکاپ **اختیاری** است (AES-GCM وقتی تعیین شود، وگرنه بدون رمز). هنگام ریستور، مسیرهای داخل بکاپ به‌صورت پیش‌فرض روی **مسیرهای فعلی IDM همین سیستم** نگاشت می‌شوند (پوشه اصلی، دسته‌ها، موقت و مسیر ذخیره‌شده هر رکورد) تا همه‌چیز سر جای درست خودش بنشیند؛ با برداشتن تیک گزینه مربوطه در فرم ریستور می‌توان مسیرهای بکاپ را عیناً برگرداند.
- **فایل جدا‌ی لینک‌ها و پسوردها** (`.idmlinks`): لینک‌ها گروه‌بندی‌شده بر اساس سایت + پسورد هر دانلود و لیست پسورد آرشیوها (رمزنگاری اختیاری با پسورد بکاپ)؛ قابل واردکردن مستقل به برنامه.
- **گاوصندوق محلی پسورد آرشیو** (رمزنگاری DPAPI ویندوز) داخل برنامه.
- **ارسال لینک به IDM از داخل برنامه** (پیست/درگ‌ودراپ/ایمپورت متنی، شناسایی و حذف تکراری لینک‌ها، افزودن به صف یا دانلود فوری از طریق COM رسمی IDM با خط فرمان به‌عنوان پشتیبان).
- **دسته‌ها و صف واقعی داخل IDM**: انتقال رکوردهای انتخاب‌شده به دسته‌های IDM (و ساخت دسته سفارشی جدید با نام/پوشه/پسوند)، جلو بردن رکوردها در صف IDM (اولویت) و حذف از صف — تغییرات مستقیم در ساختارهای خود IDM با بکاپ.
- **راهنمای داخلی فارسی** (دکمه «راهنما» یا کلید F1) و **ToolTip** روی همه کنترل‌ها.
- خروجی CSV از نتیجه بررسی.

![مدیریت پوشه موقت](screenshots/03-temp-manager.png)

![راهنمای برنامه](screenshots/02-help.png)

## دانلود و اجرا

از بخش [**Releases**](../../releases) یکی از دو نسخه زیر را دانلود کنید:

| نسخه | فایل | حجم | توضیح |
|---|---|---|---|
| **سبک (Light)** | `IdmCleaner-light.exe` | حدود ۰٫۳MB | نیازمند نصب [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) روی سیستم (ویندوز به‌صورت پیش‌فرض فقط .NET Framework 4.8 دارد که متفاوت است). اگر این ران‌تایم را دارید همین نسخه کافی است. |
| **کامل (Full)** | `IdmCleaner-v1.0.0-full.zip` | حدود ۶۱MB (پس از استخراج ~۱۴۶MB) | نسخه self-contained: کل ران‌تایم .NET داخل فایل است و **نیازی به نصب هیچ چیزی نیست**؛ کافی است از حالت zip دربیاورید و `IdmCleaner.exe` را اجرا کنید. |

- نیازمندی مشترک: ویندوز ۱۰/۱۱ نسخه ۶۴ بیت.
- هنگام اولین اجرا روی «شروع بررسی» کلیک کنید (یا اگر اسکن خودکار روشن است صبر کنید اسکن تمام شود)، نتیجه را در جدول ببینید، تیک‌های لازم را بزنید و عملیات موردنظر را انجام دهید.

## حالت خودکار هوشمند چطور کار می‌کند؟

۱. اسکن و تطبیق انجام می‌شود. ۲. برنامه خلاصه کار (تعداد اصلاح مسیر / حذف / حجم قابل آزادسازی) را نشان می‌دهد و شما تأیید می‌کنید. ۳. از همه رکوردهای درگیر بکاپ `.reg` گرفته می‌شود، IDM بسته می‌شود، تغییرات اعمال و IDM دوباره باز می‌شود. ۴. گزارش کامل در پوشه `backups\<تاریخ>-auto` کنار برنامه ذخیره می‌شود.

## ایمنی و بکاپ

- قبل از هر حذف/اصلاح، بکاپ `.reg` رکوردها در پوشه `backups` کنار برنامه ذخیره می‌شود؛ برای برگرداندن یک رکورد کافی است روی فایلش دوبار کلیک کنید.
- IDM هنگام عملیات باید بسته باشد (برنامه خودش می‌بندد و بعد باز می‌کند؛ چون IDM به Tray می‌رود ممکن است برای بستن اجباری از شما تأیید بگیرد).
- «حذف از لیست» فقط رکورد را پاک می‌کند؛ فایل دانلودشده روی دیسک دست نمی‌خورد.
- برنامه هیچ داده‌ای را به شبکه نمی‌فرستد؛ همه‌چیز به‌صورت محلی روی سیستم شما انجام می‌شود.

## ساخت از روی سورس

نیازمند [‎.NET 8 SDK](https://dotnet.microsoft.com/download) (یا بالاتر):

```powershell
dotnet publish src/IdmCleaner.App/IdmCleaner.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist
```

تست‌ها:

```powershell
dotnet run --project tests/IdmCleaner.Tests/IdmCleaner.Tests.csproj
```

## ساختار پروژه

```
src/
  IdmCleaner.Core/   منطق اصلی: خواندن رجیستری IDM، رمزگشایی EncLNFSW، ایندکس فایل، تطبیق، اسکن پوشه موقت، خودکارسازی
  IdmCleaner.App/    رابط گرافیکی ویندوز (WinForms)
tests/
  IdmCleaner.Tests/  تست‌های خودکار (بدون وابستگی خارجی)
docs/                اسناد طراحی و برنامه پیاده‌سازی
screenshots/         تصاویر محیط برنامه
```

## سلب مسئولیت

> ⚠️ **این نرم‌افزار «همان‌طور که هست» (AS IS) و بدون هیچ‌گونه ضمانتی ارائه می‌شود. استفاده از آن با مسئولیت کامل خود کاربر است.**

- سازنده و توسعه‌دهندگان این پروژه **هیچ مسئولیتی** در قبال هیچ‌گونه مشکل، خرابی یا خسارتی که از استفاده (یا عدم امکان استفاده) از این نرم‌افزار ایجاد شود نمی‌پذیرند؛ از جمله: حذف اشتباه رکوردها، از دست رفتن فایل‌ها یا داده‌های دانلود، از کار افتادن یا به‌هم‌ریختن لیست/صف دانلودهای IDM، نیاز به نصب مجدد IDM یا ویندوز، و هر خسارت مستقیم یا غیرمستقیم.
- این ابزار در رجیستری ویندوز و پوشه‌های موقت IDM تغییراتی ایجاد می‌کند (حذف/اصلاح رکورد و مسیر، پاک‌کردن پوشه‌های موقت). حذف پوشه موقت یک دانلود ناتمام یعنی ادامه آن دانلود دیگر ممکن نخواهد بود.
- **قبل از استفاده، خودتان بکاپ کامل بگیرید**: Export کامل از کلید `HKCU\Software\DownloadManager` و نگه‌داری از فایل‌های مهم‌تان. ابزار قبل از هر تغییر بکاپ `.reg` رکوردهای درگیر را می‌گیرد، ولی بکاپ‌گیری نهایی و اطمینان از سالم‌بودنش بر عهده کاربر است.
- این پروژه مستقل است و هیچ وابستگی یا تأییدی از طرف Tonec Inc. (سازنده Internet Download Manager) ندارد.
- لایسنس MIT هم همین سلب ضمانت و سلب مسئولیت («THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND... IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY») را از نظر حقوقی پوشش می‌دهد.

### Disclaimer (English)

> ⚠️ **This software is provided "AS IS", without warranty of any kind. Use it at your own risk.**

The authors and contributors accept **no liability** for any problem, damage, or loss arising from the use or inability to use this software — including deleted/incorrectly modified IDM records, lost files or download data, a broken download list/queue, or any direct or indirect damages. This tool modifies the Windows registry and IDM's temp folders; deleting an incomplete download's temp folder makes resuming that download impossible. **Always back up first** (export the full `HKCU\Software\DownloadManager` key and keep your important files safe). This project is independent and is not affiliated with or endorsed by Tonec Inc. The MIT license likewise disclaims all warranties and liability.

---

# English summary

**IDM Cleaner** is a Windows utility that reconciles Internet Download Manager's download list with the files actually on disk. It reads IDM's folders (main + per-category) from the registry, scans them Everything-style (parallel name indexing, or the Everything `es.exe` index when available), decodes each entry's stored final path (`EncLNFSW`), and classifies entries as Found / Found-elsewhere (path fixable) / Suspicious / NotFound. It can safely remove stale list entries, repair stored paths, manually confirm suspicious entries, and organize IDM's `DwnlData` temp folder — always with `.reg` backups, IDM closed during writes, and a one-click smart automation mode. A built-in Persian guide (F1) and tooltips explain every control.

Download from [Releases](../../releases): `IdmCleaner-light.exe` (~0.3 MB, requires the .NET 8 Desktop Runtime) or `IdmCleaner-v1.0.0-full.zip` (~61 MB, self-contained — extract and run, nothing to install). Windows 10/11 x64. The UI defaults to English, with Persian selectable in-app (Language dropdown; applied after a restart). Also included: single-file full backup/restore (.idmbak, optional passphrase), a separate links+passwords file (.idmlinks), a local DPAPI password vault, sending links to IDM (COM/CLI), and real in-IDM category + queue-priority management via the registry — always with backups.

</div>
