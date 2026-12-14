using System.Security.Cryptography;
using System.Text;

namespace QuanNhaLa.Helpers;

/// <summary>
/// Sinh mã dùng một lần cho email xác minh / đặt lại mật khẩu.
/// Mã gửi cho khách là chuỗi ngẫu nhiên; CSDL chỉ lưu bản băm để lộ CSDL cũng không dùng lại được.
/// </summary>
public static class SecureTokens
{
    public static string New()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    public static string Hash(string token) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
