namespace QuanNhaLa.Services;

/// <summary>Chạy sinh việc chăm sóc lúc khởi động và định kỳ mỗi 6 giờ.</summary>
public class CareJobService(IServiceScopeFactory scopes, ILogger<CareJobService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var generator = scope.ServiceProvider.GetRequiredService<CareTaskGenerator>();
                    var n = await generator.GenerateAsync(stoppingToken);
                    log.LogInformation("Đã sinh {Count} việc chăm sóc tự động", n);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Lỗi job nền không được làm sập ứng dụng.
                    log.LogError(ex, "Sinh việc chăm sóc tự động thất bại");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Ứng dụng đang tắt.
        }
    }
}
