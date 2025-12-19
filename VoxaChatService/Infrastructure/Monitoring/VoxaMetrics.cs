using System.Diagnostics.Metrics;

namespace VoxaChatService.Infrastructure.Monitoring;

public static class VoxaMetrics
{
    // Meter = ابزار ثبت متریک‌ها برای سرویس Voxa
    public static readonly Meter Meter = new("Voxa.Metrics", "1.0.0");

    // شمارنده تعداد پیام‌های ارسال‌شده
    public static readonly Counter<long> MessagesSent =
        Meter.CreateCounter<long>("voxa_messages_sent", "count", "Total messages sent");

    // زمان پاسخ endpoint /api/messages/recent (در میلی‌ثانیه)
    public static readonly Histogram<double> ReadLatency =
        Meter.CreateHistogram<double>("voxa_recent_read_latency_ms", "ms", "Latency of recent message reads");

}