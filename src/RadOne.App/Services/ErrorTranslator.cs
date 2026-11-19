using System.IO;
using Microsoft.EntityFrameworkCore;
using RadOne.Domain.Primitives;

namespace RadOne.App.Services;

/// <summary>
/// ترجمه استثناءها به پیام فارسی ساده برای نمایش به کاربر. (ممیزی — C3)
/// استثناءهای Domain که از قبل فارسی‌اند دست‌نخورده عبور می‌کنند.
/// </summary>
public static class ErrorTranslator
{
    public static string ToFarsi(Exception ex)
    {
        // لاگ فنی برای عیب‌یابی (پیام کاربر دست‌نخورده می‌ماند)
        try
        {
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(AppContext.BaseDirectory, "radone-ui-errors.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { /* لاگ نوشته نشد — ادامه بده */ }

        // 1) استثناء دامنه — پیام از قبل فارسی است
        if (ex is DomainException domainEx)
            return domainEx.Message;

        // 2) InnerException دامنه (مثلاً TargetInvocationException)
        if (ex.InnerException is DomainException innerDomain)
            return innerDomain.Message;

        // 3) خطاهای دیتابیس
        if (ex is DbUpdateException dbEx)
        {
            if (dbEx.InnerException is Exception inner)
                return DbError(inner);
            return "خطا در ذخیره‌سازی اطلاعات. داده‌ها معتبر نیستند یا تکراری‌اند.";
        }

        if (ex is Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
            return "اطلاعات همزمان توسط کاربر دیگری تغییر کرده است. صفحه را تازه‌سازی کنید.";

        if (ex is Npgsql.NpgsqlException npgsql)
            return DbError(npgsql);

        if (ex is IOException)
            return "خطا در دسترسی به فایل. مسیر فایل را بررسی کنید.";

        if (ex is UnauthorizedAccessException)
            return "دسترسی لازم را ندارید.";

        if (ex is TimeoutException)
            return "پاسخ‌گویی سیستم بیش از حد طول کشید. دوباره تلاش کنید.";

        if (ex is InvalidOperationException && ex.Message.Contains("اتصال"))
            return ex.Message;

        // 4) پیش‌فرض: پیام انگلیسی را با پیش‌فرض فارسی جایگزین کن
        return DbError(ex);
    }

    private static string DbError(Exception ex)
    {
        var msg = ex.Message;

        // الگوهای رایج EF/Npgsql → فارسی
        if (msg.Contains("unique", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("23505"))
            return "این مقدار قبلاً ثبت شده است (تکراری). مقدار دیگری وارد کنید.";

        if (msg.Contains("foreign key", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("23503"))
            return "رکورد وابسته وجود ندارد یا قبلاً حذف شده است.";

        if (msg.Contains("not null", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("23502"))
            return "یکی از فیلدهای الزامی خالی است.";

        if (msg.Contains("numeric", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("22P02"))
            return "مقدار عددی وارد شده معتبر نیست.";

        if (msg.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("42P01", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("relation", StringComparison.OrdinalIgnoreCase) && msg.Contains("not exist", StringComparison.OrdinalIgnoreCase))
            return "دادهٔ مورد نیاز این صفحه در دیتابیس ساخته نشده است. ابتدا DbTool را با «init» اجرا کنید یا با مدیر تماس بگیرید.";

        if (msg.Contains("second operation was started", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("A second operation", StringComparison.OrdinalIgnoreCase))
            return "بارگذاری همزمان انجام شد. صفحه را دوباره باز کنید.";

        if (msg.Contains("connection", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
            msg.Contains(" refused", StringComparison.OrdinalIgnoreCase))
            return "اتصال به دیتابیس برقرار نشد. تنظیمات اتصال را بررسی کنید.";

        if (msg.Contains("database", StringComparison.OrdinalIgnoreCase) &&
            msg.Contains("does not exist", StringComparison.OrdinalIgnoreCase))
            return "دیتابیس پیدا نشد. ابتدا DbTool را با «init» اجرا کنید.";

        // پیش‌generic
        return "خطای غیرمنتظره رخ داد. لطفاً دوباره تلاش کنید.";
    }
}
