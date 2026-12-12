using System.Net;
using System.Net.Mail;

namespace QuanNhaLa.Services;

public interface IEmailSender
{
    bool IsConfigured { get; }
    Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default);
}

/// <summary>
/// Gửi email qua SMTP nếu cấu hình Email:* trong appsettings. Chưa cấu hình thì chỉ ghi log
/// để thông báo trong ứng dụng vẫn hoạt động bình thường.
/// </summary>
public sealed class SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> log) : IEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Email:SmtpHost"]);

    public async Task<bool> SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            log.LogInformation("[Email bỏ qua - chưa cấu hình SMTP] tới {To}: {Subject}", to, subject);
            return false;
        }
        try
        {
            var host = config["Email:SmtpHost"]!;
            var port = config.GetValue("Email:SmtpPort", 587);
            var from = config["Email:From"] ?? config["Email:UserName"];
            if (string.IsNullOrWhiteSpace(from)) return false;

            using var message = new MailMessage
            {
                From = new MailAddress(from, config["Email:FromName"] ?? "Quán Nhà Lá"),
                Subject = subject,
                Body = body,
                IsBodyHtml = false,
            };
            message.To.Add(to);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = config.GetValue("Email:UseSsl", true),
                DeliveryMethod = SmtpDeliveryMethod.Network,
            };
            var user = config["Email:UserName"];
            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, config["Email:Password"]);

            await client.SendMailAsync(message, ct);
            log.LogInformation("Đã gửi email tới {To}: {Subject}", to, subject);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Gửi email tới {To} thất bại", to);
            return false;
        }
    }
}
