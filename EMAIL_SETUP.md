# تنظیم ارسال ایمیل تأیید

رمز ایمیل را هیچ‌وقت در `appsettings.json` ننویس و کامیت نکن.

## تست بدون هیچ حساب ایمیلی
اگر یوزرنیم یا پسورد SMTP خالی باشد و برنامه در `Development` اجرا شود، ایمیلی ارسال نمی‌شود و متن آن در `TripMate/App_Data/DevEmails` ذخیره می‌شود. فایل را در مرورگر باز کن و روی لینک تأیید کلیک کن. پیام «ایمیل ارسال شد» در این حالت فقط یعنی فایل ساخته شده است.

## ارسال با ایمیل دامنه (بدون App Password)
اگر هاست دامنه‌ات سرویس ایمیل دارد، یک صندوق مثل `noreply@your-domain.com` بساز:

```bash
dotnet user-secrets set "Email:Smtp:Host" "mail.your-domain.com"
dotnet user-secrets set "Email:Smtp:Port" "587"
dotnet user-secrets set "Email:Smtp:Username" "noreply@your-domain.com"
dotnet user-secrets set "Email:Smtp:Password" "MAILBOX_PASSWORD"
```

آدرس سرور را از پنل هاست بردار. این برنامه STARTTLS (معمولاً پورت 587) را پشتیبانی می‌کند و با SSL مستقیم روی پورت 465 کار نمی‌کند.

## ۱. ساخت App Password در گوگل
1. در حساب گوگل، تأیید دومرحله‌ای (2-Step Verification) را روشن کن.
2. از https://myaccount.google.com/apppasswords یک App Password بساز.

رمز معمولی Gmail برای SMTP کار نمی‌کند.

## ۲. اجرای محلی (User Secrets)
در پوشه `TripMate` (جایی که فایل `.csproj` است):

```bash
dotnet user-secrets set "Email:Smtp:Username" "you@gmail.com"
dotnet user-secrets set "Email:Smtp:Password" "APP_PASSWORD"
dotnet user-secrets set "AdminAccount:Password" "A_NEW_STRONG_PASSWORD"
dotnet ef database update
dotnet run --launch-profile https
```

User Secrets فقط در محیط `Development` خوانده می‌شود.

## ۳. روی هاست (متغیرهای محیطی)
```
Email__Smtp__Username=you@gmail.com
Email__Smtp__Password=APP_PASSWORD
AdminAccount__Password=A_NEW_STRONG_PASSWORD
App__PublicBaseUrl=https://your-domain.com
```

## اگر باز هم ارسال نشد
خطای دقیق در لاگ برنامه با عبارت `Could not send confirmation email` یا `Could not resend confirmation email` ثبت می‌شود.

| خطا در لاگ | علت محتمل |
|---|---|
| `SMTP authentication is not configured` | یوزرنیم یا پسورد خالی است |
| `5.7.0 Authentication Required` یا `5.7.8` | App Password اشتباه است |
| Timeout یا `Failure sending mail` | پورت 587 بسته است یا دسترسی به Gmail از آن شبکه فیلتر است |
| `Invalid object name 'PendingRegistrations'` (خطای صفحه ثبت‌نام) | `dotnet ef database update` اجرا نشده |
