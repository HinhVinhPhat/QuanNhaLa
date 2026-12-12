namespace QuanNhaLa.Services;

/// <summary>Chạy quét thông báo lúc khởi động và mỗi 30 phút.</summary>
public class NotificationJobService(IServiceScopeFactory scopes, ILogger<NotificationJobService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var generator = scope.ServiceProvider.GetRequiredService<NotificationGenerator>();
                    var n = await generator.GenerateAsync(stoppingToken);
                    if (n > 0) log.LogInformation("Đã tạo {Count} thông báo", n);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Quét thông báo thất bại");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
